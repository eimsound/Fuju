using Fuju.Graphics;
using Fuju.Linux.Platform;
using Fuju.Linux.X11.Interop;
using Fuju.Linux.Xkb;
using Fuju.Platform;
using Fuju.Wgpu;

namespace Fuju.Linux.X11;

/// <summary>A top-level X11 window whose content is presented by a <see cref="WgpuRenderer"/>.</summary>
/// <remarks>
/// <para>
/// <b>Frames.</b> With the Present extension (every current X server has it), each frame asks for a notification at
/// the next vertical blank (<c>PresentNotifyMSC</c>) and the next frame waits for it, as a Wayland window waits for its
/// frame callback; the swap chain presents in mailbox mode, so a present never blocks the UI thread. Without Present,
/// frames are not throttled by the platform and FIFO presentation blocks in the present until the next vertical blank.
/// A window that stops asking is not woken again.
/// </para>
/// <para>
/// FIFO alone does not pace a software swap chain on X11, which copies with PutImage and never waits for a vertical
/// blank. Present's notification paces on every driver; the swap chain's FIFO only on some.
/// </para>
/// <para>
/// <b>Live resize.</b> The window takes part in <c>_NET_WM_SYNC_REQUEST</c>: when the window manager announces a
/// resize, the window applies the new size, draws a frame at once if the core asks for one, and only then updates its
/// XSync counter, so the window manager shows each size with content drawn for it.
/// </para>
/// <para>
/// <b>Activation.</b> Unless <see cref="WindowOptions.ShowInactive"/> is set, the window asks the window manager to
/// activate it (<c>_NET_ACTIVE_WINDOW</c>), or takes the input focus itself when no window manager runs. With
/// <see cref="WindowOptions.ShowInactive"/> its <c>_NET_WM_USER_TIME</c> is 0, which EWMH window managers read as
/// "do not focus on map".
/// </para>
/// </remarks>
internal sealed unsafe partial class X11Window : LinuxWindow
{
    private readonly X11Display _display;
    private readonly nint _connection;
    private readonly bool _showInactive;
    private readonly bool _pacedByPresent;
    private readonly bool[] _keysDown = new bool[256];
    private uint _id;
    private uint _colormap;

    /// <inheritdoc />
    protected override nint NativeId => (nint)_id;

    private X11Native? _native;

    /// <inheritdoc />
    public Fuju.Platform.NativeWindow? Native => _native ??= new X11Native(this);

    private sealed class X11Native(X11Window window) : X11NativeWindow
    {
        public override nint Connection => window._display.Connection;

        public override nint Display => window._display.Xlib;

        public override uint Window => window.IsClosed ? 0 : window._id;

        public override uint Root => window._display.Root;
    }

    private uint _syncCounter;
    private long _syncValue;
    private bool _syncPending;
    private uint _mscSerial;
    private PixelSize _pixels;

    // Click counting.
    private uint _lastPressTime;
    private PointerButton _lastPressButton;
    private Point _lastPressPosition;
    private int _clickCount;

    public X11Window(X11Display display, in WindowOptions options, IWindowEvents events)
        : base(display.Platform, events)
    {
        _display = display;
        _connection = display.Connection;
        _showInactive = options.ShowInactive;
        _pacedByPresent = display.PresentOpcode != 0;
        float scale = display.Scale;
        _pixels = new PixelSize(Math.Max(1, (int)MathF.Round(options.Size.Width * scale)), Math.Max(1, (int)MathF.Round(options.Size.Height * scale)));

        // Before the window exists: what the features ask of it (its visual, a remembered size, ...), kept by their parts.
        options.ApplyFeatures(this);

        uint visual = 0, colormap = 0;
        byte depth = 0;
        bool transparent = _transparent is { } surface && surface.ChooseVisual(out visual, out depth, out colormap);
        _id = Xcb.GenerateId(_connection);
        int x = 0, y = 0;
        _opening?.CreationPosition(ref x, ref y);
        CreateNative(x, y, Xcb.EventMaskKeyPress | Xcb.EventMaskKeyRelease | Xcb.EventMaskExposure | Xcb.EventMaskStructureNotify |
            Xcb.EventMaskFocusChange | Xcb.EventMaskPropertyChange, overrideRedirect: false, visual, depth, colormap);

        InitializeRootPosition(x, y);
        SetProperties(options.Title ?? "");
        _customFrame?.BeforeMap();
        _opening?.BeforeMap();
        SelectInput();
        if (_pacedByPresent)
        {
            uint eid = Xcb.GenerateId(_connection);
            Xcb.PresentSelectInput(_connection, eid, _id, XcbExt.PresentEventMaskCompleteNotify);
        }
        _focusOnMap = !_showInactive;
        if (!_hidden)
        {
            Xcb.MapWindow(_connection, _id);
            if (!_showInactive && display.HasWindowManager)
                display.SendClientMessage(display.Root, _id, display.Atoms.NetActiveWindow, Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect, 1, Xcb.TimeCurrentTime, 0);
        }
        else
        {
            HoldFrames(true);
        }
        display.Flush();

        InitializeGeometry(new Size(_pixels.Width / scale, _pixels.Height / scale), scale, _pixels);
        Fuju.Wgpu.Interop.WGPUSurface gpuSurface = display.CreateSurface(_id);
        WindowRenderer = WgpuRenderer.ForSurface(display.Gpu!, gpuSurface, _pixels, PresentModes.For(LinuxBackend.X11, _pacedByPresent), transparent);
    }

    /// <summary>
    /// Creates the X window: no background (the renderer draws it), north-west bit gravity (a resize keeps the old
    /// content in place until the next frame), and the visual, depth and colormap given (zero: the parent's).
    /// </summary>
    private void CreateNative(int x, int y, uint eventMask, bool overrideRedirect, uint visual, byte depth, uint colormap)
    {
        // Values in the order of their mask bits.
        uint* values = stackalloc uint[6];
        uint mask = Xcb.CwBackPixmap;
        int n = 0;
        values[n++] = 0; // Back pixmap None.
        if (colormap != 0)
        {
            mask |= XcbWindowing.CwBorderPixel;
            values[n++] = 0; // A window of another depth than its parent needs a border pixel and a colormap of its own.
        }
        mask |= Xcb.CwBitGravity;
        values[n++] = 1; // NorthWest.
        if (overrideRedirect)
        {
            mask |= XcbWindowing.CwOverrideRedirect;
            values[n++] = 1;
        }
        mask |= Xcb.CwEventMask;
        values[n++] = eventMask;
        if (colormap != 0)
        {
            mask |= XcbWindowing.CwColormap;
            values[n++] = colormap;
            _colormap = colormap;
        }
        Xcb.CreateWindow(_connection, depth, _id, _display.Root, (short)x, (short)y, (ushort)_pixels.Width, (ushort)_pixels.Height, 0,
            Xcb.WindowClassInputOutput, visual, mask, values);
    }

    /// <summary>The X window.</summary>
    public uint Id => _id;

    /// <summary>Whether frames wait for Present's vertical-blank notification.</summary>
    internal bool PacedByPresent => _pacedByPresent;

    /// <summary>The XSync counter of <c>_NET_WM_SYNC_REQUEST</c>, or 0.</summary>
    internal uint SyncCounter => _syncCounter;

    /// <summary>The last value the counter was set to, for tests.</summary>
    internal long SyncValue { get; private set; }

    private void SetProperties(string title)
    {
        X11Atoms atoms = _display.Atoms;
        byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(title);
        fixed (byte* p = utf8)
        {
            _display.SetProperty(_id, atoms.NetWmName, atoms.Utf8String, 8, (uint)utf8.Length, p);
            _display.SetProperty(_id, Xcb.AtomWmName, atoms.Utf8String, 8, (uint)utf8.Length, p);
        }
        string name = DesktopApplicationId.Value;
        byte[] wmClass = System.Text.Encoding.UTF8.GetBytes(name + "\0" + name + "\0");
        fixed (byte* p = wmClass)
            _display.SetProperty(_id, Xcb.AtomWmClass, Xcb.AtomString, 8, (uint)wmClass.Length, p);
        uint pid = (uint)Environment.ProcessId;
        _display.SetProperty(_id, atoms.NetWmPid, Xcb.AtomCardinal, 32, 1, &pid);
        uint type = atoms.NetWmWindowTypeNormal;
        _display.SetProperty(_id, atoms.NetWmWindowType, Xcb.AtomAtom, 32, 1, &type);

        // WM_HINTS: InputHint | StateHint, input true, initial state NormalState.
        uint* hints = stackalloc uint[9];
        new Span<uint>(hints, 9).Clear();
        hints[0] = 1 | 2;
        hints[1] = 1;
        hints[2] = 1;
        _display.SetProperty(_id, Xcb.AtomWmHints, Xcb.AtomWmHints, 32, 9, hints);

        uint* protocols = stackalloc uint[3];
        uint count = 0;
        protocols[count++] = atoms.WmDeleteWindow;
        protocols[count++] = atoms.NetWmPing;
        if (_display.HasSync)
        {
            protocols[count++] = atoms.NetWmSyncRequest;
            _syncCounter = Xcb.GenerateId(_connection);
            Xcb.SyncCreateCounter(_connection, _syncCounter, default);
            uint counter = _syncCounter;
            _display.SetProperty(_id, atoms.NetWmSyncRequestCounter, Xcb.AtomCardinal, 32, 1, &counter);
        }
        _display.SetProperty(_id, atoms.WmProtocols, Xcb.AtomAtom, 32, count, protocols);

        if (_showInactive)
        {
            uint zero = 0;
            _display.SetProperty(_id, atoms.NetWmUserTime, Xcb.AtomCardinal, 32, 1, &zero);
        }
    }

    private void SelectInput()
    {
        // Every pointer event through XInput 2, from the master pointer: motion, buttons, crossing, touch.
        uint mask = (1u << XcbExt.XiButtonPress) | (1u << XcbExt.XiButtonRelease) | (1u << XcbExt.XiMotion) |
            (1u << XcbExt.XiEnter) | (1u << XcbExt.XiLeave) | (1u << XcbExt.XiDeviceChanged) |
            (1u << XcbExt.XiTouchBegin) | (1u << XcbExt.XiTouchUpdate) | (1u << XcbExt.XiTouchEnd);
        byte* buffer = stackalloc byte[sizeof(XiEventMask) + sizeof(uint)];
        XiEventMask* header = (XiEventMask*)buffer;
        header->DeviceId = XcbExt.XiAllMasterDevices;
        header->MaskLen = 1;
        *(uint*)(buffer + sizeof(XiEventMask)) = mask;
        Xcb.InputXiSelectEvents(_connection, _id, 1, buffer);
    }

    // ---- From the display ----

    public void OnMapped()
    {
        OnMappedState();
        _opening?.AfterMap();
        AfterMapped();
        if (_focusOnMap && !_display.HasWindowManager)
        {
            Xcb.SetInputFocus(_connection, Xcb.InputFocusParent, _id, Xcb.TimeCurrentTime);
            _display.Flush();
        }
    }

    public void OnConfigure(ushort width, ushort height)
    {
        _display.InputMethod?.OnWindowConfigured(this);
        PixelSize pixels = new(Math.Max(1, (int)width), Math.Max(1, (int)height));
        if (pixels != _pixels)
        {
            RequestPopupsClose(); // The owner was resized: its popups are dismissed.
            _pixels = pixels;
            float scale = _display.Scale;
            UpdateGeometry(new Size(pixels.Width / scale, pixels.Height / scale), scale, pixels);
        }
        if (_syncPending)
        {
            // The window manager waits for the counter before it shows the new size: draw first.
            _syncPending = false;
            DeliverFrameNow();
            SetSyncCounter(_syncValue);
        }
    }

    public void OnScaleChanged(float scale) =>
        UpdateGeometry(new Size(_pixels.Width / scale, _pixels.Height / scale), scale, _pixels);

    public void OnClientMessage(XcbClientMessageEvent* message)
    {
        X11Atoms atoms = _display.Atoms;
        if (message->Type != atoms.WmProtocols || message->Format != 32)
            return;
        uint protocol = message->Data32[0];
        if (protocol == atoms.WmDeleteWindow)
        {
            ReportCloseRequested();
        }
        else if (protocol == atoms.NetWmPing)
        {
            XcbClientMessageEvent reply = *message;
            reply.Window = _display.Root;
            Xcb.SendEvent(_connection, 0, _display.Root, Xcb.EventMaskSubstructureNotify | Xcb.EventMaskSubstructureRedirect, (byte*)&reply);
            _display.Flush();
        }
        else if (protocol == atoms.NetWmSyncRequest && _syncCounter != 0)
        {
            _syncValue = (long)((ulong)message->Data32[3] << 32 | message->Data32[2]);
            _syncPending = true;
        }
    }

    public void OnMscNotify(uint serial)
    {
        if (serial == _mscSerial)
            ReleaseThrottle();
    }

    public void OnFocus(bool focused)
    {
        ReportFocus(focused);
        _display.InputMethod?.Update(this);
    }

    public void OnKey(byte keycode, bool pressed, XkbKeyboard keyboard, ushort state)
    {
        _keyState = state;
        bool repeat = pressed && _keysDown[keycode];
        _keysDown[keycode] = pressed;
        uint keysym = keyboard.Keysym(keycode);
        KeyEvent keyEvent = keyboard.Translate(keycode, pressed ? KeyEventKind.Down : KeyEventKind.Up, repeat);
        if (pressed)
            ReportKeyPress(keyEvent, keycode, keysym, keyboard);
        else
            ReportKeyRelease(keyEvent, keycode, keysym, keyboard);
    }

    public void OnPointerMotion(Point position, KeyModifiers modifiers) =>
        ReportPointer(new PointerEvent(PointerEventKind.Move, position, PointerButton.None) { Modifiers = modifiers });

    public void OnPointerLeave(Point position, KeyModifiers modifiers) =>
        ReportPointer(new PointerEvent(PointerEventKind.Leave, position, PointerButton.None) { Modifiers = modifiers });

    public void OnButton(uint button, bool pressed, bool emulated, uint time, Point position, KeyModifiers modifiers)
    {
        if (_customFrame is { } frame && frame.Intercept(button, pressed, time, position, modifiers))
            return;
        if (button is >= 4 and <= 7)
        {
            // Wheel buttons: devices with scroll valuators report their scrolling through those (the server marks the
            // buttons it emulates for old clients); the others are one notch per press.
            if (!pressed || emulated)
                return;
            float n = X11Display.PixelsPerNotch;
            ScrollEvent scroll = button switch
            {
                4 => new ScrollEvent(position, 0, -n),
                5 => new ScrollEvent(position, 0, n),
                6 => new ScrollEvent(position, -n, 0),
                _ => new ScrollEvent(position, n, 0),
            };
            ReportScroll(scroll with { Modifiers = modifiers });
            return;
        }
        PointerButton which = button switch
        {
            1 => PointerButton.Primary,
            2 => PointerButton.Middle,
            3 => PointerButton.Secondary,
            _ => PointerButton.None,
        };
        if (which == PointerButton.None)
            return;
        if (pressed)
        {
            bool repeated = which == _lastPressButton && time - _lastPressTime <= DoubleClickTime &&
                MathF.Abs(position.X - _lastPressPosition.X) <= _display.DoubleClickDistance &&
                MathF.Abs(position.Y - _lastPressPosition.Y) <= _display.DoubleClickDistance;
            _clickCount = repeated ? _clickCount + 1 : 1;
            _lastPressTime = time;
            _lastPressButton = which;
            _lastPressPosition = position;
            _heldButton = button;
            ReportPointer(new PointerEvent(PointerEventKind.Down, position, which) { ClickCount = _clickCount, Modifiers = modifiers });
        }
        else
        {
            if (button == _heldButton)
                _heldButton = 0;
            ReportPointer(new PointerEvent(PointerEventKind.Up, position, which) { ClickCount = which == _lastPressButton ? _clickCount : 1, Modifiers = modifiers });
        }
    }

    public void OnScroll(in ScrollEvent scrollEvent) => ReportScroll(scrollEvent);

    private uint DoubleClickTime => (uint)(ReportedDoubleClickTime ?? LinuxDoubleClick.DefaultTime);

    // ---- LinuxWindow ----

    /// <inheritdoc/>
    /// <remarks>XSETTINGS' <c>Net/DoubleClickTime</c>, else what the desktop's portal says.</remarks>
    protected override int? ReportedDoubleClickTime => _display.DoubleClickTime ?? base.ReportedDoubleClickTime;

    protected override XkbKeyboard? ComposeKeyboard => _display.FocusedWindow == this ? _display.Keyboard : null;

    protected override void BeforeFrame()
    {
        if (!_pacedByPresent || IsThrottled || _id == 0)
            return;
        // Notify at the next vertical blank (divisor 1: the first MSC after the current one).
        Xcb.PresentNotifyMsc(_connection, _id, ++_mscSerial, 0, 1, 0);
        SetThrottled();
    }

    protected override void ApplyCursor(CursorShape cursor)
    {
        uint value = _display.CursorFor(cursor);
        Xcb.ChangeWindowAttributes(_connection, _id, Xcb.CwCursor, &value);
        _display.Flush();
    }

    protected override void ApplyTextInput(in TextInputState state, bool wasActive) => _display.UpdateInputMethod(this);

    protected override void DestroyNative()
    {
        _remembered?.Save();
        WindowRenderer?.ReleaseSurface();
        _display.InputMethod?.OnWindowDestroyed(this);
        _display.OnWindowDestroyed(this);
        if (_syncCounter != 0)
            Xcb.SyncDestroyCounter(_connection, _syncCounter);
        _syncCounter = 0;
        if (_id != 0)
            Xcb.DestroyWindow(_connection, _id);
        _id = 0;
        if (_colormap != 0 && XcbWindowing.Load())
            XcbWindowing.FreeColormap(_connection, _colormap);
        _colormap = 0;
        _display.Flush();
    }

    private void SetSyncCounter(long value)
    {
        if (_syncCounter == 0)
            return;
        SyncValue = value;
        Xcb.SyncSetCounter(_connection, _syncCounter, new XcbSyncInt64 { Hi = (int)(value >> 32), Lo = (uint)value });
        _display.Flush();
    }
}
