using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>Size, position, state and the other window features, recorded and reported as a platform would.</summary>
public partial class TestWindow
{
    private WindowState _state;
    private bool _stateRead;
    private Point _position;
    private bool _positionRead;

    /// <inheritdoc/>
    public WindowState State
    {
        get
        {
            if (!_stateRead)
            {
                _state = Options.State;
                _stateRead = true;
            }

            return _state;
        }
    }

    /// <summary>How many times the core asked for a state.</summary>
    public int StateRequests { get; private set; }

    /// <summary>Whether the window stays on top: as it opened (<see cref="WindowOptions.AlwaysOnTop"/>), then as the core last set it.</summary>
    public bool AlwaysOnTop { get; private set; }

    /// <summary>The smallest content size allowed: as the window opened (<see cref="WindowOptions.MinSize"/>), then as the core last set it.</summary>
    public Size MinSize { get; private set; }

    /// <summary>The largest content size allowed: as the window opened (<see cref="WindowOptions.MaxSize"/>), then as the core last set it.</summary>
    public Size MaxSize { get; private set; }

    /// <summary>The window's title: as it opened (<see cref="WindowOptions.Title"/>), then as the core last set it.</summary>
    public string? Title { get; private set; }

    /// <summary>Whether the window accepts <see cref="BeginWindowDrag"/>; false by default, as on systems without such a move.</summary>
    public bool CanBeginWindowDrag { get; set; }

    /// <summary>How many times the core asked the system to start moving the window.</summary>
    public int BeginWindowDragRequests { get; private set; }

    /// <inheritdoc/>
    public bool BeginWindowDrag()
    {
        BeginWindowDragRequests++;
        return CanBeginWindowDrag;
    }

    /// <summary>How many times the core gave a press to the system (<see cref="AppWindow.GivePressToSystem"/>) and asked the window to let go of it.</summary>
    public int ReleasePressRequests { get; private set; }

    /// <inheritdoc/>
    public void ReleasePress() => ReleasePressRequests++;

    /// <summary>The backdrop: as the window opened (<see cref="WindowOptions.Backdrop"/>), then as the core last asked for it.</summary>
    public Backdrop Backdrop { get; private set; }

    /// <summary>
    /// How far the system's own window buttons are moved: as the window opened
    /// (<see cref="WindowOptions.WindowButtonsOffset"/>), then as the core last asked. The test window has no buttons of
    /// its own, so <see cref="SystemTitleBarControls"/> does not follow it.
    /// </summary>
    public Point WindowButtonsOffset { get; private set; }

    /// <summary>The features a window opens with, recorded as the values later requests replace.</summary>
    private void RecordOpeningFeatures(in WindowOptions options)
    {
        AlwaysOnTop = options.AlwaysOnTop;
        MinSize = options.MinSize;
        MaxSize = options.MaxSize;
        Title = options.Title;
        Backdrop = options.Backdrop;
        WindowButtonsOffset = options.WindowButtonsOffset;
        IsVisible = !options.Hidden;
    }

    /// <summary>
    /// Whether the window is shown: as it opened (hidden with <see cref="WindowOptions.Hidden"/>), then as the core last
    /// asked through <see cref="SetVisible"/> or <see cref="Activate"/>.
    /// </summary>
    public bool IsVisible { get; private set; }

    /// <summary>How many times the core hid or showed the window.</summary>
    public int VisibilityRequests { get; private set; }

    /// <summary>How many times the core asked to bring the window to the front (<see cref="Activate"/>).</summary>
    public int Activations { get; private set; }

    /// <inheritdoc/>
    public void SetVisible(bool visible)
    {
        VisibilityRequests++;
        IsVisible = visible;
        if (!visible && IsFocused)
            SetFocused(false); // A hidden window has no keyboard focus.
    }

    /// <inheritdoc/>
    /// <remarks>As a system that lets the application in front: shows the window, restores it if minimised, and focuses it.</remarks>
    public void Activate()
    {
        Activations++;
        IsVisible = true;
        if (State == WindowState.Minimized)
            UserSetsState(WindowState.Normal);
        if (!IsFocused)
            SetFocused(true);
    }

    /// <inheritdoc/>
    public Point Position
    {
        get
        {
            if (!_positionRead)
            {
                _position = Options.Position ?? new Point(100, 100);
                _positionRead = true;
            }

            return _position;
        }
    }

    /// <inheritdoc/>
    public Rect SystemTitleBarControls { get; set; }

    /// <summary>
    /// Whether the window may be full screen. When <see langword="false"/>, a request for it is refused as a browser refuses
    /// one: the state the window still has is reported.
    /// </summary>
    public bool AllowsFullScreen { get; set; } = true;

    /// <inheritdoc/>
    public void SetState(WindowState state)
    {
        StateRequests++;
        _ = State;
        if (state == WindowState.FullScreen && !AllowsFullScreen)
        {
            Events.OnStateChanged(_state);
            return;
        }

        if (state == _state)
            return;
        _state = state;
        Events.OnStateChanged(state);
    }

    /// <inheritdoc/>
    public void SetAlwaysOnTop(bool alwaysOnTop) => AlwaysOnTop = alwaysOnTop;

    /// <inheritdoc/>
    public void SetSizeLimits(Size minimum, Size maximum)
    {
        MinSize = minimum;
        MaxSize = maximum;
    }

    /// <inheritdoc/>
    public void SetContentSize(Size size) => Resize(size, Scale);

    /// <inheritdoc/>
    public void SetPosition(Point position)
    {
        _ = Position;
        _position = position;
        Events.OnMoved();
    }

    /// <inheritdoc/>
    public void SetTitle(string title) => Title = title;

    /// <inheritdoc/>
    public void SetBackdrop(in Backdrop backdrop) => Backdrop = backdrop;

    /// <inheritdoc/>
    public void SetWindowButtonsOffset(Point offset) => WindowButtonsOffset = offset;

    /// <summary>The user maximises, restores or minimises the window: the change is reported.</summary>
    public void UserSetsState(WindowState state)
    {
        _ = State;
        _state = state;
        Events.OnStateChanged(state);
    }

    /// <summary>The user moves the window.</summary>
    public void UserMoves(Point position)
    {
        _ = Position;
        _position = position;
        Events.OnMoved();
    }
}
