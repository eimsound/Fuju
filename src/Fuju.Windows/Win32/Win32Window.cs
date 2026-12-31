using System.Diagnostics;
using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// A top-level Win32 window whose client area is a Direct3D 11 flip-model swap chain, with its mouse, touch
/// and pen messages translated into <see cref="PointerEvent"/>s. Keyboard, text input, input methods,
/// scrolling, the cursor and focus are in <c>Win32Window.Input.cs</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Geometry.</b> The process is per-monitor DPI aware (v2), so the client area is measured in device
/// pixels: <see cref="PixelSize"/> is the client rectangle, <see cref="Scale"/> is the window's DPI over
/// 96, and <see cref="Size"/> is the pixel size divided by the scale. A window is created with
/// <c>round(size × scale)</c> device pixels for the monitor it opens on, centred on that monitor's work
/// area. <c>WM_SIZE</c> and <c>WM_DPICHANGED</c> (after applying the rectangle Windows suggests) resize
/// the swap chain and then report <see cref="IWindowEvents.OnResize"/>; a minimised window keeps its
/// last size.
/// </para>
/// <para>
/// <b>Live resize.</b> While the user drags an edge, Windows runs a modal loop inside
/// <c>DefWindowProc</c> and sends <c>WM_SIZE</c> for every step. Between <c>WM_ENTERSIZEMOVE</c> and
/// <c>WM_EXITSIZEMOVE</c>, a frame requested while handling <c>OnResize</c> is delivered immediately,
/// inside <c>WM_SIZE</c>, so that the content for each size is presented before Windows moves on to the
/// next one. Frames requested at other times arrive from the platform's frame pacer, whose messages the
/// modal loop dispatches as well.
/// </para>
/// <para>
/// <b>Minimised, cloaked and occluded windows get no frames.</b> While the window is minimised (<c>WM_SIZE</c>
/// with <c>SIZE_MINIMIZED</c>), cloaked by the desktop window manager (on another virtual desktop, or hidden
/// by the shell: <c>EVENT_OBJECT_CLOAKED</c>, which the platform hooks for its thread), or after a present
/// reported that nothing of it is visible (<c>DXGI_STATUS_OCCLUDED</c>), a requested frame is kept pending
/// instead of being delivered, and the window does not wake the frame pacer. The cloak event arrives through the
/// message loop after the window has been cloaked, so a frame about to be delivered reads the window's cloaked
/// state (<c>DWMWA_CLOAKED</c>) first and is held if it is set. Restoring the window ends the first state. The
/// second ends with the uncloak event, and a cloaked window sleeps until it comes. Only where the platform has no
/// cloak hook (<c>SetWinEventHook</c> failed) does a timer read the cloaked state every
/// <see cref="VisibilityPollMilliseconds"/> ms while a frame is pending, resuming frames once it is cleared. For the
/// third, a timer checks as often with a test present (<c>DXGI_PRESENT_TEST</c>, which draws nothing) whether the
/// window can be seen again.
/// The pending frame is then delivered at the next refresh. Input and everything else keep working meanwhile.
/// Windows 11 reports neither a cloaked nor a fully covered flip-model window as occluded when it presents,
/// so a window that other windows merely cover keeps its frames.
/// </para>
/// <para>
/// <b>Mouse.</b> Positions are client coordinates divided by the scale. The window captures the mouse
/// while any button is held, so moves and the release arrive even outside it, and asks for
/// <c>WM_MOUSELEAVE</c> on the first move after entering. When something else takes the capture while
/// buttons are held (a menu, a dialog, <c>Alt</c>+<c>Tab</c>, the system's <c>WM_CANCELMODE</c>), the press
/// ends with a <see cref="PointerEventKind.Cancel"/>. A press's <see cref="PointerEvent.ClickCount"/> counts
/// presses of the same button that follow each other within the system's double-click time
/// (<c>GetDoubleClickTime</c>) inside the double-click rectangle of the window's DPI
/// (<c>GetSystemMetricsForDpi</c>, <c>SM_CXDOUBLECLK</c> by <c>SM_CYDOUBLECLK</c>, centred on the first press),
/// measured with the messages' own times; its release carries the same count. Modifiers come from the
/// message (<c>Shift</c>, <c>Control</c>) and the thread's key state (<c>Alt</c>, the Windows key, the locks).
/// The mouse is <see cref="PointerType.Mouse"/> with <see cref="PointerEvent.PointerId"/> zero.
/// </para>
/// <para>
/// <b>Touch and pen</b> arrive as <c>WM_POINTER*</c> messages, which the window handles itself (so Windows
/// does not also turn them into mouse messages): each contact is a <see cref="PointerType.Touch"/> or
/// <see cref="PointerType.Pen"/> pointer with the system's pointer identifier, pressed with the primary
/// button (a pen's barrel button makes it the secondary one), moved, released, or cancelled when the system
/// takes it for a gesture or another window captures it. A pen hovering in range moves without a button, and
/// leaves. Click counts follow the mouse's rule per pointer type. Precision touchpads do not arrive here; see
/// the scrolling notes in <c>Win32Window.Input.cs</c>.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window : IPlatformWindow
{
    private const uint Style = User32.WS_OVERLAPPEDWINDOW;
    private const uint ExtendedStyle = 0;

    /// <summary>
    /// How often an occluded window, or a cloaked one with a frame pending on a platform without the cloak hook, checks
    /// whether it can be seen again.
    /// </summary>
    internal const uint VisibilityPollMilliseconds = 250; // Ours: a polling interval for a hidden window, not a design value.

    /// <summary>The <c>WM_TIMER</c> identifier of the occlusion check.</summary>
    private const nuint OcclusionTimer = 1;

    /// <summary>The <c>WM_TIMER</c> identifier of the cloak check (<see cref="DelayTimer"/> is 2).</summary>
    private const nuint CloakTimer = 3;

    /// <summary>The most touch and pen pointers tracked at the same time.</summary>
    private const int MaxPointers = 16;

    private readonly WindowsPlatform _platform;
    private readonly IWindowEvents _events;
    private readonly D3D11Renderer _renderer;
    private GCHandle _self;
    private nint _window;
    private bool _constructed;
    private bool _closing;
    private bool _closed;
    private bool _disposed;
    private bool _frameRequested;
    private bool _inSizeMove;
    private bool _minimized;
    private bool _occluded;
    private bool _cloaked;
    private bool _reportedOccluded; // Cloaked or occluded, as last told to the core.
    private bool _cloakTimerArmed;
    private bool _trackingLeave;
    private int _buttonsDown;
    private Size _size;
    private float _scale;
    private PixelSize _pixelSize;

    // Click counting: the last press, and the count each held button's release repeats.
    private PointerButton _clickButton;
    private PointerType _clickType;
    private int _clickTime;
    private POINT _clickPoint;
    private int _clickCount;
    private readonly int[] _buttonClickCounts = new int[4];

    // Touch and pen contacts in progress.
    private readonly uint[] _pointerIds = new uint[MaxPointers];
    // Stored as the underlying type: an array of an enum makes Native AOT keep the boxed enum, and with it
    // Enum.ToString and the reflection it needs.
    private readonly byte[] _pointerButtons = new byte[MaxPointers];
    private readonly int[] _pointerClickCounts = new int[MaxPointers];
    private int _pointerCount;

    internal Win32Window(WindowsPlatform platform, in WindowOptions options, IWindowEvents events, InputMethodContext inputMethod)
    {
        _platform = platform;
        _events = events;
        _inputMethod = inputMethod;
        _self = GCHandle.Alloc(this);
        WindowClass.EnsureRegistered();

        _options = options;
        string title = options.Title ?? string.Empty;
        fixed (char* className = WindowClass.Name)
        fixed (char* text = title)
        {
            _window = User32.CreateWindowExW(ExtendedStyleFor(options), className, text, Style,
                User32.CW_USEDEFAULT, User32.CW_USEDEFAULT, User32.CW_USEDEFAULT, User32.CW_USEDEFAULT,
                0, 0, Kernel32.GetModuleHandleW(null), (void*)GCHandle.ToIntPtr(_self));
        }
        if (_window == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            _self.Free();
            throw new InvalidOperationException("CreateWindowExW failed with error " + error.ToString() + ".");
        }

        try
        {
            ApplyFrameOptions(options);
            Place(options.Size);
            _startup?.AfterPlace();
            ReadGeometry(out _size, out _scale, out _pixelSize);
            _renderer = _surface?.CreateRenderer(_pixelSize) ?? D3D11Renderer.ForWindow(_window, _pixelSize);
            _renderer.ContentsLost = OnRendererReset;
        }
        catch
        {
            User32.DestroyWindow(_window);
            _window = 0;
            _self.Free();
            throw;
        }

        // No text target yet, so no input method: keys arrive as plain key messages.
        _inputMethod.SetEnabled(_window, false);

        // Activated unless the options say otherwise. When the process was started with a show command of
        // its own (a shortcut set to open minimised, say), Windows applies that one to the first window
        // instead of SW_SHOWNORMAL.
        bool inactive = options.ShowInactive || platform.OpensWindowsInactive;
        Show(options, inactive);
        ReadGeometry(out _size, out _scale, out _pixelSize);
        _renderer.Resize(_pixelSize);
        _minimized = User32.IsIconic(_window) != 0;
        _focused = User32.GetFocus() == _window;
        _state = ReadState();
        _constructed = true;
    }

    /// <inheritdoc />
    public Size Size => _size;

    /// <inheritdoc />
    public float Scale => _scale;

    /// <inheritdoc />
    public TimeSpan? FrameClockNow => WindowsPlatform.Now();

    /// <inheritdoc />
    /// <remarks>The client rectangle in device pixels, which is the size of the swap chain's buffers.</remarks>
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc />
    public IRenderer Renderer => _renderer;

    /// <summary>The platform that owns the window.</summary>
    internal WindowsPlatform Platform => _platform;

    /// <inheritdoc />
    public nint NativeHandle => _window;

    private Win32Native? _native;

    /// <inheritdoc />
    public Fuju.Platform.NativeWindow? Native => _native ??= new Win32Native(this);

    private sealed class Win32Native(Win32Window window) : Win32NativeWindow
    {
        public override nint Hwnd => window._closed ? 0 : window._window;
    }

    /// <summary>The window handle, for tests; zero once the window is gone.</summary>
    internal nint NativeWindow => _window;

    /// <summary>The receiver of this window's events, for tests.</summary>
    internal IWindowEvents Events => _events;

    /// <summary>Whether a frame has been requested and not yet delivered.</summary>
    internal bool FrameRequested => _frameRequested;

    /// <summary>Whether frames are held back because the window is minimised.</summary>
    internal bool IsMinimized => _minimized;

    /// <summary>Whether frames are held back because the last present found the window invisible.</summary>
    internal bool IsPresentOccluded => _occluded;

    /// <inheritdoc />
    /// <remarks>
    /// While the desktop window manager cloaks the window (it is on another virtual desktop, or the shell hides it) or
    /// a present found it invisible (the screen is locked or off). A window covered by other windows is not reported.
    /// </remarks>
    public bool IsOccluded => _reportedOccluded;

    /// <summary>Whether frames are held back because the desktop window manager has cloaked the window.</summary>
    internal bool IsCloaked => _cloaked;

    /// <summary>Whether the timer that reads the cloaked state is running.</summary>
    internal bool CloakTimerArmed => _cloakTimerArmed;

    /// <summary>Whether requested frames are held back (minimised, cloaked, occluded or hidden by the application).</summary>
    private bool Suspended => _minimized || _cloaked || _occluded || _hidden;

    /// <inheritdoc />
    /// <remarks>While the window is minimised or occluded the request is kept and delivered once it can be seen again.</remarks>
    public void RequestFrame()
    {
        if (_closed || _frameRequested)
            return;
        _frameRequested = true;
        if (_cloaked)
            PollCloak();
        if (!Suspended)
            _platform.RequestTick();
    }

    /// <inheritdoc />
    /// <remarks><see cref="IWindowEvents.OnClosed"/> is called before this method returns.</remarks>
    public void Close()
    {
        if (_closed)
            return;
        _remembered?.Save();
        ClosePopups(); // Popups go before their owner.
        _closing = true;
        DestroyNativeWindow();
        Finish();
    }

    /// <summary>Closes the window if it is open and releases its native objects.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        Close();
        _renderer.Dispose();
        _self.Free();
    }

    /// <summary>Delivers a requested frame; called by the platform for each tick of its pacer.</summary>
    internal void DeliverFrame(TimeSpan timestamp)
    {
        UpdateTouchpad();
        if (_closed || !_frameRequested || Suspended)
            return;
        // The cloak event comes after the window has been cloaked, and a tick can come before it.
        if (Dwmapi.IsCloaked(_window))
        {
            OnCloakChanged(true);
            return;
        }

        _frameRequested = false;
        _events.OnFrame(timestamp);
        AfterFrame();
    }

    /// <summary>This window's part of the window procedure.</summary>
    internal nint HandleMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (TryHandlePopupMessage(message, wParam, lParam, out nint popupResult))
            return popupResult;
        if (TryHandleAccessibilityMessage(message, wParam, lParam, out nint accessibilityResult))
            return accessibilityResult;
        if (TryHandleMenuMessage(message, wParam))
            return 0;
        if (TryHandleTouchpadMessage(message, wParam, out nint touchpadResult))
            return touchpadResult;
        if (TryHandleFrameMessage(window, message, wParam, lParam, out nint frameResult))
            return frameResult;
        if (_platform.SessionEnd is { } sessionEnd && (message is User32.WM_QUERYENDSESSION or User32.WM_ENDSESSION))
            return sessionEnd.Handle(window, message, wParam, lParam);

        switch (message)
        {
            case User32.WM_CLOSE:
                // The close button and Alt+F4: the core decides whether the window closes.
                if (!_closed)
                    _events.OnCloseRequested();
                return 0;

            case User32.WM_DESTROY:
                _beforeDestroy?.Invoke();
                if (!_closing)
                {
                    // Destroyed by something other than Close: the system, or a parent.
                    _closing = true;
                    _renderer.ReleaseSurface();
                    _window = 0;
                    Finish();
                }
                return 0;

            case User32.WM_SIZE:
                if (wParam == User32.SIZE_MINIMIZED)
                {
                    _minimized = true;
                }
                else
                {
                    bool restored = _minimized;
                    _minimized = false;
                    OnGeometryChanged();
                    if (restored)
                        Resume();
                }
                return 0;

            case User32.WM_DPICHANGED:
            {
                // Windows suggests a rectangle that keeps the window's logical size at the new DPI.
                RECT* suggested = (RECT*)lParam;
                User32.SetWindowPos(window, 0, suggested->Left, suggested->Top,
                    suggested->Right - suggested->Left, suggested->Bottom - suggested->Top,
                    User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);
                OnGeometryChanged();
                return 0;
            }

            case User32.WM_ENTERSIZEMOVE:
                _inSizeMove = true;
                break;

            case User32.WM_EXITSIZEMOVE:
                _inSizeMove = false;
                break;

            case User32.WM_TIMER:
                if (wParam == (nint)OcclusionTimer)
                {
                    CheckOcclusion();
                    return 0;
                }

                if (wParam == (nint)CloakTimer)
                {
                    CheckCloak();
                    return 0;
                }

                if (wParam == (nint)DelayTimer)
                {
                    OnDelayTimer();
                    return 0;
                }

                break;

            case User32.WM_SETTINGCHANGE:
            case User32.WM_SYSCOLORCHANGE:
            case User32.WM_THEMECHANGED:
            case User32.WM_DWMCOLORIZATIONCOLORCHANGED:
                if (message == User32.WM_SETTINGCHANGE)
                    _events.OnLocaleChanged();
                _platform.OnSystemSettingsChanged();
                break;

            case User32.WM_POWERBROADCAST:
                _platform.OnPowerBroadcast(wParam);
                break;

            case User32.WM_ERASEBKGND:
                return 1;

            case User32.WM_PAINT:
            {
                // The swap chain holds the content; there is nothing to paint with GDI.
                PAINTSTRUCT paint;
                User32.BeginPaint(window, &paint);
                User32.EndPaint(window, &paint);
                return 0;
            }

            case User32.WM_MOUSEMOVE:
                if (!_trackingLeave && _buttonsDown == 0)
                {
                    TRACKMOUSEEVENT track = new() { Size = (uint)sizeof(TRACKMOUSEEVENT), Flags = User32.TME_LEAVE, Window = window };
                    _trackingLeave = User32.TrackMouseEvent(&track) != 0;
                }
                Mouse(PointerEventKind.Move, wParam, lParam, PointerButton.None, 0);
                return 0;

            case User32.WM_LBUTTONDOWN:
                Press(wParam, lParam, PointerButton.Primary);
                return 0;
            case User32.WM_LBUTTONUP:
                Release(wParam, lParam, PointerButton.Primary);
                return 0;
            case User32.WM_RBUTTONDOWN:
                Press(wParam, lParam, PointerButton.Secondary);
                return 0;
            case User32.WM_RBUTTONUP:
                Release(wParam, lParam, PointerButton.Secondary);
                return 0;
            case User32.WM_MBUTTONDOWN:
                Press(wParam, lParam, PointerButton.Middle);
                return 0;
            case User32.WM_MBUTTONUP:
                Release(wParam, lParam, PointerButton.Middle);
                return 0;

            case User32.WM_CAPTURECHANGED:
                // Something else took the capture (a menu, Alt+Tab, WM_CANCELMODE): the held buttons no longer count.
                if (lParam != window && _buttonsDown != 0)
                {
                    _buttonsDown = 0;
                    Array.Clear(_buttonClickCounts);
                    if (!_closed)
                        ReportAtCursor(PointerEventKind.Cancel);
                }
                return 0;

            case User32.WM_MOUSELEAVE:
                _trackingLeave = false;
                if (!_closed)
                    ReportAtCursor(PointerEventKind.Leave);
                return 0;

            case User32.WM_POINTERDOWN:
            case User32.WM_POINTERUPDATE:
            case User32.WM_POINTERUP:
            case User32.WM_POINTERLEAVE:
            case User32.WM_POINTERCAPTURECHANGED:
            {
                uint id = (uint)(wParam & 0xFFFF);
                uint type;
                if (User32.GetPointerType(id, &type) != 0 && (type == User32.PT_TOUCH || type == User32.PT_PEN))
                {
                    POINT screen = new() { X = User32.SignedLow(lParam), Y = User32.SignedHigh(lParam) };
                    // When the contact moved, by the counter the frame clock reads (Source: POINTER_INFO, PerformanceCount:
                    // "The value of the high-resolution performance counter when the pointer message was received"),
                    // so several messages handled in one pass of the loop keep the times between them. The message time
                    // counts in the system's ticks of 10 to 16 ms, too coarse to take a speed from.
                    POINTER_INFO info;
                    TimeSpan eventTime = User32.GetPointerInfo(id, &info) != 0 && info.PerformanceCount != 0
                        ? Stopwatch.GetElapsedTime(0, (long)info.PerformanceCount)
                        : default;
                    HandlePointer(message, id, type == User32.PT_PEN ? PointerType.Pen : PointerType.Touch,
                        (uint)((wParam >> 16) & 0xFFFF), screen, User32.GetMessageTime(), eventTime);
                    return 0;
                }
                // The mouse (where mouse-in-pointer mode is on) and touchpads: Windows makes mouse messages of them.
                break;
            }
        }

        if (TryHandleInput(window, message, wParam, lParam, out nint result))
            return result;
        return User32.DefWindowProcW(window, message, wParam, lParam);
    }

    // ---- Mouse ----

    private void Press(nint wParam, nint lParam, PointerButton button)
    {
        if (_buttonsDown == 0)
            User32.SetCapture(_window);
        _buttonsDown |= 1 << (int)button;
        POINT point = new() { X = User32.SignedLow(lParam), Y = User32.SignedHigh(lParam) };
        int count = CountClick(button, PointerType.Mouse, point, User32.GetMessageTime());
        _buttonClickCounts[(int)button] = count;
        Mouse(PointerEventKind.Down, wParam, lParam, button, count);
    }

    private void Release(nint wParam, nint lParam, PointerButton button)
    {
        int bit = 1 << (int)button;
        bool wasDown = (_buttonsDown & bit) != 0;
        _buttonsDown &= ~bit;
        int count = _buttonClickCounts[(int)button];
        _buttonClickCounts[(int)button] = 0;
        if (wasDown && _buttonsDown == 0)
            User32.ReleaseCapture();
        Mouse(PointerEventKind.Up, wParam, lParam, button, wasDown ? count : 0);
    }

    private void Mouse(PointerEventKind kind, nint wParam, nint lParam, PointerButton button, int clickCount)
    {
        if (_closed)
            return;
        PointerEvent pointerEvent = new(kind, new Point(User32.SignedLow(lParam) / _scale, User32.SignedHigh(lParam) / _scale), button)
        {
            ClickCount = clickCount,
            Modifiers = MouseModifiers(wParam),
        };
        _events.OnPointer(in pointerEvent);
    }

    /// <summary>A leave or a cancel, at the cursor's current position.</summary>
    private void ReportAtCursor(PointerEventKind kind)
    {
        POINT cursor;
        User32.GetCursorPos(&cursor);
        User32.ScreenToClient(_window, &cursor);
        PointerEvent pointerEvent = new(kind, new Point(cursor.X / _scale, cursor.Y / _scale), PointerButton.None)
        {
            Modifiers = Win32Keys.Modifiers(),
        };
        _events.OnPointer(in pointerEvent);
    }

    /// <summary>The modifiers of a mouse message: <c>Shift</c> and <c>Control</c> from its flags, the rest from the key state.</summary>
    private static KeyModifiers MouseModifiers(nint wParam)
    {
        KeyModifiers modifiers = Win32Keys.Modifiers() & ~(KeyModifiers.Shift | KeyModifiers.Control);
        if ((wParam & User32.MK_SHIFT) != 0)
            modifiers |= KeyModifiers.Shift;
        if ((wParam & User32.MK_CONTROL) != 0)
            modifiers |= KeyModifiers.Control;
        return modifiers;
    }

    private TapCounter _taps; // A finger's taps.

    /// <summary>
    /// The click count of a press: one more than the last press's if it was of the same button and pointer type,
    /// within the double-click time and inside the double-click rectangle around the first press of the series, the pen's
    /// own where the user set them.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <param name="type">The pointer type.</param>
    /// <param name="point">Where, in client device pixels.</param>
    /// <param name="time">The message's time (<c>GetMessageTime</c>), in milliseconds.</param>
    internal int CountClick(PointerButton button, PointerType type, POINT point, int time)
    {
        uint dpi = User32.GetDpiForWindow(_window);
        int width = User32.GetSystemMetricsForDpi(User32.SM_CXDOUBLECLK, dpi);
        int height = User32.GetSystemMetricsForDpi(User32.SM_CYDOUBLECLK, dpi);
        int reachX = width / 2, reachY = height / 2;
        uint longest = User32.GetDoubleClickTime();
        if (type == PointerType.Pen)
        {
            (uint penTime, uint penDistance) = Win32Settings.PenDoubleTap();
            if (penTime > 0)
                longest = penTime;
            if (penDistance > 0)
                reachX = reachY = (int)(penDistance * dpi / 96);
        }

        bool series = _clickCount > 0 && button == _clickButton && type == _clickType &&
                      (uint)(time - _clickTime) <= longest &&
                      Math.Abs(point.X - _clickPoint.X) <= reachX && Math.Abs(point.Y - _clickPoint.Y) <= reachY;
        if (series)
        {
            _clickCount++;
        }
        else
        {
            _clickCount = 1;
            _clickPoint = point;
        }

        _clickButton = button;
        _clickType = type;
        _clickTime = time;
        return _clickCount;
    }

    // ---- Touch and pen ----

    /// <summary>
    /// A <c>WM_POINTER*</c> message of a touch or pen pointer, already decoded: the pointer identifier, the
    /// <c>POINTER_MESSAGE_FLAG_*</c> flags of the message's <c>WPARAM</c>, the position in screen pixels and the
    /// message time, and when the contact moved on the frame clock where the system says. Called by the window
    /// procedure, and by the tests, which cannot create real pointers.
    /// </summary>
    internal void HandlePointer(uint message, uint pointerId, PointerType type, uint flags, POINT screen, int time, TimeSpan eventTime = default)
    {
        if (_closed)
            return;
        POINT client = screen;
        User32.ScreenToClient(_window, &client);
        Point position = new(client.X / _scale, client.Y / _scale);
        int slot = FindPointer(pointerId);
        switch (message)
        {
            case User32.WM_POINTERDOWN:
            {
                PointerButton button = type == PointerType.Pen && (flags & User32.POINTER_MESSAGE_FLAG_SECONDBUTTON) != 0
                    ? PointerButton.Secondary
                    : PointerButton.Primary;
                // A finger's taps are counted as on every other system without a count of its own: the mouse's
                // double-click rectangle is a few pixels, narrower than a fingertip lands twice.
                int count = type == PointerType.Touch
                    ? _taps.Press(TimeSpan.FromTicks(time * TimeSpan.TicksPerMillisecond), position, type, button,
                        new TapLimits { DoubleTapTimeout = Win32Settings.TouchDoubleTapTime() })
                    : CountClick(button, type, client, time);
                if (slot < 0 && _pointerCount < MaxPointers)
                {
                    slot = _pointerCount++;
                    _pointerIds[slot] = pointerId;
                }
                if (slot >= 0)
                {
                    _pointerButtons[slot] = (byte)button;
                    _pointerClickCounts[slot] = count;
                }
                ReportPointer(PointerEventKind.Down, position, button, count, type, pointerId, eventTime);
                return;
            }

            case User32.WM_POINTERUPDATE:
                if (type == PointerType.Touch)
                    _taps.Move(position);
                ReportPointer(PointerEventKind.Move, position, PointerButton.None, 0, type, pointerId, eventTime);
                return;

            case User32.WM_POINTERUP:
            {
                if (slot < 0)
                    return; // A contact that began elsewhere.
                PointerButton button = (PointerButton)_pointerButtons[slot];
                int count = _pointerClickCounts[slot];
                RemovePointer(slot);
                if ((flags & User32.POINTER_MESSAGE_FLAG_CANCELED) != 0)
                {
                    if (type == PointerType.Touch)
                        _taps.Cancel();
                    ReportPointer(PointerEventKind.Cancel, position, PointerButton.None, 0, type, pointerId, eventTime);
                }
                else
                {
                    if (type == PointerType.Touch)
                        _taps.Release(TimeSpan.FromTicks(time * TimeSpan.TicksPerMillisecond), type, button);
                    ReportPointer(PointerEventKind.Up, position, button, count, type, pointerId, eventTime);
                }
                return;
            }

            case User32.WM_POINTERCAPTURECHANGED:
                if (slot >= 0)
                {
                    RemovePointer(slot);
                    ReportPointer(PointerEventKind.Cancel, position, PointerButton.None, 0, type, pointerId, eventTime);
                }
                return;

            case User32.WM_POINTERLEAVE:
                ReportPointer(PointerEventKind.Leave, position, PointerButton.None, 0, type, pointerId, eventTime);
                return;
        }
    }

    private void ReportPointer(PointerEventKind kind, Point position, PointerButton button, int clickCount, PointerType type, uint pointerId, TimeSpan eventTime)
    {
        PointerEvent pointerEvent = new(kind, position, button)
        {
            ClickCount = clickCount,
            Modifiers = Win32Keys.Modifiers(),
            PointerType = type,
            PointerId = pointerId,
            Time = eventTime,
        };
        _events.OnPointer(in pointerEvent);
    }

    private int FindPointer(uint pointerId)
    {
        for (int i = 0; i < _pointerCount; i++)
        {
            if (_pointerIds[i] == pointerId)
                return i;
        }

        return -1;
    }

    private void RemovePointer(int slot)
    {
        int last = --_pointerCount;
        _pointerIds[slot] = _pointerIds[last];
        _pointerButtons[slot] = _pointerButtons[last];
        _pointerClickCounts[slot] = _pointerClickCounts[last];
    }

    // ---- Frames and geometry ----

    /// <summary>After a frame: a present that found the window invisible holds back further frames.</summary>
    private void AfterFrame()
    {
        _popupRole?.AfterFirstFrame();
        if (_closed || _occluded || !_renderer.PresentWasOccluded)
            return;
        _occluded = true;
        User32.SetTimer(_window, OcclusionTimer, VisibilityPollMilliseconds, null);
        ReportOcclusion();
    }

    /// <summary>The occlusion timer: resumes frames once a test present finds the window visible.</summary>
    private void CheckOcclusion()
    {
        if (_closed || !_occluded || _renderer.TestOccluded())
            return;
        _occluded = false;
        User32.KillTimer(_window, OcclusionTimer);
        ReportOcclusion();
        Resume();
    }

    /// <summary>The window was cloaked (moved to another virtual desktop, hidden by the shell) or uncloaked.</summary>
    internal void OnCloakChanged(bool cloaked)
    {
        if (_closed || cloaked == _cloaked)
            return;
        _cloaked = cloaked;
        ReportOcclusion();
        if (cloaked)
        {
            if (_frameRequested)
                PollCloak();
            return;
        }

        StopCloakTimer();
        Resume();
    }

    /// <summary>Tells the core when the window has become occluded or seen again, cloaked or found so by a present.</summary>
    private void ReportOcclusion()
    {
        bool occluded = _cloaked || _occluded;
        if (_closed || occluded == _reportedOccluded)
            return;
        _reportedOccluded = occluded;
        _events.OnOcclusionChanged(occluded);
    }

    /// <summary>
    /// Starts the cloak check, which ends the cloak when the window manager no longer reports it, where the platform has
    /// no cloak hook to send the uncloak event. It runs only while the window is cloaked with a frame pending.
    /// </summary>
    private void PollCloak()
    {
        if (_platform.HasCloakHook || _cloakTimerArmed)
            return;
        User32.SetTimer(_window, CloakTimer, VisibilityPollMilliseconds, null);
        _cloakTimerArmed = true;
    }

    /// <summary>Stops the cloak check if it runs.</summary>
    private void StopCloakTimer()
    {
        if (!_cloakTimerArmed)
            return;
        User32.KillTimer(_window, CloakTimer);
        _cloakTimerArmed = false;
    }

    /// <summary>The cloak timer: resumes frames once the window is no longer cloaked.</summary>
    private void CheckCloak()
    {
        if (!_closed && _cloaked && Dwmapi.IsCloaked(_window))
            return;
        StopCloakTimer();
        OnCloakChanged(false);
    }

    /// <summary>The window can be seen again: a frame requested meanwhile is delivered at the next refresh.</summary>
    private void Resume()
    {
        if (!_closed && !Suspended && _frameRequested)
            _platform.RequestTick();
    }

    /// <summary>The client size or the DPI may have changed.</summary>
    private void OnGeometryChanged()
    {
        // Windows sends WM_SIZE while the constructor is still assembling the window.
        if (_closed || !_constructed)
            return;

        ReadGeometry(out Size size, out float scale, out PixelSize pixelSize);
        if (size == _size && scale == _scale && pixelSize == _pixelSize)
            return;

        _size = size;
        _scale = scale;
        _pixelSize = pixelSize;
        _renderer.Resize(pixelSize);
        _touchpad?.Resize(pixelSize);
        _accessibility?.OnScaleChanged(scale);
        _events.OnResize(size, scale);

        // During a live resize, draw now, so that the frame for this size is presented before Windows
        // continues with the next step of the drag.
        if (_inSizeMove && _frameRequested && !_closed && !Suspended)
        {
            _frameRequested = false;
            _events.OnFrame(WindowsPlatform.Now());
            AfterFrame();
        }
    }

    /// <summary>Sizes the window for <paramref name="logicalSize"/> at its DPI and centres it on its monitor's work area.</summary>
    private void Place(Size logicalSize)
    {
        uint dpi = User32.GetDpiForWindow(_window);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            float scale = dpi / 96f;
            RECT frame = new()
            {
                Right = Math.Max(1, (int)MathF.Round(Math.Max(1, logicalSize.Width) * scale)),
                Bottom = Math.Max(1, (int)MathF.Round(Math.Max(1, logicalSize.Height) * scale)),
            };
            User32.AdjustWindowRectExForDpi(&frame, Style, 0, ExtendedStyle, dpi);
            if (_options.TitleBar == TitleBarStyle.Custom)
                frame.Top = 0; // The client area reaches the top of the window: no caption, no top border.
            int width = frame.Right - frame.Left;
            int height = frame.Bottom - frame.Top;

            MONITORINFO monitor = new() { Size = (uint)sizeof(MONITORINFO) };
            User32.GetMonitorInfoW(User32.MonitorFromWindow(_window, User32.MONITOR_DEFAULTTONEAREST), &monitor);
            int x = monitor.Work.Left + (monitor.Work.Right - monitor.Work.Left - width) / 2;
            int y = monitor.Work.Top + (monitor.Work.Bottom - monitor.Work.Top - height) / 2;
            User32.SetWindowPos(_window, 0, x, y, width, height, User32.SWP_NOZORDER | User32.SWP_NOACTIVATE);

            // Moving the window may have put it on a monitor with another DPI; size it again for that one.
            uint placed = User32.GetDpiForWindow(_window);
            if (placed == dpi)
                return;
            dpi = placed;
        }
    }

    private void ReadGeometry(out Size size, out float scale, out PixelSize pixelSize)
    {
        RECT client;
        User32.GetClientRect(_window, &client);
        pixelSize = new PixelSize(Math.Max(0, client.Right - client.Left), Math.Max(0, client.Bottom - client.Top));
        uint dpi = User32.GetDpiForWindow(_window);
        scale = (dpi == 0 ? 96 : dpi) / 96f;
        size = new Size(pixelSize.Width / scale, pixelSize.Height / scale);
    }

    private void DestroyNativeWindow()
    {
        if (_window == 0)
            return;
        DisposeTouchpad();

        // The swap chain goes before the window it presents to.
        _renderer.ReleaseSurface();
        nint window = _window;
        _window = 0;
        User32.DestroyWindow(window);
    }

    private void Finish()
    {
        if (_closed)
            return;
        _closed = true;
        _frameRequested = false;
        _buttonsDown = 0;
        _pointerCount = 0;
        ForgetKeyboardState();
        _popupRole?.Detach();
        try
        {
            _events.OnClosed();
        }
        finally
        {
            _platform.OnWindowClosed(this);
        }
    }
}
