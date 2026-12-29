using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;
using Fuju.Platform;

namespace Fuju.Linux.X11;

/// <summary>Sizes, position, states, the title, custom title bars, backdrops and remembered placements of an X11 window.</summary>
/// <remarks>
/// <para>
/// <b>A window manager does the work.</b> Everything here except the position, the size and the title is a request to
/// the window manager through EWMH and ICCCM, so without one (a bare X server) states, size limits, always on top and
/// interactive moves have no effect; the window's position, size and title still change.
/// </para>
/// <para>
/// <b>Coordinates.</b> <see cref="IPlatformWindow.Position"/> is the content's top-left corner in logical pixels from the
/// top-left corner of the work area (<c>_NET_WORKAREA</c>, the whole screen without it), read with
/// <c>TranslateCoordinates</c>. X11 has one scale for the whole screen. A window given a position
/// (<see cref="WindowOptions.Position"/>, <see cref="SetPosition"/>, a remembered placement) gets <c>StaticGravity</c> and
/// <c>USPosition</c> in <c>WM_NORMAL_HINTS</c>, so that a reparenting window manager places its content, not its frame,
/// there. Moves are reported (<see cref="IWindowEvents.OnMoved"/>) from the window manager's synthetic
/// <c>ConfigureNotify</c> events, which carry root coordinates (ICCCM 4.1.5), or from real ones without a window manager.
/// </para>
/// <para>
/// <b>State.</b> Read from <c>_NET_WM_STATE</c> whenever it changes: <c>_NET_WM_STATE_HIDDEN</c> is minimised,
/// <c>_FULLSCREEN</c> full screen, both <c>_MAXIMIZED_VERT</c> and <c>_MAXIMIZED_HORZ</c> maximised. Maximising and full
/// screen are <c>_NET_WM_STATE</c> client messages, minimising is <c>WM_CHANGE_STATE</c> with <c>IconicState</c>, restoring
/// a minimised window maps it again. An initial state is set as the property (or <c>WM_HINTS</c>' initial state) before
/// the window is mapped, and maximised, full screen and always on top are asked for again once it is. Always on top is <c>_NET_WM_STATE_ABOVE</c>. Size limits are <c>WM_NORMAL_HINTS</c>' minimum and
/// maximum sizes; a window outside them is resized into them.
/// </para>
/// <para>
/// <b>Custom title bar.</b> <c>_MOTIF_WM_HINTS</c> asks the window manager for no decorations. A press on the drag area
/// (<see cref="FrameHit.Caption"/>), or within <see cref="ResizeBorder"/> logical pixels of an edge of a normal window,
/// ungrabs the pointer (the core and the XInput 2 implicit grabs) and asks the window manager for an interactive move or
/// resize (<c>_NET_WM_MOVERESIZE</c>); such presses are not reported to the core. Two presses on the drag area within the
/// double-click time toggle maximisation; a secondary press asks for the window menu (<c>_GTK_SHOW_WINDOW_MENU</c>,
/// which only some window managers answer). A release on the window button the press began on minimises, maximises (or
/// restores) or asks to close.
/// </para>
/// <para>
/// <b>Backdrops.</b> <see cref="Backdrop.Transparent"/> and <see cref="LinuxBackdrop.Blur"/> give a window with the screen's 32-bit ARGB visual
/// (from the Composite extension) and a premultiplied surface, on which the core's transparent clear lets what is behind
/// show through where a compositing manager runs; without one the transparent parts show black. The visual is chosen
/// when the window is created: a window created otherwise stays opaque, one created transparent can become opaque and
/// back. Without an ARGB visual the window is opaque. The blur is KWin's <c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>
/// (<c>X11Window.Material.cs</c>); elsewhere <see cref="LinuxWindow.GetMaterialSupport"/> reports none and the core paints
/// the solid background.
/// </para>
/// <para>
/// <b>Remembered placement</b> (see <see cref="PlacementStore"/>): the normal position and size, and the state, written
/// when the window closes. The normal geometry is the last one the window had while normal; a resize that arrives
/// together with a change of state (as maximising does) is not counted as normal.
/// </para>
/// </remarks>
internal sealed unsafe partial class X11Window : IWindowFeatureTarget
{
    /// <summary>The band along the edges of a window with a custom title bar that resizes it, in logical pixels.</summary>
    internal const int ResizeBorder = 6;

    private const uint IconicState = 3;
    private const uint NormalState = 1;

    private FramePart? _customFrame;    // A custom title bar's hints and pointer handling.
    private SurfacePart? _transparent;  // An ARGB visual, for a backdrop.
    private PlacementPart? _remembered; // A remembered placement.
    private StartupPart? _opening;      // A position, state or level to open with.

    // WM_NORMAL_HINTS, in device pixels; zero for none.
    private int _minWidth, _minHeight, _maxWidth, _maxHeight;
    private bool _positionHint;
    private bool _managed; // Mapped by a window manager, which owns _NET_WM_STATE from then on.

    // Where the content is in root coordinates (from configure events), and the geometry it had while normal.
    private int _rootX, _rootY;
    private bool _rootKnown;
    private int _normalX, _normalY, _normalWidth, _normalHeight;
    private int _previousX, _previousY, _previousWidth, _previousHeight;
    private long _lastGeometryChange;

    // ---- IPlatformWindow ----

    /// <inheritdoc />
    /// <remarks>See the remarks of this part: needs a window manager.</remarks>
    public void SetState(WindowState state)
    {
        if (IsClosed || IsPopup)
            return;
        RequestState(state);
        _display.Flush();
    }

    /// <inheritdoc />
    public void SetAlwaysOnTop(bool alwaysOnTop)
    {
        if (IsClosed || IsPopup)
            return;
        X11WindowAtoms atoms = _display.WindowAtoms;
        ChangeNetState(alwaysOnTop ? 1u : 0u, atoms.NetWmStateAbove, 0);
        _display.Flush();
    }

    /// <inheritdoc />
    public void SetSizeLimits(Size minimum, Size maximum)
    {
        if (IsClosed || IsPopup)
            return;
        RecordSizeLimits(minimum, maximum);
        WriteNormalHints();
        int width = Math.Max(_pixels.Width, _minWidth), height = Math.Max(_pixels.Height, _minHeight);
        if (_maxWidth > 0)
            width = Math.Min(width, _maxWidth);
        if (_maxHeight > 0)
            height = Math.Min(height, _maxHeight);
        if (width != _pixels.Width || height != _pixels.Height)
            ConfigureSize(width, height);
        _display.Flush();
    }

    /// <inheritdoc />
    /// <remarks>The new size is reported once the X server (or the window manager) has applied it.</remarks>
    public void SetContentSize(Size size)
    {
        if (IsClosed || IsPopup)
            return;
        if (State != WindowState.Normal)
            RequestState(WindowState.Normal);
        float scale = _display.Scale;
        ConfigureSize(Math.Max(1, (int)MathF.Round(size.Width * scale)), Math.Max(1, (int)MathF.Round(size.Height * scale)));
        _display.Flush();
    }

    /// <inheritdoc />
    /// <remarks>See the remarks of this part. Reads the position from the server (a round trip).</remarks>
    public Point Position
    {
        get
        {
            if (IsClosed || !_display.RootPosition(_id, out int x, out int y))
                return default;
            Rect area = _display.WorkArea();
            float scale = _display.Scale;
            return new Point((x - area.X) / scale, (y - area.Y) / scale);
        }
    }

    /// <inheritdoc />
    public void SetPosition(Point position)
    {
        if (IsClosed || IsPopup)
            return;
        if (!_positionHint)
        {
            _positionHint = true;
            WriteNormalHints();
        }
        ScreenPosition(position, out int x, out int y);
        uint* values = stackalloc uint[2];
        values[0] = (uint)x;
        values[1] = (uint)y;
        Xcb.ConfigureWindow(_connection, _id, XcbWindowing.ConfigWindowX | XcbWindowing.ConfigWindowY, values);
        _display.Flush();
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        if (IsClosed)
            return;
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(title ?? "");
        fixed (byte* p = utf8)
        {
            _display.SetProperty(_id, _display.Atoms.NetWmName, _display.Atoms.Utf8String, 8, (uint)utf8.Length, p);
            _display.SetProperty(_id, Xcb.AtomWmName, _display.Atoms.Utf8String, 8, (uint)utf8.Length, p);
        }
        _display.Flush();
    }

    /// <inheritdoc />
    /// <remarks>
    /// <c>_GTK_THEME_VARIANT</c> (<c>dark</c> or <c>light</c>), which Mutter, Metacity and other window managers follow for
    /// the decorations they draw around the window.
    /// </remarks>
    public void SetAppearance(bool isDark)
    {
        if (IsClosed)
            return;
        ReadOnlySpan<byte> variant = isDark ? "dark"u8 : "light"u8;
        fixed (byte* p = variant)
            _display.SetProperty(_id, _display.WindowAtoms.GtkThemeVariant, _display.Atoms.Utf8String, 8, (uint)variant.Length, p);
        _display.Flush();
    }

    /// <inheritdoc />
    /// <remarks>
    /// A window created transparent switches between transparent and opaque composition; one created otherwise has no
    /// ARGB visual and stays opaque (see the remarks of this part).
    /// </remarks>
    public void SetBackdrop(in Backdrop backdrop)
    {
        if (IsClosed || WindowRenderer is null || _colormap == 0)
            return;
        WindowRenderer.SetTransparent(backdrop.IsTransparent || backdrop.Linux == LinuxBackdrop.Blur);
        RequestFrame();
    }

    // ---- From the display (every window) ----

    /// <summary>
    /// A <c>ConfigureNotify</c>: where the window is. Synthetic events (the window manager's, ICCCM 4.1.5) and those of
    /// a window without a window manager carry root coordinates; a real one under a reparenting window manager is
    /// relative to its frame, so the root position is asked for (a round trip; these come with resizes).
    /// </summary>
    public void OnConfigurePosition(short x, short y, ushort width, ushort height, bool synthetic)
    {
        int rootX = x, rootY = y;
        if (IsPopup)
        {
            _rootX = rootX;
            _rootY = rootY;
            _rootKnown = true;
            return; // Popups are placed by the platform itself.
        }
        if (!synthetic && _display.HasWindowManager && !_display.RootPosition(_id, out rootX, out rootY))
            return;
        bool moved = !_rootKnown || rootX != _rootX || rootY != _rootY;
        if (State == WindowState.Normal && (moved || width != _normalWidth || height != _normalHeight))
        {
            _previousX = _normalX;
            _previousY = _normalY;
            _previousWidth = _normalWidth;
            _previousHeight = _normalHeight;
            _normalX = rootX;
            _normalY = rootY;
            _normalWidth = width;
            _normalHeight = height;
            _lastGeometryChange = Environment.TickCount64;
        }
        _rootX = rootX;
        _rootY = rootY;
        _rootKnown = true;
        if (!moved)
            return; // Under a window manager, the first position known (where it placed the window) counts as a move.
        RequestPopupsClose(); // The owner moved: its popups are dismissed.
        ReportMoved();
    }

    /// <summary>Where the window was created, in root coordinates: without a window manager, where it is.</summary>
    private void InitializeRootPosition(int x, int y)
    {
        _normalWidth = _pixels.Width;
        _normalHeight = _pixels.Height;
        if (_display.HasWindowManager)
            return;
        _rootX = _normalX = x;
        _rootY = _normalY = y;
        _rootKnown = true;
    }

    /// <summary>A property of the window changed.</summary>
    public void OnPropertyChanged(uint atom)
    {
        // Until a window manager has mapped the window, the property is the window's own request, not its state.
        if (!_managed || IsPopup || atom == 0 || atom != _display.WindowAtoms.NetWmState)
            return;
        WindowState state = ReadState();
        if (state == State)
            return;
        if (State == WindowState.Normal && Environment.TickCount64 - _lastGeometryChange < 100)
        {
            // The resize that came with the change (a maximisation) is not the normal geometry.
            _normalX = _previousX;
            _normalY = _previousY;
            _normalWidth = _previousWidth;
            _normalHeight = _previousHeight;
        }
        RequestPopupsClose();
        ReportState(state);
    }

    /// <summary>The window was mapped: under a window manager, its state is read from now on (and once now).</summary>
    private void OnMappedState()
    {
        if (_managed || IsPopup || !_display.HasWindowManager)
            return;
        _managed = true;
        OnPropertyChanged(_display.WindowAtoms.NetWmState);
    }

    private WindowState ReadState()
    {
        X11WindowAtoms atoms = _display.WindowAtoms;
        byte[]? value = _display.ReadProperty(_id, atoms.NetWmState, Xcb.AtomAtom, out _);
        if (value is null)
            return WindowState.Normal;
        bool hidden = false, fullscreen = false, vertical = false, horizontal = false;
        foreach (uint atom in MemoryMarshal.Cast<byte, uint>(value))
        {
            hidden |= atom == atoms.NetWmStateHidden;
            fullscreen |= atom == atoms.NetWmStateFullscreen;
            vertical |= atom == atoms.NetWmStateMaximizedVert;
            horizontal |= atom == atoms.NetWmStateMaximizedHorz;
        }
        return hidden ? WindowState.Minimized : fullscreen ? WindowState.FullScreen : vertical && horizontal ? WindowState.Maximized : WindowState.Normal;
    }

    // ---- Requests ----

    private void RequestState(WindowState state)
    {
        X11WindowAtoms atoms = _display.WindowAtoms;
        if (state != WindowState.Minimized && State == WindowState.Minimized)
            Xcb.MapWindow(_connection, _id); // ICCCM: mapping an iconic window makes it normal.
        switch (state)
        {
            case WindowState.Normal:
                ChangeNetState(0, atoms.NetWmStateFullscreen, 0);
                ChangeNetState(0, atoms.NetWmStateMaximizedVert, atoms.NetWmStateMaximizedHorz);
                break;
            case WindowState.Maximized:
                ChangeNetState(0, atoms.NetWmStateFullscreen, 0);
                ChangeNetState(1, atoms.NetWmStateMaximizedVert, atoms.NetWmStateMaximizedHorz);
                break;
            case WindowState.FullScreen:
                ChangeNetState(1, atoms.NetWmStateFullscreen, 0);
                break;
            case WindowState.Minimized:
                _display.SendClientMessage(_display.Root, _id, atoms.WmChangeState,
                    Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect, IconicState);
                break;
        }
    }

    /// <summary>A <c>_NET_WM_STATE</c> request: action 0 removes, 1 adds, 2 toggles; source 1, an application.</summary>
    private void ChangeNetState(uint action, uint first, uint second) =>
        _display.SendClientMessage(_display.Root, _id, _display.WindowAtoms.NetWmState,
            Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect, action, first, second, 1);

    /// <summary>
    /// Root coordinates for a position: from the work area's corner at the screen's scale, moved so that the window
    /// lies inside the work area where it fits (a position off the screen is moved onto it).
    /// </summary>
    private void ScreenPosition(Point position, out int x, out int y)
    {
        Rect area = _display.WorkArea();
        float scale = _display.Scale;
        x = (int)MathF.Round(area.X + position.X * scale);
        y = (int)MathF.Round(area.Y + position.Y * scale);
        x = Math.Max((int)area.X, Math.Min(x, (int)(area.X + area.Width) - _pixels.Width));
        y = Math.Max((int)area.Y, Math.Min(y, (int)(area.Y + area.Height) - _pixels.Height));
    }

    private void ConfigureSize(int width, int height)
    {
        uint* values = stackalloc uint[2];
        values[0] = (uint)width;
        values[1] = (uint)height;
        Xcb.ConfigureWindow(_connection, _id, Xcb.ConfigWindowWidth | Xcb.ConfigWindowHeight, values);
    }

    private void RecordSizeLimits(Size minimum, Size maximum)
    {
        float scale = _display.Scale;
        _minWidth = Math.Max(0, (int)MathF.Ceiling(minimum.Width * scale));
        _minHeight = Math.Max(0, (int)MathF.Ceiling(minimum.Height * scale));
        _maxWidth = maximum.Width > 0 ? Math.Max(_minWidth, (int)MathF.Floor(maximum.Width * scale)) : 0;
        _maxHeight = maximum.Height > 0 ? Math.Max(_minHeight, (int)MathF.Floor(maximum.Height * scale)) : 0;
    }

    /// <summary>Writes <c>WM_NORMAL_HINTS</c> (ICCCM 4.1.2.3) from the size limits and the position hint.</summary>
    private void WriteNormalHints()
    {
        const uint USPosition = 1, PPosition = 4, PMinSize = 16, PMaxSize = 32, PWinGravity = 512;
        uint* hints = stackalloc uint[18];
        new Span<uint>(hints, 18).Clear();
        if (_positionHint)
        {
            hints[0] |= USPosition | PPosition | PWinGravity;
            hints[17] = XcbWindowing.GravityStatic;
        }
        if (_minWidth > 0 || _minHeight > 0)
        {
            hints[0] |= PMinSize;
            hints[5] = (uint)_minWidth;
            hints[6] = (uint)_minHeight;
        }
        if (_maxWidth > 0 || _maxHeight > 0)
        {
            hints[0] |= PMaxSize;
            hints[7] = (uint)(_maxWidth > 0 ? _maxWidth : 32767);
            hints[8] = (uint)(_maxHeight > 0 ? _maxHeight : 32767);
        }
        const uint WmNormalHints = 40, WmSizeHints = 41;
        _display.SetProperty(_id, WmNormalHints, WmSizeHints, 32, 18, hints);
    }

    // ---- The features, applied only when the options ask (see WindowOptions.ApplyFeatures); before the window exists ----

    void IWindowFeatureTarget.UseCustomTitleBar() => _customFrame = new CustomFrame(this);

    void IWindowFeatureTarget.UseBackdrop(in Backdrop backdrop)
    {
        if (backdrop.IsTransparent || backdrop.Linux == LinuxBackdrop.Blur)
        {
            _transparent = new ArgbSurface(this);
            Materials = new BlurProperties(this); // KWin's blur behind a region, on the ARGB visual.
        }
    }

    void IWindowFeatureTarget.UseSizeLimits(Size minimum, Size maximum)
    {
        RecordSizeLimits(minimum, maximum);
        Opening().Limits = true;
        int width = Math.Max(_pixels.Width, _minWidth), height = Math.Max(_pixels.Height, _minHeight);
        if (_maxWidth > 0)
            width = Math.Min(width, _maxWidth);
        if (_maxHeight > 0)
            height = Math.Min(height, _maxHeight);
        SetInitialPixels(width, height);
    }

    void IWindowFeatureTarget.UsePosition(Point position) => Opening().Position = position;

    void IWindowFeatureTarget.UseAlwaysOnTop() => Opening().Above = true;

    void IWindowFeatureTarget.UsePlacementKey(string key)
    {
        _remembered = new RememberedPlacement(this, key);
        if (!PlacementStore.TryRead(Platform, key, out SavedPlacement saved))
            return;
        float scale = _display.Scale;
        OpeningState opening = Opening();
        SetInitialPixels(Math.Max(1, (int)MathF.Round(saved.Width * scale)), Math.Max(1, (int)MathF.Round(saved.Height * scale)));
        if (saved.HasPosition)
            opening.Position = new Point(saved.X, saved.Y);
        opening.State = saved.State == WindowState.Minimized ? WindowState.Normal : saved.State;
        opening.StateRestored = true;
    }

    void IWindowFeatureTarget.UseState(WindowState state)
    {
        OpeningState opening = Opening();
        if (!opening.StateRestored)
            opening.State = state;
    }

    private OpeningState Opening() => (OpeningState)(_opening ??= new OpeningState(this));

    private void SetInitialPixels(int width, int height)
    {
        _pixels = new PixelSize(width, height);
        float scale = _display.Scale;
        InitializeGeometry(new Size(width / scale, height / scale), scale, _pixels);
    }

    private abstract class StartupPart
    {
        /// <summary>Where to create the window, in root coordinates.</summary>
        public abstract void CreationPosition(ref int x, ref int y);

        /// <summary>After the window and its properties exist, before it is mapped.</summary>
        public abstract void BeforeMap();

        /// <summary>Once mapped: asks again, with client messages, for a state the window manager may have missed.</summary>
        public abstract void AfterMap();
    }

    private sealed class OpeningState(X11Window window) : StartupPart
    {
        public Point? Position;
        public WindowState State;
        public bool StateRestored;
        public bool Above;
        public bool Limits;

        public override void CreationPosition(ref int x, ref int y)
        {
            if (Position is not { } position)
                return;
            window.ScreenPosition(position, out x, out y);
        }

        public override void BeforeMap() => window.ApplyOpening(Position is not null, State, Above, Limits);

        public override void AfterMap()
        {
            // Adding a state the window already has changes nothing, so asking again is safe.
            if (!window._display.HasWindowManager)
                return;
            if (State is WindowState.Maximized or WindowState.FullScreen)
                window.RequestState(State);
            if (Above)
                window.ChangeNetState(1, window._display.WindowAtoms.NetWmStateAbove, 0);
            State = WindowState.Normal;
            Above = false;
            window._display.Flush();
        }
    }

    private void ApplyOpening(bool positioned, WindowState state, bool above, bool limits)
    {
        _positionHint |= positioned;
        if (positioned || limits)
            WriteNormalHints();
        X11WindowAtoms atoms = _display.WindowAtoms;
        uint* states = stackalloc uint[4];
        uint count = 0;
        if (state == WindowState.Maximized)
        {
            states[count++] = atoms.NetWmStateMaximizedVert;
            states[count++] = atoms.NetWmStateMaximizedHorz;
        }
        else if (state == WindowState.FullScreen)
        {
            states[count++] = atoms.NetWmStateFullscreen;
        }
        if (above)
            states[count++] = atoms.NetWmStateAbove;
        if (count > 0)
            _display.SetProperty(_id, atoms.NetWmState, Xcb.AtomAtom, 32, count, states);
        if (state == WindowState.Minimized)
        {
            // WM_HINTS: InputHint | StateHint, input true, initial state IconicState.
            uint* hints = stackalloc uint[9];
            new Span<uint>(hints, 9).Clear();
            hints[0] = 1 | 2;
            hints[1] = 1;
            hints[2] = IconicState;
            _display.SetProperty(_id, Xcb.AtomWmHints, Xcb.AtomWmHints, 32, 9, hints);
        }
    }

    private abstract class SurfacePart
    {
        /// <summary>The ARGB visual, its depth and a colormap for it; false where the screen has none.</summary>
        public abstract bool ChooseVisual(out uint visual, out byte depth, out uint colormap);
    }

    private sealed class ArgbSurface(X11Window window) : SurfacePart
    {
        public override bool ChooseVisual(out uint visual, out byte depth, out uint colormap) =>
            window._display.TryArgbVisual(out visual, out depth, out colormap);
    }

    private abstract class PlacementPart
    {
        public abstract void Save();
    }

    private sealed class RememberedPlacement(X11Window window, string key) : PlacementPart
    {
        public override void Save() => window.SavePlacement(key);
    }

    private void SavePlacement(string key)
    {
        if (_id == 0)
            return;
        float scale = _display.Scale;
        Rect area = _display.WorkArea();
        SavedPlacement saved = new() { State = State, Width = (int)MathF.Round(_pixels.Width / scale), Height = (int)MathF.Round(_pixels.Height / scale) };
        if (_normalWidth > 0 && (State != WindowState.Normal || _rootKnown))
        {
            saved.HasPosition = true;
            saved.X = (int)MathF.Round((_normalX - area.X) / scale);
            saved.Y = (int)MathF.Round((_normalY - area.Y) / scale);
            saved.Width = (int)MathF.Round(_normalWidth / scale);
            saved.Height = (int)MathF.Round(_normalHeight / scale);
        }
        else if (_display.RootPosition(_id, out int x, out int y))
        {
            saved.HasPosition = true;
            saved.X = (int)MathF.Round((x - area.X) / scale);
            saved.Y = (int)MathF.Round((y - area.Y) / scale);
        }
        PlacementStore.Write(Platform, key, saved);
    }

    private abstract class FramePart
    {
        /// <summary>Before the window is mapped: asks for no decorations.</summary>
        public abstract void BeforeMap();

        /// <summary>A button press or release over the content; true if the title bar took it (it is not reported).</summary>
        public abstract bool Intercept(uint button, bool pressed, uint time, Point position, KeyModifiers modifiers);
    }

    private sealed class CustomFrame(X11Window window) : FramePart
    {
        private FrameHit _pressed;
        private uint _lastCaptionPress;
        private bool _swallowRelease;

        public override void BeforeMap() => window.RemoveDecorations();

        public override bool Intercept(uint button, bool pressed, uint time, Point position, KeyModifiers modifiers) =>
            window.InterceptTitleBar(button, pressed, time, position, ref _pressed, ref _lastCaptionPress, ref _swallowRelease);
    }

    private void RemoveDecorations()
    {
        // _MOTIF_WM_HINTS: flags MWM_HINTS_DECORATIONS, decorations none.
        uint* hints = stackalloc uint[5];
        new Span<uint>(hints, 5).Clear();
        hints[0] = 2;
        uint atom = _display.WindowAtoms.MotifWmHints;
        _display.SetProperty(_id, atom, atom, 32, 5, hints);
    }

    private bool InterceptTitleBar(uint button, bool pressed, uint time, Point position, ref FrameHit pressedHit, ref uint lastCaptionPress, ref bool swallowRelease)
    {
        if (button is not (1 or 3))
            return false;
        if (!pressed)
        {
            if (swallowRelease)
            {
                swallowRelease = false;
                return true;
            }
            if (button == 1 && pressedHit != FrameHit.Client)
            {
                FrameHit was = pressedHit;
                pressedHit = FrameHit.Client;
                if (HitTestFrame(position) == was)
                    ActOnButton(was);
            }
            return false;
        }

        // A press the window manager took ended without a release here.
        swallowRelease = false;

        // The resize band along the edges of a normal window, then what the core says.
        if (button == 1 && State == WindowState.Normal && EdgeAt(position) is { } edge)
        {
            RequestPopupsClose();
            StartMoveResize(edge, button, time);
            swallowRelease = true;
            return true;
        }
        FrameHit hit = HitTestFrame(position);
        if (hit == FrameHit.Caption)
        {
            RequestPopupsClose(); // The press is the window manager's: the core does not see it.
            swallowRelease = true;
            if (button == 1)
            {
                if (lastCaptionPress != 0 && time - lastCaptionPress <= DoubleClickTime)
                {
                    lastCaptionPress = 0;
                    RequestState(State == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
                }
                else
                {
                    lastCaptionPress = time == 0 ? 1 : time;
                    StartMoveResize(8, button, time); // _NET_WM_MOVERESIZE_MOVE
                }
            }
            else
            {
                Ungrab(time);
                _display.SendClientMessage(_display.Root, _id, _display.WindowAtoms.GtkShowWindowMenu,
                    Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect,
                    _display.LastPressDevice, (uint)_display.LastPressRootX, (uint)_display.LastPressRootY);
            }
            _display.Flush();
            return true;
        }
        pressedHit = button == 1 && hit is FrameHit.MinimizeButton or FrameHit.MaximizeButton or FrameHit.CloseButton ? hit : FrameHit.Client;
        return false;
    }

    /// <summary>The mouse button of the press the core was told of, while it is held; 0 when none is.</summary>
    private uint _heldButton;

    /// <inheritdoc />
    /// <remarks>
    /// While a mouse button pressed on the window is held, the pointer is ungrabbed and the window manager asked for
    /// an interactive move (<c>_NET_WM_MOVERESIZE_MOVE</c>) with that button, as for a press on a drag area. A finger
    /// cannot start it: X11's touch events have no such request. The press is let go of first, by
    /// <see cref="ReleasePress"/>.
    /// </remarks>
    public bool BeginWindowDrag()
    {
        if (IsClosed || IsPopup || _id == 0 || _heldButton == 0 || !_display.HasWindowManager)
            return false;
        uint button = _heldButton;
        RequestPopupsClose();
        ReleasePress();
        SendMoveResize(8, button); // _NET_WM_MOVERESIZE_MOVE
        _display.Flush();
        return true;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A held mouse button is forgotten, and the pointer's grabs (the core grab and XInput 2's implicit grab of the
    /// press) are let go of, so that another client (the window manager) can take the pointer. A finger holds nothing
    /// here that needs letting go.
    /// </remarks>
    public void ReleasePress()
    {
        if (IsClosed || _heldButton == 0)
            return;
        _heldButton = 0;
        Ungrab(_display.LastInputTime);
        _display.Flush();
    }

    /// <summary>The <c>_NET_WM_MOVERESIZE</c> direction for a point in the resize band, or null.</summary>
    private uint? EdgeAt(Point p)
    {
        Size size = Size;
        bool left = p.X < ResizeBorder, right = p.X >= size.Width - ResizeBorder;
        bool top = p.Y < ResizeBorder, bottom = p.Y >= size.Height - ResizeBorder;
        if (top)
            return left ? 0u : right ? 2u : 1u;
        if (bottom)
            return left ? 6u : right ? 4u : 5u;
        if (left)
            return 7u;
        if (right)
            return 3u;
        return null;
    }

    private void StartMoveResize(uint direction, uint button, uint time)
    {
        Ungrab(time);
        SendMoveResize(direction, button);
        _display.Flush();
    }

    /// <summary>Asks the window manager for an interactive move or resize with <paramref name="button"/>; the pointer must be ungrabbed.</summary>
    private void SendMoveResize(uint direction, uint button) =>
        _display.SendClientMessage(_display.Root, _id, _display.WindowAtoms.NetWmMoveResize,
            Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect,
            (uint)_display.LastPressRootX, (uint)_display.LastPressRootY, direction, button, 1);

    /// <summary>Gives up the pointer grab of the press, so that the window manager can take the pointer.</summary>
    private void Ungrab(uint time)
    {
        if (!XcbWindowing.Load())
            return;
        XcbWindowing.UngrabPointer(_connection, time);
        if (XcbWindowing.InputXiUngrabDevice != null && _display.LastPressDevice != 0)
            XcbWindowing.InputXiUngrabDevice(_connection, time, _display.LastPressDevice);
    }

    private void ActOnButton(FrameHit button)
    {
        switch (button)
        {
            case FrameHit.MinimizeButton:
                RequestState(WindowState.Minimized);
                break;
            case FrameHit.MaximizeButton:
                RequestState(State == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
                break;
            case FrameHit.CloseButton:
                RequestClose();
                return;
        }
        _display.Flush();
    }
}
