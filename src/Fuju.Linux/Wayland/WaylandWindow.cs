using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Linux.Xkb;
using Fuju.Platform;
using Fuju.Wgpu;

namespace Fuju.Linux.Wayland;

/// <summary>
/// An <c>xdg_toplevel</c> window on a Wayland compositor whose content surface is presented by a
/// <see cref="WgpuRenderer"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Scale.</b> With <c>wp_fractional_scale_v1</c> and <c>wp_viewporter</c>, the compositor's preferred scale (in
/// 120ths) is the window's scale; the buffer is <c>round(size × scale)</c> device pixels and the viewport maps it onto
/// the logical size, with a buffer scale of 1. Without fractional scaling, the scale is the integer
/// <c>wl_surface.preferred_buffer_scale</c> (still through the viewport where there is one, else through
/// <c>set_buffer_scale</c>).
/// </para>
/// <para>
/// <b>Frames.</b> Before each frame the window asks for a <c>wl_surface.frame</c> callback, which the renderer's
/// present commits. Further frames wait for that callback, so a window that keeps drawing draws once per compositor
/// refresh, and one that the compositor hides (minimised, on another workspace) stops being given frames. When the
/// core presents nothing in a frame, the window commits the surface itself so that the callback still arrives; before
/// the first present the surface is not mapped and gets no callbacks, so the next frame does not wait.
/// </para>
/// <para>
/// <b>The first scale.</b> Compositors report a surface's preferred scale once it is shown on an output, which is
/// after its first frame: a window starts at the scale 1 (or what the compositor said before mapping it) and reports
/// the output's scale through <see cref="IWindowEvents.OnResize"/> right after its first frame.
/// </para>
/// <para>
/// <b>Decorations.</b> Server-side through <c>xdg-decoration</c> where the compositor offers it; otherwise, or when the
/// compositor asks for client-side decorations, the platform's own minimal frame (<see cref="ClientDecorations"/>).
/// </para>
/// <para>
/// <b>Popups, features.</b> Popups are <c>xdg_popup</c>s (<c>WaylandWindow.Popup.cs</c>); sizes, states, title bars,
/// backdrops and remembered placements are in <c>WaylandWindow.Features.cs</c>.
/// </para>
/// <para>
/// <b>Activation.</b> Wayland lets a client neither take nor refuse the keyboard focus:
/// <see cref="WindowOptions.ShowInactive"/> has no effect, and whether a new window is focused is the compositor's
/// policy (every common compositor focuses it). An open window asks for the focus through <c>xdg_activation_v1</c>
/// (<c>WaylandWindow.Visibility.cs</c>).
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandWindow : LinuxWindow
{
    private readonly WaylandDisplay _display;
    private readonly Listener _listener;
    private nint _surface;
    private nint _xdgSurface;

    /// <inheritdoc />
    protected override nint NativeId => _surface;

    private nint _toplevel;

    /// <summary>The serial of the last pointer button press or touch down on the window, which the seat records.</summary>
    internal uint PressSerial { get; set; }

    private WaylandNative? _native;

    /// <inheritdoc />
    public Fuju.Platform.NativeWindow? Native => _native ??= new WaylandNative(this);

    private sealed class WaylandNative(WaylandWindow window) : WaylandNativeWindow
    {
        public override nint Display => window._display.Display;

        public override nint Surface => window.IsClosed ? 0 : window._surface;

        public override nint Toplevel => window.IsClosed ? 0 : window._toplevel;

        public override nint Seat => window._display.Seat?.Proxy ?? 0;

        public override uint PressSerial => window.PressSerial;
    }
    private nint _decoration;
    private nint _viewport;
    private nint _fractionalScale;
    private nint _frameCallback;
    private ClientDecorations? _frame;
    private bool _wantsClientDecorations;
    private bool _dark; // The content's theme is dark (SetAppearance): the frame's shade.
    private string _title = "";

    // Geometry: logical content size, the scale in 120ths (fractional) or the integer buffer scale.
    private int _width;
    private int _height;
    private int _scale120;
    private int _bufferScale = 1;
    private bool _configured;

    // The pending toplevel configure.
    private int _pendingWidth;
    private int _pendingHeight;
    private bool _pendingMaximized;
    private bool _pendingFullscreen;
    private bool _pendingTiled;
    private bool _pendingActivated;
    private bool _pendingSuspended;

    public WaylandWindow(WaylandDisplay display, in WindowOptions options, IWindowEvents events)
        : base(display.Platform, events)
    {
        _display = display;
        _listener = new Listener(this);
        _width = Math.Max(1, (int)MathF.Round(options.Size.Width));
        _height = Math.Max(1, (int)MathF.Round(options.Size.Height));
        _title = options.Title ?? "";

        CreateSurface();
        _xdgSurface = XdgWmBase.GetXdgSurface(display.WmBase, _surface);
        _listener.Listen(_xdgSurface);
        _toplevel = XdgSurface.GetToplevel(_xdgSurface);
        _listener.Listen(_toplevel);
        fixed (byte* title = WaylandCursor.Utf8Z(_title))
            XdgToplevel.SetTitle(_toplevel, title);
        fixed (byte* appId = WaylandCursor.Utf8Z(DesktopApplicationId.Value))
            XdgToplevel.SetAppId(_toplevel, appId);

        // Before the initial commit: what the features ask of the first configure (sizes, a state, the decorations).
        options.ApplyFeatures(this);
        _normalWidth = _width; // Until a normal configure says otherwise (a window may open maximised).
        _normalHeight = _height;

        if (display.DecorationManager != 0)
        {
            _decoration = ZxdgDecorationManagerV1.GetToplevelDecoration(display.DecorationManager, _toplevel);
            _listener.Listen(_decoration);
            ZxdgToplevelDecorationV1.SetMode(_decoration, _customFrame is not null ? ZxdgToplevelDecorationV1.Mode.ClientSide : ZxdgToplevelDecorationV1.Mode.ServerSide);
        }
        else
        {
            _wantsClientDecorations = true;
        }

        // The initial commit, without a buffer, asks for the first configure; wait for it, so that the window starts
        // with the size and scale the compositor chose.
        WlSurface.Commit(_surface);
        for (int i = 0; i < 16 && !_configured && !Platform.HasPendingError; i++)
            display.Roundtrip();
        if (!_configured)
            throw new InvalidOperationException("The Wayland compositor did not configure the new window.");

        if (_wantsClientDecorations)
            EnsureClientDecorations();
        _frame?.SetStates(_pendingMaximized, _pendingFullscreen, _pendingTiled, _pendingActivated);
        ApplyConfiguredSize();
        InitializeState(ConfiguredState);
        InitializeOcclusion(_pendingSuspended);
        PixelSize pixels = ComputePixelSize();
        ApplySurfaceScale();
        InitializeGeometry(new Size(_width, _height), CurrentScale, pixels);
        _frame?.Update(_xdgSurface, _width, _height, CursorScale);

        CreateRenderer(pixels, transparent: _transparent is not null);
        if (_hidden)
            HoldFrames(true); // Configured but never given a buffer: not mapped until it shows.
    }

    /// <summary>The <c>wl_surface</c> and, where the compositor has them, its viewport and fractional scale.</summary>
    private void CreateSurface()
    {
        _surface = WlCompositor.CreateSurface(_display.Compositor);
        _listener.Listen(_surface);
        if (_display.Viewporter != 0)
            _viewport = WpViewporter.GetViewport(_display.Viewporter, _surface);
        if (_display.FractionalScaleManager != 0 && _viewport != 0)
        {
            _fractionalScale = WpFractionalScaleManagerV1.GetFractionalScale(_display.FractionalScaleManager, _surface);
            _listener.Listen(_fractionalScale);
        }
    }

    /// <summary>The renderer on the surface; a transparent one composites with premultiplied alpha where offered.</summary>
    private void CreateRenderer(PixelSize pixels, bool transparent)
    {
        Fuju.Wgpu.Interop.WGPUSurface gpuSurface = _display.CreateSurface(_surface);
        WindowRenderer = WgpuRenderer.ForSurface(_display.Gpu!, gpuSurface, pixels, PresentModes.For(LinuxBackend.Wayland), transparent);
    }

    /// <summary>The <c>wl_surface</c> the renderer presents to.</summary>
    public nint ContentSurface => _surface;

    /// <summary>The <c>xdg_toplevel</c>, for tests.</summary>
    internal nint Toplevel => _toplevel;

    /// <summary>The platform's own frame, when the window has client-side decorations.</summary>
    internal ClientDecorations? Decorations => _frame;

    /// <summary>The integer scale for cursor images and the decoration buffer: the window's scale rounded up.</summary>
    public int CursorScale => Math.Max(1, (int)MathF.Ceiling(CurrentScale - 0.001f));

    /// <summary>The text input state the core set last.</summary>
    public TextInputState TextInputState => TextInput;

    private float CurrentScale => _scale120 > 0 ? _scale120 / 120f : _bufferScale;

    /// <summary>Whether <paramref name="surface"/> is this window's content surface.</summary>
    public bool IsContentSurface(nint surface) => surface != 0 && surface == _surface;

    /// <summary>Whether <paramref name="surface"/> belongs to this window: its content or its frame.</summary>
    public bool Owns(nint surface) => surface != 0 && (surface == _surface || (_frame is not null && surface == _frame.Surface));

    // ---- From the seat ----

    public void OnPointer(PointerEventKind kind, Point position, PointerButton button, int clickCount, KeyModifiers modifiers)
    {
        if (_customFrame is { } frame && frame.Intercept(kind, position, button, clickCount))
            return;
        ReportPointer(new PointerEvent(kind, position, button) { ClickCount = clickCount, Modifiers = modifiers });
    }

    public void OnScroll(in ScrollEvent scrollEvent) => ReportScroll(scrollEvent);

    public void OnKeyPress(in KeyEvent keyEvent, uint keycode, uint keysym, XkbKeyboard keyboard) =>
        ReportKeyPress(keyEvent, keycode, keysym, keyboard);

    public void OnKeyRelease(in KeyEvent keyEvent, uint keycode, uint keysym, XkbKeyboard keyboard) =>
        ReportKeyRelease(keyEvent, keycode, keysym, keyboard);

    public void OnKeyboardFocus(bool focused) => ReportFocus(focused);

    public void OnDecorationPointer(nint surface, Point position, uint button, bool pressed, uint serial)
    {
        WaylandSeat? seat = _display.Seat;
        if (_frame is null || seat is null || surface != _frame.Surface)
            return;
        if (pressed)
            RequestPopupsClose(); // A press on the frame is outside the content; the core cannot see it.
        CursorShape shape = _frame.Pointer(position, button, pressed, serial, seat, _toplevel);
        seat.ApplyDecorationCursor(shape, CursorScale);
    }

    public void OnDecorationLeave() => _frame?.Leave();

    public void OnDecorationCloseClicked() => ReportCloseRequested();

    /// <summary>The input method accepted text; any composition ends after it.</summary>
    public void OnInputMethodCommit(string text, bool endComposition)
    {
        // The contract orders accepted text before the end of its composition; a preedit that follows in the same
        // update starts a new composition.
        _ = endComposition;
        CommitText(text);
    }

    /// <summary>The input method's preedit changed; an empty one ends the composition without text.</summary>
    public void OnInputMethodPreedit(string text, int selectionStart, int selectionLength) =>
        UpdateComposition(text, selectionStart, selectionLength, platform: false);

    /// <summary>The compositor took the input method away with the focus: a composition is discarded.</summary>
    public void OnTextInputLeft()
    {
        if (IsComposing)
            DiscardComposition();
    }

    // ---- LinuxWindow ----

    protected override XkbKeyboard? ComposeKeyboard => _display.Seat?.KeyboardWindow == this ? _display.Seat.Keyboard : null;

    protected override void BeforeFrame()
    {
        if (_frameCallback != 0 || _surface == 0)
            return;
        _frameCallback = WlSurface.Frame(_surface);
        _listener.Listen(_frameCallback);
        SetThrottled();
    }

    protected override void AfterFrame(bool presented)
    {
        if (presented)
        {
            _stateRequests?.AfterPresent();
            ActivateIfShownForIt();
        }
        if (presented || _surface == 0)
            return;
        if ((WindowRenderer?.Presents ?? 0) == _presentsWhenUnmapped)
        {
            // Not mapped yet (nothing was ever presented): compositors fire no frame callbacks for a surface without
            // a buffer, so the next frame must not wait for this one's.
            if (_frameCallback != 0)
                WaylandClient.ProxyDestroy(_frameCallback);
            _frameCallback = 0;
            ReleaseThrottle();
            return;
        }
        // The frame callback goes live with the next commit; without a present, commit now so that it still fires.
        WlSurface.Commit(_surface);
        _display.Flush();
    }

    protected override void ApplyCursor(CursorShape cursor) => _display.Seat?.ApplyCursor(this, cursor);

    protected override void ApplyTextInput(in TextInputState state, bool wasActive) =>
        _display.Seat?.TextInput?.Update(this, state);

    protected override void DestroyNative()
    {
        WindowRenderer?.ReleaseSurface();
        if (_activationToken != 0)
            XdgActivationTokenV1.Destroy(_activationToken);
        _activationToken = 0;
        _display.Seat?.OnWindowDestroyed(this);
        _display.OnWindowDestroyed(this);
        if (_frameCallback != 0)
            WaylandClient.ProxyDestroy(_frameCallback);
        _frameCallback = 0;
        _frame?.Dispose();
        _frame = null;
        _remembered?.Save();
        _popupRole?.Destroy();
        if (_decoration != 0)
            ZxdgToplevelDecorationV1.Destroy(_decoration);
        _decoration = 0;
        if (_toplevel != 0)
            XdgToplevel.Destroy(_toplevel);
        _toplevel = 0;
        if (_xdgSurface != 0)
            XdgSurface.Destroy(_xdgSurface);
        _xdgSurface = 0;
        if (_fractionalScale != 0)
            WpFractionalScaleV1.Destroy(_fractionalScale);
        _fractionalScale = 0;
        if (_viewport != 0)
            WpViewport.Destroy(_viewport);
        _viewport = 0;
        if (_surface != 0)
            WlSurface.Destroy(_surface);
        _surface = 0;
        _display.Flush();
    }

    protected override void ReleaseNative() => _listener.Release();

    // ---- Events ----

    private void OnEvent(nint proxy, uint opcode, WlArgument* args)
    {
        if (proxy == _activationToken && _activationToken != 0)
        {
            if (opcode == XdgActivationTokenV1.Events.Done)
                OnActivationToken(args[0].S);
        }
        else if (proxy == _frameCallback && _frameCallback != 0)
        {
            if (opcode == WlCallback.Events.Done)
            {
                WaylandClient.ProxyDestroy(_frameCallback);
                _frameCallback = 0;
                ReleaseThrottle();
            }
        }
        else if (_popupRole is { } popup && popup.OnEvent(proxy, opcode, args))
        {
        }
        else if (proxy == _toplevel)
        {
            if (opcode == XdgToplevel.Events.Configure)
                OnToplevelConfigure(args[0].I, args[1].I, args[2].A);
            else if (opcode == XdgToplevel.Events.Close)
                ReportCloseRequested();
        }
        else if (proxy == _xdgSurface)
        {
            if (opcode == XdgSurface.Events.Configure)
            {
                if (_popupRole is { } role)
                    role.OnConfigure(args[0].U);
                else
                    OnConfigure(args[0].U);
            }
        }
        else if (proxy == _fractionalScale)
        {
            if (opcode == WpFractionalScaleV1.Events.PreferredScale)
            {
                _scale120 = (int)args[0].U;
                if (_configured)
                    ApplyScaleChange();
            }
        }
        else if (proxy == _surface)
        {
            if (opcode == WlSurface.Events.PreferredBufferScale && _fractionalScale == 0)
            {
                _bufferScale = Math.Max(1, args[0].I);
                if (_configured)
                    ApplyScaleChange();
            }
        }
        else if (proxy == _decoration)
        {
            if (opcode == ZxdgToplevelDecorationV1.Events.Configure)
            {
                bool clientSide = args[0].U == ZxdgToplevelDecorationV1.Mode.ClientSide;
                if (clientSide && _frame is null && _configured)
                {
                    EnsureClientDecorations();
                }
                else if (!clientSide && _frame is not null)
                {
                    _frame.Dispose();
                    _frame = null;
                    _limits?.Resend();
                    XdgSurface.SetWindowGeometry(_xdgSurface, 0, 0, _width, _height);
                }
                if (!_configured)
                    _wantsClientDecorations = clientSide;
            }
        }
    }

    private void OnToplevelConfigure(int width, int height, WlArray* states)
    {
        _pendingWidth = width;
        _pendingHeight = height;
        _pendingMaximized = _pendingFullscreen = _pendingTiled = _pendingActivated = _pendingSuspended = false;
        if (states != null)
        {
            uint* state = (uint*)states->Data;
            int count = (int)(states->Size / sizeof(uint));
            for (int i = 0; i < count; i++)
            {
                switch (state[i])
                {
                    case XdgToplevel.State.Maximized:
                        _pendingMaximized = true;
                        break;
                    case XdgToplevel.State.Fullscreen:
                        _pendingFullscreen = true;
                        break;
                    case XdgToplevel.State.Activated:
                        _pendingActivated = true;
                        break;
                    case XdgToplevel.State.Suspended:
                        _pendingSuspended = true;
                        break;
                    case XdgToplevel.State.TiledLeft or XdgToplevel.State.TiledRight or XdgToplevel.State.TiledTop or XdgToplevel.State.TiledBottom:
                        _pendingTiled = true;
                        break;
                }
            }
        }
    }

    private void OnConfigure(uint serial)
    {
        XdgSurface.AckConfigure(_xdgSurface, serial);
        if (!_configured)
        {
            // The first configure: the constructor applies it once the decorations are known.
            _configured = true;
            return;
        }

        _frame?.SetStates(_pendingMaximized, _pendingFullscreen, _pendingTiled, _pendingActivated);
        int width = _width, height = _height;
        ApplyConfiguredSize();
        WindowState state = ConfiguredState;
        if (state != State || width != _width || height != _height)
            RequestPopupsClose(); // The owner was resized, maximised or made full screen: its popups are dismissed.
        PixelSize pixels = ComputePixelSize();
        ApplySurfaceScale();
        _frame?.Update(_xdgSurface, _width, _height, CursorScale);
        if (!UpdateGeometry(new Size(_width, _height), CurrentScale, pixels))
        {
            // Nothing for the core to redraw: commit the acknowledgement (and the frame's new state) now.
            WlSurface.Commit(_surface);
            _display.Flush();
        }
        if (state != State)
            ReportState(state);
        ReportOcclusion(_pendingSuspended);
        _stateRequests?.AfterConfigure(state);
    }

    /// <summary>The state the pending configure describes.</summary>
    private WindowState ConfiguredState => _pendingFullscreen ? WindowState.FullScreen : _pendingMaximized ? WindowState.Maximized : WindowState.Normal;

    private void ApplyScaleChange()
    {
        PixelSize pixels = ComputePixelSize();
        ApplySurfaceScale();
        _frame?.Update(_xdgSurface, _width, _height, CursorScale);
        UpdateGeometry(new Size(_width, _height), CurrentScale, pixels);
    }

    private void EnsureClientDecorations()
    {
        if (_frame is not null || _display.Subcompositor == 0 || _display.Shm == 0)
            return;
        _frame = new ClientDecorations(_display, this, _surface, titleBar: _customFrame is null) { Dark = _dark, Title = _title };
        _limits?.Resend(); // Their units include the title bar now.
    }

    private void ApplyConfiguredSize()
    {
        int title = _frame?.TitleBarHeight ?? 0;
        bool normal = !_pendingMaximized && !_pendingFullscreen && !_pendingTiled;
        if (normal && (_pendingWidth <= 0 && _pendingHeight <= 0 || _wantsNormal) && _normalWidth > 0 && State != WindowState.Normal)
        {
            // Restored from maximised or full screen, and the compositor leaves the size to the window (or suggests one,
            // which a normal window may ignore, after the window asked to be normal): the size it had.
            _pendingWidth = _pendingHeight = 0;
            _width = _normalWidth;
            _height = _normalHeight;
        }
        if (_pendingWidth > 0)
            _width = Math.Max(1, _pendingWidth);
        if (_pendingHeight > 0)
            _height = Math.Max(1, _pendingHeight - title);
        _limits?.Clamp(ref _width, ref _height);
        if (normal)
        {
            _normalWidth = _width;
            _normalHeight = _height;
        }
    }

    private PixelSize ComputePixelSize()
    {
        if (_scale120 > 0)
        {
            // wp_fractional_scale_v1: the buffer is the logical size times the scale, rounded half away from zero.
            return new PixelSize((int)((_width * (long)_scale120 + 60) / 120), (int)((_height * (long)_scale120 + 60) / 120));
        }
        return new PixelSize(_width * _bufferScale, _height * _bufferScale);
    }

    private void ApplySurfaceScale()
    {
        if (_viewport != 0)
            WpViewport.SetDestination(_viewport, _width, _height);
        else
            WlSurface.SetBufferScale(_surface, _bufferScale);
    }

    /// <summary>The window's proxies' events.</summary>
    private sealed class Listener(WaylandWindow window) : WaylandListener(window.Platform)
    {
        protected override void OnEvent(nint proxy, uint opcode, WlArgument* args) => window.OnEvent(proxy, opcode, args);

        public void Release() => ReleaseHandle();
    }
}
