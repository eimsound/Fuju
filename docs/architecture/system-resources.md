# What a component asks of the system

A component that holds something of the system's (a camera, a microphone, a location, a sensor, a media session, a
connection that feeds only what is shown) needs the same few things on every system: to know when the user can no
longer see it, so that it lets go; to know when memory is short; to ask the user for access and hear the answer; and
to declare what the application must state to the system for it.
This file describes what the core provides for each, how each system's own model maps onto it, and what a platform
implements, and how a component declares at build time what each system must be told for it.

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

## Permissions

### The model

A component creates one `SystemPermission` per kind (`"camera"`, `"location"`) and keeps it. `Status` is tracked:
`NotDetermined`, `Granted`, `Denied` or `Restricted` (a policy the user cannot change). `RequestAsync` asks the user
where the system asks; a request while another is open returns the open one, and its answer, from whatever thread the
system gives it, reaches `Status` on the UI thread. `OpenSettingsAsync` shows the system's settings where the user
changes a refusal, where `CanOpenSettings`.

Who answers, in order:

1. **The platform**, where its system has a channel that works by name (`IPlatformPermissions`, found by a type test).
2. **The component's `PermissionSource`**, its own code for the system's framework: AVFoundation or CoreLocation on
   Apple's systems, a desktop portal on Linux, a browser API that asks when used.
3. **Neither**: the system asks nothing, and the permission is `Granted`.

The status is read on its first read, after each request, when the platform announces a change, and whenever the
application becomes `Active` (`LifecycleMonitor.BecameActive`), which is when a change the user made in the system's
settings shows.

### Each system

| System | Status | Request | Settings |
| --- | --- | --- | --- |
| Android | `AndroidPermissions` names: granted if any is; denied once the user has answered for one | one queue for the process through the activity in front (`onRequestPermissionsResult`); a dismissed question leaves the status | the application's details page |
| The web | `WebPermission` through the Permissions API, followed by its change events; a name the browser does not know is `NotDetermined` | none: the browser asks when its API is used | none |
| Windows | `WindowsCapability` from the privacy settings (`CapabilityAccessManager\ConsentStore`): the computer's switch off is `Restricted`; the user's switch for all applications, or for desktop applications (for a packaged application, its own), off is `Denied` | none: Windows asks a desktop application nothing | `ms-settings:privacy-<page>` |
| iOS | the source | the source | the application's page of Settings |
| macOS, Linux | the source | the source | the source's `SettingsUri` |

### Testing

`TestPlatform` answers for every permission by its name, so a component's tests never reach its source:
`SetPermission` sets a status (announced, or left for the return to `Active` to find), `AnswerPermissionRequests`
answers every request from then on, and `PendingPermissionRequests` with `AnswerPermissionRequest` hold a request open
and answer it from any thread. `PermissionRequests` and `OpenedPermissionSettings` record what was asked.

## Declarations

### The mechanism

A component says what the systems must be told for it once, with attributes on its assembly (`Fuju.Platform`):
`AppleUsageDescription`, `MacEntitlement`, `iOSEntitlement`, `AppleFramework` and `FlatpakPermission`. The core's
build file (`src/Fuju/build/Fuju.Declarations.targets`, imported by `Fuju.targets`) runs after
`ResolveAssemblyReferences` in every executable that is not a test project, reads the attributes of each referenced
assembly that is not the framework's, and makes `FujuDeclaration` items (the value, its `Kind` and the declaring
assembly as `Source`). The platforms' build files write them where each system reads them.

Reading the assemblies rather than items of a component's build file is what makes a project reference work the same
as a package reference: a package's `buildTransitive` file is imported, a referenced project's is not, but both put
their assembly in `ReferencePath`. The task is an inline one (`RoslynCodeTaskFactory`), which compiles against
netstandard, so it reaches `System.Reflection.MetadataLoadContext`, which ships beside MSBuild, through reflection and
uses only `Assembly` and `CustomAttributeData` directly. Its result is kept in `obj/` and read again only when a
reference changes, so a warm build does not compile the task.

### Each system

| Declaration | Where it goes |
| --- | --- |
| `AppleUsageDescription` | macOS: the bundle's Info.plist (`FujuPackage`); iOS: a partial app manifest. The text is the application's `FujuUsageDescription` item; a declared key with no text, by an item or in the application's own plist, stops the build, since the system ends the process when the component asks |
| `MacEntitlement` | merged into `FujuCodesignEntitlements` for `codesign`, the application's value winning: the hardened runtime a packaged application is signed with refuses the camera, the microphone and the location without them |
| `iOSEntitlement` | `CustomEntitlements`, unless the application sets it |
| `AppleFramework` | `DirectPInvoke` of the framework and `-framework` for a macOS or iOS runtime identifier |
| `FlatpakPermission` | the Flatpak manifest's `finish-args`; `Fuju.Linux` itself declares `--system-talk-name=org.freedesktop.login1` for the computer's sleep |

Android needs none of them: its workload merges a library's `[assembly: UsesPermission]` and `[UsesFeature]` into the
application's manifest, by package and by project reference. Windows asks desktop applications to declare nothing, and
the web nothing.

### What it does not carry

A component's build steps, native code built for the application's target (a WebAssembly archive, a JavaScript
library linked into the runtime), are not declarations: they stay in the component's `buildTransitive` file, which an
application referencing the component by project imports itself. `Fuju.Packaging.Tests` guards the mechanism with a
stand-in component referenced once by project and once by package.
