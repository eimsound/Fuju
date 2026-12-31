# Windows, popups and materials

This page covers the windows of an application: the main window and how it is described, more windows, closing
and quitting, windows on a second platform, custom title bars, popups, and the translucent materials each system draws behind windows and
popups. Read [Getting started](getting-started.md) and [State and structure](state.md) first: windows and popups
open and close with state, the same way `Show` creates and destroys a subtree.

Every type on this page is in the `Fuju` namespace, the window options' enumerations and materials (`WindowState`,
`TitleBarStyle`, `FrameHit`, `Backdrop` and its per-system parts) included; `Fuju.Platform` holds what platforms
implement, which an application rarely names.

## The application and its main window

An application is a class derived from `App`. It describes the window it opens at start in `MainWindow()`, and
Fuju builds that window's content once, when the window opens. The class marked `[Main]` (see
[Getting started](getting-started.md)) is the one the generated entry point runs.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/MainWindow.cs#app -->
```csharp
public sealed class NotesApp : App
{
    protected override Window MainWindow() => new("Notes", new Size(900, 600), () => new Editor())
    {
        MinSize = new Size(480, 320),
        PlacementKey = "main",
    };
}
```
<!-- endsnippet -->

A `Window` is a description, not an open window: a title, an initial content size in logical pixels (640 by 480
when none is given), a function that creates the root node, and optional settings in an object initialiser. Fuju
calls the content function each time the window opens. The `App` base class also has `Window(title, content)` and
`Window(title, size, content)` helpers that create the same object.

## What a window description can say

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/MainWindow.cs#description -->
```csharp
new Window("Palette", new Size(240, 400), () => new Editor())
{
    Position = new Point(40, 40),
    AlwaysOnTop = true,
    ShowInactive = true,
    MaxSize = new Size(320, 0), // No limit on the height.
    Background = Color.Rgb(0x20, 0x20, 0x20),
    Direction = LayoutDirection.RightToLeft,
};
```
<!-- endsnippet -->

| Property | What it does | Default |
|---|---|---|
| `Background` | The colour the window is cleared to behind its content. | The theme's `SolidBackgroundFillColorBase`, which follows light and dark. |
| `Direction` | The layout direction the window starts with; see [Layout](layout.md). | Left to right. |
| `ShowInactive` | Opens the window without taking the keyboard focus. | Off: a window the user has just opened is the one they type into. |
| `MinSize`, `MaxSize` | The content sizes the user may resize to. Zero in a direction means no limit. | No limits. |
| `Position` | Where the content's top-left corner opens, in logical pixels from the top-left of the primary screen's work area. A position off every screen is moved onto the nearest one. | Centred. |
| `State` | Opens the window normal, maximised, minimised or full screen (`WindowState`). | `Normal`. |
| `AlwaysOnTop` | Keeps the window above windows that are not. | Off. |
| `PlacementKey` | A name under which the window's position, size and state are remembered across runs. A remembered placement wins over `Size`, `Position` and `State`, except that a window remembered minimised opens normally. | Nothing remembered. |
| `TitleBar` | Who draws the title bar; see [Custom title bars](#custom-title-bars). | The system. |
| `Backdrop` | What shows behind the content; see [Materials](#materials). | The solid background colour. |
| `WindowButtonsOffset` | With a custom title bar, moves macOS's traffic lights from where the system puts them: `X` inward from their edge, `Y` downward, in logical pixels. See [Custom title bars](#custom-title-bars). On every other system the setting does nothing. | Where the system puts them. |
| `Hidden` | Opens the window hidden: it is open, its content is built and its code runs, but it is not on the screen until `AppWindow.Show()` or `Activate()`. See [Hiding, showing and bringing a window forward](#hiding-showing-and-bringing-a-window-forward). | Shown. |
| `HidesOnClose` | The user's request to close the window hides it instead; quitting still closes it. See [Closing as a conversation](#closing-as-a-conversation). | Off: the window closes. |
| `Control` | The window's `AppWindow`, created in application state before the window opens; see the next section. | One is created when first asked for. |
| `CanClose`, `CanCloseAsync` | Asked before the window closes at the user's, the application's or the system's request; `false` keeps it open. The asynchronous form can await a dialog. See [Closing as a conversation](#closing-as-a-conversation). | The window closes. |

An application pays only for the settings it uses: each setting adds its request to the window's options only when
it is set, and the code that applies it on each system is left out of applications that never set it.

Where the settings are kept and how they are applied differs per system:

| | Windows | macOS | Linux |
|---|---|---|---|
| Remembered placement | A `REG_BINARY` value named `<key>` under `HKCU\Software\<id>\Placements`, written when the window closes. A window remembered full screen opens full screen. | AppKit's frame autosave (`NSWindow Frame <key>` in the application's user defaults), with the state beside it as `Fuju Window State <key>`. | A one-line file, `$XDG_STATE_HOME/<id>/placements/<key>` (`~/.local/state` when `XDG_STATE_HOME` is not set), written when the window closes. On X11 the position, size and state; on Wayland only the size and state, because the compositor places windows. |
| Maximised | `ShowWindow` maximise. | AppKit's zoomed state. | `xdg_toplevel.set_maximized` on Wayland; `_NET_WM_STATE` on X11. |
| Full screen | The frame is taken away and the window covers its monitor. | A full-screen space of its own. | `xdg_toplevel.set_fullscreen` on Wayland, on the screen the compositor chooses; `_NET_WM_STATE_FULLSCREEN` on X11. |
| Always on top | `HWND_TOPMOST`, set when the window is created. | The floating window level. | `_NET_WM_STATE_ABOVE` on X11. Not possible on Wayland: ignored. |
| `ShowInactive` | Applied. | Applied: the window is ordered to the front without becoming key or activating the application. | Applied on X11; on Wayland the compositor decides. |

`<id>` is the application's identifier, which also names its settings: see [Settings](desktop-integration.md#settings)
for what it is, and for a program run during development.

Wayland does not let an application place its windows or learn where they are, or keep one above others. There,
`Position` and `AlwaysOnTop` are ignored, `AppWindow.Position` stays at the origin, and minimising is only a
request: the compositor may ignore it (sway does), the application is not told whether it did, and it cannot restore
the window. On X11 every setting except the position, size and title is a request to the window manager, so without
one it has no effect.

Some Wayland compositors (GNOME's Mutter, Weston) do not draw title bars. There Fuju draws a plain frame of its own
around a window with the system title bar: a flat title bar in the base shade of the light or dark theme (muted while
the window is inactive) with the window's title and three plain minimise, maximise and close buttons, and an
invisible margin to resize from. A window with a custom title bar gets only the margin.

## Reaching the window: AppWindow

`AppWindow` is an open window as application code sees it. There is one per window, and code reaches it in one of
three ways:

- `AppWindow.Current` from any code Fuju runs for a window: a component's `Build`, a binding, an effect, every
  event handler (a click, a key, a shortcut, a menu item, an accessibility action, a context request, a scroll), and
  an `await` continuation in any of them. Outside every window's code it throws, saying so; code that runs in both
  places asks `AppWindow.TryGetCurrent(out AppWindow? window)`, which answers `false` there.
- `AppWindow.Of(node)` for a mounted node, and `AppWindow.Of(scope)` for code that holds only a scope. A node that is
  not mounted yet (one created in `Build`, before `Build` returns) has no window: use `AppWindow.Current` there.
- The `Window` property of a key, scroll, context-menu or drop event.

In a popup's content, all three give the window that opened the popup.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/ReachingTheWindow.cs#current -->
```csharp
public sealed partial class Toolbar : Component
{
    protected override Node Build()
    {
        AppWindow window = AppWindow.Current; // In Build: the window this component is mounted in.
        return Row(
            Button("Mirror", () => window.Direction = window.Direction == LayoutDirection.RightToLeft
                ? LayoutDirection.LeftToRight : LayoutDirection.RightToLeft),
            Button("Saved", () => AppWindow.Current.Announce("Saved")), // In a handler: the window of the click.
            Text(() => window.Theme.Variant == ThemeVariant.Dark ? "Dark" : "Light").TestId("theme"),
            Button("Close", () => window.Close())
        ).Gap(8);
    }
}
```
<!-- endsnippet -->

| Member | What it is |
|---|---|
| `State`, `Size`, `Position`, `MinSize`, `MaxSize`, `Title`, `IsAlwaysOnTop` | The window's placement and title as tracked state; see below. |
| `IsVisible`, `Show()`, `Hide()`, `Activate()` | Whether the window is on the screen (tracked); hiding it and showing it again, and bringing it to the front with the keyboard focus. See [Hiding, showing and bringing a window forward](#hiding-showing-and-bringing-a-window-forward). |
| `Close()` | Closes the window as its close button would: asks `CanClose` or `CanCloseAsync` first. The task says whether it closed. |
| `Clipboard` | The system clipboard; see [Desktop integration](desktop-integration.md#the-clipboard). |
| `Announce(message)`, `ReadAccessibility()` | Tells a screen reader something; reads the semantic tree ([Accessibility](accessibility.md)). |
| `Direction` | The whole window's layout direction; tracked, and setting it lays the window out mirrored. |
| `Theme` | The window's theme now; tracked, so `.Height(() => AppWindow.Current.Theme.Get(MyTokens.RowHeight))` follows light, dark and high contrast. A subtree under `.Theme(...)` uses another. |
| `Backdrop` | What shows behind the content ([Materials](#materials)); tracked, and setting it changes the material while the window is open. |
| `TitleBar`, `TitleBarInsets`, `SystemDrawsWindowButtons`, `WindowButtonsOffset` | Who draws the title bar, what the system's own buttons occupy, and how far they are moved; see [Custom title bars](#custom-title-bars). |
| `FocusedNode`, `IsFocused`, `MoveFocus()` | Focus in the window. Not tracked. |
| `NativeHandle`, `Native`, `GivePressToSystem()` | The window system's own objects behind the window, and handing it the press in progress; see [Calling the window system](#calling-the-window-system). Not tracked. |

Every handler runs in the scope of the code that built its node, so a synchronous click handler can show a
`ContentDialog` or a file picker, start a `Resource` that belongs to the component, or `await` and resume in it,
just as an asynchronous one does.

An application pays only for what it reaches: the `AppWindow` is created the first time it is asked for, and each
member's code is kept only where it is called.

### Following and changing a window

The `AppWindow` holds a window's state, size, position, size limits, title and always-on-top setting as tracked
state. A binding that reads one of its properties re-runs when the window changes (the user maximises it, resizes
it, moves it), and writing a property changes the window. It has `Maximize()`, `Minimize()`, `Restore()` and
`ToggleFullScreen()` for the common changes. The title has one source: the description's is what the window opens
with, and `AppWindow.Title` is the title from then on.

To keep an `AppWindow` in application state before its window opens, create one and give it to the window:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/WindowState.cs#control -->
```csharp
public sealed partial class Viewer : Component
{
    public AppWindow Frame { get; } = new();

    protected override Node Build() =>
        Column(
            Text(() => Frame.State == WindowState.Maximized ? "Maximised" : $"{Frame.Size.Width} wide").TestId("state"),
            Button("Maximise", Frame.Maximize),
            Button("Full screen", Frame.ToggleFullScreen)
        ).Gap(8);
}
```
<!-- endsnippet -->

Give it to the window with `Control`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/WindowState.cs#control-window -->
```csharp
var viewer = new Viewer();
var window = new Window("Viewer", new Size(800, 600), () => viewer) { Control = viewer.Frame };
```
<!-- endsnippet -->

Values written to an `AppWindow` before its window opens are what the window opens with, instead of the
description's. One belongs to one open window at a time. A value a system cannot apply is kept and has no effect.

### One part of the window in full screen

`ToggleFullScreen()` makes the whole window full screen, its toolbars included. To give the screen to one part of it, a
picture, a canvas, a chart or a presentation, put that part in a `FullScreenArea`. It takes the state that says whether
the content fills the screen and an action that writes it, as a check box does:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/FullScreen.cs#area -->
```csharp
public sealed partial class PictureViewer : Component
{
    [State] public partial bool FullScreen { get; set; }

    [State] public partial int Page { get; set; } = 1;

    protected override Node Build() =>
        Column(
            Text("Holiday pictures"),
            FullScreenArea(() => FullScreen, v => FullScreen = v,
                Column(
                    Text(() => $"Picture {Page}").Grow(),
                    Row(
                        Button("Next", () => Page++),
                        Button(() => FullScreen ? "Leave full screen" : "Full screen", () => FullScreen = !FullScreen)
                    ).Gap(8)
                ).Padding(() => FullScreen ? AppWindow.Current.SafeAreaInsets : default)
            ).Grow()
        ).Gap(8);
}
```
<!-- endsnippet -->

- **The content is moved, not built again.** Its state, bindings, scrolling, focus, animations and native views go on, in
  both directions. It inherits the same theme, text settings, language, direction and provided values in full screen as
  in its place, and the place keeps its size meanwhile.
- **It gets the whole window**, edge to edge, over the theme's window background. Keep controls clear of a notch or a
  rounded corner with `SafeAreaInsets`, as the example does.
- **What is behind is out of reach** of the pointer, of `Tab` and of screen readers. Focus outside the content is given
  up, and comes back at the end. Dialogs, menus, tooltips and toasts still show above the content.
- **Ways out.** `Esc`, unless the content, a menu or a dialog takes it; the system's own (the green button on macOS, a
  browser's `Esc`, Android's back gesture); and the state. For the first two the area calls the action with `false`. A
  touch screen has no `Esc` and iOS no way out of its own, so always put a button in the content.
- **The window's state** is set to full screen and goes back to what it was, normal or maximised. A window that was full
  screen before stays so.
- **Where the window cannot be full screen**, the content fills the window all the same: a browser allows full screen
  only in answer to a click or a key press, and an iPhone's not at all. `AppWindow.State` says which it is.
- **An area that leaves the tree** while it is full screen takes its content with it, restores the window and calls the
  action with `false`. An area inside another, or a second one, goes above the first. In a popup an area does nothing.

A component that places a native view over its part of the window, which nothing Fuju paints can cover, hides the view
while `FullScreenAreaNode.Covers(node)` is true: the node is behind an area in full screen.

## More windows

A second window exists while state says so. `ShowWindow(when, window, closed)` is a node that takes no space and
paints nothing; while its condition holds, the window it describes is open, with its own tree, focus and theme.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/MoreWindows.cs#second-window -->
```csharp
public sealed partial class Workspace : Component
{
    [State] public partial bool SettingsOpen { get; set; }

    protected override Node Build() =>
        Column(
            Button("Settings", () => SettingsOpen = true),
            ShowWindow(() => SettingsOpen,
                new Window("Settings", new Size(480, 360), () => new SettingsPage()),
                closed: () => SettingsOpen = false)
        );
}
```
<!-- endsnippet -->

- The window opens when the condition becomes true and closes, with its tree, when it becomes false.
- It also closes when the `ShowWindow` node leaves the tree, and when the window that declares it closes.
- When the user closes it, it closes at once and `closed` is called, so that the application can update the state
  its condition reads. Until the condition becomes false and true again, the window stays closed.
- Its content is built in a scope nested in the declaring component's, so state and asynchronous work behave as in
  any other subtree ([State and structure](state.md)).

## Hiding, showing and bringing a window forward

A window can leave the screen without closing. `AppWindow.Hide()` hides it: it stays open, with its content, its
state, its size and position and its asynchronous work, and `AppWindow.Show()` puts it back where it was. Nothing is
built again, so a hidden window comes back exactly as it was left. `AppWindow.IsVisible` is tracked like the window's
other values, and `Window.Hidden` opens a window hidden from the start.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/MoreWindows.cs#hide-and-show -->
```csharp
public sealed partial class Inspector : Component
{
    public AppWindow Panel { get; } = new();

    protected override Node Build() =>
        Column(
            ShowWindow(() => true, new Window("Inspector", new Size(240, 400), () => Text("Properties"))
            {
                Control = Panel,
                Hidden = true,       // Open from the start, its content built, but not on the screen.
                HidesOnClose = true, // Its close button puts it away again.
            }),
            Button("Inspector", Panel.Activate), // Shown, restored and in front, with the keyboard focus.
            Button("Put away", Panel.Hide),
            Text(() => Panel.IsVisible ? "Inspector shown" : "Inspector hidden").TestId("inspector")
        ).Gap(8);
}
```
<!-- endsnippet -->

- `Show()` does not take the keyboard focus: the window comes back as the system shows a window without activating it.
  `Activate()` is the call for "bring it to me": it shows a hidden window, restores a minimised one, puts it in front
  and gives it the keyboard focus.
- A hidden window is an open window. The application does not end while it is open, so an application whose only
  window is hidden runs on until it shows the window again, closes it or quits.
- Its popups close when it hides (a light-dismissed one as if the user had dismissed it), and none opens until it
  shows; the windows it declares are windows of their own and stay as they are. Its frames wait until it shows. A
  state set while it is hidden (`Maximize()`, say) is applied when it shows.
- Written before the window opens, `IsVisible = false` (or `Hide()`) is what it opens with, as for the other values.

Each system has its own rule for when an application may put itself in front of the window the user is working in.
`Activate()` asks, and the system decides: it lets the window come forward when the user's last action was with the
application (a click on its tray icon, on its notification, on its Dock icon, in its own windows), and otherwise does
what that system does instead. A refusal is not reported.

| | Windows | macOS | Linux (X11) | Linux (Wayland) |
|---|---|---|---|---|
| Hiding | `ShowWindow(SW_HIDE)`: off the screen, the taskbar and Alt+Tab; its placement and state are kept. | Ordered out: off the screen, the window cycle and the Dock's list of windows. A minimised window leaves the Dock and is minimised again when it shows. | Withdrawn (ICCCM): off the screen and out of the window manager's lists. Its position and state are given back to the window manager when it shows. | Unmapped: off the screen and out of the compositor's lists. Its size and a maximised or full-screen state are kept; where it reappears is the compositor's choice, as for any Wayland window. |
| Showing | In its current state, without activating it. | In front of the application's windows, without making it key or activating the application. | Mapped with `_NET_WM_USER_TIME` 0, which asks the window manager not to focus it. | Mapped again; whether it gets the focus is the compositor's policy. |
| Activating | Restored or shown, then `SetForegroundWindow`. Windows grants the foreground to the process the user just used: a click on its notification-area icon or a choice in that icon's menu, a click on its toast, input in its windows. Otherwise the taskbar button flashes. | Deminiaturised, made key and ordered front, and the application asked to activate. Since macOS 14 the system activates it when the user's last action was with the application; otherwise it stays behind the active application. | `_NET_ACTIVE_WINDOW` with the time of the user's last input to the application, or the time in the startup id a notification's click handed over. A window manager that prevents focus stealing may refuse and mark the window as wanting attention. Without a window manager the window raises itself and takes the focus. | `xdg_activation_v1`: with the token a notification's click handed over, or a token the window asks for with the serial of the user's last input. The compositor decides. A compositor without the protocol (weston) gets no request: the window is shown and nothing more. A client cannot restore a minimised window; an activation the compositor grants does. |
| `Hidden` | Shown the first time in the state (or remembered placement) it opens with. | The same. | The same. | Configured when it opens and mapped by its first frame once it shows. |

On macOS a click on the application's Dock icon while none of its windows is on the screen brings back the window
it hid: the main window if it is hidden, else the window hidden last. With no window open at all it opens the main
window again ([Quitting](#quitting)). While a window shows, or with only minimised windows, AppKit's own handling
applies (it deminiaturises a minimised window).

In tests, the test window records `IsVisible`, `VisibilityRequests` and `Activations`, and activating it restores and
focuses it, as a system that lets the application in front does; `TestPlatform.RequestReopenFromSystem()` is the
Dock's click.

## Closing as a conversation

`CanClose` lets a window refuse to close. It is asked whenever anyone but the application's own tree closes the
window: the user (its close button, Alt+F4, Cmd+W), the application (`AppWindow.Close()`, `App.Quit()`) and the
system (see [Quitting](#quitting)). A window closed by its `ShowWindow` condition or by its parent window closes
without being asked.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/MoreWindows.cs#can-close -->
```csharp
public sealed partial class Document : Component
{
    [State] public partial bool HasChanges { get; set; } = true;

    public Window Describe() => new("Document", () => this)
    {
        CanClose = () => !HasChanges,
    };

    protected override Node Build() => Button("Save", () => HasChanges = false);
}
```
<!-- endsnippet -->

`CanCloseAsync` is the same question as a conversation: it runs in the window's scope, so it can show a dialog and
await the answer, and the window closes if the task's result is `true`. A request that arrives while the question
is up (a second click on the close button, a quit) waits for the same answer instead of asking again. A window has
one or the other.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/ReachingTheWindow.cs#can-close-async -->
```csharp
public sealed partial class Draft : Component
{
    [State] public partial bool HasChanges { get; set; } = true;

    public Window Describe() => new("Draft", () => this)
    {
        CanCloseAsync = async () => !HasChanges || await Dialog.Show(new ContentDialog
        {
            Title = "Discard your changes?",
            PrimaryButtonText = "Discard",
            CloseButtonText = "Cancel",
        }) == ContentDialogResult.Primary,
    };

    protected override Node Build() => Button("Save", () => HasChanges = false);
}
```
<!-- endsnippet -->

### Closing to hidden

`HidesOnClose = true` turns the user's request to close a window (its close button, Alt+F4, Cmd+W, the taskbar's or
the window manager's Close) into `Hide()`: nothing closes, so `CanClose` and `CanCloseAsync` are not asked. The
application's own `AppWindow.Close()`, `App.Quit()` and the system's requests to quit (Cmd+Q on macOS, a log-off on
Windows) still close the window, asking them first. This is how an application that lives in the tray puts its window
away; see [An application that lives in the tray](desktop-integration.md#an-application-that-lives-in-the-tray).
Give a window this only where the user has a way to bring it back: a tray icon, the Dock on macOS, a notification, or
another window of the application.

## Quitting

Every window other than the main one is declared, directly or through other windows, by the main window's tree, so
closing the main window closes all of them. What happens then follows each system's convention:

- **On Windows, Linux and the web** the application ends with its last window, unless a shown tray icon with
  `KeepsApplicationRunning` keeps it running ([Desktop integration](desktop-integration.md#an-application-that-lives-in-the-tray)).
- **On macOS** the application runs on without a window, stays in the Dock, and ends when the user quits it (Cmd+Q,
  Quit in the application menu, the Dock's Quit) or the application calls `App.Current.Quit()`. A click on its Dock
  icon, or opening the application again from the Finder, opens the main window again. An application with nothing
  to do without its window (a utility) overrides `QuitsWithLastWindow` to return `true` and ends with it, as on the
  other systems.

A window that closed is gone: its tree is torn down, after `CanClose` or `CanCloseAsync` agreed. The main window
comes back by opening again from `MainWindow()`, so it starts as its description and the application's own state
say, not as the closed window was left. That keeps closing meaning one thing on every system, and an answer of "yes,
discard the changes" is not undone by the window coming back with them; an application whose window should come back
exactly as it was left hides it instead ([Closing to hidden](#closing-to-hidden)). A hidden window is open: it keeps
the application running on every system.

| Member of `App` | What it is |
|---|---|
| `QuitsWithLastWindow` | Override to return `true` to end with the last window on macOS too. `false` by default. |
| `HasOpenWindows` | Whether a window is open (shown or hidden). Not tracked. |
| `OnLastWindowClosed()` | Called when the last window has closed and the application runs on without one (on macOS by default, elsewhere while a tray icon keeps it running). |
| `OnWindowReopened()` | Called when a window opens while none was open: the main window opened again, in its scope, before it comes to the front. |
| `ShowMainWindow()` | Activates the main window if it is open (shown or hidden), and otherwise opens it again and brings it to the front. What a tray icon's "Show" calls; the Dock's click does the same. |
| `ShowsInDock` | macOS: whether the application is in the Dock; see below. Elsewhere it does nothing and reads `true`. |

### The Dock on macOS

`App.ShowsInDock` takes the application out of the Dock or puts it back, while it runs or, set in the application's
constructor, from the start. It is AppKit's activation policy: in the Dock is the regular policy; out of it the
accessory policy, which an application that lives in the menu bar uses. Out of the Dock the application has no Dock
icon, is not in the application switcher (Cmd+Tab) and shows no menu bar of its own; its windows still show, and
`AppWindow.Activate()` still brings one to the front when the user asks through a tray icon or a notification. The
Dock's click cannot come then: the tray icon and notifications are the ways back. Put back in the Dock, the
application gets its icon again and its menu bar the next time it is in front. Leaving takes effect at once; an
application put back within a second of leaving comes back when the second is over, since the Dock would otherwise
keep its icon after it quits. `ShowsInDock` reads what was asked for meanwhile. On Windows, Linux and the web an
application is shown by its windows, so setting it does nothing and it reads `true`.

The three ways to go on without a window on the screen have one role each:

| | What it is for | macOS | Windows and Linux |
|---|---|---|---|
| Hiding (`Hide()`, `HidesOnClose`) | The window comes back as it was left: content, state, position. | The window stays open; the Dock's click shows it again. | The same; a tray icon or a notification brings it back. |
| The system's lifetime | The application runs on after its window closed, and opens the main window again when asked. | The default: nothing to set. | Not the convention: the application ends with its last window. |
| `TrayIcon.KeepsApplicationRunning` | An application in the tray that runs on after its last window closed. | Changes nothing unless the application overrides `QuitsWithLastWindow`: then a shown icon with it keeps the application running. | Keeps the application running while the icon shows; `ShowMainWindow()` opens the window again. |

`App.Current` is the running application. `App.Current.Quit()` asks every window that has a question
(`CanClose` or `CanCloseAsync`), the most recently opened first and one at a time; if all agree, the windows close
and `App.Run` returns, with the exit code `Quit(exitCode)` was given. If one refuses, nothing closes and the task's
result is `false`. `OnStarted()` is the application's start-up hook: it runs once the platform is ready and the
main window is open, in the main window's scope, so `AppWindow.Current` is the main window there (on a platform
without windows of its own it runs outside every window; see
[An application without windows of its own](#an-application-without-windows-of-its-own)).

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/ReachingTheWindow.cs#quit -->
```csharp
public sealed class DraftApp : App
{
    public static readonly Setting<string> LastFile = AppSettings.String("lastFile");

    protected override Window MainWindow() => new Draft().Describe();

    protected override void OnStarted()
    {
        // The platform is ready and the main window is open; this runs in the main window's scope.
        AppWindow.Current.Title = LastFile.Value.Length > 0 ? LastFile.Value : "Untitled";
    }
}

public sealed partial class QuitButton : Component
{
    protected override Node Build() => Button("Quit", () => App.Current.Quit()); // Asks every window first.
}
```
<!-- endsnippet -->

The system's own requests to quit go through the same questions while a window that asks is open:

| | Windows | macOS | Linux |
|---|---|---|---|
| The user closes a window | Its close button, Alt+F4 and the taskbar's Close ask that window. | Its close button and Cmd+W ask that window. | Its close button (the compositor's or Fuju's frame) asks that window. |
| The last window closes | The application ends (unless a tray icon keeps it). | The application runs on in the Dock; the Dock's click opens the main window again. | The application ends (unless a tray icon keeps it). |
| The user quits the application | Not a gesture on Windows: closing the main window quits. | Cmd+Q, the application menu's Quit and the Dock's Quit ask every window, through `App.Quit`, and end the application, with or without a window. | Not a gesture on Linux: closing the main window quits. |
| The session ends | A log-off, restart or shutdown is first refused, with the reason "Asking whether to save changes" (shown by the system's "these apps are preventing shutdown" screen) while every window is asked; if they agree, the application quits and the system goes on. A forced shutdown is let through. | A log-out or shutdown asks every window. Agreeing quits the application, but the log-out has been cancelled by then and the user starts it again. | Not observed: the session's end closes the application without asking. |

Without a window that asks, quitting is the system's own business, and none of this is in the application.

## Windows on a second platform

An application runs on one platform, the one it was started on. A platform package can show
the same application somewhere else at once, a remote browser for instance, as a second platform whose windows paint
into a sink. The package's code, called from `OnStarted`, opens the main window's description there with
`App.Current.OpenMainWindow(platform)`. Everything still runs on the one UI thread: the second platform hands its work
to it through the main window's `AppWindow.Post`, which keeps working after that window has closed (or, where the
application has no window of its own, through its platform's `Post`).

Each window has its own platform's text, clipboard, appearance and input, and the windows it opens (`OpenWindow`, a
window declared with `ShowWindow`, its popups) stay on that platform. They are the second platform's user's, not the
application's:

- Closing them never ends the application or calls `OnLastWindowClosed`. While only they are open the application
  behaves as if it had no window: `HasOpenWindows` is false, and on Windows and Linux closing the application's last
  window of its own ends it, closing these with it.
- `Quit` does not ask them `CanClose` or `CanCloseAsync`: nobody at the application's machine could answer. Their own
  close button still asks.
- `ShowMainWindow` and a click on the Dock icon never bring one of them forward.
- They close, and their trees are torn down, when the application ends: first `App.Ending` is raised, then these
  windows close, then the application's own, whatever ended it (`Quit`, the last window, Cmd+Q, the end of the
  session). A package reads the event to tell its user that the application has ended rather than that one window
  was closed.

The package may lay text out and decode images with the application's platform's own text system and decoder,
`App.TextSystem` and `App.ImageDecoder`, without naming the system's types; both are there while the application
runs, with a window open or none.

What a window's code asks of the system goes to the window's platform where that platform offers it: a link opened
with `UriLauncher`, a notification shown with `SystemNotification`, a remembered item restored with
`StorageItem.RestoreAsync` (the application's platform is asked too, for a token it issued), and file pickers. Settings,
tray icons and the menu bar are the application's, and stay on its platform.

### An application without windows of its own

A package may also run the application where there is no screen, a server whose windows are all on other platforms
(the pages that connect to it): its platform says it has no windows (`IPlatform.HasWindows` is false), and the
application starts there through `App.Run` as anywhere else, or through the package's own entry point. Then:

- No main window opens. `OnStarted` still runs once, when the platform is ready, but outside every window:
  `AppWindow.Current` throws there, and an `await` resumes on the UI thread until the application ends. A dialog and a
  file picker without an owner throw there, as anywhere outside a window: show them from a window's code. The menu
  bar, tray icons, notifications and links are the platform's, and where it has none their `IsSupported` is false.
  `ShowMainWindow` does nothing, and `HasOpenWindows` stays false.
- The application runs with no window open, and windows on other platforms opening and closing never end it. It ends
  when it quits (`App.Quit`, whose exit code `App.Run` returns, after `App.Ending`) or when the platform's loop ends.
- State outside every window works as with windows: an effect started in `OnStarted` runs again when what it read
  changes, with no window open, as it does on macOS after the last window closed.
- Settings, `App.TextSystem` and `App.ImageDecoder` are the application's platform's; a window on another platform is
  served by its own platform where it offers a service, as above.

## Custom title bars

With `TitleBar = TitleBarStyle.Custom`, the content reaches the top of the window and the application draws the
title bar. The application marks which parts of its content are the title bar's drag area and which are the
window buttons; the system keeps its own behaviour for them.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/TitleBar.cs#custom-title-bar -->
```csharp
new Window("Browser", new Size(900, 600), () =>
    Column(
        Row(
            Text("Browser").Grow().WindowDrag().TestId("caption"),
            Text("—").Padding(8).WindowButton(FrameHit.MinimizeButton),
            Text("□").Padding(8).WindowButton(FrameHit.MaximizeButton),
            Text("✕").Padding(8).WindowButton(FrameHit.CloseButton)
        ).Height(32),
        Text("Page").Grow()
    ))
{
    TitleBar = TitleBarStyle.Custom,
};
```
<!-- endsnippet -->

- `.WindowDrag()` marks the drag area. Pressing it moves the window; double-clicking it maximises or restores the
  window, as the user's system settings say; a secondary click opens the system's window menu, and the system's
  snapping works there. A clickable node or a text field inside the drag area stays ordinary content.
- `.WindowButton(FrameHit.MinimizeButton | MaximizeButton | CloseButton)` gives a node the system's button
  behaviour. The node draws the button, and still receives pointer moves for its hover look.
- Resizing from the window's edges stays the system's.

| | Windows | macOS | Linux |
|---|---|---|---|
| Drag area | Moving, double-click maximise, Aero Snap, the window menu on a secondary click. | Moving; a double click does what the user chose in Desktop & Dock. Presses on the drag area are not reported to the application. | Moving, double-click maximise, the compositor's window menu on a secondary click (on X11 only where the window manager answers `_GTK_SHOW_WINDOW_MENU`). Presses that start a move are not reported to the application. |
| Window buttons | Drawn by the application. Hovering the maximise button opens Windows 11's snap layouts. | The system's own buttons (the traffic lights) stay at the top left, moved by `WindowButtonsOffset` if it is set; the content must keep clear of them. | Drawn by the application. A compositor that insists on drawing its own decorations puts its title bar above the application's. |

The window says what the system occupies, so one title bar serves every system. `AppWindow.SystemDrawsWindowButtons`
is `true` where the system keeps its own buttons (macOS's traffic lights), and the application then draws none;
`AppWindow.TitleBarInsets` is how much of the title bar's start and end those buttons cover. Both are tracked: the
traffic lights go in full screen, and their side is the end when the window is mirrored.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/ReachingTheWindow.cs#title-bar-insets -->
```csharp
public sealed partial class CaptionBar : Component
{
    protected override Node Build()
    {
        AppWindow window = AppWindow.Current;
        return Row(
            Text("Browser").Grow().WindowDrag().TestId("caption"),
            Show(() => !window.SystemDrawsWindowButtons, () => Row(
                Text("—").Padding(8).WindowButton(FrameHit.MinimizeButton),
                Text("□").Padding(8).WindowButton(FrameHit.MaximizeButton),
                Text("✕").Padding(8).WindowButton(FrameHit.CloseButton)))
        ).Height(32)
         // Room for what the system draws itself: macOS's traffic lights, at the start (the end when mirrored).
         .Padding(() => new Insets(window.TitleBarInsets.Start, 0, window.TitleBarInsets.End, 0));
    }
}
```
<!-- endsnippet -->

The Fluent controls have both parts ready made. `TitleBar(title, subtitle, icon, content, rightHeader, ...)` is WinUI's
title bar: the drag area, back and pane buttons, a left header, the icon and texts, content in the middle, a right header
and the window buttons, keeping clear of what the system draws.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/TitleBar.cs#fluent-title-bar -->
```csharp
new Window("Notes", new Size(900, 600), () =>
    Column(
        TitleBar("Notes", Slot(() => page.Value),
                icon: Glyphs.Clock,
                content: TextField(() => search.Value, v => search.Value = v).Placeholder("Search").MaxWidth(360),
                leftHeader: Button("File", () => { }))
            .ContentAlignment(Align.Stretch)
            .TitleVisible(() => window.Size.Width >= 640),
        Text("Page").Grow()
    ))
{
    TitleBar = TitleBarStyle.Custom,
    Control = window,
};
```
<!-- endsnippet -->

- The title and the subtitle are [content slots](controls/README.md#labels-content-and-icons) and the icon an icon slot:
  a fixed or tracked text, a path, an image or any content.
- `ContentAlignment` says where the content goes between the title and the right header; `Align.Stretch` gives it the
  room, up to its greatest width. `TitleVisible` and `IconVisible` hide those parts in a narrow window.
- The bar is 32 px tall, and 48 with content, a left header or a subtitle. `.Height(...)` makes it taller, its window
  buttons with it.
- `BackButton`, `PaneToggleButton` and `CaptionButtons` are its buttons, for a test identifier or a tooltip.

`CaptionButtons()` is the window buttons alone, for a title bar laid out by the application: the same look, names and
behaviour, for the window they are in. They take no room where the system draws its own buttons.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/TitleBar.cs#caption-buttons -->
```csharp
new Window("Player", new Size(900, 600), () =>
    Column(
        Row(
            Text("Player").Padding(16, 0).AlignSelf(Align.Center).Grow(),
            CaptionButtons()
        ).AlignItems(Align.Stretch).Height(56).WindowDrag(),
        Text("Page").Grow()
    ))
{
    TitleBar = TitleBarStyle.Custom,
};
```
<!-- endsnippet -->

A title bar taller than the system's would leave the traffic lights at its top. `WindowButtonsOffset` moves them:
`X` inward from the edge they sit at, `Y` downward, in logical pixels, keeping their spacing.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/TitleBar.cs#window-buttons-offset -->
```csharp
new Window("Browser", new Size(900, 600), () =>
    Column(
        Row(Text("Browser").Grow().WindowDrag().TestId("caption")).Height(52),
        Text("Page").Grow()
    ))
{
    TitleBar = TitleBarStyle.Custom,
    // macOS's traffic lights 12 points further in and 11 down: centred in the 52-point bar.
    WindowButtonsOffset = new Point(12, 11),
};
```
<!-- endsnippet -->

- The traffic lights stay where the offset puts them when the window is resized, leaves full screen or changes its
  title or appearance. In full screen the system shows them in its own title bar, where they are not moved.
- `AppWindow.TitleBarInsets` follows the moved buttons: the start inset grows by `X`, so a title bar that keeps clear
  of the insets, as above, keeps clear of them without knowing the offset. In a window laid out right to left the
  traffic lights' edge is the end, and the end inset grows instead.
- `AppWindow.WindowButtonsOffset` is tracked; setting it moves the buttons while the window is open.
- On macOS with the system's title bar, and on every other system, the setting does nothing.

To move a window from content that is not marked with `.WindowDrag()` (a window whose body is the drag handle, where a
press may still be a click, say), call `AppWindow.BeginWindowDrag()` from a pointer handler while a press is in
progress, once the pointer has moved past the distance that tells a drag from a click. The system then moves the window
as it does from its title bar, with its own snapping, until the press is released; the call returns at once. When the
platform accepts the request, `BeginWindowDrag()` ends the press on the core's side, so no click follows and
`OnPointerCanceled` handlers run; the application receives no release for that press. It returns whether the platform
accepted the request; a window manager may still ignore it (for a full-screen window, say).

| System | How the window moves | Presses it moves with |
|---|---|---|
| macOS | `performWindowDragWithEvent:` with the event being handled | a mouse button, a pen |
| Windows | the title bar's move loop (`WM_NCLBUTTONDOWN` with `HTCAPTION`) | the primary mouse button |
| X11 | `_NET_WM_MOVERESIZE`, under a window manager | a mouse button, a pen |
| Wayland | `xdg_toplevel.move` with the press's serial | a mouse button, a pen, a finger |
| iOS, Android, the web | the call does nothing and returns `false` | none |

With any other press it returns `false` and the press goes on as before. Once the move ends `AppWindow.Position` is where
the window went, except on Wayland, which does not report a window's position (`AppWindow.Position` stays the origin),
so there the application cannot remember where it was moved to.

## Calling the window system

Where Fuju has no call for something a window system can do, the application calls the system itself.
`AppWindow.NativeHandle` is the window's own handle on every system (`HWND`, `NSWindow`, the `wl_surface`, the XID,
`UIWindow`, the Android view, the browser host's window id). `AppWindow.Native` gives, on the desktop systems, what the
system's calls need besides, as the subclass of `NativeWindow` for the system, which the application tests for with a
pattern; it is `null` on iOS, Android, the web and a test platform, and while the window is not open.

| System | `Native` is | Its members |
|---|---|---|
| Windows | `Win32NativeWindow` | `Hwnd` |
| macOS | `AppKitNativeWindow` | `Window`, the `NSWindow` |
| X11 | `X11NativeWindow` | `Connection` (`xcb_connection_t*`), `Display` (the Xlib `Display*` that opened it), `Window`, `Root` |
| Wayland | `WaylandNativeWindow` | `Display` (`wl_display`), `Surface` (`wl_surface`), `Toplevel` (`xdg_toplevel`), `Seat` (`wl_seat`), `PressSerial` |

The members read the current values: read them where they are used, on the UI thread. A closed window's are 0. On
Wayland hiding a window destroys its `xdg_toplevel` and showing it creates another, so `Toplevel` is 0 while the window
is hidden, and is read again once `AppWindow.IsVisible` is true. `PressSerial` is the serial of the last button press or
touch down on the window, which requests naming the user's action (`xdg_toplevel.move`, `resize`,
`show_window_menu`) take while the press is held.

The objects stay Fuju's. Make requests with them; do not destroy them, replace their handlers, delegates or event
masks, or read and dispatch events on Fuju's connection:

- On Wayland Fuju dispatches the display's default queue. Objects the application creates (a registry to bind
  `wl_compositor`, say) go on a queue of its own: `wl_display_create_queue`, then `wl_proxy_create_wrapper` and
  `wl_proxy_set_queue` on the object that creates them, dispatched with `wl_display_roundtrip_queue` or
  `wl_display_dispatch_queue_pending`.
- On X11 XCB owns the event queue, which Fuju reads: the application makes requests and waits for their replies, and
  events, those of windows of its own included, go to Fuju and are dropped. To receive events it opens a connection of
  its own, on which `Window` names Fuju's window.
- What Fuju sets for a window's features (the title bar, always on top, size limits, the state) stays Fuju's:
  changing it behind Fuju's back leaves `AppWindow`'s values wrong.

A system interaction that takes the pointer press in progress (moving or resizing the window, the system's window
menu) needs the press given to the system first: `AppWindow.GivePressToSystem()` ends it on Fuju's side, so no click
follows and `OnPointerCanceled` handlers run, lets go of the capture or grab the platform holds for it (the mouse
capture on Windows, the pointer grabs on X11, the seat's press on Wayland), and drops the press's release should the
system still send one. It returns `false` when no press is in progress. Called from a pointer handler, the press ends
once the event has been handled; `PressSerial` stays readable after it. `BeginWindowDrag()` gives the press in the
same way. The example moves a window with each system's own call, as `BeginWindowDrag()` does:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/SystemCalls.cs#give-press -->
```csharp
public sealed partial class DragHandle : Component
{
    private Point _pressedAt;
    private bool _pressed;

    protected override Node Build() =>
        Text("Drag me").Width(160).Height(160).TestId("handle")
            .OnPointerPressed(e => (_pressedAt, _pressed) = (e.WindowPosition, true))
            .OnPointerReleased(_ => _pressed = false)
            .OnPointerMoved(e =>
            {
                float dx = e.WindowPosition.X - _pressedAt.X, dy = e.WindowPosition.Y - _pressedAt.Y;
                if (_pressed && dx * dx + dy * dy > 16)
                {
                    _pressed = false;
                    SystemMove.Start(AppWindow.Current); // From the handler, while the press is held.
                }
            });
}

/// <summary>Moves a window with the press in progress through each window system's own call.</summary>
public static class SystemMove
{
    public static void Start(AppWindow window)
    {
        switch (window.Native)
        {
            case Win32NativeWindow win32:
                if (!window.GivePressToSystem()) // Fuju lets go of the mouse capture.
                    return;
                GetCursorPos(out Point32 cursor);
                PostMessageW(win32.Hwnd, 0x00A1 /* WM_NCLBUTTONDOWN */, 2 /* HTCAPTION */, (cursor.X & 0xFFFF) | (cursor.Y << 16));
                break;

            case AppKitNativeWindow appKit:
                // The event being handled: the press, or a move with the button held.
                nint app = objc_msgSend(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                nint current = objc_msgSend(app, sel_registerName("currentEvent"));
                if (current == 0 || !window.GivePressToSystem())
                    return;
                objc_msgSend(appKit.Window, sel_registerName("performWindowDragWithEvent:"), current);
                break;

            case X11NativeWindow x11:
                if (!window.GivePressToSystem()) // Fuju ungrabs the pointer, as the window manager needs.
                    return;
                nint pointer = xcb_query_pointer_reply(x11.Connection, xcb_query_pointer(x11.Connection, x11.Root), 0);
                nint atom = xcb_intern_atom_reply(x11.Connection, xcb_intern_atom(x11.Connection, 0, 18, "_NET_WM_MOVERESIZE"), 0);
                if (pointer == 0 || atom == 0)
                    return;
                byte[] message = new byte[32];
                message[0] = 33; // XCB_CLIENT_MESSAGE
                message[1] = 32; // format
                BitConverter.TryWriteBytes(message.AsSpan(4), x11.Window);
                BitConverter.TryWriteBytes(message.AsSpan(8), (uint)Marshal.ReadInt32(atom, 8));
                BitConverter.TryWriteBytes(message.AsSpan(12), (int)Marshal.ReadInt16(pointer, 16)); // root x
                BitConverter.TryWriteBytes(message.AsSpan(16), (int)Marshal.ReadInt16(pointer, 18)); // root y
                BitConverter.TryWriteBytes(message.AsSpan(20), 8);   // _NET_WM_MOVERESIZE_MOVE
                BitConverter.TryWriteBytes(message.AsSpan(24), 1);   // the button
                BitConverter.TryWriteBytes(message.AsSpan(28), 1);   // asked by an application
                free(pointer); // XCB's replies are the C library's to free.
                free(atom);
                xcb_send_event(x11.Connection, 0, x11.Root, 0x00180000 /* substructure redirect and notify */, message);
                xcb_flush(x11.Connection);
                break;

            case WaylandNativeWindow wayland when wayland.Toplevel != 0 && wayland.Seat != 0:
                uint serial = wayland.PressSerial;
                if (!window.GivePressToSystem()) // The seat forgets the press: the compositor sends no release.
                    return;
                long[] arguments = [wayland.Seat, serial];
                wl_proxy_marshal_array_flags(wayland.Toplevel, 5 /* xdg_toplevel.move */, 0,
                    wl_proxy_get_version(wayland.Toplevel), 0, arguments);
                wl_display_flush(wayland.Display);
                break;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    private static extern int GetCursorPos(out Point32 point);

    [DllImport("user32.dll")]
    private static extern int PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_getClass(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint sel_registerName(string name);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_msgSend(nint receiver, nint selector);

    [DllImport("/usr/lib/libobjc.A.dylib")]
    private static extern nint objc_msgSend(nint receiver, nint selector, nint argument);

    [DllImport("libxcb.so.1")]
    private static extern uint xcb_query_pointer(nint connection, uint window);

    [DllImport("libxcb.so.1")]
    private static extern nint xcb_query_pointer_reply(nint connection, uint cookie, nint error);

    [DllImport("libxcb.so.1")]
    private static extern uint xcb_intern_atom(nint connection, byte onlyIfExists, ushort length, string name);

    [DllImport("libxcb.so.1")]
    private static extern nint xcb_intern_atom_reply(nint connection, uint cookie, nint error);

    [DllImport("libxcb.so.1")]
    private static extern uint xcb_send_event(nint connection, byte propagate, uint destination, uint mask, byte[] message);

    [DllImport("libxcb.so.1")]
    private static extern int xcb_flush(nint connection);

    [DllImport("libc.so.6")]
    private static extern void free(nint memory);

    [DllImport("libwayland-client.so.0")]
    private static extern nint wl_proxy_marshal_array_flags(nint proxy, uint opcode, nint type, uint version, uint flags, long[] arguments);

    [DllImport("libwayland-client.so.0")]
    private static extern uint wl_proxy_get_version(nint proxy);

    [DllImport("libwayland-client.so.0")]
    private static extern int wl_display_flush(nint display);
}
```
<!-- endsnippet -->

On macOS a call that takes the event being handled takes `NSApplication.currentEvent` from inside the pointer
handler: Fuju reports a mouse event while AppKit dispatches it, so the current event is that press or that move with
the button held, and stops being it once the handler returns.

What a system fixes when a window is created stays as Fuju created it. On Wayland a surface's role cannot change, and
Fuju gives the window's surface the `xdg_toplevel` role when it creates the window, so the surface cannot become
another kind (a layer-shell surface, say). On X11 what must be set before a window is first mapped (its
`_NET_WM_WINDOW_TYPE`, `override_redirect`) can be set on a window opened with `Window.Hidden` before it is shown.

## Popups

A popup is content of its own beside an anchor: a menu, a drop-down list, a flyout, a tooltip. On the desktop each
popup is a separate system window, so it can extend past the edges of the window that opened it. It never takes the
keyboard focus from that window, which keeps its active look; while a popup is open, the window's key presses and
text go to it.

The controls ([Flyout, menus, drop-downs, tooltips](controls/README.md)) are built on popups, and most
applications use those. `ShowPopup(when, content, options)` is the general form, and works like `ShowWindow`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/Popups.cs#popup -->
```csharp
public sealed partial class ColourPicker : Component
{
    [State] public partial bool Open { get; set; }

    protected override Node Build()
    {
        var choose = Button("Colour", () => Open = true);
        return Row(
            choose,
            ShowPopup(() => Open, () => Text("Red, green, blue").Padding(12).Background(FlyoutStyles.Background),
                new PopupOptions { Anchor = choose, Gap = 4, Dismissed = () => Open = false })
        );
    }
}
```
<!-- endsnippet -->

- **Placement.** `PopupOptions` says which side of the anchor (`Direction`, below by default), how to line up
  (`Align`), the gap, and what the system may do to keep the popup on screen (`Adjustments`: flip to the other side,
  slide, shrink). `Anchor` is the node to anchor to (the popup's parent by default); `AnchorNode = () => ...` chooses
  the node while the popup is shown, so one menu can open at whichever column header asked for it; `AnchorRect`
  anchors to a rectangle instead, such as the pointer's position for a context menu (`node.BoundsInWindow` is a
  node's rectangle in its window). `UseAlternatePlacement = () => ...` switches to `AlternateDirection` and
  `AlternateAlign` while a tracked condition holds. `PopupNode.Side` and `Placement` tell where it ended up.
- **Dismissal.** A popup is light-dismissed by default (`LightDismiss`): a press outside it, Escape, and its window
  losing the keyboard focus close it. A press outside that dismisses a popup does nothing else: it does not reach the
  control under it. After the user dismissed it, the popup has closed and `Dismissed` is called, so that the
  application updates the state its condition reads. A popup that is not light-dismissed (a tooltip) closes only
  when its condition stops holding. Content closes the popup it is in with `PopupNode.Current?.Close()` (or
  `PopupNode.Of(node)`), as the user dismissing it would: a flyout's or a menu's own state follows.
- **Content.** The content is built each time the popup opens and torn down when it closes. It takes the theme in
  effect where the popup is declared and the anchor's layout direction. `Margin` adds room around the content for a
  shadow.
- **Keyboard.** `TakesKeyboard` (on by default) sends the window's keys to the popup; an auto-complete list that the
  field beneath keeps typing into turns it off.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/ReachingTheWindow.cs#close-popup -->
```csharp
public sealed partial class Sharing : Component
{
    [State] public partial string Shared { get; set; } = "";

    protected override Node Build() =>
        Column(
            Button("Share").Flyout(() => Column(
                Text("Share with the team?"),
                Button("Share", () =>
                {
                    Shared = "Shared";
                    PopupNode.Current?.Close(); // The flyout this button is in.
                }))),
            Text(() => Shared).TestId("shared"));
}
```
<!-- endsnippet -->

A button that only opens a flyout or a menu needs no action of its own: `Button("Share").Flyout(...)`.

On a platform without popups, the popup does not open and `PopupNode.IsUnavailable` (tracked) is true until its
condition becomes false again. Every system Fuju runs on has popups: on Linux an `xdg_popup` on Wayland and an
override-redirect window on X11, on the web and the mobile systems a view over the window (see
[The web and mobile systems](#the-web-and-mobile-systems)). On Linux a light-dismissed popup grabs the pointer (on
Wayland `xdg_popup.grab`, on X11 an XInput grab), so a press on another application, a panel, the desktop or the
window manager's title bar closes it. A Wayland compositor accepts the grab only in answer to a press or a touch in a
window that has the keyboard focus; a popup opened otherwise (before any input, or from a tooltip) takes none, and
such presses then close it only through the window losing the focus.

## Materials

A material is a translucent surface a system draws behind a window or a popup: Mica and acrylic on Windows 11,
vibrancy materials and Liquid Glass on macOS, a compositor's blur on Linux, blur materials and Liquid Glass behind
popups on iOS. The systems' materials have their own
names and their own intended uses, and do not correspond one to one, so Fuju does not offer one set of names that
it maps onto each system. A `Backdrop` states, for each system separately, which of that system's materials the
application wants, in that system's own vocabulary:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/Materials.cs#window-material -->
```csharp
new Window("Notes", () => new Editor())
{
    Backdrop = new Backdrop
    {
        Windows = WindowsBackdrop.Mica,
        MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground),
    },
};
```
<!-- endsnippet -->

- **A system for which nothing is stated shows the solid colour.** In the example, Linux shows the window's
  background colour.
- The description is plain data: one source states every system without conditional compilation, and each
  system's platform reads only its own part.
- `Backdrop.Solid` (the default) and `Backdrop.Transparent` are the only values that mean the same on every system.
- Where a material shows, the window is cleared to transparent so that the material shows wherever the content does
  not paint. Setting `Background` turns that off: the window is cleared to the background colour, which covers the
  material if it is opaque.
- When the user has turned transparency effects off, a window's material is replaced by the system's own fallback
  (the desktop window manager's on Windows, AppKit's on macOS). Behind a popup, Fuju paints the popup's solid
  background instead: when transparency effects are off, when the battery saver is on (Windows), when the compositor
  offers no blur (Linux), for an opaque popup, and always in high contrast.

A window that shows nothing behind it, so that the desktop shows through where the content does not paint, uses
`Backdrop.Transparent`:

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/Materials.cs#transparent -->
```csharp
new Window("Overlay", new Size(300, 120), () => Text("Recording").Padding(12).Background(Color.Rgb(0, 0, 0)))
{
    Backdrop = Backdrop.Transparent,
};
```
<!-- endsnippet -->

A window's backdrop is set when it opens. On Windows a window created with the solid backdrop cannot get a material
later, because the system fixes how the window is composed when it is created.

### Windows

`WindowsBackdrop` names Windows 11's system backdrop materials, by Microsoft's names.

| Value | What it is for | Behind a window | Behind a popup |
|---|---|---|---|
| `WindowsBackdrop.Mica` | The base layer of long-lived windows: opaque, tinted by the desktop wallpaper. | `DWMSBT_MAINWINDOW` | Not offered: the solid colour. |
| `WindowsBackdrop.MicaAlt` | Windows with tabs in the title bar: more strongly tinted. | `DWMSBT_TABBEDWINDOW` | Not offered: the solid colour. |
| `WindowsBackdrop.Acrylic` | Transient surfaces (flyouts, menus) and windows that are not the main one: translucent and blurred. | `DWMSBT_TRANSIENTWINDOW`, the system's own tint. | WinUI's acrylic recipe, with `AcrylicTint` or Fluent's `AcrylicInAppFillColorDefaultBrush` tint for the theme. |

The frame and the material follow light and dark mode. While the system prepares the acrylic effect, for about 60 to
100 ms at the first popup in a process, the popup shows its solid colour; reopening shows the acrylic at once.

### macOS

`MacBackdrop` names AppKit's materials.

| Value | What it is |
|---|---|
| `MacBackdrop.VisualEffect(material, blending, state)` | An `NSVisualEffectView`. `MacVisualEffectMaterial` has AppKit's semantic materials by Apple's names: `Titlebar`, `Selection`, `Menu`, `Popover`, `Sidebar`, `HeaderView`, `Sheet`, `WindowBackground`, `HUDWindow`, `FullScreenUI`, `ToolTip`, `ContentBackground`, `UnderWindowBackground`, `UnderPageBackground` (the deprecated appearance-based ones are left out). Apple asks that a material be chosen by its intended use, not by the colour it seems to give. `MacBlendingMode` is `BehindWindow` (the default; what sheets and popovers use) or `WithinWindow`; `MacVisualEffectState` is `FollowsWindowActiveState` (the default), `Active` or `Inactive`. |
| `MacBackdrop.Glass(style, tint)` | Liquid Glass, an `NSGlassEffectView`: `MacGlassStyle.Regular` (for surfaces with text) or `Clear` (only over visually rich backgrounds such as photos), optionally tinted. Its corner radius is the surface's. |

A popup never becomes the key window, so a vibrancy material behind a popup always has its active look. With
"Reduce transparency" on, a popup shows its solid colour and a window AppKit's own fallback.

### Linux

`LinuxBackdrop` has one material: `LinuxBackdrop.Blur`, the compositor's blur of what is behind the surface, where
the compositor offers one (the Wayland protocol `ext-background-effect-v1`, or KWin's blur behind a window on X11).
Neither has a tint, so Fuju paints the acrylic tint over the blur itself. A compositor without a blur shows the
solid colour.

`Backdrop.Transparent` and `LinuxBackdrop.Blur` give the window or popup a transparent surface. On X11 that needs a
compositing manager: without one, the transparent parts show black.

| Compositor | Blur offered through `ext-background-effect-v1` since |
|---|---|
| KWin | 6.7.0 |
| Mutter (GNOME) | 51 |
| Hyprland | 0.56.0 (behind popups only with `decoration:blur:popups`, off by default) |
| niri | 26.04 |
| cosmic-comp | epoch-1.3.0 |
| sway 1.12, SwayFX, Weston, labwc, Wayfire | None: the solid colour. |

### iOS

`IOSBackdrop` names UIKit's materials. They show behind popups: an application's window fills the screen with nothing
of the system's behind it, so a window's backdrop shows its solid colour.

| Value | What it is |
|---|---|
| `IOSBackdrop.Blur(style)` | A `UIVisualEffectView` with a `UIBlurEffect`. `IOSBlurStyle` has UIKit's system materials by Apple's names, from the thinnest to the thickest: `SystemUltraThinMaterial`, `SystemThinMaterial`, `SystemMaterial`, `SystemThickMaterial`, `SystemChromeMaterial`. Each follows the content's light or dark theme. |
| `IOSBackdrop.Glass(style, tint)` | Liquid Glass, a `UIGlassEffect`: `IOSGlassStyle.Regular` (for surfaces with text) or `Clear` (only over visually rich backgrounds such as photos), optionally tinted. It takes the surface's corner radii. Where the system has no Liquid Glass, the popup shows its solid colour. |

With Reduce Transparency on, a popup shows its solid colour.

### Materials behind popups

A popup states its material in `PopupOptions.Backdrop`, in the same per-system form. The material fills the shape
of the popup's content (the root's bounds, with its corner radii), moves and fades with it as it slides in, and
replaces the root's background while it shows. Give the root its solid background anyway: it is what shows where
the material cannot.

<!-- snippet: tests/Fuju.Docs.Tests/Guide/Windows/Popups.cs#popup-material -->
```csharp
public sealed partial class Palette : Component
{
    [State] public partial bool Open { get; set; }

    protected override Node Build() =>
        Row(
            Button("Palette", () => Open = true),
            ShowPopup(() => Open, () => Text("Swatches").Padding(12).Background(FlyoutStyles.Background).CornerRadius(8),
                new PopupOptions
                {
                    Margin = 28, // Room for the shadow.
                    Dismissed = () => Open = false,
                    Backdrop = new Backdrop
                    {
                        Windows = WindowsBackdrop.Acrylic,
                        MacOS = MacBackdrop.Glass(MacGlassStyle.Regular),
                        Linux = LinuxBackdrop.Blur,
                        IOS = IOSBackdrop.Glass(IOSGlassStyle.Regular),
                    },
                })
        );
}
```
<!-- endsnippet -->

The built-in flyouts, menus and drop-down lists use `FlyoutStyles.FlyoutBackdrop` and `FlyoutStyles.MenuBackdrop`
(acrylic on Windows, regular Liquid Glass on macOS and iOS, the blur on Linux), and tooltips use
`ToolTipStyles.Backdrop`.
A popup with `Opaque = true` shows no material.

In tests, `UITest.MaterialSupport` (or `TestOptions.MaterialSupport`) says how much of a material the test platform
draws, and `UITest.MaterialOf(popup)` returns the material the popup asked for; see [Testing](testing.md).

## The web and mobile systems

On an iPad, and on Android where the system shows applications side by side (a tablet, a foldable, split screen), each
window the application opens is shown by the system in a window scene or an activity of its own, beside the others.
The window exists at once and appears when the system has made room for it. The user moves, sizes and closes it with
the system's controls. Closing it there (in the app switcher, or among Android's recent tasks) closes the window, as
its close button would. Such a window cannot be hidden: hiding one that is on the screen leaves it there.

On an iPhone, and on an Android phone showing one application, an application has one window, which fills the screen:

- `WindowHost.CanOpenWindows` is false;
- a window declared with `ShowWindow` does not open;
- `OpenWindow` throws `NotSupportedException`;
- a tab view's tabs do not tear out into windows.

On Android this changes while the application runs, as the user enters or leaves split screen. Offer another way to
what a second window would show (a page, a dialog).

Popups are views over their window, placed inside its safe area, clear of its edges and above the on-screen keyboard, and moved when the
keyboard comes or goes. Title bars, a window's material, always-on-top and remembered placements have no meaning on
these systems; on iOS a popup shows the material its backdrop states ([iOS](#ios)).

A window on iOS and Android has the whole of what the system gives it already. Full screen (`ToggleFullScreen()`, a
description's `State`, a [`FullScreenArea`](#one-part-of-the-window-in-full-screen)) hides the system's bars around it:
on Android the status and navigation bars, which a swipe from the edge shows for a moment and the back gesture brings
back, leaving full screen; on iOS the status bar, and the home indicator while the screen is not touched. Maximising
and minimising change nothing.

On the web the main window is the page's application area: it fills its host element whatever size it asks for, and
its title is the document's. Every further window is an element of the requested size centred over the page, above
the windows before it, with its title as its accessible name; the page gives it no close button of its own, so the
application closes it, and closing the browser's tab ends the page without asking any window. Do not rely on a second
window being a system window if your application is meant to reach those systems. Full screen on the web is the page's: `ToggleFullScreen()` in answer to a
click or a key press makes the application area cover the screen (the browser refuses it otherwise, and an iPhone
always does), `Esc` leaves it, and `AppWindow.State` follows either way; maximising and minimising change nothing.

Next: [Asynchronous work](async.md), [Desktop integration](desktop-integration.md).
