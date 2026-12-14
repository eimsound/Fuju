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

### The system ending the application

The application's own end is `App.Ending`: the last window closed, or `App.Quit`. When the system ends the
application and says so, the same event is raised, inside the system's notice (`IPlatform.ObserveTermination`, which
the session observes from its start to its stop): the session stops there and then, `Ending` runs, the windows close
and the trees are torn down, before the notice returns, because the system may end the process as soon as it does.
There is no second event for it: what an application does at its end does not depend on who ended it.

No system promises the notice. Each sends it in some cases and ends the process without a word in others (a forced
kill everywhere; a process the system suspended in the background on iOS, Android and the web). So `Ending` is where
an application finishes in order, and never the only place it saves: what must survive is saved when `State` drops
to `Background`, which every system reports first. This is the convention of iOS (`sceneDidEnterBackground`) and
Android (`onStop`), and it holds on a desktop too.

| System | The notice, where `App.Ending` is raised | Ended without it |
|---|---|---|
| macOS | the quit Apple event that carries a reason (`kAEQuitReason`: log out, restart, shut down), which ends the application without asking its windows; `SIGTERM`, `SIGINT` and `SIGHUP` | Force Quit, `SIGKILL`. A quit without a reason (Cmd+Q, the Dock) is the user's, and asks the windows as closing them does |
| Windows | `WM_ENDSESSION` saying that the session ends (log off, restart, shut down), on a top-level window the platform keeps for it, never shown, so that an application without a window hears it once | the Task Manager's End task on a process, `TerminateProcess` |
| Linux | `SIGTERM`, `SIGINT`, `SIGHUP`; and where the desktop portal watches the session (`org.freedesktop.portal.Inhibit`'s monitor: GNOME, KDE Plasma), its `StateChanged` to ending. The portal's question before that (query end) is acknowledged at once: the application does not hold the session back | `SIGKILL`; a session that ends by closing the display connection on a desktop without the monitor |
| iOS | `applicationWillTerminate:`, which iOS sends an application it ends while the application runs (in front, or in the background while it still runs), with a few seconds to finish | a suspended application, which is how most leave memory; the user swiping a suspended application away |
| Android | none: `onDestroy` is not promised, and a process is ended in the cached state | always. The last callback Android promises is `onStop`, which is `Background` |
| The web | `pagehide` of a page that is not kept in the back-forward cache: the page is unloaded. What the handler writes synchronously (the settings) is kept | a tab discarded or a browser ended while the page is hidden; `pagehide` is not reliable on phones. The last event a browser promises is `visibilitychange` to hidden, which is `Background` |

The termination signals are taken by one shared class (`src/Shared/Lifecycle/TerminationSignals.cs`): the first signal
is cancelled and posted to the UI thread, where the application ends and the loop returns; a second one, or any once
the session has stopped, does what the system does by default, so a process whose UI thread is stuck can still be
stopped.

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
| `IPlatform.ObserveTermination(Action?)` | The system is ending the application and says so: called from inside the system's notice, on the UI thread. The core ends the session in the call |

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
`TestPlatform.ObservesSuspension`, `ObservesMemoryPressure` and `ObservesTermination` say whether the core is
listening, and `TestPlatform.TerminateFromSystem` ends the application as a system's notice does.

## Permissions

### The model

A `SystemPermission` is one kind of access the user gives (`Status`, tracked: `NotDetermined`, `Granted`, `Denied`,
or `Restricted` by a policy the user cannot change). `RequestAsync` asks the user where the system asks; a request
while another is open returns the open one, and its answer, from whatever thread the system gives it, reaches
`Status` on the UI thread. `OpenSettingsAsync` shows the system's settings where the user changes a refusal, where
`CanOpenSettings`.

Four kinds are the core's: `SystemPermission.Camera`, `Microphone`, `Location` and `Notifications`. Every platform
answers for them, so a component that needs one writes no code for any system. A component creates a permission of
its own for any other kind (contacts, a sensor), with its own `PermissionSource`.

Who answers, in order:

1. **The platform by name**, where its system has a channel that works by name (`IPlatformPermissions`, found by a
   type test): Android's runtime permissions, the web's Permissions API (the status), Windows' privacy settings, and
   a test platform.
2. **The component's `PermissionSource`**, where it gave one: its own code for the system's framework. It wins over
   the platform's source below, so a component that already has one keeps its behaviour.
3. **The platform's source for the kind** (`IPlatformPermissionSources`: one member per kind, each a
   `PermissionSource` or null), for the four kinds the core knows.
4. **None of them**: the system asks nothing, and the permission is `Granted`.

`IPlatformPermissionSources` has a member per kind, and each kind's `SystemPermission` is made when first read, so
that an application carries only the kinds it uses: under Native AOT the other members, their sources and the names
of the system classes in them are trimmed. This matters beyond size. Apple's store refuses an application whose
binary refers to the location's or the camera's classes without the usage description for them; an application that
only shows notifications must not carry the location's. For the same reason the platforms open Apple's frameworks at
run time (macOS: `dlopen`, classes by name) or through bindings that hold no class of their own, and the location's
source, whose delegate would be a registered class kept in every iOS application, uses the Objective-C runtime on
both systems (`src/Fuju.Apple/Permissions/AppleLocationPermission.cs`).

The status is read on its first read, after each request, when the platform or the source announces a change
(`PermissionSource.NotifyChanged`), and whenever the application becomes `Active` (`LifecycleMonitor.BecameActive`),
which is when a change the user made in the system's settings shows.

A source never asks where asking would end the process: on macOS and iOS a permission whose usage description the
application's Info.plist lacks reads `Denied` instead of `NotDetermined`, and a request answers that.

### Each system

The four kinds:

| System | Camera, microphone | Location | Notifications |
| --- | --- | --- | --- |
| macOS | AVFoundation's authorisation for the media type; asks once | CoreLocation's authorisation (`requestWhenInUseAuthorization`), followed through the manager's delegate | the notification centre's authorisation, read asynchronously (the status is the last answer); denied outside an application bundle |
| iOS | the same, through the bindings | the same source as macOS | the same, through the bindings; the request is the one a notification makes |
| Android | by name: `CAMERA`, `RECORD_AUDIO` | by name: `ACCESS_FINE_LOCATION` and `ACCESS_COARSE_LOCATION`, granted when the user gives either | by name: `POST_NOTIFICATIONS`; before Android 13, which has no such permission and asks nothing, whether notifications are on (`areNotificationsEnabled`) |
| Windows | by name, from the privacy settings (`webcam`, `microphone`): Windows asks a desktop application nothing for them | the application's own access (`AppCapability.Create("location").CheckAccess`, after the privacy settings' switches), asked for with `Geolocator.RequestAccessAsync`, which Windows shows once for an application | the notifier's setting (`ToastNotifier.Setting`): on until the user, a policy or the manifest turns them off; nothing is asked |
| Linux | in a Flatpak sandbox the camera portal's `AccessCamera`; the microphone has no portal and no question (the sandbox's audio permission). Outside a sandbox nothing asks: granted | in a Flatpak sandbox the location portal (`CreateSession`, `Start`, the session closed on the answer); outside nothing asks | nothing asks: granted |
| The web | the status by name through the Permissions API; asked with `getUserMedia`, whose stream is stopped at once | the status by name; asked with `getCurrentPosition` | the status by name; asked with `Notification.requestPermission` |

What is the systems' own and shows through:

- **Linux.** A portal has no way to read an answer without asking, so the camera and the location are
  `NotDetermined` in each run until the application asks, even where the portal remembers the user's answer and
  answers without a dialog.
- **Windows.** The location's question is Windows' own and is shown once for an application; afterwards the settings
  answer. Where Windows has no `AppCapability` (before Windows 10 1809) the privacy settings' switches answer alone.
- **The web.** A browser shows a question only during a click or a key press. A request the user dismisses answers
  `NotDetermined`; in Firefox a question left open never answers, so the request stays open until the user decides.
  Safari announces no change of a permission: the status follows on the return to `Active`. Firefox before 132 does
  not know `camera` and `microphone` by name: they read `NotDetermined` until asked.
- **macOS.** A program started outside an application bundle has no Info.plist of its own, and the system judges by
  whatever started it, which the process cannot read: its permissions read `Denied` until the system already has an
  answer, and nothing is asked.

Any permission, by the channels a platform has:

| System | Status | Request | Settings |
| --- | --- | --- | --- |
| Android | `AndroidPermissions` names: granted if any is; denied once the user has answered for one | one queue for the process through the activity in front (`onRequestPermissionsResult`); a dismissed question leaves the status | the application's details page |
| The web | `WebPermission` through the Permissions API, followed by its change events; a name the browser does not know is `NotDetermined` | the four kinds only; for another name the browser asks when its API is used | none |
| Windows | `WindowsCapability` from the privacy settings (`CapabilityAccessManager\ConsentStore`): the computer's switch off is `Restricted`; the user's switch for all applications, or for desktop applications (for a packaged application, its own), off is `Denied` | none: Windows asks a desktop application nothing | `ms-settings:privacy-<page>` |
| iOS | the source | the source | the application's page of Settings |
| macOS, Linux | the source | the source | the source's `SettingsUri` |

### Testing

`TestPlatform` answers for every permission by its name, the four kinds included (`"camera"`, `"microphone"`,
`"location"`, `"notifications"`), so a component's tests never reach a source: `SetPermission` sets a status
(announced, or left for the return to `Active` to find), `AnswerPermissionRequests` answers every request from then
on, and `PendingPermissionRequests` with `AnswerPermissionRequest` hold a request open and answer it from any thread.
`PermissionRequests` and `OpenedPermissionSettings` record what was asked. A test of a platform's own sources gives
them instead (`TestOptions.PermissionSources`, by kind name): the test platform then has no channel by name, as
macOS has none.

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
| `MacEntitlement` | merged into `FujuCodesignEntitlements` for `codesign`, the application's value winning: the hardened runtime a packaged application is signed with refuses the camera, the microphone and the location without them. The bundle gets the same entitlement for each use the application describes itself (`FujuUsageDescription` for the camera, the microphone, the location, contacts, calendars, photos, Apple events), so an application that uses `SystemPermission.Camera` with no component declares one thing, the text |
| `iOSEntitlement` | `CustomEntitlements`, unless the application sets it |
| `AppleFramework` | `DirectPInvoke` of the framework and `-framework` for a macOS or iOS runtime identifier |
| `FlatpakPermission` | the Flatpak manifest's `finish-args`; `Fuju.Linux` itself declares `--system-talk-name=org.freedesktop.login1` for the computer's sleep |

Android needs none of them: its workload merges a library's `[assembly: UsesPermission]` and `[UsesFeature]` into the
application's manifest, by package and by project reference. Windows asks desktop applications to declare nothing, and
the web nothing.

### A component's JavaScript for the web

A file, not a fact about the assembly, so it is an item in the component's project and not an attribute: the
Emscripten library that implements the component's native imports of one module, named after the module.

```xml
<ItemGroup>
  <FujuWebScriptLibrary Include="js/fuju_camera.lib.js" />  <!-- [LibraryImport("fuju_camera")] -->
</ItemGroup>
```

It reaches the application by package and by project reference alike. The item puts the file into the component's
package under `fuju/web/`, and the web platform's build file looks there in every package the application references.
For a project reference the application's build asks each referenced project for its libraries
(`FujuGetWebScriptLibraries` in `Fuju.Declarations.targets`, which every project that references Fuju has and which
asks that project's own references in turn): items cannot be imported from a referenced project, but a target of it
can be called. `Fuju.Web.targets` then links each library as it links its own: as an Emscripten JavaScript library,
with an empty archive that names the module for the runtime's import table.

### What it does not carry

Any other build step of a component, such as native code compiled for the application's target, stays in the
component's `buildTransitive` file, which reaches an application that references the component by package only.
MSBuild decides what a project imports before it knows the project's references, so a project reference cannot bring
a file of targets with it; an application that references such a component by project imports that file itself.
`Fuju.Packaging.Tests` guards both mechanisms with a stand-in component referenced once by project and once by
package.
