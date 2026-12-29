using Fuju.Input;
using Fuju.Linux.Wayland.Interop;
using Fuju.Linux.Wayland.Protocols;
using Fuju.Platform;

namespace Fuju.Linux.Wayland;

/// <summary>
/// The compositor's first seat: its pointer, keyboard and touch devices, the cursor, the text input object and the
/// data device (clipboard). Events are routed to the window whose surface they name.
/// </summary>
/// <remarks>
/// <para>
/// <b>Pointer.</b> Motion and buttons are reported as they arrive; axis events are collected until
/// <c>wl_pointer.frame</c> and reported as one <see cref="ScrollEvent"/>. Wheels report <c>axis_value120</c> (version
/// 8), converted at <see cref="PixelsPerNotch"/> logical pixels per notch; touchpads report precise pixels, with
/// <c>axis_stop</c> ending the gesture. Wayland compositors add no momentum: a scroller animates flings itself.
/// </para>
/// <para>
/// <b>Click counts.</b> Wayland has no system double-click setting; presses of the same button within
/// <see cref="DoubleClickTime"/> and <see cref="DoubleClickDistance"/> of the previous one count up, the values GTK uses
/// by default.
/// </para>
/// <para>
/// <b>Touch.</b> Each touch point is a pointer of <see cref="PointerType.Touch"/> with the identifier the compositor
/// gives it plus one (zero is the mouse); <c>wl_touch.cancel</c> cancels every active point.
/// </para>
/// </remarks>
internal sealed unsafe partial class WaylandSeat : WaylandListener, IDisposable
{
    /// <summary>Logical pixels per wheel notch: three lines of 16 pixels.</summary>
    internal const float PixelsPerNotch = 48;

    /// <summary>Longest gap between presses of a multiple click, in milliseconds (GTK's default).</summary>
    internal const uint DoubleClickTime = 400;

    /// <summary>Largest distance between presses of a multiple click, in logical pixels (GTK's default).</summary>
    internal const float DoubleClickDistance = 5;

    private const uint BtnLeft = 0x110;
    private const uint BtnRight = 0x111;
    private const uint BtnMiddle = 0x112;

    private readonly WaylandDisplay _display;
    private readonly nint _seat;
    private readonly uint _version;
    private nint _pointer;
    private nint _keyboard;
    private nint _touch;
    private nint _pinch;
    private WaylandWindow? _pinchWindow;
    private float _pinchScale = 1;
    private float _pinchRotation;
    private WaylandCursor? _cursor;
    private WaylandTextInput? _textInput;
    private WaylandClipboard? _clipboard;

    // Pointer state.
    private WaylandWindow? _pointerWindow;
    private nint _pointerSurface;
    private uint _enterSerial;
    private Point _pointerPosition;
    private int _buttonsDown;
    private uint _lastPressTime;
    private PointerButton _lastPressButton;
    private Point _lastPressPosition;
    private int _clickCount;

    // Scroll state of the current pointer frame.
    private float _scrollX;
    private float _scrollY;
    private bool _scrolled;
    private bool _wheel;
    private bool _axisStop;
    private bool _gestureActive;
    private uint _axisSource;

    // Touch points: compositor id, window, position.
    private readonly List<(int Id, WaylandWindow Window, Point Position)> _touches = [];

    internal WaylandSeat(WaylandDisplay display, nint seat, uint version, uint globalName)
        : base(display.Platform)
    {
        _display = display;
        _seat = seat;
        _version = version;
        GlobalName = globalName;
        Listen(seat);
        OnGlobalsChanged();
    }

    /// <summary>The registry name of the seat's global.</summary>
    public uint GlobalName { get; }

    /// <summary>The <c>wl_seat</c>.</summary>
    public nint Proxy => _seat;

    /// <summary>The <c>wl_pointer</c>, or zero.</summary>
    public nint Pointer => _pointer;

    /// <summary>The clipboard, once the data device exists.</summary>
    public WaylandClipboard? Clipboard => _clipboard;

    /// <summary>The cursor, once the seat has a pointer.</summary>
    internal WaylandCursor? CursorDevice => _cursor;

    /// <summary>The text input object, when the compositor offers text-input-v3.</summary>
    public WaylandTextInput? TextInput => _textInput;

    /// <summary>A keyboard seat only advertises its selection to the focused client.</summary>
    internal bool CanSetSelection => _keyboard == 0 || _keyboardWindow is not null;

    /// <summary>The serial of the last press or key event, which some requests must name (selection, move, resize).</summary>
    public uint LastInputSerial { get; private set; }

    /// <summary>The serial of the last pointer button press or touch down, which <c>wl_data_device.start_drag</c> names.</summary>
    public uint PressSerial { get; private set; }

    /// <summary>
    /// The serial of the last pointer button press or touch down: the user action that a grabbing popup
    /// (<c>xdg_popup.grab</c>) names. Compositors that check it accept only the device's latest one (weston, Mutter). Key
    /// presses are left out: weston refuses their serials (the popup is dismissed at once), and a press serial stays valid for later popups, whatever keys came since.
    /// </summary>
    public uint GrabSerial { get; private set; }

    /// <summary>The serial of the last pointer enter, which cursor requests name.</summary>
    public uint PointerEnterSerial => _enterSerial;

    /// <summary>Whether a pointer button or touch is down on <paramref name="window"/>.</summary>
    internal bool IsPressing(WaylandWindow window)
    {
        if (_pointerWindow == window && _buttonsDown != 0)
            return true;
        for (int i = 0; i < _touches.Count; i++)
        {
            if (_touches[i].Window == window)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Forgets the presses on <paramref name="window"/> after the compositor took one for an interactive move: the
    /// compositor sends no release for a press it took.
    /// </summary>
    internal void ConsumePress(WaylandWindow window)
    {
        if (_pointerWindow == window)
            _buttonsDown = 0;
        for (int i = _touches.Count - 1; i >= 0; i--)
        {
            if (_touches[i].Window == window)
                _touches.RemoveAt(i);
        }
    }

    /// <summary>The window under the pointer, or null.</summary>
    public WaylandWindow? PointerWindow => _pointerWindow;

    /// <summary>The window with the keyboard focus, or null.</summary>
    public WaylandWindow? KeyboardWindow => _keyboardWindow;

    /// <summary>Creates the objects that depend on globals announced after the seat.</summary>
    internal void OnGlobalsChanged()
    {
        if (_textInput is null && _display.TextInputManager != 0)
            _textInput = new WaylandTextInput(_display, this, ZwpTextInputManagerV3.GetTextInput(_display.TextInputManager, _seat));
        if (_clipboard is null && _display.DataDeviceManager != 0)
            _clipboard = new WaylandClipboard(_display, this, WlDataDeviceManager.GetDataDevice(_display.DataDeviceManager, _seat));
        if (_cursor is null && _pointer != 0)
            _cursor = new WaylandCursor(_display, this);
    }

    /// <summary>Shows a cursor shape for <paramref name="window"/> if the pointer is over its content.</summary>
    internal void ApplyCursor(WaylandWindow window, CursorShape shape)
    {
        if (_pointerWindow == window && window.IsContentSurface(_pointerSurface))
            _cursor?.Set(_enterSerial, shape, window.CursorScale);
    }

    /// <summary>Shows a cursor for a decoration area (the edges and title bar of client-side decorations).</summary>
    internal void ApplyDecorationCursor(CursorShape shape, int scale)
    {
        _cursor?.Set(_enterSerial, shape, scale);
    }

    /// <summary>A window is going away: forget it as a focus.</summary>
    internal void OnWindowDestroyed(WaylandWindow window)
    {
        if (_pointerWindow == window)
        {
            _pointerWindow = null;
            _pointerSurface = 0;
            _buttonsDown = 0;
        }
        if (_keyboardWindow == window)
        {
            _keyboardWindow = null;
            StopRepeat();
        }
        if (_pendingLeave == window)
            _pendingLeave = null;
        // A loop, not RemoveAll: a Predicate over the tuple would keep the run-time type loader (FUJU0203).
        for (int i = _touches.Count - 1; i >= 0; i--)
        {
            if (_touches[i].Window == window)
                _touches.RemoveAt(i);
        }
        _textInput?.OnWindowDestroyed(window);
    }

    public void Dispose()
    {
        StopRepeat();
        _repeatTimer?.Dispose();
        _repeatTimer = null;
        _textInput?.Dispose();
        _clipboard?.Dispose();
        _cursor?.Dispose();
        DestroyPinch();
        ReleaseDevice(ref _pointer, &WlPointer.Release);
        ReleaseDevice(ref _keyboard, &WlKeyboard.Release);
        ReleaseDevice(ref _touch, &WlTouch.Release);
        _xkb?.Dispose();
        _xkb = null;
        if (_version >= 5)
            WlSeat.Release(_seat);
        else
            WaylandClient.ProxyDestroy(_seat);
        ReleaseHandle();
    }

    private void ReleaseDevice(ref nint proxy, delegate*<nint, void> release)
    {
        if (proxy == 0)
            return;
        if (_version >= 3)
            release(proxy);
        else
            WaylandClient.ProxyDestroy(proxy);
        proxy = 0;
    }

    protected override void OnEvent(nint proxy, uint opcode, WlArgument* args)
    {
        if (proxy == _seat)
        {
            if (opcode == WlSeat.Events.Capabilities)
                OnCapabilities(args[0].U);
        }
        else if (proxy == _pointer)
        {
            // Source: wayland.xml, wl_pointer: motion, button, axis and axis_stop carry the time, the button after its
            // serial. A scroll is reported with its frame, at the time of its last axis event.
            switch (opcode)
            {
                case WlPointer.Events.Motion:
                    Owner.BeginInput(args[0].U);
                    break;
                case WlPointer.Events.Button:
                    Owner.BeginInput(args[1].U);
                    break;
                case WlPointer.Events.Axis:
                case WlPointer.Events.AxisStop:
                    _axisTime = args[0].U;
                    _hasAxisTime = true;
                    break;
            }

            if (_hasAxisTime && (opcode == WlPointer.Events.Frame || _version < 5))
                Owner.BeginInput(_axisTime);
            if (opcode == WlPointer.Events.Frame || _version < 5)
                _hasAxisTime = false;
            try
            {
                OnPointer(opcode, args);
            }
            finally
            {
                Owner.EndInput();
            }
        }
        else if (proxy == _keyboard)
        {
            OnKeyboard(opcode, args);
        }
        else if (proxy == _touch)
        {
            // Source: wayland.xml, wl_touch: down and up carry the time after their serial, motion first.
            if (opcode is WlTouch.Events.Down or WlTouch.Events.Up)
                Owner.BeginInput(args[1].U);
            else if (opcode == WlTouch.Events.Motion)
                Owner.BeginInput(args[0].U);
            try
            {
                OnTouch(opcode, args);
            }
            finally
            {
                Owner.EndInput();
            }
        }
        else if (proxy == _pinch)
        {
            // Source: pointer-gestures-unstable-v1.xml: begin and end carry the time after their serial, update first.
            Owner.BeginInput(opcode == ZwpPointerGesturePinchV1.Events.Update ? args[0].U : args[1].U);
            try
            {
                OnPinch(opcode, args);
            }
            finally
            {
                Owner.EndInput();
            }
        }
    }

    private void OnCapabilities(uint capabilities)
    {
        bool pointer = (capabilities & WlSeat.Capability.Pointer) != 0;
        bool keyboard = (capabilities & WlSeat.Capability.Keyboard) != 0;
        bool touch = (capabilities & WlSeat.Capability.Touch) != 0;

        if (pointer && _pointer == 0)
        {
            _pointer = WlSeat.GetPointer(_seat);
            Listen(_pointer);
            _cursor ??= new WaylandCursor(_display, this);
            _cursor.OnPointerCreated();
            if (_display.PointerGestures != 0)
            {
                _pinch = ZwpPointerGesturesV1.GetPinchGesture(_display.PointerGestures, _pointer);
                Listen(_pinch);
            }
        }
        else if (!pointer && _pointer != 0)
        {
            _cursor?.OnPointerDestroyed();
            DestroyPinch();
            ReleaseDevice(ref _pointer, &WlPointer.Release);
            _pointerWindow = null;
        }

        if (keyboard && _keyboard == 0)
        {
            _keyboard = WlSeat.GetKeyboard(_seat);
            Listen(_keyboard);
        }
        else if (!keyboard && _keyboard != 0)
        {
            ReleaseDevice(ref _keyboard, &WlKeyboard.Release);
            if (_keyboardWindow is not null)
                _keyboardWindow.OnKeyboardFocus(false);
            _keyboardWindow = null;
            StopRepeat();
        }

        if (touch && _touch == 0)
        {
            _touch = WlSeat.GetTouch(_seat);
            Listen(_touch);
        }
        else if (!touch && _touch != 0)
        {
            ReleaseDevice(ref _touch, &WlTouch.Release);
            _touches.Clear();
        }
    }

    // ---- A touchpad's pinch (zwp_pointer_gesture_pinch_v1) ----

    private void OnPinch(uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case ZwpPointerGesturePinchV1.Events.Begin:
                // On the surface under the pointer, which the pinch is centred on; a decoration's surface takes none.
                _pinchWindow = _display.WindowOf(args[2].O) is { } window && window.IsContentSurface(args[2].O) ? window : null;
                _pinchScale = 1;
                _pinchRotation = 0;
                _pinchWindow?.ReportPinch(new PinchEvent(PinchPhase.Started, _pointerPosition, 1));
                return;
            case ZwpPointerGesturePinchV1.Events.Update:
                _pinchScale = (float)WaylandClient.FromFixed(args[3].I); // Since the begin, as the core's scale is.
                // Degrees clockwise since the last update (Source: pointer-gestures-unstable-v1.xml, the update event's
                // rotation); the core's is in radians since the begin.
                _pinchRotation += (float)WaylandClient.FromFixed(args[4].I) * (MathF.PI / 180);
                _pinchWindow?.ReportPinch(new PinchEvent(PinchPhase.Changed, _pointerPosition, _pinchScale, _pinchRotation));
                return;
            case ZwpPointerGesturePinchV1.Events.End:
                _pinchWindow?.ReportPinch(new PinchEvent(args[2].I != 0 ? PinchPhase.Cancelled : PinchPhase.Ended, _pointerPosition, _pinchScale,
                    _pinchRotation));
                _pinchWindow = null;
                return;
        }
    }

    private void DestroyPinch()
    {
        if (_pinch == 0)
            return;
        ZwpPointerGesturePinchV1.Destroy(_pinch);
        _pinch = 0;
        _pinchWindow = null;
    }

    // ---- Pointer ----

    private static Point Fixed(WlArgument x, WlArgument y) =>
        new((float)WaylandClient.FromFixed(x.I), (float)WaylandClient.FromFixed(y.I));

    private void OnPointer(uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case WlPointer.Events.Enter:
            {
                _enterSerial = args[0].U;
                _pointerSurface = args[1].O;
                _pointerWindow = _display.WindowOf(_pointerSurface);
                _pointerPosition = Fixed(args[2], args[3]);
                if (_pointerWindow is null)
                    return;
                if (_pointerWindow.IsContentSurface(_pointerSurface))
                {
                    _cursor?.Set(_enterSerial, _pointerWindow.Cursor, _pointerWindow.CursorScale);
                    _pointerWindow.OnPointer(PointerEventKind.Move, _pointerPosition, PointerButton.None, 0, Modifiers);
                }
                else
                {
                    _pointerWindow.OnDecorationPointer(_pointerSurface, _pointerPosition, 0, false, 0);
                }
                return;
            }
            case WlPointer.Events.Leave:
            {
                WaylandWindow? window = _pointerWindow;
                nint surface = _pointerSurface;
                _pointerWindow = null;
                _pointerSurface = 0;
                _buttonsDown = 0;
                if (_gestureActive)
                {
                    // The fingers' scrolling goes on to whatever the pointer is over now: this window sees no stop.
                    _gestureActive = false;
                    if (window is not null && window.IsContentSurface(surface))
                        window.OnScroll(new ScrollEvent(_pointerPosition, 0, 0) { IsPrecise = true, Phase = ScrollPhase.Cancelled, Modifiers = Modifiers });
                }

                if (window is not null && window.IsContentSurface(surface))
                    window.OnPointer(PointerEventKind.Leave, _pointerPosition, PointerButton.None, 0, Modifiers);
                else
                    window?.OnDecorationLeave();
                return;
            }
            case WlPointer.Events.Motion:
            {
                _pointerPosition = Fixed(args[1], args[2]);
                if (_pointerWindow is null)
                    return;
                if (_pointerWindow.IsContentSurface(_pointerSurface))
                    _pointerWindow.OnPointer(PointerEventKind.Move, _pointerPosition, PointerButton.None, 0, Modifiers);
                else
                    _pointerWindow.OnDecorationPointer(_pointerSurface, _pointerPosition, 0, false, 0);
                return;
            }
            case WlPointer.Events.Button:
                OnButton(args[0].U, args[1].U, args[2].U, args[3].U == WlPointer.ButtonState.Pressed);
                return;
            case WlPointer.Events.Axis:
            {
                float value = (float)WaylandClient.FromFixed(args[2].I);
                if (args[1].U == WlPointer.Axis.VerticalScroll)
                {
                    if (!_wheel)
                        _scrollY += value;
                }
                else if (!_wheel)
                {
                    _scrollX += value;
                }
                _scrolled = true;
                return;
            }
            case WlPointer.Events.AxisSource:
                _axisSource = args[0].U;
                return;
            case WlPointer.Events.AxisStop:
                _axisStop = true;
                _scrolled = true;
                return;
            case WlPointer.Events.AxisValue120:
            {
                // Replaces the axis value of the same frame: notches, converted with the platform's own step.
                if (!_wheel)
                {
                    _wheel = true;
                    _scrollX = 0;
                    _scrollY = 0;
                }
                float notches = args[1].I / 120f;
                if (args[0].U == WlPointer.Axis.VerticalScroll)
                    _scrollY += notches * PixelsPerNotch;
                else
                    _scrollX += notches * PixelsPerNotch;
                _scrolled = true;
                return;
            }
            case WlPointer.Events.Frame:
                FlushScroll();
                return;
        }

        // Pointers before version 5 send no frame events; each axis event stands alone.
        if (_version < 5 && _scrolled)
            FlushScroll();
    }

    private void FlushScroll()
    {
        if (!_scrolled)
            return;
        bool precise = !_wheel && (_axisSource == WlPointer.AxisSource.Finger || _axisSource == WlPointer.AxisSource.Continuous);
        ScrollPhase phase = ScrollPhase.None;
        if (_axisSource == WlPointer.AxisSource.Finger)
        {
            if (_axisStop)
            {
                phase = _gestureActive ? ScrollPhase.Ended : ScrollPhase.Cancelled;
                _gestureActive = false;
            }
            else if (!_gestureActive)
            {
                phase = ScrollPhase.Began;
                _gestureActive = true;
            }
            else
            {
                phase = ScrollPhase.Changed;
            }
        }
        float dx = _scrollX;
        float dy = _scrollY;
        _scrollX = _scrollY = 0;
        _scrolled = _wheel = _axisStop = false;
        _axisSource = 0;

        WaylandWindow? window = _pointerWindow;
        if (window is null || !window.IsContentSurface(_pointerSurface) || (dx == 0 && dy == 0 && phase == ScrollPhase.None))
            return;
        // Continuous axis events without a source (old compositors, or a mouse's free-spinning wheel) are pixels too.
        window.OnScroll(new ScrollEvent(_pointerPosition, dx, dy)
        {
            IsPrecise = precise,
            Phase = phase,
            Modifiers = Modifiers,
        });
    }

    private uint _axisTime; // The time of the last axis event of the frame being gathered.
    private bool _hasAxisTime;

    private void OnButton(uint serial, uint time, uint button, bool pressed)
    {
        LastInputSerial = serial;
        if (pressed)
            PressSerial = GrabSerial = serial;
        else
            _clipboard?.DragHook?.OnButtonReleased();
        PointerButton which = button switch
        {
            BtnLeft => PointerButton.Primary,
            BtnRight => PointerButton.Secondary,
            BtnMiddle => PointerButton.Middle,
            _ => PointerButton.None,
        };
        WaylandWindow? window = _pointerWindow;
        if (window is null)
            return;
        if (!window.IsContentSurface(_pointerSurface))
        {
            window.OnDecorationPointer(_pointerSurface, _pointerPosition, button, pressed, serial);
            return;
        }
        if (which == PointerButton.None)
            return;

        int bit = 1 << (int)which;
        if (pressed)
        {
            bool repeated = which == _lastPressButton && time - _lastPressTime <= DoubleClickTime &&
                MathF.Abs(_pointerPosition.X - _lastPressPosition.X) <= DoubleClickDistance &&
                MathF.Abs(_pointerPosition.Y - _lastPressPosition.Y) <= DoubleClickDistance;
            _clickCount = repeated ? _clickCount + 1 : 1;
            _lastPressTime = time;
            _lastPressButton = which;
            _lastPressPosition = _pointerPosition;
            _buttonsDown |= bit;
            window.PressSerial = serial;
            window.OnPointer(PointerEventKind.Down, _pointerPosition, which, _clickCount, Modifiers);
        }
        else
        {
            _buttonsDown &= ~bit;
            window.OnPointer(PointerEventKind.Up, _pointerPosition, which, which == _lastPressButton ? _clickCount : 1, Modifiers);
        }
    }

    // ---- Touch ----

    private void OnTouch(uint opcode, WlArgument* args)
    {
        switch (opcode)
        {
            case WlTouch.Events.Down:
            {
                LastInputSerial = args[0].U;
                PressSerial = GrabSerial = args[0].U; // A drag may start from a touch too.
                WaylandWindow? window = _display.WindowOf(args[2].O);
                if (window is null || !window.IsContentSurface(args[2].O))
                    return;
                int id = args[3].I;
                Point position = Fixed(args[4], args[5]);
                _touches.Add((id, window, position));
                window.PressSerial = args[0].U;
                window.OnTouch(PointerEventKind.Down, position, (uint)(id + 1), Modifiers);
                return;
            }
            case WlTouch.Events.Up:
            {
                _clipboard?.DragHook?.OnButtonReleased();
                int index = FindTouch(args[2].I);
                if (index < 0)
                    return;
                (int id, WaylandWindow window, Point position) = _touches[index];
                _touches.RemoveAt(index);
                window.OnTouch(PointerEventKind.Up, position, (uint)(id + 1), Modifiers);
                return;
            }
            case WlTouch.Events.Motion:
            {
                int index = FindTouch(args[1].I);
                if (index < 0)
                    return;
                Point position = Fixed(args[2], args[3]);
                (int id, WaylandWindow window, _) = _touches[index];
                _touches[index] = (id, window, position);
                window.OnTouch(PointerEventKind.Move, position, (uint)(id + 1), Modifiers);
                return;
            }
            case WlTouch.Events.Cancel:
            {
                _clipboard?.DragHook?.OnButtonReleased();
                for (int i = 0; i < _touches.Count; i++)
                {
                    (int id, WaylandWindow window, Point position) = _touches[i];
                    window.OnTouch(PointerEventKind.Cancel, position, (uint)(id + 1), Modifiers);
                }
                _touches.Clear();
                return;
            }
        }
    }

    private int FindTouch(int id)
    {
        for (int i = 0; i < _touches.Count; i++)
        {
            if (_touches[i].Id == id)
                return i;
        }
        return -1;
    }
}
