# Platforms

This file covers the boundary between the core and the operating systems: the platform contract in
`src/Fuju/Platform/` (windows, frames, input, popups, materials, file pickers, drag and drop, files the system asks the
application to open, the clipboard, the system appearance, accessibility adapters), the platforms that implement it (`Fuju.Apple`,
`Fuju.Windows`, `Fuju.Linux`, `Fuju.iOS`, `Fuju.Android`, `Fuju.Web`; the three desktop bindings have sections of their
own below), and what each platform takes from the native library. The
principles, the layers and the coding rules are in [the architecture document](../architecture.md); the renderer
contract is in [graphics.md](graphics.md) and the text system contract in [text.md](text.md).

## The platform contract

A platform assembly implements `Fuju.Platform.IPlatform`, `IPlatformWindow` (drawn by its `Renderer`, or painted into the sink its `PaintSink` returns, in which case `Renderer` throws `NotSupportedException`; with an optional `IPlatformNativeTextFields`) and calls `IWindowEvents`
(`src/Fuju/Platform/IPlatform.cs` and the files beside it). The XML documentation of those files is the
specification; this section summarises it, names where each rule is enforced, and says what each platform does where
the contract leaves a choice. Every platform, mobile and web included, follows the same rules.

- **Callbacks and threads.** The platform drives the core through `IWindowEvents` on its UI thread, the thread that
  created it. Everything happens on that thread except `IPlatform.Post`, which may be called from any thread, runs
  actions in the order they were posted, and never runs one inline (Hot Reload updates arrive this way, and the
  asynchronous dispatcher is built on it). Exceptions the application throws inside a callback never reach native
  code: the first one stops the loop and `Run` rethrows it with its stack trace. Each desktop platform states this in
  its own class remarks (`ApplePlatform`, `WindowsPlatform`, `LinuxPlatform`), and on the web the exception faults the
  task of `WebPlatform.RunAsync` with its stack trace; the interface does not. Tests on Linux:
  `AnExceptionInAFrameEndsThePumpAndIsRethrownWithItsStack`, `PostedActionsRunInOrderUnderLoadFromOtherThreads`.
- **Frames.** `IPlatformWindow.RequestFrame` asks for one `OnFrame`; repeated requests before the callback coalesce.
  `OnFrame` timestamps are monotonic. An idle window costs nothing: macOS pauses its display link, Windows blocks its
  pacing thread (`src/Fuju.Windows/Win32/FramePacer.cs`), Linux sleeps in `poll` (`src/Fuju.Linux/Platform/EventLoop.cs`).
  Tests: `RepeatedRequestsGiveOneFrameAndAnIdleWindowGetsNoCallbacks` (macOS, Windows),
  `ContinuousFramesArePacedByTheCompositorAndAnIdleWindowSleeps` and
  `ContinuousFramesFollowTheVerticalBlankAndAnIdleWindowSleeps` (Linux).
- **Delayed frames.** `IPlatformWindow.RequestFrameAfter(TimeSpan)` asks for one `OnFrame` no earlier than the delay,
  on the clock of the frame timestamps, for waits during which nothing is drawn (the caret's blink, a scroll bar
  that fades after two seconds, a held repeat button). A later call replaces a pending one; `RequestFrame` is
  independent of it. The default asks for a frame at once, which is correct but wakes the window at every refresh.
  The core calls it from one place, `WindowHost` (`WindowHost.RequestFrameAt` in
  `src/Fuju/Hosting/WindowHost.Extensions.cs`, through `WindowDelays`). Every platform implements it with a one-shot
  timer of its system: a `CFRunLoopTimer` in the common modes (`MacWindow.Delay.cs`), a window `SetTimer` timer that
  waits frame by frame instead for delays of at most `ShortestTimed` (50 ms), because the timer only fires on the system
  tick (`Win32Window.Delay.cs`), a timerfd per window (`LinuxWindow.cs`), an `NSTimer` in the common modes on iOS
  (`iOSWindow.Delay.cs`), a runnable posted with a delay to the main looper on Android (`AndroidWindow.cs`) and
  `setTimeout` on the web (`WebWindow.cs`). Tests: `ADelayedFrameComesNoEarlierThanItsDelayAndNothingRunsWhileItWaits`
  (macOS, Windows), `ALaterRequestReplacesAnEarlierOneAndAWaitingWindowSleeps` (Linux).
- **The platform owns a window's surface.** It sizes the renderer's surface when it creates the window and resizes it
  before it reports `IWindowEvents.OnResize`, because only it knows the exact size in device pixels.
  `IPlatformWindow.PixelSize` gives that size; the core never multiplies and rounds, and never calls
  `IRenderer.Resize` on a window's renderer (`PaintTests` asserts `ResizeCalls == 0`).
- **No initial `OnResize`.** A window's starting `Size`, `Scale`, `PixelSize`, `IsFocused` and `State` are read from its
  properties; the callbacks report changes only.
- **Closing.** The system's close button (and Alt+F4, Cmd+W) only raises `OnCloseRequested`. The core asks
  `Window.CanClose` (`src/Fuju/Hosting/App.cs`) and closes the window unless it returns false; for a popup the request
  means the system dismissed it. `IPlatformWindow.Close` delivers `OnClosed` once, before it returns, on every
  platform (the interface states it), after which no callback arrives; `OnClosed` hands the window to the core, which
  disposes it. Closing a window
  closes its popups first. Closing and disposing from inside the close request is safe
  (`ClosingAndDisposingFromTheCloseRequestIsSafe` on macOS and Windows,
  `ACloseRequestIsReportedAndTheWindowClosesWhenTheCoreCloses` on Wayland and X11).
- **Quitting.** `IPlatform.Quit` and the system's own quit (Cmd+Q) end the event loop so that `IPlatform.Run` returns;
  they never terminate the process. `App.Run` (`src/Fuju/Hosting/App.cs`) ends when the last window closes, unless a shown
  `TrayIcon` has `KeepsApplicationRunning` (on macOS only where the application's `QuitsWithLastWindow` is true), and
  closes any window still open when the loop ends, so every tree is torn down before it returns. Secondary windows are
  declared with `UI.ShowWindow` (`WindowNode`, `src/Fuju/Hosting/WindowNode.cs`) and close with the window that declared
  them, so closing the main window closes them all (`AWindowClosesWithTheScopeAndTheWindowThatDeclareIt`).
- **Text and images.** Each platform supplies its text system unless one is passed to its constructor
  (`CoreTextSystem` on macOS and iOS, `DirectWriteTextSystem`, `LinuxTextSystem`, `AndroidTextSystem`,
  `WebTextSystem`); it creates it on first use and disposes it with itself, and one passed in stays the caller's.
  `IPlatform.ImageDecoder` (default null) is the raster decoder: ImageIO on macOS and iOS (`Imaging/ImageIODecoder.cs`),
  WIC on Windows (`Imaging/WicDecoder.cs`), on Linux the core's `NativeImageDecoder` (PNG in C#, JPEG, WebP and GIF
  from the native library), Android's `ImageDecoder` (`AndroidImageDecoder.cs`) and the browser's
  (`WebImageDecoder.cs`). Only the image loader reads it, so an application without images keeps no decoder.

### Windows and window features

- **Window options.** `WindowOptions` (`IPlatform.cs`) carries the title, the size, `ShowInactive` and the window
  features: `MinSize`, `MaxSize`, `Position`, `State`, `AlwaysOnTop`, `PlacementKey`, `TitleBar`, `Backdrop`,
  `WindowButtonsOffset` and `Hidden`.
  Applications set them on `Window` (`src/Fuju/Hosting/App.cs`), whose properties write into the options, and change
  them at run time through `AppWindow` (`Window.Control`, `src/Fuju/Hosting/AppWindow.cs`).
- **Features are paid for per use.** Setting a feature's property adds a small request object to the options; a
  desktop platform applies them only through `WindowOptions.ApplyFeatures(IWindowFeatureTarget)`, once, after creating
  the native window and before showing it, in the fixed order custom title bar, backdrop, size limits, position, always
  on top, placement, state, window buttons offset, hidden (`src/Fuju/Platform/WindowFeatures.cs`). iOS and Android
  apply none of them, because the system owns those properties, and read only `Hidden`; the web applies none. Each `IWindowFeatureTarget` member reaches its
  feature's code, so Native AOT drops the code of every feature an application does not set. A branch on a data
  field cannot be trimmed this way; that is why the features are objects and not flags. Platforms keep what must wait
  until the window is shown in parts of their own (`MacWindow.Features.cs`: `FramePart`, `PlacementPart`,
  `StartupPart`). Tests: `WindowFeatureTests` (macOS, Windows), `WaylandFeatureTests`, `X11FeatureTests`.
- **State and geometry.** `IPlatformWindow.State`/`SetState`, `SetAlwaysOnTop`, `SetSizeLimits`, `SetContentSize`,
  `Position`/`SetPosition`, `SetTitle` and `SetBackdrop`, with `OnStateChanged` and `OnMoved`. Their defaults are those
  of a platform that cannot change them. A platform that refuses a state reports the one it still has, so that the core
  does not keep the state it asked for (`fuju_web_window_set_state`). On iOS and Android full screen hides the system's
  bars; Android's back gesture leaves it. `Position` is the content's top-left corner in logical pixels from the
  top-left of the primary screen's work area.
- **Focus on opening.** A window an application opens takes the keyboard focus, and a
  window which should not sets `ShowInactive` (`Window.ShowInactive`). macOS activates the application and makes the
  window key unless the option is set (`MacWindow.Features.cs`); Windows activates it unless the option is set
  (`Win32Window.cs`); X11 asks the window manager with `_NET_ACTIVE_WINDOW`, and with the option sets
  `_NET_WM_USER_TIME` 0 (`X11Window.cs`, test `AWindowShownInactiveDoesNotTakeTheFocus`); on Wayland the option has no
  effect, because the compositor alone decides (`WaylandWindow.cs`). Test runs keep windows from taking the focus
  through `MacApplication.OpensWindowsInactive` and `WindowsPlatform.OpensWindowsInactive`.
- **Custom title bars.** With `TitleBarStyle.Custom` the content reaches the top of the window and the platform asks
  `IWindowEvents.HitTestFrame` what a point is (`FrameHit`: client, caption, the three window buttons), from the last
  layout without running application code. The system keeps moving, resizing, snapping, its window menu and the
  double-click behaviour. On macOS the traffic lights stay, and `IPlatformWindow.SystemTitleBarControls` is the
  rectangle the content must keep clear of. Applications mark the drag area with `.WindowDrag()`.
- **Moving with a press.** `IPlatformWindow.BeginWindowDrag` asks the system to move the window with the pointer press
  in progress and returns at once: macOS gives the mouse event being handled to `performWindowDragWithEvent:`
  (`MacWindow.Features.cs`); Windows releases the press's capture and posts itself a message that hands
  `WM_NCLBUTTONDOWN` with `HTCAPTION` to `DefWindowProc` while the primary button is still down (`Win32Window.Features.cs`);
  X11 ungrabs the pointer and sends `_NET_WM_MOVERESIZE_MOVE` with the held button (`X11Window.Features.cs`); Wayland
  sends `xdg_toplevel.move` with the press's serial, for a button or a finger. Windows takes no touch or pen press, X11 and
  macOS no finger; the other platforms return `false`. The core calls it from `AppWindow.BeginWindowDrag`; a platform
  that takes the move lets go of the press as `ReleasePress` does, and the core gives the press up as below. Tests:
  `WindowFeatureTests`, `WaylandFeatureTests`, `X11FeatureTests`, `InputTests` (Windows).
- **Giving a press to the system.** `AppWindow.GivePressToSystem` (`WindowHost.GivePressToSystem`,
  `src/Fuju/Hosting/WindowHost.Frame.cs`) is how a press leaves Fuju for a system interaction, `BeginWindowDrag`'s and
  one the application starts itself through `AppWindow.Native`. The core calls `IPlatformWindow.ReleasePress`, in which
  the platform forgets the press and lets go of what it holds for it (Windows its held buttons and the mouse capture,
  X11 its held button and the pointer's core and XInput 2 grabs, Wayland the seat's buttons and fingers on the window;
  macOS holds nothing), then cancels the press (inside a pointer event, once the event has been handled, since a
  press's own handlers run before the window captures it), so no click follows and `OnPointerCanceled` handlers run,
  and drops the press's release, or a cancel, should the platform still report one before the next press of that
  pointer. That one drop serves every platform, so a platform reports what it receives. Test:
  `APressGivenToTheSystemEndsWithACancelAndItsReleaseIsNotDelivered`.
- **The window system's objects.** `IPlatformWindow.Native` gives `AppWindow.Native` one object per window, the
  subclass of `NativeWindow` (`src/Fuju/Platform/NativeWindow.cs`) for the system, whose members read the platform's
  current values: `Win32NativeWindow` (`Win32Window.cs`), `AppKitNativeWindow` (`MacWindow.cs`), `X11NativeWindow`
  (`X11Window.cs`: the XCB connection, the Xlib display that opened it, the XID, the root) and `WaylandNativeWindow`
  (`WaylandWindow.cs`: the display, the surface, the toplevel, which is 0 while the window is hidden and another after
  it is shown again, the seat, and the serial of the last press on the window, which the seat records for each
  window). iOS, Android and the web leave the default, `null`, as does a test platform. Test (the toplevel across
  hiding and showing, and the press serial being the pressed window's):
  `OnSwayActivationWithTheUsersSerialFocusesTheWindowAndANotificationsTokenIsUsedAsItIs`.
- **Remembered placement.** `PlacementKey` names a stored placement that wins over the size, position and state,
  except that a window remembered minimised opens normally. Each platform keeps it in its own place: AppKit's frame
  autosave plus a user-defaults entry for the state (macOS), a `WINDOWPLACEMENT` under
  `HKCU\Software\<id>\Placements` (Windows), a file under `$XDG_STATE_HOME/<id>/placements/<key>` (Linux,
  `PlacementStore.cs`; Wayland stores size and state only). `<id>` is the application's identifier
  (`ApplicationIdentity.cs` on Windows, `DesktopApplicationId.cs` on Linux), so nothing the framework keeps for an
  application is named after Fuju.

What the window systems allow differs; the contract's defaults cover the gaps:

| | macOS | Windows | X11 | Wayland |
|---|---|---|---|---|
| `Position`, `SetPosition`, `OnMoved` | yes | yes | yes (through the window manager) | no: always the origin, never reported |
| `AlwaysOnTop` | floating level | `WS_EX_TOPMOST` at creation, `HWND_TOPMOST` later | `_NET_WM_STATE_ABOVE` | no |
| Minimise | yes | yes | yes | a request the compositor may ignore; it cannot be undone or observed |
| `ShowInactive` | yes | yes | `_NET_WM_USER_TIME` 0 | no effect |
| Remembered placement | frame and state | position, size, maximised or full screen | position, size, state | size and state |
| Popup placement | `PopupPositioner` | `PopupPositioner` | `PopupPositioner`, one work area for all monitors | the compositor's `xdg_positioner` |
| A press outside the application dismisses popups | through the loss of focus | non-client presses, loss of focus | a pointer grab for a light-dismissed popup, loss of focus | `xdg_popup.grab` for a light-dismissed popup, loss of focus |
| Material support | `Full` | `Full` (acrylic only behind popups) | `Blur` on KWin | `Blur` where `ext-background-effect-v1` blurs |
| Composition clauses | yes | yes | IBus, from its attributes | no |

**Windows on iOS and Android.** Each window is shown by a system container of its own: a window scene on iOS
(`FujuSceneDelegate`, `iOSPlatform.ConnectScene`) and an activity in a task of its own on Android (`FujuActivity`,
`AndroidPlatform.ConnectActivity`). Each window has its own view, renderer, input, popups, accessibility tree, safe area
and keyboard insets; on Android the windows draw with one shared wgpu device. The first container starts the
application and shows the main window.

`CreateWindow` cannot wait for the system. A further window is therefore created at once, without a container and at
the size it was described with, and then asks for one:

- on iOS through `UIApplication.ActivateSceneSession`, with an `NSUserActivity` of type `<bundle id>.window` that
  carries the window's number;
- on Android through an intent for the same activity (for `FujuActivity.WindowActivity`, the generated
  `WindowActivity` in an application that declares document types), with the window's number in the extra `fuju.window` and
  `FLAG_ACTIVITY_LAUNCH_ADJACENT | NEW_TASK | MULTIPLE_TASK | NEW_DOCUMENT`, so the system shows it beside the activity
  in front and lists it as a recent task of its own.

When the container connects, the window attaches to it and draws from its first surface. A window opened hidden asks
for its container when it is shown or activated. A container cannot be hidden, so hiding a window that has one leaves it
on the screen. A refused request closes the window. A container the system opens
by itself (a new window from iPadOS's menus, for example) shows another window from the main window's description
(`AppSession.OpenNewWindow`). One that carries the number of a window that has since closed is let go.

Closing a window destroys its scene (`RequestSceneSessionDestruction`), or finishes its activity and removes its task.
When the system disconnects the scene or destroys the activity, the window closes: this is what happens when the user
closes it in the app switcher or among the recent tasks. Dragging Android's split-screen divider to the edge only stops
the task, which stays among the recent ones, so the window stays open. State is not restored: after the application
has ended, the first scene or task to come back starts it with the main window, and the others are let go.

`SupportsMultipleWindows` is read each time it is asked:

- on iOS it is `UIApplication.SupportsMultipleScenes`: true on iPad and false on iPhone (the package's scene manifest
  declares multiple scenes);
- on Android it is true while a window's activity is in multi-window mode, on a screen at least 600 dp wide at its
  narrowest, or where the system has freeform windows.

Where it is false, the core opens no further window. The members for position, minimising, always on top and titles
keep their defaults, because the system owns those.

### Popups

A popup is a surface of its own owned by a window (or by another popup), opened with
`IPlatformWindow.CreatePopup(in PopupRequest, IWindowEvents)` and implementing `IPlatformPopup`
(`src/Fuju/Platform/Popups.cs`). It may extend past its owner, never takes the keyboard focus, stays above its owner
and closes with it.

- **The request describes a relation, not screen coordinates**: an anchor rectangle in the owner's content, a
  physical side and alignment (the core has resolved start and end), `Gap`, `Offset`, `Margin` (room for the shadow,
  part of the surface but not of the content), the allowed `Adjustments` (flip, slide, shrink), `Opaque` and `LightDismiss` (a menu, flyout or drop-down, as opposed
  to a tooltip). That is
  what lets Wayland hand it to `xdg_positioner` and the web place an element in the page.
- **One placement rule.** Every platform with screen coordinates places popups with `PopupPositioner.Place` (macOS in
  whole points, as AppKit keeps window frames, Windows in device pixels, X11 in root-window pixels, iOS and Android in
  the main window's logical pixels and the web in CSS pixels, each on the screen's device pixel grid, the testing
  library's fake platform). The size is rounded up to the grid it is given, so that the content is never given less
  room than it was measured to need; a size measured on that grid stays exact. Wayland
  gives the request to the compositor, whose own rules may put the popup slightly elsewhere, with the content's size
  rounded up to whole surface units. Tests: `PlacedInPointsAPopupKeepsTheSizeItsContentWasMeasuredAt` (core);
  `APopupGoesWhereTheSharedRuleSaysAndPlacingAgainResizesIt` (macOS); `APopupFlipsAtTheScreensEdgeAndFollowsPlace` (X11);
  `APopupFlipsNearTheOutputsEdgeAndFollowsPlace` (Wayland).
- **Showing and focus.** The platform shows the popup once its first frame has been presented and never activates it.
  The owner keeps the keyboard, its active look and its key presses, text and compositions, which the core routes to
  the popup; a popup's `IsFocused` is false. Its text-input state is given in its own coordinates and applied by the
  owner, moved into the owner's coordinates (`APopupsTextInputIsAppliedByItsOwnerInTheOwnersCoordinates` on Wayland,
  `APopupsTextInputAppliesToItsOwnerUntilItStops` on macOS and Windows). `IPlatformWindow.InterpretKey` on a popup passes to the
  owner.
- **Dismissal.** The platform calls `OnCloseRequested` on the popup for what the core cannot see: a press outside the
  owner's content, the owner moving, resizing or being minimised, a compositor's `popup_done`. The core handles
  presses in the owner's content, Escape and the owner's loss of focus itself. An outside press that dismisses does
  nothing else. What each platform can see is in the table above. Where presses
  outside the application are seen only through a grab, the platform takes one for a light-dismissed popup and never
  for another (a tooltip must not grab): `xdg_popup.grab` on Wayland, whose compositor then sends `popup_done`, and an
  XInput 2 pointer grab on X11 (`X11Display.PopupGrab.cs`). A grab never takes the keyboard focus from the owner; where
  none is possible (no input event to name, a light-dismissed popup opened from one that is not), presses on panels, the
  desktop or another application's window are seen only when they move the focus. Windows, macOS and the web see such
  presses without a grab. Tests: `OnSwayALightDismissedPopupGrabsAndAPressOnAnotherClientDismissesIt`,
  `OnX11ALightDismissedPopupGrabsThePointerAndAPressOutsideTheApplicationDismissesIt`.
- **Asynchronous answers.** `IPlatformPopup.Placement` says where the content went. `OnPlacementChanged` reports a
  placement the platform changed by itself (Wayland's `configure`, which arrives after a round trip; on iOS and Android the
  on-screen keyboard coming or going; a DPI change on Windows places the popup again from the request without reporting
  it), and a change of size comes through `OnResize`.
- **On iOS and Android** a popup is a view of its own over its window's view, in the same view controller or
  activity: a `FujuMetalView` with its own layer and display link (`iOSWindow.Popup.cs`), or a `FujuSurfaceView` whose
  surface lies over the window's and draws with the device the windows share (`AndroidWindow.Popup.cs`). An Android
  window that is still waiting for its activity opens none. The work area is the window's view inside its safe area and
  above the on-screen keyboard, and at least 8 logical pixels from each edge (`ScreenEdgeGap`), as the systems' own
  menus keep;
  when the keyboard comes or goes, the platform places its popups again and reports it with `OnPlacementChanged`, so a
  flyout whose field brought up the keyboard moves above it. A popup's view never takes focus: keys and the input
  method stay with the main view. A touch in the margin around a popup's content (the shadow's) goes to the view
  beneath, as one outside the popup does. On Android the back gesture closes the last popup opened. On iOS a material
  can show behind a popup's content; on Android none does (see "Materials and backdrops").
- **Without popups.** The default `CreatePopup` returns null; the core then keeps the popup closed and sets
  `PopupNode.IsUnavailable` (`src/Fuju/Hosting/Popup.cs`, test `APopupThePlatformCannotOpenIsNotTriedAgainUntilItsConditionHoldsAgain`).
- **Popup-only code is reached through roles.** The core reaches what only popups do through an abstract role whose one
  implementation only a popup creates (`WindowHost.Popups.cs`), and the platforms do the same (`PopupLink` in
  `src/Fuju.Linux/Platform/LinuxWindow.Popups.cs`), so an application without popups keeps none of that code.

### Materials and backdrops

What shows behind a window's content, or behind a popup's content shape, is a `Backdrop`
(`src/Fuju/Hosting/Backdrop.cs`; `MaterialSupport` and `MaterialRequest` are in `src/Fuju/Platform/Materials.cs`): `Backdrop.Solid` (the default), `Backdrop.Transparent`, or a material stated per
system in that system's own vocabulary. Each system's materials have
their own names and situations, so an application states `Windows` (`WindowsBackdrop`: Mica, Mica Alt, Acrylic with an
optional `MaterialTint`), `MacOS` (`MacBackdrop.VisualEffect` with an `NSVisualEffectMaterial`, blending mode and
state, or `MacBackdrop.Glass` for Liquid Glass), `Linux` (`LinuxBackdrop.Blur`) and `IOS` (`IOSBackdrop.Blur` with one
of `UIBlurEffectStyle`'s system materials, or `IOSBackdrop.Glass` for Liquid Glass). A system for which nothing is
stated shows the solid colour. The core keeps the parts as plain data; only the named system's platform reads its own
part, so one source states them all without conditional compilation.

- **Support.** `IPlatformWindow.GetMaterialSupport(in Backdrop)` says how much of its part the platform draws now:
  `None` (the core paints the solid colour), `Blur` (a bare blur, over which the core paints the acrylic tint) or
  `Full`. It changes with the user's transparency setting, the battery saver or a compositor's capability, and the
  platform then calls `IWindowEvents.OnMaterialSupportChanged`. `SystemAppearance.ReducesTransparency` reports the
  setting for an application's own translucent surfaces.
- **Windows.** A window's backdrop is applied at creation (`IWindowFeatureTarget.UseBackdrop`). With no
  `Window.Background`, the core clears the window to transparent when the backdrop is transparent or the platform
  shows its material, and to the background colour otherwise
  (`AWindowWhoseMaterialTheSystemShowsIsClearedToTransparentAndOtherwiseToItsBackground`).
- **Popups.** `IPlatformWindow.SetMaterial(in MaterialRequest)` shows the material behind a rounded rectangle of a
  popup's surface (the content's shape, inside the shadow margin), at an opacity, in the content's theme. The core
  sends a new request whenever any part changes, every frame while the content slides and fades in, before that
  frame is presented, so that the material moves and fades with it; it asks only where the support is not `None` and
  only on a surface with alpha. The material code is reached only from `PopupOptions.Backdrop`'s setter
  (`WindowHost.Material.cs`), so a popup without a material costs nothing.
- **What each platform does.** macOS: an `NSVisualEffectView` or `NSGlassEffectView` behind the Metal view
  (`MacWindow.Features.cs` for windows, `MacWindow.Material.cs` for popups; unequal corner radii take the largest).
  Windows: the window-level system backdrop (`DWMWA_SYSTEMBACKDROP_TYPE`) for windows; behind popups, acrylic composed
  with `Windows.UI.Composition` over the host backdrop brush following WinUI's recipe, without its noise texture; Mica
  is not offered behind popups (`Win32Window.Material.cs`). Linux: the compositor's blur behind a region,
  `ext-background-effect-v1` on Wayland and KWin's `_KDE_NET_WM_BLUR_BEHIND_REGION` on X11, with no tint and no
  radius, so the core paints the tint and the region approximates the corners with one-unit rows
  (`LinuxWindow.Material.cs`, `MaterialRegion.cs`). A compositor cannot fade its blur, so the region appears at once.
  Tests: `MaterialTests` (Linux). iOS: behind a popup, a `UIVisualEffectView` with a `UIBlurEffect` or, where the
  system has `UIGlassEffect` (looked for at run time), Liquid Glass, in a view that clips to the popup's view and lies
  just below it in the main window's view; each corner takes its own radius (`cornerConfiguration`). With Reduce
  Transparency on, the popup shows its solid colour. The main window fills the screen with nothing of the system's
  behind it, so its backdrop reports `None` and it shows its solid colour (`iOSWindow.Material.cs`). Android and the web
  leave both members at their defaults: a `Backdrop` states no material for them, so a window or popup shows its solid
  colour.
  Android has no system blur of what lies behind a view (`RenderEffect` blurs the view's own content).

### Input

- **Pointer** (`PointerEvent`): `Move`, `Down`, `Up`, `Leave` and `Cancel` (the system took the pointer away; the press
  ends without a click), with the position in logical pixels from the content's top-left, the button, `ClickCount` by
  the system's rules (the `Up` carries its `Down`'s count), modifiers, the pointer type (mouse, touch, pen) and a
  per-contact `PointerId`. The platform captures the pointer while a button is held and reports `Cancel` when the
  capture is lost. Other buttons than the primary do not click.
- **Event time.** Pointer, scroll and pinch events carry `Time`: when the system says the event happened, on the
  clock of the frame timestamps (`IPlatformWindow.FrameClockNow`), or zero where the system does not say, for which
  the window takes the moment it handles the event. Speeds (a fling, a drag's velocity, a scroll gesture's) are
  measured between these times, so events delivered late or several at once keep the speed the fingers had. macOS
  gives `NSEvent.timestamp` and iOS `UITouch.timestamp`, both seconds since start-up as `CACurrentMediaTime` counts
  them; Android `MotionEvent.getEventTime` (`uptimeMillis`, the clock of `System.nanoTime`); the web
  `Event.timeStamp`, where it is on `performance.now()`'s clock; Wayland and X11 the server's 32-bit milliseconds,
  whose start is unknown and which wrap, mapped onto the frame clock by `EventClock`
  (`src/Shared/Input/EventClock.cs`: the first time is now, a time ahead of now moves the mapping back); Windows the
  performance counter of `POINTER_INFO` for touch and pen. Windows' mouse and wheel messages carry a time in ticks of
  10 to 16 ms, too coarse for a speed, and a trackpad's gestures on iOS and through DirectManipulation carry none:
  those are left at zero. The window never takes a time later than now, and `PointerEventArgs.Timestamp`,
  `ScrollEventArgs.Timestamp`, `PinchEventArgs.Timestamp` and `DragEventArgs.Timestamp` are that time.
  A touch's `ClickCount` counts taps by `TapCounter` (`src/Shared/Input/TapCounter.cs`) where the system does not count
  them, so that a double tap is a double click.
- **Pinch** (`PinchEvent`, `IWindowEvents.OnPinch`): a trackpad's pinch as the system recognises it, with its phase,
  the pointer's position and the magnification since it began (a system that reports steps adds them up). Fingers on a
  touch screen are not reported this way: the core recognises their pinch from the pointer events. Windows reports a
  precision touchpad's pinch from DirectManipulation (below, "Windows"); where that is not set up, and in the
  browsers, a trackpad's pinch arrives as `Ctrl` with the wheel, and the platform passes that on as a scroll; the web
  platform passes Safari's gesture events on in the same form.
  `IPlatform.OpensContextMenuOnRelease` says whether the secondary button's release (Windows) or press (macOS, GNOME,
  KDE; the default) asks for a context menu.
- **Keyboard** (`src/Fuju/Platform/Keyboard.cs`, `src/Fuju/Input/Keys.cs`): `KeyCode` is the physical key, named after the W3C `code` value at
  its US-layout position; `Key` is the logical key, a named key (W3C `key`) or a single code point, never a string.
  With Control or Meta held the platform reports the shortcut character (`c`, not U+0003, and the Latin letter on
  non-Latin layouts). `KeyModifiers.Primary` (Command on macOS, iOS and the web on an Apple system, Control elsewhere, from
  `IPlatform.PrimaryModifier`)
  appears only in chords; events never carry it.
- **Keys before text.** A press goes to `OnKey` first. Only a press the core did not handle, and only while text
  input is active, goes on to the system's text handling (input methods, dead keys); text that a handled press would
  have produced is suppressed. During a composition presses go to the input method without `OnKey`, so the core may
  see a release whose press it never saw. Test: `PressesGoToTheCoreFirstAndOnlyUnhandledOnesBecomeText` (macOS,
  Windows).
- **Text commands** (`src/Fuju/Platform/TextCommands.cs`). On macOS the system's key bindings decide what an editing
  key does (the user's `DefaultKeyBinding.dict` included): a text box calls `IPlatformWindow.InterpretKey` at its place
  in the key's route, after the application's handlers, and the platform reports what `interpretKeyEvents:` makes of
  the press through `OnTextInput`, the composition callbacks and `OnTextCommand` before it returns
  (`MacWindow.TextCommands.cs`). A command the element does not perform leaves the press unhandled, so Escape still
  reaches a dialog. Elsewhere `InterpretKey` returns false and the core's key tables decide, chosen by the primary
  modifier (`src/Fuju/Controls/TextKeyBindings.cs`): macOS conventions where it is Command (iOS, the web on an Apple
  system), else Windows' table, which Linux and Android share.
- **Text input and composition** (`src/Fuju/Platform/TextInput.cs`): the core activates text input with
  `IPlatformWindow.SetTextInput` (caret bounds in logical window coordinates and a purpose such as `Password`, for which
  input methods are off). A composition is `OnCompositionStart`, one or more `OnCompositionUpdate`, then the accepted
  text through `OnTextInput` before `OnCompositionEnd`; an end without text means cancelled. Offsets are UTF-16. A
  platform that reads the input method's clauses calls the overload with `CompositionClause`s (macOS from the marked
  text's attributes, Windows from `GCS_COMPCLAUSE`, IBus on X11 from its preedit attributes); the default drops them and the text box derives the underline
  from the selection. When the window loses focus or text input becomes inactive, the platform discards the
  composition without reporting it and the core ends it on its side.
- **The text around the caret.** `TextInputState.Content` (`TextInputContent`) carries the text box's length, its
  selection, its composition and a version that changes with every edit; the text itself is read on demand through
  `IWindowEvents.ReadText(start, length)`, so a long document costs no more than its window around the caret. The input
  method's own edits come back through `OnTextReplace(start, length, text)` (one undo step; a selection after the range
  moves with the text) and `OnTextSelect(anchor, caret)`, both of which first commit a composition as it stands. After
  every text, composition, command, replacement or selection callback the core calls `SetTextInput` again before it
  returns, so the input method reads the state its edit left; a platform tells the input method only of changes it did
  not make itself. A password box gives no content (`IsAvailable` false) and reads as empty; the platform then turns off
  whatever would act on text it cannot see. `IWindowEvents.ReadTextBounds(start, length)` gives where a range is shown
  (its first line, in window coordinates; the caret for a password box) and `HitTestText(point)` the character under a
  point (-1 for none), for an input method that places its windows beside the text it works on. iOS (`UITextInput`:
  the document is the core's text, `replaceRange:` and `selectedTextRange` write through; `firstRectForRange:` and
  `closestPositionToPoint:` read the range's place and the character under a point), Android (`InputConnection`:
  reads bounded to 2048 characters, Android's `MEMORY_EFFICIENT_TEXT_LENGTH`, `setComposingRegion`, `replaceText`, `takeSnapshot`, extracted text, `updateSelection`, and the initial selection and
  surrounding text in `EditorInfo`) and macOS (`NSTextInputClient`: the document is the core's text with the marked
  text in it; `attributedSubstringForProposedRange:actualRange:`, `selectedRange`, `markedRange`,
  `firstRectForCharacterRange:actualRange:` and `characterIndexForPoint:` read it; `insertText:replacementRange:` and
  `setMarkedText:selectedRange:replacementRange:` with a range replace it, so the accent menu replaces the letter
  before the caret and reconversion turns committed text back into marked text in its place; a click on the marked
  text goes to the input context first; `invalidateCharacterCoordinates` after every change, and
  `discardMarkedText` when the core ended the composition) read it, and so do Windows (IMM32's `WM_IME_REQUEST`:
  `IMR_RECONVERTSTRING` and `IMR_CONFIRMRECONVERTSTRING` for reconversion, which selects the range the input method
  confirms, and `IMR_DOCUMENTFEED` for the context of its predictions, each with up to 1024 code units either side;
  `Win32Window.Reconversion.cs`) and Linux (Wayland's `set_surrounding_text` with `set_text_change_cause` and
  `delete_surrounding_text`, IBus's `SetSurroundingText` and `DeleteSurroundingText`: at most 4000 bytes of UTF-8
  around the selection, without the composition; `InputMethods/SurroundingText.cs`). The web gives the focused text
  field's accessibility mirror the field's text and selection (see "Accessibility" under "Constraints the contracts
  must not deepen").
- **The edit menu.** A platform whose system draws the text edit menu implements `IPlatformEditMenu`
  (`src/Fuju/Platform/EditMenu.cs`); the text's edit bar then shows it instead of drawing its own, with the same
  commands from an `IEditMenuSource`. iOS shows `UIEditMenuInteraction` with the system's own Cut, Copy, Paste and
  Select All commands; its Paste is what lets the application read another application's text without the permission
  prompt (`iOSWindow.EditMenu.cs`). A hardware keyboard's `⌘V` is left to the system while the view can paste, so that
  it arrives as the system's `paste:` too, as it does in a text field. The other platforms draw the bar.
- **Scrolling** (`src/Fuju/Platform/Scroll.cs`): deltas in logical pixels with the W3C sign (positive scrolls toward
  the end), the natural-scrolling preference already applied; `IsPrecise` for trackpads and free wheels, line deltas
  already converted with the platform's line height; gesture phases and momentum where the system has them (macOS
  has both, and so has a precision touchpad on Windows, through DirectManipulation; Wayland reports phases for finger
  scrolling from `wl_pointer`'s axis source and stop events, `WaylandSeat.FlushScroll`, X11 for a touchpad's from
  XInput 2's scroll valuators, and iOS from its scroll gesture, all three without momentum; a mouse's wheel, Android
  and the web report `ScrollPhase.None`). Where the system ends a gesture without momentum of its own
  (`IPlatform.FlingsScrollGestures`: Linux and iOS), the scroller that took the gesture carries it on from the speed it
  ended at, as a finger's fling (`ScrollViewTests.AGestureThatEndsAtSpeedIsCarriedOnWhereTheSystemSendsNoMomentum`).
- **Cursors** (`CursorShape`, `src/Fuju/Input/CursorShape.cs`) are named after the CSS `cursor` values; a shape the system lacks shows the arrow. The platform
  reapplies the shape when the pointer re-enters.
- **Clipboard** (`src/Fuju/Platform/Clipboard.cs`) is asynchronous because browsers and Wayland are; synchronous
  platforms complete before returning. It is called from input handlers, because the web needs a user gesture and X11
  and Wayland an input serial. It reads plain text or one format by MIME type (`GetFormatAsync`, the data as the
  writer gave it, null where the format is absent), asks whether a format is there without reading it
  (`HasFormatAsync`), and writes plain text or a `ClipboardContent`: the text and other formats by MIME type, all
  replacing what the clipboard held. MIME types are compared case-insensitively. Each platform writes the formats under its system's
  names (below; iOS and Android write `text/html` beside the text and no other format) and reads them under the same
  names (iOS reads `text/html` as `public.html`, `text/markdown` as `net.daringfireball.markdown` and another type
  under the MIME type; Android reads a clip's HTML text, or its text when its description lists the type); a content with no other formats takes the plain-text path, and a format named `text/plain` is
  skipped because the content's text is the plain text. The interface's default writes the text alone and reads only
  `text/plain`.
  Images have their own methods: `SetImageAsync(png)` takes a PNG file's bytes and `GetImageAsync()` returns one
  (`HasImage` and `SupportsImages` report whether there is one and whether the platform copies them). Every platform
  with a clipboard implements them: another application's image is read from the native image formats and converted
  to PNG where it is not PNG (Windows DIB/DIBV5, macOS and iOS pasteboard image types through `ImageIODecoder`,
  Linux image types through the platform decoder, Android `content://` image clips through `BitmapFactory`, a
  browser's `image/*` clipboard item through a canvas), and copying writes PNG beside the system's own formats
  where they differ. A file list (Windows `CF_HDROP`, macOS `public.file-url`, a Linux `text/uri-list`) is not an
  image: the platforms look only for image formats. The default returns `null` and `false`; `TestClipboard` keeps a
  PNG in `Image`.
  Files have theirs too: `GetFilesAsync` gives the `StorageItem`s a drop gives and `SetFilesAsync` takes them, with
  `HasFiles` and `SupportsFiles`; `HasCutFilesAsync` and `cut` carry the mark that whoever pastes moves the files,
  which Windows and Linux have (`SupportsCutFiles`). `TestClipboard` keeps them in `Files` and `FilesAreCut`. Converting an image uses the shared `ClipboardImage` helper (compiled into the native platform assemblies):
  it checks PNG structure and encodes straight-alpha RGBA as PNG.
- **Window focus.** `IPlatformWindow.IsFocused` and `OnFocusChanged` report whether the window has keyboard focus (on
  macOS: the key window of the active application). Shortcuts, focus styles and popup dismissal depend on it.

### File pickers and drag and drop

Both are contracts a platform window implements beside `IPlatformWindow`, which the core finds by a type test and
uses only when an application asks, so an application without them keeps none of their code.

- **Files and folders** (`StorageItem`, `FileItem`, `FolderItem` in `src/Fuju/Desktop/StorageItems.cs`) are what the
  user gave the application, from a picker or a drop, and the application reads and writes through them
  (`OpenReadAsync`, `OpenWriteAsync`, `GetItemsAsync`, `CreateFileAsync`), never through a path it assumes. The core's
  path-backed items (`StorageItem.FromPath`, `PathStorage`) serve every platform with a file system; a platform that
  hands out grants instead (a `content://` URI, a security-scoped URL, a browser handle) subclasses them, with
  `LocalPath` null or a copy's. `Remember` gives a token and `StorageItem.RestoreAsync` turns it back: `file:` tokens
  are the core's own; any other goes to the platform's `IPlatformStorageAccess`.
- **File pickers** (`IPlatformFilePicker`, `src/Fuju/Platform/FilePicker.cs`; the application's API is `FilePicker`
  in `src/Fuju/Desktop/FilePicker.cs`). `SupportsFilePicker` answers per kind (the core shows nothing and returns as
  cancelled where it is false); `PickAsync` shows the system's picker owned by the window and returns at once; the
  task completes on the UI thread with at least one item, or null when the user cancelled. `SaveAsync` has a default
  that picks and then writes into the chosen file; a system that can only export a file that exists overrides it to
  write first. While the picker is up, frames, posted work and timers keep running. Cancelling the token closes the
  picker; the core cancels it when the asking scope goes or the window closes. Two cases differ (`FilePicker.cs`
  remarks; `PopupDialogTests`): a menu item's action runs in the scope of the component that attached the menu, so its
  picker outlives the menu. A picker opened in any other light-dismissed popup lives with the window too.
  The popup's handler resumes with the result even if taking focus dismissed the popup.
  macOS: `NSOpenPanel` and `NSSavePanel` as sheets, file types as `UTType`s. Windows: the common item dialogs
  (`IFileOpenDialog`, `IFileSaveDialog`), modal to the owner. Linux: the desktop portal's FileChooser
  (`src/Fuju.Linux/Portal/`), with the parent window given as `x11:<XID>` or, on Wayland, an xdg-foreign v2 export;
  responses 1 and 2 are both a cancel, `Request.Close` cancels, and the portal's document paths give access to the
  files. iOS: `UIDocumentPickerViewController` with security-scoped URLs, read and written under `NSFileCoordinator`
  (`src/Fuju.iOS/iOSStorage.cs`); a save writes a temporary file and exports a copy (`SaveAsync` overridden); tokens are
  bookmarks. Android: `ACTION_OPEN_DOCUMENT`, `ACTION_CREATE_DOCUMENT` and `ACTION_OPEN_DOCUMENT_TREE` through
  `FujuActivity.StartForResult` (cancelling finishes the picker activity), documents over the `ContentResolver`
  (`src/Fuju.Android/AndroidStorage.cs`), tokens are URIs whose permission was persisted; a failed save deletes the
  document it created empty. The manifest's `<queries>` (`build/Fuju.Android.Queries.xml`) lets `SupportsFilePicker`
  resolve the pickers. The web: the File System Access API's pickers where the browser has them, else an
  `<input type="file">` and a download (`WebWindow.FilePicker.cs`, under "Constraints" below). The only API is asynchronous: an application without other async code pays for the first `Task` (see the
  constructs table in the architecture document).
- **Drag and drop** (`IPlatformDropTarget`, `IPlatformDragDrop`, `IDropEvents`, `IPlatformDragData`, `IPlatformDragSource`,
  `src/Fuju/Platform/DragDrop.cs`). Nothing happens before the first call: the platform registers the window with the
  system in `EnableDrop` and initialises what it needs (OLE on Windows) on first use. The core answers enter, over and
  drop synchronously with one `DragEffects`, because every system asks synchronously. Formats are visible while the
  drag hovers; data is read only after the drop, on every platform, because a browser refuses earlier reads. A drag
  this process started is recognised by its native objects and returns its source as `LocalSource`, so nothing is
  serialised within the process. The core starts a drag from inside `OnPointer` once a primary press has moved past
  `DragThreshold`, after ending the press itself; the platform may return before the drag ends (macOS, Wayland) or run
  the system's modal loop later from its own message loop (Windows' `DoDragDrop`, posted). Custom formats are
  reverse-DNS names, passed as they are on macOS and Windows and as `application/x-<name>` on Linux
  (`src/Fuju.Linux/Platform/DragFormats.cs`). The threshold is the system's (`SM_CXDRAG` on Windows, XSETTINGS'
  `Net/DndDragThreshold` on X11), else 4 points on macOS and 8 logical pixels on Wayland (GTK's default,
  `LinuxDragThreshold`). iOS and Android start drags with their own gesture instead (`EnableDragGesture`): the platform
  calls back when the system recognises it during a press (UIKit's drag interaction; on Android a long press of a
  finger, or a mouse press past the touch slop), and the core starts the pressed source's drag; no move past the
  threshold starts one there. iOS uses `UIDropInteraction` and `UIDragInteraction`; Android an `OnDragListener` on the
  view and `startDragAndDrop`, with `requestDragAndDropPermissions` for dropped `content://` URIs. The web receives
  files through `IPlatformDropTarget`. Files a source has only as contents are written to a temporary folder of the drop's
  (`src/Shared/Desktop/DroppedFiles.cs`), which goes when the platform is disposed: `FileContents` on Windows
  (`OleVirtualFiles`), `NSFilePromiseReceiver` on macOS, the X Direct Save Protocol on X11. Effects: Windows applies the shell's modifier rule, macOS has the system mask them, Wayland has no link
  and does not know the modifiers of another client's drag. Tests: `DragDropTests` (macOS, Windows),
  `WaylandDragDropTests`, `X11DragDropTests`, `DragDropApplicationTests` (Linux), `DragSourceTests`, `DropTargetTests`
  (core).
- **Windows needs a single-threaded apartment** for OLE: the entry-point generator puts `[STAThread]` on the generated
  `Main` for Windows (`src/Fuju.Generators/EntryPoint/EntryPointGenerator.cs`).

### Files the system asks the application to open

`IPlatformOpenRequests` (`src/Fuju/Platform/OpenRequests.cs`), implemented beside `IPlatform`, delivers the files the
system asks the application to open: those it was started with and those it is given while it runs. The core
(`App.OpenFiles.cs`) calls `ObserveOpenRequests` once the main window has opened and `App.OnStarted` has run, and stops
when the application ends; it runs `App.OnOpenFiles` in the main window's scope, opening the main window again first
when none is open. A platform holds what arrives before the core observes and delivers it, in order, from inside that
call; `OpenRequestQueue` does both and turns a command line into items (`FromArguments`: the arguments that name
existing files or folders). Only an application that declares document types (`FujuDocumentType` items, which set the
feature switch `Fuju.OpenFiles.IsSupported`; test projects leave it unset, which is true) observes, so the others carry
none of it. Test: `OpenFilesTests` (core).

- **macOS**: the application delegate's `application:openURLs:` (`MacApplication.OpenFiles.cs`), added to the delegate
  class only while the switch is on, so that AppKit answers an application without document types as it answers any.
  Files given at launch arrive before `applicationDidFinishLaunching:` or just after; later ones (Finder, `open -a`,
  the Dock icon) go to the running application.
- **Windows** and **Linux**: the command line, read when the core first observes. Every launch is a process of its own;
  nothing is forwarded to a running instance.
- **iOS**: the scene's URL contexts (`FujuSceneDelegate`): those of `scene:willConnectToSession:options:` at launch and
  `scene:openURLContexts:` while it runs, read by `iOSPlatform.OpenUrlContexts`. Each becomes an `iOSFileItem`, as the document picker
  gives (`iOSStorage.cs`): the document itself where the context says it opens in place (the application declares
  `LSSupportsOpeningDocumentsInPlace`), its security scope held while a stream is open, else the copy iOS made in the
  application's Inbox, read only. `Remember` gives a bookmark of either.
- **Android**: the activity's intent, at creation (not when it is recreated with saved state) and in `OnNewIntent`, read
  by `AndroidPlatform.OpenIntent`: the data of `VIEW`, the `EXTRA_STREAM` of `SEND` and `SEND_MULTIPLE`. Each `content://`
  URI becomes an `AndroidFileItem`, as the pickers give (`AndroidStorage.cs`), read and written through the
  `ContentResolver`; it can be written when the intent grants that, and `Remember` keeps it where the sender made the
  grant persistable. The generated activity is `singleTask` in an application that declares document types, so that a file
  opened while it runs comes to it rather than to a new activity; a single task has one instance, so the generator
  adds a `WindowActivity` that the application's other windows start (`FujuActivity.WindowActivity`).
- **The web**: not implemented: a browser does not hand files to a page this way.

### The system appearance and its settings

`IPlatform.Appearance` returns a `SystemAppearance` (`src/Fuju/Platform/SystemAppearance*.cs`) and
`IPlatform.ObserveAppearance` sets the one callback the platform calls, on the UI thread, when it may have changed; the
core reads the appearance again and ignores reports that change nothing. Each group of members is a partial file of
its own, so that adding one is one self-contained change:

| Member | macOS (`MacAppearance.cs`) | Windows (`Win32Appearance.cs`, `Win32Settings.cs`) | Linux (`DesktopAppearance.cs`, the settings portal) | iOS (`iOSAppearance.cs`) | Android (`AndroidPlatform.cs`) | The web (`WebPlatform.cs`, media queries) |
|---|---|---|---|---|---|---|
| `IsDark`, `IsHighContrast`, `ReducesMotion`, `AccentColor` | yes | yes | yes (`color-scheme`, `contrast`, `accent-color`; motion from GNOME or KDE) | yes (the window's tint colour as the accent) | dark mode, motion (animator duration scale 0), the system accent from Android 12; never high contrast | yes (`prefers-color-scheme`, `prefers-contrast` or `forced-colors`, `prefers-reduced-motion`, CSS `AccentColor` where the browser knows it) |
| `HighContrastColors` | none | the contrast theme's system colours | none (the portal has none) | none | none | the CSS system colours under forced colours |
| `AccentPalette` | none (derived) | `AccentPalette` from the registry | none (derived) | none (derived) | none (derived) | none (derived) |
| `ScrollBars` | `preferredScrollerStyle` | `DynamicScrollbars` | GNOME's `overlay-scrolling` | unreported | unreported | unreported |
| `ReducesTransparency` | yes | transparency effects off or battery saver | false | Reduce Transparency | false | false |
| `HoverTimeMilliseconds`, `MenuShowDelayMilliseconds` | unreported (WinUI's 400 ms) | `SPI_GETMOUSEHOVERTIME`, `SPI_GETMENUSHOWDELAY` | unreported | unreported | unreported | unreported |
| `CaretBlinkMilliseconds` | unreported (500 ms) | `GetCaretBlinkTime` as WinUI reads it | GNOME's `cursor-blink-time` / 2 | unreported | unreported | unreported |
| `TextScale` | unreported | `UISettings.TextScaleFactor` | the desktop font's size and GNOME's `text-scaling-factor` (`DesktopAppearance.Text.cs`) | Dynamic Type's content size category | the configuration's font scale | unreported |
| `InterfaceFontFamily` | none | none | GNOME's `font-name`, KDE's general font | none | none | none |

The scroll-bar setting needs watching code of its own on macOS and Windows, so it is watched only after a scroll bar
first asks: `IPlatformScrollBarWatch.WatchScrollBars` (`src/Fuju/Platform/IPlatformScrollBarWatch.cs`), implemented by
`ApplePlatform` and `WindowsPlatform`; Linux reads it with the rest; iOS, Android and the web do not report it. On Linux the first read waits at most 500 ms for
the portal, and a later answer is applied as a change.

### Accessibility adapters

The core's semantic tree is described in [layout-and-input.md](layout-and-input.md). The platform side
(`src/Fuju/Platform/Accessibility.cs`): the core calls `IPlatformWindow.ConnectAccessibility(AccessibilityTree)` once,
right after creating a window, and only while the feature switch `Fuju.Accessibility.IsSupported` is on (MSBuild
`FujuAccessibility`, default true, `src/Fuju/build/Fuju.targets`); with it off the tree, the bindings and the adapters
are trimmed away. Popups are not connected; their content is part of their window's tree. The tree is empty and costs
nothing until an assistive technology asks, and the platform should create as little as the system allows until
then. macOS, Windows, Linux, iOS and Android connect through AccessKit's adapters, with the function pointers
`AccessibilityTree` provides (`AccessKitActivationHandler` on macOS, Windows, iOS and Android, which call it on the UI
thread; `AccessKitActivationHandlerFromAnyThread` on Linux); every action is posted to the UI thread and takes the same
path as input. The web, which has no AccessKit adapter, reads the same tree through the neutral members
(`WebAccessibility`; see "Constraints the contracts must not deepen"). AccessKit's activation also calls
`AssistiveTechnologyAttached`, which gives `AppWindow.HasAssistiveTechnology`; the web's adapter does not, as a browser
does not tell a page whether one is there. `Deactivate` takes it back.

- **macOS** (`MacAccessibility.cs`): the content view class gets `accessibilityChildren`,
  `accessibilityFocusedUIElement` and `accessibilityHitTest:` when the first window connects; the adapter is created on
  the first question. Coordinates are pixels of the backing store (`CoordinateScale` is the window's scale), which
  the adapter turns into points.
- **Windows** (`Win32Accessibility.cs`): AccessKit's UI Automation adapter must exist before the first
  `WM_GETOBJECT`, so it is created when the window connects; it builds no tree until UI Automation asks for the root.
  Coordinates are physical pixels (`CoordinateScale` is the window's scale).
- **Linux** (`LinuxAccessibility.cs`, `AccessibilityStatus.cs`): AccessKit's Unix adapter (AT-SPI over its own D-Bus
  stack, zbus) starts a thread and a bus connection of its own for the life of the process, so it is created only
  when AT-SPI's `org.a11y.Status.IsEnabled` is true, watched through Fuju's own D-Bus client; an ordinary session gets
  neither. `FUJU_LINUX_ACCESSIBILITY=0` leaves windows unconnected. Wayland does not tell a window where it is, so only
  window-relative positions are right there. Test: `AccessibilityStatusTests`, against a stand-in launcher on a private
  session bus.
- **iOS** (`iOSAccessibility.cs`): AccessKit's iOS adapter, on each window's `FujuMetalView`, created when the window
  connects. VoiceOver has no keyboard focus to move, and the adapter makes any element that has the focus action a
  leaf. A focusable scroll viewer or list would then read as one element, with its content out of reach. The tree
  therefore leaves the focus action out (`AccessibilityTree.DescribesFocusAction`, test
  `WithoutTheFocusActionNoElementCarriesItAndEveryOtherActionStays`).
- **Android** (`AndroidAccessibility.cs`): AccessKit's Android adapter, answering through an
  `AccessibilityNodeProvider` on each window's `FujuSurfaceView`. A window that is still waiting for its activity is
  given the view when the activity comes.

### Optional members

Members with default implementations let a platform be brought up without them. The defaults and who leaves them:

| Member | Default | Left at the default by |
|---|---|---|
| `IWindowEvents` callbacks after `OnClosed` | empty; `OnKey` and `OnTextCommand` return false; `HitTestFrame` is `Client` | (the core implements all) |
| `IPlatformWindow.IsFocused` | true | none |
| `RequestFrameAfter` | a frame at once | none |
| `FrameClockNow` | null (the core times frames itself) | all six platforms |
| `SetCursor`, `SetTextInput` | nothing | none |
| `ShowSoftKeyboard`, `PerformLongPressFeedback`, `SetFrameRateHint` | nothing | macOS, Windows, Linux, the web |
| `SafeAreaInsets`, `KeyboardInsets` | none | macOS, Windows, Linux |
| `InterpretKey` | false | all but macOS |
| `CreatePopup` | null (no popups) | none |
| `ConnectAccessibility` | null (invisible to assistive technologies) | none |
| `NativeHandle` | 0 | none |
| `Native` | null (no window system's objects) | iOS, Android, the web |
| `ReleasePress` | nothing | macOS (it holds nothing for a press), iOS, Android, the web |
| `IPlatform.SupportsMultipleWindows` | true | macOS, Windows, Linux, the web (iOS and Android report what the device allows at the time) |
| State, geometry and title members | a window that cannot change | Wayland for position and always on top; iOS and Android for all of them (`SetTitle` does nothing there); the web for all but the state and the title |
| `SetVisible`, `Activate`, `SetAppearance` | nothing | the web |
| `SetWindowButtonsOffset` | nothing | all but macOS |
| `GetMaterialSupport`, `SetMaterial` | `None`, nothing | Android, the web (Linux reports `None` where the compositor does not blur, iOS for its window) |
| `SystemTitleBarControls` | empty | all but macOS |
| `IPlatform.Clipboard` | null | none |
| `ImageDecoder` | null | none |
| `PrimaryModifier` | Control | none (each platform states its own) |
| `OpensContextMenuOnRelease` | false | all but Windows |
| `WheelScrollProfile` | `ScrollProfile.Default` | none |
| `TouchOverscroll` | `None`: content stops at the edge | all but iOS (`Bounce`) and Android 12 and later (`Stretch`) |
| `FlingsScrollGestures` | false: the system sends a gesture's momentum, or there are no gestures | all but Linux and iOS |
| `RecommendedTimeout` | the application's own time: no accessibility timeout | all but Android (10 and later) and Windows |
| `IPlatformWindow.FrameClockNow` | null: the last frame's timestamp plus what a stopwatch measured since | Linux, the web |
| `Appearance`, `ObserveAppearance` | light, no accent; never changes | none |
| `ObserveQuitRequests` | nothing | Linux, iOS, Android, the web |
| `IPlatformWindow.IsOccluded` | false: a shown, unminimised window is seen | X11 ([the lifecycle](system-resources.md#the-applications-lifecycle)) |
| `ObserveSuspension` | nothing: the system gives no notice | iOS, Android (Linux where logind cannot be reached) |
| `ObserveMemoryPressure` | nothing: no warning | the web |
| `ObserveTermination` | nothing: the system ends the application without a word | Android ([the system ending the application](system-resources.md#the-system-ending-the-application)) |
| `IPlatformPermissions` (a separate interface) | none: a permission's source answers ([permissions](system-resources.md#permissions)) | macOS, Linux |
| `IPlatformNotifications.NotificationPermission` | null: the platform answers `SystemPermission.Notifications` by name, or it is granted | Android, Linux, the web |
| `IPlatformNotifications.ShowsNotificationImages`, `MaximumNotificationButtons`, `PrepareNotificationImage` | false, 0, null: a notification is its title and text | the web |
| `RunsWithoutWindows`, `HasDock`, `SetShowsInDock`, `ObserveReopenRequests` | false; nothing | all but macOS |
| `HasWindows` | true | all six (a platform package's server sets false) |
| `HasWindowButtons` | true | macOS, Windows, Linux, the web |
| `IPlatformScrollBarWatch` (optional interface) | not implemented | Linux (it needs none), iOS, Android, the web |
| `IPlatformFilePicker` (optional interface) | not implemented | none |
| `IPlatformDragDrop` (optional interface) | only `IPlatformDropTarget` for files | the web |
| `IPlatformStorageAccess` (optional interface) | not implemented: only `file:` tokens are restored | Windows, Linux |
| `IPlatformSettingsStore` (optional interface) | not implemented: settings are kept for the run only | none |
| `IPlatformNotifications` (optional interface) | not implemented: `SystemNotification.IsSupported` is false | the web |
| `IPlatformTrayIcons` (optional interface) | not implemented: `TrayIcon.IsSupported` is false | iOS, Android, the web |
| `IPlatformMenuBar` (optional interface) | not implemented: `SystemMenuBar.IsSupported` is false | all but macOS |
| `IPlatformContextMenu` (optional interface on `IPlatformWindow`) | not implemented: the core draws the menu | Linux, iOS, Android, the web |
| `IPlatformUriLauncher` (optional interface) | not implemented: `UriLauncher.IsSupported` is false | none |
| `IPlatformEditMenu` (optional interface) | not implemented (the core draws the edit bar) | all but iOS |
| `TextInputState.Content` (read by the platform) | not read: the input method sees no text | none |
| `IPlatformWindow.PaintSink` | null | all GPU-rendered platforms |
| `IPlatformNativeTextFields` (optional interface on `IPlatformWindow`) | not implemented (the core paints and edits its text fields) | all six platforms |
| `IPlatformOpenRequests` (optional interface) | not implemented: the application is never asked to open files | the web |

### Platform packages built outside this repository

A platform package built outside this repository implements the same public contracts and registers itself without changes to `Fuju`:

- **Entry-point discovery.** The platform assembly applies `[assembly: PlatformEntry(target, platformType, PlatformEntryKind)]` (`src/Fuju/Platform/PlatformEntry.cs`). The `[Main]` generator scans referenced assemblies for this attribute matching the build target (`FUJU0017` when two platform types are registered for the target; `FUJU0018` when the registration cannot be used: a registration that names no platform type, a type that cannot be found or lacks the entry member its kind needs, two kinds for one type, or an empty platform name. A name no platform has matches nothing and is not reported, and a registration with an argument that does not compile, which the compiler reports in the platform's project, is left out). `PlatformEntryKind.Main` expects a parameterless constructor and calls `App.Run(app, platform)`; `PlatformEntryKind.Async` calls `public static Task<int> RunAsync(App app)`.
- **SDK selection.** Applications using `Fuju.Sdk` set `FujuPlatformPackage` and `FujuPlatformPackageVersion` to reference the external package instead of Fuju's platform package. It applies to whatever platform the build is for; a project that builds for several runtime identifiers sets `FujuPlatformPackagePlatform` to the one platform it replaces (`Sdk/Sdk.targets` has the example).
- **Trimming GPU scenes.** A platform whose windows use `IPaintSink` instead of `IRenderer` can set `FujuSceneRendering=false` in its package build properties so published executables trim away `Scene`, `IRenderer` scene passes and texture atlases (see [Graphics](graphics.md#painting-into-a-sink)).
- **A second platform in a session.** A package can also show an application that runs on Fuju's own platform somewhere
  else at once: it opens the main window's description on a platform of its own with `App.OpenMainWindow(IPlatform)`
  (`src/Fuju/Hosting/App.Lifetime.cs`), and posts its work to the UI thread through the main window's `AppWindow.Post`.
  The session keeps the windows on its own platform for its lifetime (the last window, `Quit`'s questions, the Dock's
  reopen request) and closes the others when it stops; links, notifications and restored storage items go to the
  platform of the window whose code asks, where it offers them (`App.WindowService<T>`); trackpad latching, drags in
  progress and shared image decodes are per window, per platform and per decoder. The package reaches the application's
  platform's text system and image decoder through `App.TextSystem` and `App.ImageDecoder` (the session's instances,
  not new ones; the platform itself stays out of reach, so that nothing outside the session calls its `Run`, `Quit` or
  `CreateWindow` or replaces the observers the core sets on it). `Session.Stop` (`src/Fuju/Hosting/App.cs`) is the one
  way an application ends, whatever ended it: it raises `App.Ending`, closes the windows on other platforms, then the
  application's own, removes tray icons and uninstalls the dispatcher; the application's platform, with its text
  system, is disposed after that by whoever created it. Guarded by `OtherPlatformWindowTests`.
- **An application without windows of its own.** A package that serves an application from a machine with no screen
  runs it on a platform of its own whose `HasWindows` is false, through `App.Run` or `App.Start` like any other: when the
  platform is ready, `Session.OnReady` calls `App.OnStarted` outside every window instead of opening the main window,
  and the application runs until it quits or the loop ends, its only windows those it opens on other platforms with
  `App.OpenMainWindow(IPlatform)`. The platform's `CreateWindow` is never called, `ShowMainWindow` and
  `AppSession.OpenNewWindow` do nothing, and the work of computations outside every window is flushed from the
  platform's queue (`Session.RequestAnyFrame`), as it is on any platform while the application has no window of its
  own open. Guarded by `WindowlessAppTests`.

How to build, test, package and release such a package, with a public one as the worked example, is the skill
[`docs/skills/fuju-platform-package`](../skills/fuju-platform-package/SKILL.md): copy the folder into a project's skills
directory (`.claude/skills/fuju-platform-package` for Claude Code) and it loads when such work comes up.

### Constraints the contracts must not deepen

`Fuju.Web` (`src/Fuju.Web/`) is a plain library that builds on any system and is part of `Fuju.slnx`,
`Fuju.Linux.slnx` and `Fuju.Windows.slnx`; an application targets it through `Fuju.Sdk` (`browser-wasm`,
`dotnet new fuju-web`, packaged with `dotnet publish -p:FujuPackage=true`). `Fuju.iOS` and `Fuju.Android` have solutions
of their own (`Fuju.iOS.slnx`, `Fuju.Android.slnx`). The contracts serve all of them, so nothing new may deepen
assumptions the web and the mobile systems cannot meet:

- **Start-up is host-driven on non-blocking platforms.** `App.Run` (macOS, Windows, Linux) blocks in `IPlatform.Run`
  until the loop ends. `App.Start(app, platform)` returns an `AppSession` without entering a loop, with the dispatcher,
  the error handler and Hot Reload installed, and the host calls `AppSession.OpenMainWindow()` once it can create
  surfaces: `WebPlatform.RunAsync(app)`, which the generated browser `Main` returns (`EntryPointGenerator.cs`), first
  awaits the browser's and the graphics API's initialisation; `AndroidPlatform` starts the session when the first
  activity has its first surface, and `iOSPlatform` when `FujuSceneDelegate` connects the first scene.
- **Textures can be lost.** A renderer that loses its device moves to a new one and keeps every `TextureId` with its
  size and format but not its contents: it keeps no copy (`IRenderer`). Its window then calls
  `IWindowEvents.OnRendererReset`, and the core uploads its glyph and image atlases again. Direct3D 11 and wgpu (Linux,
  Android) report a device loss; `Fuju.Web` reports a restored WebGL 2 context or a recovered WebGPU device
  (`WebWindow.cs`); Android also reports a new surface and Wayland a new swap chain. Metal does not lose its device on
  the machines Fuju supports, so macOS and iOS wire the callback but never call it (`MetalRenderer.SimulateContentsLoss`
  exercises the path in tests). Code must assume that textures can be lost, and keeps no system-memory copy of them
  where none is needed.
- **Threads.** A browser page has one thread: `Post` "from any thread" means from any context on it. Nothing may
  assume a background thread that can wait for the UI thread.
- **Windows and popups.** A page has no system close button (`OnCloseRequested` never fires) and no separate OS
  windows. `WebPopup` renders each popup as a transparent overlay surface placed against the viewport with
  `PopupPositioner` (and `WindowHost` supports nested popups), while every further window is an element of the
  requested size centred over the page. Title bars, backdrops (`GetMaterialSupport` returns `None`), always on top and remembered placement have no
  effect; `AppWindow.NativeHandle` carries the browser host window id.
- **Files, fonts and images.** There is no local file system or OS font enumeration: `WebTextSystem` and
  `WebFontCatalog` load `./fuju-fonts.json` plus a bundled default font and feed font bytes into both HarfRust and
  `SvgFontFamilies.AddFontData`; characters none of those fonts covers become glyphs of a fallback face that
  `BrowserFallbackGlyphs` measures and draws with a 2D canvas in the browser's fonts (the shared
  `HarfRustTextSystem` makes one glyph per grapheme cluster, or per word in a joining script, and asks its
  `IFallbackGlyphSource` for advances, metrics and bitmaps). `WebImageDecoder` uses a synchronous C# PNG fast-path
  and asynchronous browser `ImageDecoder` / `createImageBitmap` decoding (`IImageDecoder.IsAsynchronous`).
  `StorageItem.LocalPath` is nullable for this reason, and file pickers avoid posting before user-activated browser
  calls.
- **File pickers** (`WebWindow.FilePicker.cs`, `WebFiles.cs`, `WebFilePickerOptions.cs`). A browser shows a picker only
  while the page handles a click or a key press: the core calls `PickAsync` synchronously from the handler, and
  `fuju_web_file_pick` asks the browser before it returns (refusing at once, as a cancel, when
  `navigator.userActivation` says the page is not handling one). Where `showOpenFilePicker`, `showSaveFilePicker` and
  `showDirectoryPicker` exist, the items wrap their handles: reads go through `getFile()`, writes through
  `createWritable()` (asking for `readwrite` access first where needed), folders list `values()` and create with
  `getFileHandle(name, { create: true })`, and the folder picker asks for write access at once, since a later prompt
  would need another click. File types become the API's `types` (extensions the API would reject are dropped) and the
  `<input>`'s `accept`. Without them, open is a hidden `<input type="file">` whose `cancel` event reports a cancel and
  whose `File`s are read only; save is `SaveAsync` writing into memory and offering a download; there is no folder
  picker. The page keeps the browser's objects in a table and C# holds them by number (released by a finalizer);
  answers come through one callback (`Callbacks.File`), and a cancelled request's late answer is dropped, since
  nothing the browser shows can be closed from the page. Reads copy the whole `Blob` into C#; writes copy each buffer
  into the page and queue it on the writable, so the synchronous `Stream` calls work without waiting and report a
  failure at the next asynchronous call. `Remember` stores a handle in an IndexedDB database named after the
  application (`<identifier>.files`) under a `browser-handle:` token; `RestoreAsync` (`IPlatformStorageAccess` on
  `WebPlatform`) checks `queryPermission` and returns the item unless access was refused or a readable handle has
  gone, leaving the prompt for access to the item's first read or write.
- **Settings and safe areas.** `WebPlatform` persists settings per declared application identifier in `localStorage`
  via `IPlatformSettingsStore`, and reports the safe area from CSS `env(safe-area-inset-*)` and the on-screen
  keyboard's inset from `visualViewport`.
- **Settings and notifications on iOS and Android.** `iOSPlatform` keeps settings in the standard user defaults and
  `AndroidPlatform` in the default shared preferences (`<package>_preferences`). Notifications go through
  `UNUserNotificationCenter` (`iOSNotifications.cs`: authorisation asked by the first notification, a delegate that
  shows them while the application is in front and reports taps) and the `NotificationManager`
  (`AndroidNotifications.cs`: one channel named after the application, the `POST_NOTIFICATIONS` permission asked
  through the activity, a `PendingIntent` that starts the launcher activity with `NEW_TASK | SINGLE_TOP | CLEAR_TOP`, so the
  running main activity receives the tap in `OnNewIntent`). The permission is declared by an assembly attribute of
  `Fuju.Android`, which the Android build merges into the application's manifest.
- **Clipboard on iOS and Android.** `iOSClipboard` uses `UIPasteboard`: text, HTML and PNG images (`public.png` data)
  are written as pasteboard items, and other image pasteboard types are read through `ImageIODecoder` and converted
  to PNG. `AndroidClipboard` writes text, HTML and images: an image is a `content://` `ClipData` URI in the
  application's cache, served by `ClipboardImageProvider` (a `[ContentProvider]` under
  `${applicationId}.clipboard`), and another application's image clip URI is read through the content resolver,
  converted with `BitmapFactory` when it is not PNG. Files are item providers on iOS, loaded as a drop's are
  (`iOSDragData.LoadFiles`), and `content://` clip items on Android; both copy what another application could not open
  where it is, on Android into the cache, from where `ClipboardImageProvider` serves it too.
- **Drag and drop.** A browser decides when a drag starts and wants every format in `dragstart`, so the source
  contract lets a platform call `IPlatformDragSource.Provide` for every format when the drag starts, and drop data is
  read only after the drop (see "File pickers and drag and drop"). `Fuju.Web` receives files as a copy.
  It reports the Files type while hovering and passes the dropped File objects to the same reader as the file picker.
- **Clipboard** is asynchronous and called from input handlers for the same reasons (see "Input"). `Fuju.Web` writes
  a content's `text/html` beside the text as one `ClipboardItem` (over plain HTTP, through the copy event); browsers
  refuse most other types, so the other formats are not written. A format is read from the first
  `navigator.clipboard.read()` item that has it (Chromium removes scripts from `text/html`), and over plain HTTP from
  the paste event of the key being handled, as text is. An image is one `image/png` `ClipboardItem` written through
  `navigator.clipboard.write`, and a read takes the first `image/*` item, converting it to PNG on a canvas when it
  is not PNG; both need the asynchronous Clipboard API (a secure context) and user input. Bytes travel base64-encoded
  through the scratch buffer with the text clipboard callbacks, so no additional callback slots are needed. Files come
  only from the paste event (`clipboardData.files`), on secure pages too, and are registered as a drop's are; browsers
  have no way to write them.
- **Accessibility.** `WebAccessibility` reads `AccessibilityTree.ReadRoot()`, acknowledges delivery and sends the tree
  as JSON to `fuju_web.lib.js`, which mirrors it into a transparent DOM tree inside the window's container element and
  routes the DOM's clicks, focus and slider changes back to `tree.Perform`.
  - *Roles and states* are decided in C#: each element becomes the HTML element whose role (implicit, or one ARIA in
    HTML allows on it) supports the states it carries, and a state is written only where WAI-ARIA 1.2 lets its role
    have it. A toggled button is `aria-pressed`; items that are selected make their list a `listbox` of `option`s,
    items that expand a `tree` of `treeitem`s, selected rows a table a `grid`; a check box, radio button, slider and text
    field are native `<input>`s carrying their state in `checked`, `indeterminate`, `value`, `min`/`max` and `readonly`
    (a slider's text in `aria-valuetext`); a password field is `<input type=password>`. Controls inside an element that
    cannot hold them (a field, a button, a role whose content is presentational) follow it instead, and an element of a
    role that holds controls follows it whole (a button's open menu, with its groups); a select-only combo box's content
    is its value alone. A list box, grid or tree that takes several items is `aria-multiselectable`; a table's or grid's
    rows and cells carry `aria-rowindex` and `aria-colindex` (from 1, among all the source's rows, which `aria-rowcount`
    counts, the header row's `columnheader`s included), and an element that names the element it controls (an open
    picker's or combo box's popup, the scroll view a scroll bar scrolls) carries `aria-controls` with that element's
    mirror's `id`. An element named by its content carries its name as text, others as `aria-label`; the tree has
    already dropped a description equal to the name (as for every system), and a state description is a range's
    `aria-valuetext`, is left out where the role states it (a switch's checked state), and is otherwise part of the
    description. Bounds that are not finite are written as 0. An announcement goes into a live region the mirror keeps.
  - *Updates* keep one DOM element per element identifier and change only what differs, so the focused element, a
    screen reader's place and live regions survive; the element that holds the focus is never moved.
  - *Focus.* The browser's focus is on the mirror of Fuju's focused element (each focusable mirror has
    `tabindex="-1"`; the window's own mirror when nothing is focused), so screen readers follow it; keys are heard on the
    window's container wherever the focus is in it, and the keys a mirror would act on by itself (Enter, Space, arrows,
    Home, End, Page Up and Down) do nothing there. While text input is active the focused text field's mirror is what
    text is typed into: it holds the field's text and the selection `SetTextInput` passes, typed text goes to the core
    instead of into it, another edit (a replacement, a cut) is found by comparing the mirror's text with the field's and
    sent as a selection and its replacement, a composition is the part between what was before and after the selection
    when it started (a composition over other text first selects that text in the core), and
    its padding puts its caret at the core's caret, where the input method's candidate window opens. Without such a
    mirror (accessibility off, a focused element that is not a text field) the hidden text element (a `<textarea>`, or
    `<input type=password>` for a password) takes the text as before; it is `aria-hidden` except while it has the focus,
    when it carries the focused element's name.

## Apple platform bindings

`Fuju.Apple` (`src/Fuju.Apple/`) is the AppKit window and input layer, the Metal renderer, Core Text and ImageIO;
`Fuju.iOS` compiles the same interop, Metal, Core Text and ImageIO sources (`src/Fuju.iOS/Fuju.iOS.csproj`). The
window's parts are partial files of `MacWindow` (`MacOS/MacWindow.*.cs`: features, popups, materials, delayed frames,
drag and drop, file pickers, context menus, text commands, composition clauses, accessibility and others), and the
feature parts reach AppKit only when their feature is used.

- **Direct binding.** Every native import names a full library path from `Interop/Libraries.cs`, and
  `build/Fuju.Apple.targets` lists the same paths for direct binding under Native AOT, together with `fuju_native`.
  Objective-C is reached through typed `objc_msgSend` entry points, one per C signature (`Interop/Msg.cs`). The tests in
  `tests/Fuju.Apple.Tests/Interop/` (`SignatureTests.cs` and the other `*SignatureTests.cs`) check the selectors they
  list, one line each, against the type encoding the runtime reports for the class the code sends them to. A selector
  the code starts to send is checked once a line for it is added there; nothing finds one that is missing.
- **Exported data symbols** (constant `CFString` keys, callback tables, `NSRunLoopCommonModes`) are read once through
  `dlsym` and kept; an import can only bind functions.
- **Core Text calls drain an autorelease pool.** Core Text autoreleases internal objects even through its C interface;
  each text-system call pushes and pops its own pool, so memory never depends on whether the calling thread drains
  one.
- **Frameworks whose classes are only looked up by name must be loaded explicitly** with `dlopen` before first use
  (`LibSystem.LoadFramework`: AppKit in `Interop/UIFramework.cs`, QuartzCore in `MacOS/AppKit.cs`, ImageIO and Core
  Graphics in `Interop/ImageIO.cs`, UserNotifications in `MacNotifications.cs`, `UniformTypeIdentifiers` in
  `MacDesktop.cs` and `MacClipboard.cs`): on the JIT runtime nothing loads them, and the linker drops a library nothing binds to. AppKit must also be loaded before Core Text creates its
  first font, because they share one font cache and entries created without AppKit later abort the process in
  `+[NSFont systemFontOfSize:]`; `CoreTextSystem` therefore loads it first.
- **Classes defined at run time.** The content view gains methods only when a feature needs them: the dragging
  destination methods with the first drop target, the three accessibility methods with the first connected window
  (`MacDesktop.ExtendViewForDrops`, `MacAccessibility.cs`). Drag sources are a class of their own, `FujuDragSource`.
- **Popups** are borderless non-activating `NSPanel`s added as child windows of their owner, ordered in at alpha zero
  so the display link runs, and made visible after their first frame (`MacWindow.Popup.cs`, test
  `APopupIsANonActivatingChildPanelShownAfterItsFirstFrame`). A press on the owner's title bar that starts no drag does
  not dismiss them (it would need an event monitor), and presses on a custom title bar's drag area are not reported to
  the core.
- **Clipboard** (`MacOS/MacClipboard.cs`): the general pasteboard. A content is one pasteboard item: the text as
  `public.utf8-plain-text`, `text/html` as `public.html`, any other MIME type under the type identifier
  `UTType` declares for it (`text/markdown` is `net.daringfireball.markdown`), or, where the system knows none (a
  dynamic identifier), under the MIME type itself, as WebKit and Chromium write custom types. A format is read as a
  string under the same type; whether it is there is whether the pasteboard's `types` contain it
  (`availableTypeFromArray:` would also answer for types the system converts to, plain text from HTML). An image is
  written as `public.png` data (`setData:forType:`) and pasted from `public.png` as it is, else from the first
  offered image pasteboard type (`public.tiff`, `public.jpeg`, HEIC, WebP, GIF, BMP, AVIF) decoded by
  `ImageIODecoder` and encoded as PNG; `HasImage` checks the pasteboard's `types` for those image types. Files are
  written as `NSURL` objects, one item each, and read as a drop's (`MacDragData.Read`).
- **Unused load commands are dropped.** `Fuju.Apple.targets` links with `-Wl,-dead_strip_dylibs`, which removes the libraries the
  .NET link line names for runtime features Fuju does not use (the Swift runtime, ICU, CryptoKit, Network, Security, GSS) and AppKit's.

## Windows platform bindings

`Fuju.Windows` (`src/Fuju.Windows/`) is the Win32 window and input layer, the Direct3D 11 renderer, DirectWrite and
WIC, written against Windows 11 only. The window's parts are partial files of `Win32Window`
(`Win32/Win32Window.*.cs`).

- **Direct binding.** Every flat import is a `[LibraryImport]` naming a library from `Interop/Libraries.cs`, and
  `build/Fuju.Windows.targets` lists the same names, and `fuju_native`, as `DirectPInvoke` items (with the import
  libraries to link,
  `runtimeobject.lib` for `combase`). The two lists must match exactly; FUJU0202 reports an import whose library is not
  listed.
- **COM without marshalling** (`Interop/Com.cs`). An interface is a struct whose only field is the vtable pointer;
  method N is called through `(*(void***)obj)[N]` as a `delegate* unmanaged[Stdcall]` with the object first. Slot
  numbers are named constants (`Direct3D/Slots.cs`, `Typography/Interop/Slots.cs`, the `IUnknown` slots in `Com.cs`).
  `Com.Check` throws a `COMException` carrying the HRESULT, so callers can react to device removal. No method returning
  a struct by value is called (that would need `[MemberFunction]`).
- **COM objects implemented in C#** are a native block pointing at one process-wide table of `[UnmanagedCallersOnly]`
  functions: DirectWrite's text renderer (`Typography/Interop/TextRenderer.cs`), the OLE drag-and-drop objects
  (`Win32/OleDragDrop.cs`: the drop target, the data object, the drop source) and the text-scale event handler
  (`Win32/Win32TextScale.cs`), the last two through `Interop/ComObject.cs`. No `ComWrappers`.
- **Frames** (`Win32/FramePacer.cs`). A native pacing thread (a managed `Thread` would bring about 13 KB of
  execution-context code) waits for the compositor clock (`DCompositionWaitForCompositorClock`), or with `DwmFlush` where
  the system has no compositor clock, when woken and posts
  one message carrying the timestamp; it is woken again only after the UI thread handled the message, so ticks never
  pile up and modal move and resize loops still get frames. During a live resize, a frame requested by `OnResize` is
  drawn inside `WM_SIZE`.
- **Hidden windows get no frames**: minimised, cloaked (a WinEvent hook; the event comes after the cloak, so
  `DWMWA_CLOAKED` is also read before each frame; only where the hook could not be set is it also read every 250 ms
  while a frame is held, so frames resume without the uncloak event) or occluded (a present returned
  `DXGI_STATUS_OCCLUDED`; test presents every 250 ms until visible). Windows 11 does not report a window covered by
  others as occluded, so a covered window keeps its frames while it animates.
- **Device loss.** `D3D11Context` is shared by the process; on device removal or reset a successor context is created
  and each renderer moves to it at its next call, recreating its swap chain, buffers, offscreen target and every
  texture under the same `TextureId`, size, format and mipmaps but with undefined contents: it keeps no copy. It then
  calls `ContentsLost`, through which the window reports `IWindowEvents.OnRendererReset` and the core writes its
  textures again (`Win32Window.Reset.cs`). A frame whose present failed is dropped and the reset asks for the next;
  `RenderToPixels` draws once more on the new device. Only a second failure in a row throws, as a `COMException`.
- **Swap chains.** An opaque window has a flip-sequential swap chain for its window (two buffers, no scaling, alpha
  ignored), whose buffers keep what was last drawn into them, so a frame draws only what changed and presents it with
  `Present1` and dirty rectangles. The buffers are readable by the shaders (`DXGI_USAGE_SHADER_INPUT`): a backdrop blur
  reads the frame being drawn. A window or popup with alpha (a transparent backdrop, a material, a popup that is not opaque) is created
  with `WS_EX_NOREDIRECTIONBITMAP` and gets a composition swap chain with premultiplied alpha shown through
  DirectComposition (`D3D11Renderer.ForTransparentWindow`, `Direct3D/D3D11Renderer.Composition.cs`); a window created
  solid therefore cannot get a backdrop later (see [graphics.md](graphics.md)).
- **DPI.** The process and the UI thread are per-monitor (v2) DPI aware; `Scale` is DPI / 96; a window is created at
  its logical size times the scale of the monitor it lands on, and follows `WM_DPICHANGED`.
- **Input.** Touch and pen arrive as `WM_POINTER` messages; the mouse and touchpads as mouse messages. Input methods
  use IMM32, not TSF (Windows 11's input methods reach IMM32 through TSF's compatibility layer;
  `Win32/InputMethodContext.cs`); the system's composition window is suppressed and its candidate window placed at the
  caret; clauses come from `GCS_COMPCLAUSE`; reconversion and the document feed read the text around the caret
  (`Win32/Win32Window.Reconversion.cs`); password fields get no input context. A wheel notch is 100 logical pixels
  for three lines; a partial notch or a precision touchpad (`GetCurrentInputMessageSource`) is reported as precise;
  wheel messages have no gesture phases. A handled press has its queued `WM_CHAR`s removed; losing focus releases
  every held key.
- **Precision touchpads** (`Win32/Win32Window.Touchpad.cs`, `Win32/TouchpadGestures.cs`,
  `Interop/DirectManipulation.cs`). A window that receives a precision touchpad's wheel message sets DirectManipulation
  up, once, as Chromium and Firefox do: a viewport over the window that shows nothing, configured for panning on both
  axes with rails and inertia and for scaling, updated by hand. From then on the window hands it each touchpad contact
  (`DM_POINTERHITTEST`, `SetContact`), those contacts make no wheel messages, and the viewport's status and its
  content's transform become scroll events with their phases, the inertia as momentum, and pinch events; the
  transform is set back after each sequence. While the viewport runs, the window asks it for updates with each tick of
  the frame pacer. A touchpad's scroll over an inactive window does not activate it (`WM_POINTERACTIVATE`). Where
  DirectManipulation cannot be set up, the wheel messages stay. The sequences are tested as the handler would report
  them (`InputTests.APrecisionTouchpadsGesturesComeWithTheirPhasesTheirMomentumAndTheirPinch`); no touchpad has
  driven them.
- **Clipboard** (`Win32/Win32Clipboard.cs`), opened with a few short retries while another program holds it. A
  content is written in one opening: the text as `CF_UNICODETEXT`; `text/html` as the registered `HTML Format`
  (CF_HTML: UTF-8 with the `Version`, `StartHTML`, `EndHTML`, `StartFragment` and `EndFragment` byte offsets, the
  fragment wrapped in `<html><body>` between the fragment comments, as Chromium and Firefox write it); any other MIME
  type as a format registered under the MIME type itself, UTF-8 with a terminating null, since Windows has no
  convention for MIME types and that name is the one another program would ask for. `text/html` is read as the
  fragment of `HTML Format`, between `StartFragment` and `EndFragment` when they are valid byte offsets, else
  between the fragment comments, else the HTML after the header; another format as UTF-8 up to its first null.
  An image is written in one opening as a `CF_DIBV5` block (BITMAPV5HEADER, 32-bit BI_BITFIELDS, bottom-up, straight
  alpha), a `CF_DIB` block (BITMAPINFOHEADER, 32-bit BI_RGB, opaque) and the registered `PNG` format with the PNG
  bytes, and pasted from `PNG` as it is when it is a valid PNG, else from `CF_DIBV5` or `CF_DIB` (8, 16, 24 or 32
  bits, BI_RGB or BI_BITFIELDS masks) converted to PNG; `HasImage` checks those formats and `CF_BITMAP` without
  opening the clipboard. Files are `CF_HDROP` with `Preferred DropEffect` (copy, or move when cut); files offered as
  contents are read through `OleGetClipboard` and `OleVirtualFiles`, as a drop's are.
- **Popups** are owned `WS_POPUP` windows with `WS_EX_NOACTIVATE` and `WS_EX_TOOLWINDOW` that answer `WM_MOUSEACTIVATE`
  with `MA_NOACTIVATE` and are shown with `SW_SHOWNA` after their first frame; placement uses the monitor that holds
  the anchor's centre, and a DPI change places them again from the request (`Win32Window.Popup.cs`).
- **Custom title bars** keep `WS_CAPTION`; `WM_NCCALCSIZE` gives the client area the whole window but the side and
  bottom borders, and `WM_NCHITTEST` answers from `HitTestFrame` (`HTCAPTION`, `HTMINBUTTON`, `HTMAXBUTTON` for snap
  layouts, `HTCLOSE`). Non-client moves and presses over the drag area and buttons are reported to the core as pointer
  events for their hover and pressed looks (`Win32Window.Features.cs`).
- **Appearance.** Read from the registry and system parameters and re-read on the broadcasts every top-level window
  receives (`WM_SETTINGCHANGE`, `WM_SYSCOLORCHANGE`, `WM_THEMECHANGED`, `WM_DWMCOLORIZATIONCOLORCHANGED`); the platform
  reports an actual change once however many windows received it (`Win32Appearance.cs`). The scroll-bar setting is
  read and watched with a registry watcher (`RegistryWatcher.cs`) only once a scroll bar asks (`IPlatformScrollBarWatch`).
- **DirectWrite** (`Typography/DirectWriteTextSystem.cs`): see [text.md](text.md).
- **Tests that need a real window** call `InteractiveSession.Require()` (`tests/Fuju.Windows.Tests/Support/Session.cs`)
  and fail in session 0, where a Direct3D device works but no swap chain can be created; everything else, including
  the renderer's tests on WARP, runs in session 0.

## Linux platform bindings

`Fuju.Linux` (`src/Fuju.Linux/`) holds the Wayland and X11 window and input layers, the wgpu renderer
(`Fuju.Wgpu.WgpuRenderer`, see [graphics.md](graphics.md)), the text system (`LinuxTextSystem`, see [text.md](text.md)),
a D-Bus client, the desktop portal's appearance and file pickers, notifications, tray icons, IBus, drag and drop,
settings (`LinuxPlatform.Settings.cs`), opening URIs (`LinuxPlatform.UriLauncher.cs`), the files the application is
asked to open (`LinuxPlatform.OpenRequests.cs`) and AT-SPI. The wgpu renderer and the HarfRust text system are
compiled from `src/Shared/`, which `Fuju.Android` compiles too; `Fuju.Web` compiles the text system from there as well. Its public types are `LinuxPlatform`, `LinuxBackend`,
`LinuxTextSystem` and `Fuju.Wgpu.WgpuRenderer`; everything else is internal. `LinuxWindow` (`Platform/LinuxWindow*.cs`)
is what both backends share; the XML remarks of `LinuxPlatform.cs`, the `Wayland/` and `X11/` window and display files
are the detailed specification. Linux implements the same contract members as macOS and Windows, within the limits of
Wayland and X11 (the table under "Windows and window features").

- **The window system is chosen when the platform is created** (`LinuxPlatform.Connect`): Wayland when
  `WAYLAND_DISPLAY` or `WAYLAND_SOCKET` is set and the compositor accepts the connection, else X11 through `DISPLAY`.
  `FUJU_LINUX_BACKEND=wayland` or `x11` forces one (any other value throws). When neither connects, the constructor
  throws `NotSupportedException` with the reason for each. `LinuxPlatform.Backend` tells which was chosen. One
  executable serves both.
- **Text** (`Typography/LinuxTextSystem.cs`, public, created by the platform on first use): fonts through fontconfig;
  the interface font is the desktop's (GNOME's or KDE's setting) where fontconfig has it, else fontconfig's
  `sans-serif`; shaping with HarfRust after splitting runs by script, with fallback per
  cluster from fontconfig's sorted lists and the whole paragraph as context; outlines from Skrifa into the core's
  exact-area rasteriser, with no hinting, positions of a quarter pixel on both axes and Windows' gamma correction for black
  text (`src/Shared/Typography/GlyphRendering.cs`); synthetic bold and oblique only where no real face exists. Font
  files are memory-mapped. Colour glyphs (COLR versions 0 and 1, CBDT and sbix bitmap strikes) are painted by
  `ColorGlyphPainter` through HarfRust's paint callbacks into `ColorGlyphAtlas`; a glyph that only an `SVG ` table
  colours is drawn from its outline. When the text system starts it sets `Fuju.Imaging.SvgFontFamilies.SansSerif` to
  the interface font's family, so that resvg finds a font for SVG `<text>` that names `sans-serif` or no family. See
  [text.md](text.md) for the contract.
- **Library loading.** Only glibc (`libc`) and the native library (`fuju_native`) are bound directly
  (`build/Fuju.Linux.targets`). Every system library beyond them (`libwayland-client.so.0`, `libwayland-cursor.so.0`,
  `libxkbcommon.so.0`, `libxkbcommon-x11.so.0`, `libX11.so.6`, `libX11-xcb.so.1`, `libxcb.so.1` and its `xkb`,
  `xinput`, `present` and `sync` extensions, `libXcursor.so.1`, and fontconfig's `libfontconfig.so.1`) is opened with
  `dlopen` when first needed and called through function pointers (`Interop/SharedLibrary.cs`, `Interop/Libraries.cs`,
  `Typography/Interop/Fontconfig.cs`), so a machine without X11's libraries still runs on Wayland and the other way
  round. A lazily bound import would do the same but bring the runtime's library resolution into every executable (the
  remarks of `Libraries.cs`).
  There is no libdbus: D-Bus is Fuju's own client.
- **glibc.** A published executable binds the symbol versions of the glibc it was linked against, so it needs the
  glibc of the machine it was published on, or later.
- **Wayland protocols.** `tools/linux/wayland/generate.cs` (`dotnet run --file tools/linux/wayland/generate.cs`) reads
  the protocol XML pinned with checksums under `tools/linux/wayland/protocols/` (`wayland.xml` 1.26.0; xdg-shell,
  xdg-decoration, viewporter, fractional-scale, cursor-shape, text-input-v3, xdg-foreign v2, xdg-activation and
  ext-background-effect from wayland-protocols 1.50) and writes `Wayland/Protocols/Protocols.g.cs`, which is checked in. Requests go through
  `wl_proxy_marshal_array_flags`, and one dispatcher (`wl_proxy_add_dispatcher`) serves the events of every proxy. The
  core interfaces' tables (`wl_*_interface`) come from the system's libwayland-client; the extensions' tables are
  built in C# at start-up, and `ProtocolTableTests` compares them message by message with wayland-scanner's output.
- **The version rule.** Because the core tables come from the system's libwayland, each global is bound at the lowest
  of the compositor's version, libwayland-client's (for core interfaces) and the highest version the code handles
  (`WaylandDisplay.Bind`), and every request added in a later version than the one a global was first bound at is
  sent only after checking the bound version. Anything new must follow this, or it fails on an older libwayland
  (Ubuntu 24.04 has 1.22). Globals only some applications use (the background effect manager, the xdg-foreign exporter,
  xdg-activation) are bound on first use.
- **Event loop and pacing** (`Platform/EventLoop.cs`, `Platform/PresentModes.cs`). One `poll` loop on the UI thread;
  `Post` writes an eventfd; timers (key repeat, clipboard time-outs, delayed frames) are timerfds; the session bus
  connection is watched by the same loop. `RequestFrame` is answered when the window system says the window may draw:
  a Wayland frame callback, or on X11 a Present-extension completion. Both present with mailbox. On X11 the swap chain
  does not pace by itself on a software device (FIFO alone ran at thousands of frames per second on Xvfb,
  `X11Window.cs`), so Present notifications do.
- **Scale.** Wayland: `wp_fractional_scale_v1` with `wp_viewporter` where offered, else the integer
  `preferred_buffer_scale`. A window starts at scale 1 and reports the output's scale through `OnResize` right after
  its first frame, because some compositors (sway, Mutter) say only after the window is mapped. X11: `Xft/DPI` from
  XSETTINGS, else `Xft.dpi` from the resource database, else 96, both followed live; RandR is not used.
- **Input.** Keyboards through libxkbcommon (on X11 through xkbcommon-x11 and the XKB extension): physical keys from
  the Linux key code (`Xkb/KeyTables.cs`), logical keys and shortcut characters from the keymap, dead keys and Compose
  from the locale's compose table (as compositions). Pointer, wheel and touchpad on Wayland from `wl_pointer`, one
  `ScrollEvent` per pointer frame; on X11 from XInput 2.2 (required). X11 has no gesture phases of its own: a
  touchpad (a device with XInput 2.4's gesture class, a dependent touch class, or libinput's or synaptics' device
  properties) begins a gesture with its first scroll valuator motion and ends it with the motion libinput sends when
  the fingers lift, whose valuators are set and have not moved, as GDK and Firefox read it; the pointer leaving the
  window cancels it. Touch is implemented on both (`wl_touch`, XInput 2 touch) but tested on neither, for want of a
  virtual touch device. X11 never cancels a touch, so the display cancels those of a window that is withdrawn or
  destroyed itself, and passes on no update of a touch it did not see begin.
- **Input methods.** Wayland: text-input-v3, the compositor routes keys to its input method. X11: IBus over Fuju's
  D-Bus client (`X11/X11InputMethod.cs`), which also reaches Fcitx 5 through its IBus front end and goes through
  `org.freedesktop.portal.IBus` inside Flatpak. Nothing starts until text input first becomes active; one input context
  follows the focus; each unhandled press waits at most 500 ms for the input method's answer, so keys keep their order;
  a password field is treated as not taking text. Both tell the input method the text around the caret (at most 4000
  bytes of UTF-8 around the selection, without the composition; `InputMethods/SurroundingText.cs`) whenever it changes,
  Wayland with its change's cause, IBus also when the engine asks; a deletion around the caret (bytes on Wayland,
  characters on IBus) ends the composition and replaces the range. IBus's preedit attributes give the composition's
  clauses (`IBusText.cs`); Wayland's text-input-v3 has none.
- **Clipboard**: Wayland's data device; X11's `CLIPBOARD` selection with INCR transfers in both directions and a 3 s
  time-out; no hand-off to a clipboard manager. Text is read, and a format by its offered type (Wayland) or by its target
  once `TARGETS` lists it (X11, since some owners answer every target with their data), decoded as UTF-8 or as UTF-16
  by its byte order mark (Firefox writes `text/html` that way); reads queue behind each other. Text is offered as `text/plain;charset=utf-8`,
  `UTF8_STRING`, `text/plain`, `TEXT` and `STRING`, and a content's other formats beside it under their MIME types
  (Wayland's offered types, X11 targets whose atoms are named by them), as UTF-8. An image is offered as `image/png` and
  pasted from the first of `image/png`, `image/x-png`, `image/webp`, `image/jpeg`, `image/jpg` and `image/gif` the
  selection offers: PNG as it is, others decoded by `NativeImageDecoder` and encoded as PNG. Files (`Platform/ClipboardFiles.cs`) are offered as
  `text/uri-list`, `x-special/gnome-copied-files` (the GNOME family's, whose first line is `copy` or `cut`) and
  `application/x-kde-cutselection` (KDE's `1` for cut), and pasted from the first of the first two, after the document portal's key (see "Files between sandboxes"). **Cursors**: Wayland's cursor-shape-v1 by name, else the
  cursor theme through libwayland-cursor (`XCURSOR_THEME`, `XCURSOR_SIZE`); X11 through libXcursor, else the core
  cursor font.
- **Windows and title bars.** Wayland: server-side decorations through xdg-decoration where offered; otherwise the
  platform draws a minimal frame of its own on a synchronised `wl_shm` subsurface (`Wayland/ClientDecorations.cs`),
  with the title and minimise, maximise and close buttons; its visual design is provisional. A custom title bar asks for client-side decorations
  and keeps only the frame's invisible resize margin; a press on the drag area starts `xdg_toplevel.move`. X11 leaves
  decorations to the window manager, implements `WM_DELETE_WINDOW`, `_NET_WM_PING` and `_NET_WM_SYNC_REQUEST` with an
  XSync counter, asks for no decorations with `_MOTIF_WM_HINTS` for a custom title bar and moves or resizes through
  `_NET_WM_MOVERESIZE`. What xdg-shell cannot do is listed in `WaylandWindow.Features.cs`.
- **Transparency.** A transparent backdrop or a blur gives a premultiplied surface: on Wayland where the GPU's surface
  offers it, on X11 with the screen's 32-bit ARGB visual chosen when the window is created (without a compositing
  manager the transparent parts show black).
- **Popups.** Wayland: `xdg_popup`s placed by the compositor from an `xdg_positioner` (`Wayland/WaylandWindow.Popup.cs`),
  reactive and repositioned from `xdg_wm_base` version 3; on version 1 or 2 (sway 1.9) a popup stays where it opened.
  A light-dismissed popup (`PopupRequest.LightDismiss`) grabs (`xdg_popup.grab`, naming the seat's latest press) where
  xdg-shell and the compositor allow it (`WaylandSeat.CanGrabOn`), so that the compositor dismisses it with
  `popup_done` on a press on another client, a panel or the desktop; a tooltip never grabs, and a compositor that moves
  the keyboard focus into a grabbing popup is reported as focus on the popup's root window. X11: override-redirect
  windows of type `_NET_WM_WINDOW_TYPE_POPUP_MENU`, transient for the owner, with the ARGB visual, placed by
  `PopupPositioner` against `_NET_WORKAREA` (`X11/X11Window.Popup.cs`); a light-dismissed popup grabs the master pointer
  through XInput 2 with owner events, so that presses elsewhere close it (`X11/X11Display.PopupGrab.cs`). Tests:
  `WaylandPopupTests`, `PopupGrabTests`, `X11FeatureTests`.
- **Materials.** See "Materials and backdrops": `Wayland/WaylandDisplay.Materials.cs`, `X11/X11Display.Materials.cs`.
  The Wayland protocol is implemented by KWin 6.7, Mutter 51, Hyprland 0.56, niri 26.04 and cosmic-comp epoch 1.3
  (the remarks of `WaylandDisplay.Materials.cs`), and not by sway 1.12, weston or labwc; on
  X11 only KWin's blur is read.
- **D-Bus** (`DBus/DBusConnection.cs`, `DBusWire.cs`, `DBusObject.cs`): one session-bus connection per platform,
  shared by the appearance, the accessibility status, notifications and the tray's watch (`LinuxPlatform.SessionBus.cs`),
  opened on first use; SASL EXTERNAL, `Hello`, method calls with a reply or a time-out, errors, match rules and
  signals; objects served at paths (`DBusObject`: dispatch by path and interface, `Properties` `Get` and `GetAll`,
  `Introspectable`, `Peer`, the standard error replies, nothing sent to a call that asks for no reply), which only a
  program with tray icons keeps; and, for test services, owned names, served calls and emitted signals. Sending never
  waits: what the socket does not take is kept and written when it is writable again. Little-endian messages only. File
  descriptors are sent, on a connection that asked for it (`NEGOTIATE_UNIX_FD`), and not received. The file pickers, opening URIs and file transfers use a portal connection of their own (`LinuxPlatform.DesktopPortal.cs`), IBus its
  own bus, and each tray icon with an image its own session-bus connection.
- **Tray icons** (`Tray/`, `LinuxPlatform.TrayIcons.cs`): a StatusNotifierItem per icon with its menu through
  `com.canonical.dbusmenu`, registered with `org.kde.StatusNotifierWatcher` by path under the icon's own unique name
  (no well-known name, which Flatpak refuses by default). `StatusNotifierWatch` follows the watcher's owner and its
  host: `IsSupported` is a watcher with a host now, an icon is shown while it is registered with the current watcher
  and a host is registered, and a loss the session caused takes effect only after a grace of ten seconds, so that a
  panel that restarts does not end an application kept running by its icon. Menu state is read on every property read
  and again on `AboutToShow`/`AboutToShowGroup`, which sends what changed in `ItemsPropertiesUpdated`. The remarks of
  `StatusNotifierItem`, `DBusMenu` and `StatusNotifierWatch` are the specification; tested against a stand-in watcher
  and host only.
- **File pickers** through `org.freedesktop.portal.FileChooser` (`Portal/DesktopPortal.cs`, `Portal/PortalFileDialog.cs`):
  each request is subscribed before the call, from the predictable request path; the parent window is `x11:<XID>` or
  an xdg-foreign v2 handle (`Wayland/WaylandWindow.FileDialogs.cs`). Without a session bus, a portal or a FileChooser,
  `SupportsFilePicker` is false and the core shows nothing.
- **Drag and drop**: the Wayland data device (`Wayland/WaylandDragDrop.cs`, created by the first drop target or drag;
  it shares the data device with the clipboard) and XDND version 5 (`X11/X11DragDrop.cs`, which runs the source's drag
  loop itself and draws the image in an override-redirect window). Formats travel as MIME types
  (`Platform/DragFormats.cs`); drags of this process carry a private type named after the process.
- **Files between sandboxes** (`Portal/FileTransfer.cs`): drags and the clipboard also give files as a key of the
  document portal's `org.freedesktop.portal.FileTransfer`, under `application/vnd.portal.filetransfer` before
  `text/uri-list`, and read that type (or GTK's older `application/vnd.portal.files`) first, falling back to the URIs
  when the portal does not give the files. The type is offered only while the portal is running, asked of the bus when
  a drag starts or files are copied; a sandbox starts it. A transfer is started for each request of the key, so X11's
  `SelectionNotify` and Wayland's write to the pipe follow the portal's answer.
- **Appearance** (`Platform/DesktopAppearance.cs`): the XDG desktop portal's `org.freedesktop.portal.Settings`; see "The
  system appearance and its settings".
- **Accessibility**: see "Accessibility adapters".
- **X11 connection.** Xlib opens the display and XCB does everything else, because wgpu's GL back end aborts the
  process when given a pure XCB connection.
- **Packaging**: a tree in the layout of an installation prefix (the executable, a desktop entry, AppStream metainfo
  and icons at every size), a tarball of it, and a Flatpak manifest that installs it
  (`build/Fuju.Linux.Packaging.targets`; see [delivery.md](delivery.md)).

### Tests

- `tests/Fuju.Linux.Tests` starts its own headless sway, weston (for client-side decorations; also nested in sway, so
  that sway's virtual input reaches it) and Xvfb (`Windowing/DisplayServers.cs`) and drives them with small C clients
  built at test time from pinned protocol XML (virtual pointer, virtual keyboard, input-method-v2, and drag-and-drop
  peers for Wayland and XDND; `Windowing/Injector`), with xdotool and xclip on X11. Stand-ins replace IBus, the desktop
  portal (FileChooser and OpenURI), the document portal's file transfers, the accessibility bus, the notification service and the StatusNotifierWatcher on
  private buses (`IBusStandIn.cs`, `PortalStandIn.cs`, `DocumentsStandIn.cs`, `AccessibilityStandIn.cs`, `NotificationStandIn.cs`,
  `StatusNotifierStandIn.cs`). `EndToEnd` runs applications through `App.Run`: drag and drop on both backends, and a
  window brought back by its notification or kept running by its tray icon on sway.

## The native library

`native/` builds one library per target (static; a shared `libfuju_native.so` for Android) that holds every native
dependency written in Rust (wgpu-native,
HarfRust with Skrifa, AccessKit, resvg and image decoders, per platform), each exporting its own C API unchanged, with
no framework logic in it. `native/README.md` documents the components per platform, the pinned sources and patches,
the build profile and the web link. An executable consumes it
through `native/build/Fuju.Native.targets` (in the repository through `src/Fuju/build/Fuju.targets`; outside it from
the `Fuju.Native.<rid>` package) and binds with `[LibraryImport("fuju_native")]`; the linker keeps only the functions a
program calls.

What binds it:

| Binding | Where | Platforms |
|---|---|---|
| resvg (SVG) | `src/Fuju/Imaging/Svg/Resvg.cs` (core) | all, when an application draws SVG |
| AccessKit's tree updates and action requests | `src/Fuju/Accessibility/AccessKit/AccessKitNative.cs` (core) | all but the web, while accessibility is on |
| AccessKit's platform adapter | `MacAccessibility.cs`, `Win32Accessibility.cs`, `LinuxAccessibility.cs`, `iOSAccessibility.cs`, `AndroidAccessibility.cs` | macOS, Windows, Linux, iOS, Android |
| JPEG, WebP, GIF decoders | `src/Fuju/Imaging/NativeImageDecoder.cs` (core) | Linux (macOS and iOS use ImageIO, Windows WIC, Android `ImageDecoder`, the web the browser's) |
| HarfRust and Skrifa | `src/Shared/Typography/Interop/HarfRust.cs` | Linux, Android, the web (on macOS, iOS and Windows only inside resvg, for SVG text) |
| wgpu-native | `src/Shared/Wgpu/Interop/WebGpu.cs` | Linux, Android |

Because accessibility is on by default, every application on every platform links the library, which must therefore
have been built for the target (`sh native/build.sh <target>`); `Fuju.targets` sets `FujuNativeRequired` wherever
`FujuAccessibility` is true, Linux, Android and the web require it always, and the build stops with that instruction
otherwise. Under the JIT the archive is linked
into `libfuju_native.dylib`, `fuju_native.dll` or `libfuju_native.so` next to the program. On Linux AccessKit's AT-SPI
adapter (zbus and its async runtime) is linked into every application even though
it is created only when an assistive technology is on.
