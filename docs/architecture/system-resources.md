# What a component asks of the system

A component that holds something of the system's (a camera, a microphone, a location, a sensor, a media session, a
connection that feeds only what is shown) needs the same few things on every system: to know when the user can no
longer see it, so that it lets go; to know when memory is short; to ask the user for access and hear the answer; and
to declare at build time what the application must state to the system. This file describes what the core provides
for each, how each system's own model maps onto it, and what a platform implements.

## The application's lifecycle

### The model

The systems disagree about what an application's lifecycle is. iOS reports each scene's activation state
(foreground active, foreground inactive, background) and suspends a process in the background without notice.
Android reports each activity's start, resume, pause and stop, and ends a cached process without notice. A desktop
application runs until it quits; its windows are minimised, covered, moved to another desktop, and the computer
sleeps. A web page is shown, hidden, frozen and kept in the back-forward cache.

What these share, and what a component needs, is two facts: **whether the user can see a window**, and **whether
the system is about to stop running the application**. Fuju builds the lifecycle from those two facts:

- **`AppWindow.IsOnScreen`** (tracked, per window): the window is open, not hidden by the application, not
  minimised, and not occluded as the platform reports it (`IPlatformWindow.IsOccluded`).
- **`AppLifecycle.State`** (tracked, per platform): an `AppState`, ordered from the least present to the most:
  - `Suspended`: the system is about to stop running the application, or has (the platform's suspension);
  - `Background`: none of its windows is on the screen;
  - `Inactive`: one is, and none has the keyboard focus;
  - `Active`: one is on the screen and has the focus.

  `State >= AppState.Inactive` asks whether anything can be seen.
- **`AppLifecycle.MemoryWarning`**: raised with whether the shortage is critical.

The state is derived, never set: each platform reports its windows' occlusion, minimisation and focus, its own
suspension and its memory warnings, and the core works the state out (`LifecycleMonitor`, `Hosting/AppLifecycle.cs`).
The same rules then hold everywhere, and `Fuju.Testing` drives them by reporting the same facts.

There is no notice of the application's end. iOS, Android and the browsers end an application in the background
without one, and a desktop's own end is `App.Ending`. What must survive the system ending the application is saved
when `State` drops to `Background`. This is the convention of iOS (`sceneDidEnterBackground`) and Android (`onStop`).

### Timing

A drop is reported at once, and the effects that follow it run before the platform's notice returns: the system may
stop the application right after (iOS and Android suspend a process soon after it leaves the screen; the computer
sleeps; the browser freezes the page). A window that goes off the screen flushes the application's pending effects
before its notice returns, for the same reason.

A rise is reported once the events of the moment have been handled (one posted update). This is so that focus moving
from one of the application's windows to another does not report `Inactive` in between.

Each platform the application runs windows on has its own monitor, created when its first window opens or when
code first reads the state there. Code in a window reads its platform's state; code outside every window reads the
running application's. A platform starts reporting suspension only once something reads the state
(`IPlatform.ObserveSuspension`). It starts reporting memory warnings only once something keeps what it could give
back, or subscribes (`IPlatform.ObserveMemoryPressure`).

Popups do not take part: a platform never gives a popup the keyboard focus (see [Popups](platforms.md#popups)), and
a popup is seen through its owner.

### What the core does with it

- **Frames.** A window off the screen draws nothing. A frame it asks for waits until it comes back
  (`WindowHost.HoldFrame`), so animations, the caret's blink and other timed frames cost nothing. The application's
  state goes on changing, and the effects that follow it run from the platform's queue instead of a frame.
  Animations are timed by the frame clock, so one that was running is where its time has taken it when the window
  comes back. Popups are not held: a platform closes them where the owner is minimised, and draws those it keeps.
- **Images.** The image cache gives back, on a warning, the decoded renditions no node shows, down to half its
  capacity. On a critical warning it gives back all of them, and the encoded bytes too. It does this before the
  application's handlers run.

### The platform's part

| Member | What it reports |
|---|---|
| `IWindowEvents.OnOcclusionChanged(bool)`, `IPlatformWindow.IsOccluded` | Nothing of the window can be seen, as the system judges, though it is open, shown and not minimised |
| `IPlatform.ObserveSuspension(Action<bool>?)` | The system is about to stop running the application's code (`true`), and runs it again (`false`). Called from the system's own notice, which may be the last chance to run |
| `IPlatform.ObserveMemoryPressure(Action<bool>?)` | Memory is short; `true` when the system is about to end processes |

Each system's mapping:

| System | Occluded | Suspended | Memory |
|---|---|---|---|
| macOS | `windowDidChangeOcclusionState:`, the window's `occlusionState` without `NSWindowOcclusionStateVisible`: covered, on another Space, the application hidden, the display asleep | `NSWorkspaceWillSleepNotification` to `NSWorkspaceDidWakeNotification` | a dispatch source of memory pressure: warn, critical |
| Windows | cloaked by the window manager (another virtual desktop, hidden by the shell), or a present found the window invisible (screen locked or off). A window covered by others is not reported | `WM_POWERBROADCAST`: `PBT_APMSUSPEND` to `PBT_APMRESUMEAUTOMATIC`, while a window is open | `CreateMemoryResourceNotification` (low, reported critical; once per shortage, until memory is high again) |
| Linux | Wayland: the toplevel's `suspended` state (`xdg_toplevel` version 6). X11: nothing more; a window the window manager hides is minimised | logind's `PrepareForSleep` on the system bus, where it can be reached (not in a Flatpak sandbox without `--system-talk-name=org.freedesktop.login1`) | the portal's memory monitor (`LowMemoryWarning`: 50 and 100 warnings, 255 critical) |
| iOS | the scene in the background (`sceneDidEnterBackground:` to `sceneWillEnterForeground:`). An inactive scene is seen and loses the focus | nothing: iOS suspends a background process without notice | a dispatch source of memory pressure |
| Android | the activity stopped (`onStop` to `onStart`). A paused activity (a dialog over it, split screen) is seen | nothing: Android ends a cached process without notice | `onTrimMemory` (`BACKGROUND`, `MODERATE` and the running levels before Android 14 as warnings; `COMPLETE` and `RUNNING_CRITICAL` critical) and `onLowMemory` (critical), on the application's context |
| The web | the page hidden (`visibilitychange`): every window at once | `freeze` to `resume`, and `pagehide` to `pageshow` when the page goes into the back-forward cache (`persisted`) | nothing |

### Testing

`Fuju.Testing` reports the same facts the systems do. `TestWindow.SetOccluded`, `SetFocused` and `UserSetsState`
cover a window, `TestPlatform.SetSuspended` the platform, and `TestPlatform.WarnMemory` memory. `UITest` has the
same as properties that run until idle: `WindowOccluded`, `WindowFocused`, `Suspended`, `WarnMemory`. A component's
test drives its window off the screen and back and checks that it let go and took the resource again.
`TestPlatform.ObservesSuspension` and `ObservesMemoryPressure` say whether the core is listening.
