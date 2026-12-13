using Fuju.Platform;

namespace Fuju;

public sealed partial class AppWindow
{
    private bool _visible = true;
    private bool _stateWaits; // A state was set while the window was hidden: applied when it shows.
    private OptionsPart? _earlyVisibility;

    /// <summary>
    /// Whether the window is on the screen; tracked. <see langword="false"/> while it is hidden with <see cref="Hide"/>
    /// (or opened hidden, <see cref="Window.Hidden"/>); setting it hides or shows the window, as <see cref="Hide"/> and
    /// <see cref="Show"/> do. Written before the window opens, it is what the window opens with.
    /// </summary>
    /// <remarks>
    /// It follows the application's requests only: a window minimised, covered, on another desktop or in an application
    /// the user hid (Cmd+H on macOS) is still visible here.
    /// </remarks>
    public bool IsVisible
    {
        get => Get(ref _visible);
        set
        {
            if (!Set(ref _visible, value))
                return;
            if (_host is { IsClosed: false } host)
            {
                host.SetVisible(value);
                if (value)
                    ApplyWaitingState();
            }
            else
            {
                _earlyVisibility = new EarlyVisibility(!value); // What the window opens with.
            }
        }
    }

    private bool _onScreen;

    /// <summary>
    /// Whether the user can see the window now, as far as its system says; tracked. <see langword="false"/> while it is
    /// hidden (<see cref="IsVisible"/>), minimised, or occluded as the system reports it: covered whole or on a space
    /// that is not shown on macOS, cloaked on another virtual desktop or found occluded on Windows, suspended by a Wayland
    /// compositor or hidden by an X11 window manager, its scene or activity in the background on iOS and Android, its tab
    /// not shown on the web; and while it is not open. A window covered by others counts as seen on Windows and X11,
    /// which do not report it.
    /// </summary>
    /// <remarks>
    /// While it is <see langword="false"/> the window draws nothing: its animations and timed frames wait, and effects
    /// that follow the application's state still run. A component that uses something of the system's only for what the
    /// window shows (a camera preview, a sensor feeding a view) releases it when this drops and takes it again when it
    /// comes back; a drop is reported before the system's notice returns, with the effects that read it run by then. For
    /// the whole application, read <see cref="AppLifecycle.State"/>.
    /// </remarks>
    public bool IsOnScreen => Get(ref _onScreen);

    /// <summary>The window came on the screen or went off it.</summary>
    private void OnScreenChanged(bool onScreen) => Set(ref _onScreen, onScreen);

    /// <summary>
    /// Hides the window. It stays open: its content, state, size and position are kept, its code keeps running, and the
    /// application does not end because of it. It leaves the screen and the system's lists of windows (the taskbar, the
    /// window switcher, the Dock's window list), and its popups close. <see cref="Show"/> or <see cref="Activate"/>
    /// brings it back. Where the system cannot hide a window, it stays on the screen; see the guide's per-system table.
    /// </summary>
    public void Hide() => IsVisible = false;

    /// <summary>
    /// Shows a hidden window again where it was, with its size and state, without taking the keyboard focus from the
    /// window that has it. To bring it to the front and type into it, use <see cref="Activate"/>.
    /// </summary>
    public void Show() => IsVisible = true;

    /// <summary>
    /// Brings the window to the front and gives it the keyboard focus: shows it first if it is hidden, and restores it if
    /// it is minimised. What the user is doing decides, by each system's rules for taking the focus: in response to the
    /// user's click on the application's tray icon, its notification, its Dock icon or its own content the window comes
    /// to the front; otherwise the system may only show it and draw the user's attention to it (Windows flashes its
    /// taskbar button, a Wayland compositor may mark it as wanting attention). Does nothing while the window is not
    /// open, except that a window that has not opened yet opens shown.
    /// </summary>
    public void Activate()
    {
        if (_host is not { IsClosed: false } host)
        {
            IsVisible = true;
            return;
        }

        Set(ref _visible, true);
        host.Activate();
        if ((WindowState)_state == WindowState.Minimized && host.PlatformWindow is { } window)
        {
            _stateWaits = false; // Activating restores: the state is the platform's now.
            Set(ref _state, (byte)window.State);
        }

        ApplyWaitingState();
    }

    /// <summary>A state set while the window was hidden: applied now that it shows.</summary>
    private void ApplyWaitingState()
    {
        if (!_stateWaits || _host?.PlatformWindow is not { } window)
            return;
        _stateWaits = false;
        var state = (WindowState)_state;
        if (state != window.State)
            window.SetState(state);
    }

    private sealed class EarlyVisibility(bool hidden) : OptionsPart
    {
        public override WindowOptions Apply(WindowOptions options) => options with { Hidden = hidden };
    }
}
