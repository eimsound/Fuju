using Fuju.Platform;

namespace Fuju;

/// <summary>
/// An open window as application code sees it: its title, size, position and state as tracked state, and what the
/// window offers the code inside it (closing it, the clipboard, announcements, its backdrop, its title bar, its layout
/// direction and theme, focus). Reach it with <see cref="Current"/> from any code the framework runs for a window
/// (a <c>Build</c>, a binding, any event handler, an <c>await</c> continuation), or with <see cref="Of(Node)"/>.
/// </summary>
/// <remarks>
/// <para>
/// There is one per window, created the first time it is asked for. A popup's content reaches the window that opened
/// it: a popup is part of its window, not a window of its own.
/// </para>
/// <para>
/// The size, position and state are tracked: the user maximising the window changes <see cref="State"/>, and setting
/// <see cref="State"/> maximises it. Give one to a window with <see cref="Window.Control"/> to create it in application
/// state before the window opens; values written then are what the window opens with, instead of the description's.
/// A value the platform cannot apply (a position on the web, say) is kept and has no effect.
/// </para>
/// </remarks>
public sealed partial class AppWindow : Observable
{
    private WindowHost? _host;
    private byte _state; // A WindowState; an enum given to Set keeps EnumEqualityComparer and Enum formatting (FUJU0204).
    private bool _alwaysOnTop;
    private Size _size;
    private Point _position;
    private Size _minSize;
    private Size _maxSize;
    private string _title = string.Empty;
    private bool _hasState, _hasAlwaysOnTop, _hasSize, _hasPosition, _hasLimits, _hasTitle;

    /// <summary>Normal, maximised, minimised or full screen.</summary>
    public WindowState State
    {
        get => (WindowState)Get(ref _state);
        set
        {
            _hasState = true;
            MarkEarly();
            if (!Set(ref _state, (byte)value))
                return;
            if (_visible)
                _host?.PlatformWindow?.SetState(value);
            else if (_host is { IsClosed: false })
                _stateWaits = true; // Applied when the window shows again.
        }
    }

    /// <summary><see cref="State"/>, for the framework's own code, which must not make what runs depend on it.</summary>
    internal WindowState UntrackedState => (WindowState)_state;

    /// <summary>Whether the window stays above windows that are not.</summary>
    public bool IsAlwaysOnTop
    {
        get => Get(ref _alwaysOnTop);
        set
        {
            _hasAlwaysOnTop = true;
            MarkEarly();
            if (Set(ref _alwaysOnTop, value))
                _host?.PlatformWindow?.SetAlwaysOnTop(value);
        }
    }

    /// <summary>The content size, in logical pixels.</summary>
    public Size Size
    {
        get => Get(ref _size);
        set
        {
            _hasSize = true;
            MarkEarly();
            if (Set(ref _size, value))
                _host?.PlatformWindow?.SetContentSize(value);
        }
    }

    /// <summary>The content's top-left corner, in logical pixels from the top-left of the primary screen's work area.</summary>
    public Point Position
    {
        get => Get(ref _position);
        set
        {
            _hasPosition = true;
            MarkEarly();
            if (Set(ref _position, value))
                _host?.PlatformWindow?.SetPosition(value);
        }
    }

    /// <summary>The smallest content size the user may resize to; zero in a direction for no limit.</summary>
    public Size MinSize
    {
        get => Get(ref _minSize);
        set
        {
            _hasLimits = true;
            MarkEarly();
            if (Set(ref _minSize, value))
                _host?.PlatformWindow?.SetSizeLimits(value, _maxSize);
        }
    }

    /// <summary>The largest content size the user may resize to; zero in a direction for no limit.</summary>
    public Size MaxSize
    {
        get => Get(ref _maxSize);
        set
        {
            _hasLimits = true;
            MarkEarly();
            if (Set(ref _maxSize, value))
                _host?.PlatformWindow?.SetSizeLimits(_minSize, value);
        }
    }

    /// <summary>The title.</summary>
    public string Title
    {
        get => Get(ref _title);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _hasTitle = true;
            MarkEarly();
            if (Set(ref _title, value))
            {
                _host?.PlatformWindow?.SetTitle(value);
                _host?.OnTitleChanged();
            }
        }
    }

    /// <summary>Whether the window is open: the control is attached to a window that has not closed.</summary>
    public bool IsOpen => _host is { IsClosed: false };

    /// <summary>Maximises the window.</summary>
    public void Maximize() => State = WindowState.Maximized;

    /// <summary>Minimises the window.</summary>
    public void Minimize() => State = WindowState.Minimized;

    /// <summary>Restores the window to its normal state.</summary>
    public void Restore() => State = WindowState.Normal;

    /// <summary>Makes the window full screen, or restores it.</summary>
    public void ToggleFullScreen() => State = (WindowState)_state == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;

    /// <summary>
    /// Asks the window system to move the window with the pointer press in progress, as a press on a node marked with
    /// <c>.WindowDrag()</c> or on the system's title bar does. Call it from a pointer handler while the press is held,
    /// once the pointer has moved far enough to tell a drag from a click, say. The call returns at once; the system
    /// moves the window until the press is released, with its own snapping, and the application receives no release
    /// for that press. When the platform accepts, the press is given to the system as <see cref="GivePressToSystem"/>
    /// gives it: no click follows, and nodes under the pointer receive a pointer cancel. macOS (<c>performWindowDragWithEvent:</c>), Windows (the title bar's
    /// move loop), X11 (<c>_NET_WM_MOVERESIZE</c>) and Wayland (<c>xdg_toplevel.move</c>) move the window; iOS, Android
    /// and the web have no such move, and the call does nothing there. Once the move ends <see cref="Position"/> is
    /// where the window went, except on Wayland, which does not report window positions.
    /// </summary>
    /// <returns>Whether the platform accepted the request. <see langword="false"/> when the window is not open or is
    /// a popup, the system has no such move, no press is in progress, or the press is one the system cannot move
    /// with: on Windows only the primary mouse button can (not a finger or a pen), on macOS and X11 a mouse button or a
    /// pen (not a finger), on Wayland any of them. A window manager may still ignore an accepted request, as it may for
    /// a full-screen window.</returns>
    public bool BeginWindowDrag() => _host is { IsClosed: false } host && host.BeginWindowDrag();

    /// <summary>
    /// Gives the primary press in progress (a mouse button, a finger, a pen) to the window system, for an application
    /// that starts a system interaction with it itself, through <see cref="Native"/> (moving the window with the
    /// system's own call, say). The press ends on Fuju's side: no click follows, nodes under the pointer receive a
    /// pointer cancel, the platform lets go of any capture or grab it holds for the press, and the press's release, if
    /// the system still sends one, is not delivered. <see cref="BeginWindowDrag"/> gives the press in the same way.
    /// </summary>
    /// <remarks>
    /// Call it on the UI thread, from a handler of the press or while the press is held. Inside a pointer handler the
    /// press ends once the event has been handled. What the system's call needs remains readable afterwards
    /// (<see cref="WaylandNativeWindow.PressSerial"/>; on macOS <c>NSApplication.currentEvent</c> until the handler
    /// returns). If the system does not take the press, it ends with nothing more.
    /// </remarks>
    /// <returns>Whether a press was in progress and has been given; <see langword="false"/> when there was none or the
    /// window is not open.</returns>
    public bool GivePressToSystem() => _host is { IsClosed: false } host && host.GivePressToSystem();

    /// <summary>Creates a control, to give to a window with <see cref="Window.Control"/>.</summary>
    public AppWindow()
    {
        Binding = new Bound(this);
    }

    /// <summary>
    /// What the window host calls. It is abstract, and only a control creates it, so that a window without a control
    /// keeps none of this, nor the platform members it reaches.
    /// </summary>
    internal ControlBinding Binding { get; }

    internal abstract class ControlBinding
    {
        public abstract AppWindow Window { get; }

        public abstract string? OpenTitle { get; }

        public abstract WindowOptions Apply(WindowOptions options);

        public abstract void Attach(WindowHost host, IPlatformWindow window, in WindowOptions options);

        public abstract void OnStateChanged(WindowState state);

        public abstract void OnResized(Size size);

        public abstract void OnMoved();

        public abstract void OnThemeChanged();

        public abstract void OnDirectionChanged();

        public abstract void OnSafeAreaChanged();

        public abstract void OnScreenChanged(bool onScreen);

        public abstract void OnAssistiveTechnologyChanged(bool attached);
    }

    private sealed class Bound(AppWindow control) : ControlBinding
    {
        public override AppWindow Window => control;

        public override string? OpenTitle => control.IsOpen ? control.Title : null;

        public override WindowOptions Apply(WindowOptions options) => control.Apply(options);

        public override void Attach(WindowHost host, IPlatformWindow window, in WindowOptions options)
        {
            control.Attach(host, window, options);
            host.AttachControl(this);
        }

        public override void OnStateChanged(WindowState state) => control.OnStateChanged(state);

        public override void OnResized(Size size) => control.OnResized(size);

        public override void OnMoved() => control.OnMoved();

        public override void OnThemeChanged() => control.OnThemeChanged();

        public override void OnDirectionChanged() => control.OnDirectionChanged();

        public override void OnSafeAreaChanged() => control.OnSafeAreaChanged();

        public override void OnScreenChanged(bool onScreen) => control.OnScreenChanged(onScreen);

        public override void OnAssistiveTechnologyChanged(bool attached) => control.Set(ref control._assistiveTechnology, attached);
    }

    /// <summary>Applies what was set before the window opened to the options it opens with.</summary>
    private WindowOptions Apply(WindowOptions options)
    {
        WindowOptions applied = _early?.Apply(options) ?? options;
        applied = _earlyButtonsOffset?.Apply(applied) ?? applied;
        applied = _earlyVisibility?.Apply(applied) ?? applied;
        return _earlyBackdrop?.Apply(applied) ?? applied;
    }

    /// <summary>The window opened: the control now reads from it and writes to it.</summary>
    private void Attach(WindowHost host, IPlatformWindow window, in WindowOptions options)
    {
        if (_host is { IsClosed: false } other && other != host)
            throw new InvalidOperationException("This AppWindow already belongs to an open window.");
        _host = null; // No writes back while the values are taken from the window.
        Set(ref _state, (byte)window.State);
        Set(ref _size, window.Size);
        Set(ref _position, window.Position);
        Set(ref _alwaysOnTop, options.AlwaysOnTop);
        Set(ref _minSize, options.MinSize);
        Set(ref _maxSize, options.MaxSize);
        Set(ref _title, options.Title ?? string.Empty);
        Set(ref _backdrop, options.Backdrop);
        Set(ref _windowButtonsOffset, options.WindowButtonsOffset);
        Set(ref _visible, !host.IsHidden);
        Set(ref _onScreen, host.PlatformWindow is not null ? host.IsOnScreen : WindowHost.StartsOnScreen(window, host.IsHidden));
        Set(ref _assistiveTechnology, Accessibility.SemanticTree.IsSupported && host.Semantics is { HasAssistiveTechnology: true });
        _stateWaits = false;
        _host = host;
        if (_hasDirection)
            host.Direction = (LayoutDirection)_direction; // Set before the window opened.
        OnThemeChanged();
        OnDirectionChanged();
        UpdateTitleBar(window); // A window given its control is attached before its host holds the platform window.
        UpdateSafeArea(window);
    }

    /// <summary>The platform reported a change: the value is taken without being applied back.</summary>
    private void OnStateChanged(WindowState state)
    {
        Set(ref _state, (byte)state);
        UpdateTitleBar(); // Full screen hides the system's buttons.
    }

    private void OnResized(Size size)
    {
        Set(ref _size, size);
        UpdateTitleBar();
    }

    private void OnMoved()
    {
        if (_host?.PlatformWindow is { } window)
            Set(ref _position, window.Position);
    }
}
