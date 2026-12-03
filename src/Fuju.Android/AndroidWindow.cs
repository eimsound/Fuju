using System.Runtime.InteropServices;
using System.Text;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Views.InputMethods;
using Fuju.Android.Input;
using Fuju.Android.Interop;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Wgpu;
using Fuju.Wgpu.Interop;
using Java.Interop;
using AndroidInsets = Android.Graphics.Insets;
using AndroidKeycode = Android.Views.Keycode;
using AndroidKeyEvent = Android.Views.KeyEvent;
using FujuKeyEvent = Fuju.Platform.KeyEvent;
using AndroidSurface = Android.Views.Surface;

namespace Fuju.Android;

/// <summary>
/// The single main window backed by an Android <see cref="FujuSurfaceView"/> and rendered by
/// <see cref="WgpuRenderer"/> on <see cref="WGPUSurface"/> from <c>ANativeWindow</c>.
/// </summary>
internal sealed unsafe partial class AndroidWindow : IPlatformWindow
{
    // Source: standard Android mouse scroll wheel notch distance in dp (~48 dp, matches ViewConfiguration/Wayland).
    private const float ScrollPixelsPerTick = 48f;

    private readonly AndroidPlatform _platform;
    private readonly FujuSurfaceView _view;
    private readonly IWindowEvents _events;
    private readonly WgpuContext _context;
    private readonly WgpuRenderer _renderer;
    private readonly FrameCallback _frameCallback;
    private Java.Lang.Runnable? _delayedFrame; // Posted to the main looper for RequestFrameAfter.

    private nint _nativeWindow;
    private FrameRateCategory _frameRateCategory; // What the core last said the content needs (SetFrameRateHint),
    private float _frameRateFps; // with the content's rate.
    private float _highestRefreshRate; // The display's, at the current resolution; 0 until first needed.
    private PixelSize _pixelSize;
    private Size _size;
    private float _scale;
    private Edges _safeAreaInsets;
    private Edges _keyboardInsets;
    private bool _surfaceReady;
    private bool _frameRequested;
    private bool _frameScheduled;
    private bool _focused;
    private bool _closed;
    private bool _disposed;

    private TextInputState _textInput;
    private FujuInputConnection? _inputConnection;
    private (int SelectionStart, int SelectionEnd, int CompositionStart, int CompositionEnd) _reportedSelection = (-1, -1, -1, -1);
    private int _imeCalls; // Inside a call from the input method.
    private AndroidAccessibility? _accessibility;
    private TapCounter _clickCounter;

    public AndroidWindow(AndroidPlatform platform, FujuSurfaceView view, ISurfaceHolder holder, int widthPx, int heightPx, IWindowEvents events)
    {
        _platform = platform;
        _view = view;
        _events = events;
        _frameCallback = new FrameCallback(this);

        _scale = ReadScale(view);
        _pixelSize = new PixelSize(Math.Max(1, widthPx), Math.Max(1, heightPx));
        _size = new Size(_pixelSize.Width / _scale, _pixelSize.Height / _scale);

        (_nativeWindow, WGPUSurface wgpuSurface, _context) = CreateContextAndSurface(holder);
        _renderer = WgpuRenderer.ForSurface(_context, wgpuSurface, _pixelSize, WGPUPresentMode.Fifo, transparent: false);
        _renderer.ContentsLost = () => _events.OnRendererReset();
        _surfaceReady = true;

        _view.AttachWindow(this);
        _view.RequestFocus();
        _focused = _view.HasWindowFocus;

        if (_view.RootWindowInsets is { } initialInsets)
            ReadInsets(initialInsets, notify: false);
    }

    /// <inheritdoc/>
    public Size Size => _size;

    /// <inheritdoc/>
    public float Scale => _scale;

    /// <inheritdoc/>
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc/>
    public IRenderer Renderer => _renderer;

    /// <inheritdoc/>
    public nint NativeHandle => _view.Handle;

    /// <inheritdoc/>
    public bool IsFocused => _focused;

    /// <inheritdoc/>
    public Edges SafeAreaInsets => _safeAreaInsets;

    /// <inheritdoc/>
    public Edges KeyboardInsets => _keyboardInsets;

    internal bool IsTextInputActive => _textInput.IsActive;

    /// <inheritdoc/>
    /// <remarks>
    /// The surface's frame rate vote (<c>ANativeWindow_setFrameRate</c>), from which the system picks the display's
    /// refresh rate: the display's highest for fast motion, 60 for ordinary animations, the content's rate with
    /// fixed-source compatibility for a video, and no vote once nothing moves, which Android asks of a visible surface
    /// that is not being drawn to.
    /// </remarks>
    public void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)
    {
        _frameRateCategory = category;
        _frameRateFps = framesPerSecond;
        ApplyFrameRate();
    }

    private void ApplyFrameRate()
    {
        if (_nativeWindow == 0 || _closed)
            return;
        bool atLeast = OperatingSystem.IsAndroidVersionAtLeast(36); // FRAME_RATE_COMPATIBILITY_AT_LEAST: "for UIs, animations, scrolling and fling".
        sbyte ui = atLeast ? AndroidNative.FrameRateCompatibilityAtLeast : AndroidNative.FrameRateCompatibilityDefault;
        (float rate, sbyte compatibility) = _frameRateCategory switch
        {
            FrameRateCategory.High => (HighestRefreshRate(), ui),
            FrameRateCategory.Normal => (60f, ui), // Source: Android's adaptive refresh rate guide: "Normal", "often set to 60 Hz".
            FrameRateCategory.Content => (_frameRateFps, AndroidNative.FrameRateCompatibilityFixedSource), // Source: the frame rate guide, for video.
            _ => (0f, AndroidNative.FrameRateCompatibilityDefault),
        };
        AndroidNative.ANativeWindow_setFrameRate(_nativeWindow, rate, compatibility);
    }

    /// <summary>The highest refresh rate the display offers at its current resolution.</summary>
    private float HighestRefreshRate()
    {
        if (_highestRefreshRate > 0)
            return _highestRefreshRate;
        float highest = 60;
        if (_view.Display is { } display && display.GetMode() is { } current)
        {
            foreach (Display.Mode mode in display.GetSupportedModes() ?? [])
            {
                if (mode.PhysicalWidth == current.PhysicalWidth && mode.PhysicalHeight == current.PhysicalHeight)
                    highest = Math.Max(highest, mode.RefreshRate);
            }
        }

        return _highestRefreshRate = highest;
    }

    /// <inheritdoc/>
    /// <remarks>The view's long-press haptic, as a long click gives, subject to the user's touch-feedback setting.</remarks>
    public void PerformLongPressFeedback() => _view.PerformHapticFeedback(FeedbackConstants.LongPress);

    /// <inheritdoc/>
    public void RequestFrame()
    {
        if (_closed)
            return;
        _frameRequested = true;
        if (_surfaceReady && !_frameScheduled)
            ScheduleFrame();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A runnable posted to the main looper with the delay (on the uptime clock the choreographer's frame times are on),
    /// replaced by each later request, that asks for a frame when it runs. Until then no frame callback is posted.
    /// </remarks>
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed)
            return;
        Handler? handler = _view.Handler;
        if (delay <= TimeSpan.Zero || handler is null)
        {
            RequestFrame();
            return;
        }

        _delayedFrame ??= new Java.Lang.Runnable(RequestFrame);
        handler.RemoveCallbacks(_delayedFrame);
        handler.PostDelayed(_delayedFrame, (long)Math.Ceiling(delay.TotalMilliseconds));
    }

    /// <inheritdoc/>
    public void Close()
    {
        if (_closed)
            return;
        ClosePopups();
        _closed = true;
        _frameRequested = false;
        _surfaceReady = false;
        CancelFrame();
        if (_delayedFrame is not null)
            _view.Handler?.RemoveCallbacks(_delayedFrame);
        _inputConnection?.ResetComposition();
        _view.DetachWindow();
        if (IsPopup)
            ClosePopupView();
        else
            UpdateBackCallback();
        try
        {
            _events.OnClosed();
        }
        finally
        {
            if (!IsPopup)
                _platform.OnWindowClosed(this);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        Close();
        _disposed = true;

        _accessibility?.Dispose();
        _accessibility = null;

        // Release WgpuRenderer (and its WGPUSurface) strictly BEFORE releasing ANativeWindow.
        _renderer.Dispose();
        if (!IsPopup)
            _context.Dispose(); // A popup draws with its main window's device.
        ReleaseNativeWindow();

        _inputConnection?.Dispose();
        _inputConnection = null;
        _frameCallback.Dispose();
        _delayedFrame?.Dispose();
    }

    /// <inheritdoc/>
    public void SetTitle(string title)
    {
    }

    /// <inheritdoc/>
    public void SetCursor(CursorShape cursor)
    {
    }

    /// <inheritdoc/>
    public void SetTextInput(in TextInputState state)
    {
        if (_closed || RouteTextInput(state))
            return;
        ApplyTextInput(state);
    }

    private void ApplyTextInput(in TextInputState state)
    {
        if (_closed)
            return;
        TextInputState previous = _textInput;
        _textInput = state;

        var imm = _view.Context?.GetSystemService(Context.InputMethodService) as InputMethodManager;
        if (state.IsActive)
        {
            if (!previous.IsActive)
                _view.RequestFocus();
            if (!previous.IsActive || state.Purpose != previous.Purpose || state.Content.IsAvailable != previous.Content.IsAvailable)
            {
                _reportedSelection = (-1, -1, -1, -1);
                imm?.RestartInput(_view);
            }
            else if (imm is not null)
            {
                ReportSelection(imm, state.Content, previous.Content);
            }
        }
        else if (previous.IsActive)
        {
            _inputConnection?.ResetComposition();
            imm?.HideSoftInputFromWindow(_view.WindowToken, HideSoftInputFlags.None);
            imm?.RestartInput(_view);
        }
    }

    /// <summary>
    /// Tells the input method where the selection and the composition are after every change, its own included, as an
    /// <c>EditText</c> does (<c>InputMethodManager.updateSelection</c>), and gives the extracted text again to one that
    /// monitors it. A composition the core ended by itself (a tap elsewhere) is forgotten here; the input method learns
    /// it from the selection.
    /// </summary>
    private void ReportSelection(InputMethodManager imm, in TextInputContent content, in TextInputContent previous)
    {
        if (!content.IsAvailable)
            return;
        if (_imeCalls == 0 && content.CompositionLength == 0 && _inputConnection is { IsComposing: true } connection)
            connection.ForgetComposition();
        var selection = (content.SelectionStart, content.SelectionEnd, content.CompositionStart, content.CompositionEnd);
        if (selection == _reportedSelection && content.Version == previous.Version)
            return;
        if (selection != _reportedSelection)
        {
            _reportedSelection = selection;
            imm.UpdateSelection(_view, selection.SelectionStart, selection.SelectionEnd, selection.CompositionStart, selection.CompositionEnd);
        }

        _inputConnection?.ReportExtractedText(imm, _view);
    }

    /// <inheritdoc/>
    public void ShowSoftKeyboard()
    {
        if (_popupOwner is not null)
        {
            if (!_closed)
                Root.ShowSoftKeyboard();
            return;
        }
        if (_closed || !_textInput.IsActive)
            return;
        _view.RequestFocus();
        (_view.Context?.GetSystemService(Context.InputMethodService) as InputMethodManager)?.ShowSoftInput(_view, ShowFlags.Implicit);
    }

    /// <inheritdoc/>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (!AndroidAccessibility.IsSupported || _closed)
            return null;
        if (_accessibility is null)
        {
            _accessibility = new AndroidAccessibility(tree, _view, _scale);
            _view.AttachAccessibility(_accessibility);
        }
        return _accessibility;
    }

    /// <inheritdoc/>
    public void SetAppearance(bool isDark)
    {
        if (_closed || IsPopup || _platform.Activity?.Window?.InsetsController is not { } controller)
            return;
        int mask = (int)(WindowInsetsControllerAppearance.LightStatusBars | WindowInsetsControllerAppearance.LightNavigationBars);
        int value = isDark ? 0 : mask;
        controller.SetSystemBarsAppearance(value, mask);
    }

    // ---- Surface lifecycle ----

    internal void OnSurfaceCreated(ISurfaceHolder holder)
    {
        if (_closed || _disposed || _surfaceReady)
            return;

        if (holder.Surface is not { IsValid: true } surface)
            return;

        nint nativeWindow = AndroidNative.ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, surface.Handle);
        if (nativeWindow == 0)
            return;

        WGPUSurfaceSourceAndroidNativeWindow source = new()
        {
            Chain = new WGPUChainedStruct { SType = WGPUSType.SurfaceSourceAndroidNativeWindow },
            Window = (void*)nativeWindow,
        };
        WGPUSurface wgpuSurface = _context.CreateSurface(&source.Chain);
        if (wgpuSurface.IsNull)
        {
            AndroidNative.ANativeWindow_release(nativeWindow);
            return;
        }

        _nativeWindow = nativeWindow;
        ApplyFrameRate(); // A new surface has no vote of its own yet.
        _renderer.AttachSurface(wgpuSurface);
        _surfaceReady = true;
        _renderer.Resize(_pixelSize);
        _events.OnRendererReset();
        if (_frameRequested && !_frameScheduled)
            ScheduleFrame();
    }

    internal void OnSurfaceChanged(ISurfaceHolder holder, int width, int height)
    {
        if (_closed || _disposed || width <= 0 || height <= 0)
            return;

        if (!_surfaceReady)
            OnSurfaceCreated(holder);

        UpdateGeometry(width, height, ReadScale(_view));
    }

    internal void OnSurfaceDestroyed()
    {
        if (_disposed)
            return;
        _surfaceReady = false;
        CancelFrame();
        // Release WgpuRenderer's WGPUSurface strictly BEFORE ANativeWindow_release.
        _renderer.ReleaseSurface();
        ReleaseNativeWindow();
    }

    internal void OnDensityChanged()
    {
        if (_closed || _disposed)
            return;
        UpdateGeometry(_pixelSize.Width, _pixelSize.Height, ReadScale(_view));
    }

    private void UpdateGeometry(int widthPx, int heightPx, float scale)
    {
        PixelSize pixelSize = new(Math.Max(1, widthPx), Math.Max(1, heightPx));
        Size size = new(pixelSize.Width / scale, pixelSize.Height / scale);
        if (pixelSize == _pixelSize && scale == _scale && size == _size)
            return;

        bool scaleChanged = scale != _scale;
        _pixelSize = pixelSize;
        _scale = scale;
        _size = size;
        if (scaleChanged && AndroidAccessibility.IsSupported)
            _accessibility?.OnScaleChanged(scale);

        _renderer.Resize(_pixelSize);
        _events.OnResize(_size, _scale);
        if (!IsPopup)
            RequestPopupsClose();
    }

    // ---- Focus & insets ----

    internal void OnFocusChanged(bool focused)
    {
        if (_closed || focused == _focused)
            return;
        _focused = focused;
        _events.OnFocusChanged(focused);
    }

    internal void OnApplyWindowInsets(WindowInsets insets)
    {
        if (_closed || IsPopup)
            return;
        ReadInsets(insets, notify: true);
    }

    private void ReadInsets(WindowInsets insets, bool notify)
    {
        AndroidInsets safe = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
        AndroidInsets ime = insets.GetInsets(WindowInsets.Type.Ime());
        Edges nextSafe = new(safe.Left / _scale, safe.Top / _scale, safe.Right / _scale, safe.Bottom / _scale);
        Edges nextKeyboard = new(ime.Left / _scale, ime.Top / _scale, ime.Right / _scale, ime.Bottom / _scale);
        if (nextSafe == _safeAreaInsets && nextKeyboard == _keyboardInsets)
            return;

        _safeAreaInsets = nextSafe;
        _keyboardInsets = nextKeyboard;
        if (notify)
        {
            _events.OnSafeAreaChanged();
            if (!_closed)
                PlacePopupsAgain();
        }
    }

    // ---- Frame loop ----

    private void ScheduleFrame()
    {
        if (_frameScheduled || !_surfaceReady || _closed)
            return;
        if (Choreographer.Instance is { } choreographer)
        {
            _frameScheduled = true;
            choreographer.PostFrameCallback(_frameCallback);
        }
    }

    /// <summary>Takes back a posted frame callback: one whose peer is disposed would fail when the choreographer ran it.</summary>
    private void CancelFrame()
    {
        if (!_frameScheduled)
            return;
        _frameScheduled = false;
        Choreographer.Instance?.RemoveFrameCallback(_frameCallback);
    }

    private void DoFrame(long frameTimeNanos)
    {
        _frameScheduled = false;
        if (_closed || !_surfaceReady || !_frameRequested)
            return;

        _frameRequested = false;
        _events.OnFrame(TimeSpan.FromTicks(frameTimeNanos / 100));
    }

    // ---- Input: touch, mouse, keys, IME ----

    internal bool OnTouchEvent(MotionEvent ev)
    {
        if (_closed)
            return false;

        int action = (int)ev.ActionMasked;
        int actionIndex = ev.ActionIndex;
        TimeSpan time = TimeSpan.FromMilliseconds(ev.EventTime);
        KeyModifiers modifiers = AndroidKeyMap.Modifiers(ev.MetaState);

        switch (action)
        {
            case (int)MotionEventActions.Down when !TakesTouchAt(ev.GetX(actionIndex), ev.GetY(actionIndex)):
                return false;

            case (int)MotionEventActions.Down:
            case (int)MotionEventActions.PointerDown:
                DispatchPointer(ev, actionIndex, PointerEventKind.Down, time, modifiers);
                return true;

            case (int)MotionEventActions.Move:
                for (int i = 0; i < ev.PointerCount; i++)
                    DispatchPointer(ev, i, PointerEventKind.Move, time, modifiers);
                return true;

            case (int)MotionEventActions.Up:
            case (int)MotionEventActions.PointerUp:
                DispatchPointer(ev, actionIndex, PointerEventKind.Up, time, modifiers);
                return true;

            case (int)MotionEventActions.Cancel:
                for (int i = 0; i < ev.PointerCount; i++)
                    DispatchPointer(ev, i, PointerEventKind.Cancel, time, modifiers);
                return true;

            default:
                return false;
        }
    }

    internal bool OnGenericMotionEvent(MotionEvent ev)
    {
        if (_closed)
            return false;

        int action = (int)ev.ActionMasked;
        if (action == (int)MotionEventActions.Scroll)
        {
            Point position = new(ev.GetX() / _scale, ev.GetY() / _scale);
            float h = ev.GetAxisValue(Axis.Hscroll);
            float v = ev.GetAxisValue(Axis.Vscroll);
            if (h != 0 || v != 0)
            {
                var scroll = new ScrollEvent(position, h * ScrollPixelsPerTick, -v * ScrollPixelsPerTick)
                {
                    IsPrecise = false,
                    Phase = ScrollPhase.None,
                    Modifiers = AndroidKeyMap.Modifiers(ev.MetaState),
                };
                _events.OnScroll(scroll);
            }
            return true;
        }

        if (action is (int)MotionEventActions.HoverMove or (int)MotionEventActions.HoverEnter or (int)MotionEventActions.HoverExit)
        {
            PointerEventKind kind = action == (int)MotionEventActions.HoverExit ? PointerEventKind.Leave : PointerEventKind.Move;
            DispatchPointer(ev, 0, kind, TimeSpan.FromMilliseconds(ev.EventTime), AndroidKeyMap.Modifiers(ev.MetaState));
            return true;
        }

        return false;
    }

    private void DispatchPointer(MotionEvent ev, int index, PointerEventKind kind, TimeSpan time, KeyModifiers modifiers)
    {
        PointerType pointerType = (int)ev.GetToolType(index) switch
        {
            (int)MotionEventToolType.Stylus or (int)MotionEventToolType.Eraser => PointerType.Pen,
            (int)MotionEventToolType.Mouse => PointerType.Mouse,
            _ => PointerType.Touch,
        };

        uint pointerId = pointerType == PointerType.Mouse ? 0u : (uint)(ev.GetPointerId(index) + 1);
        Point position = new(ev.GetX(index) / _scale, ev.GetY(index) / _scale);

        PointerButton button = PointerButton.None;
        if (kind is PointerEventKind.Down or PointerEventKind.Up)
        {
            button = pointerType == PointerType.Mouse
                ? ButtonFromState(ev)
                : PointerButton.Primary;
        }

        int clickCount = 0;
        switch (kind)
        {
            case PointerEventKind.Down:
                clickCount = _clickCounter.Press(time, position, pointerType, button);
                break;
            case PointerEventKind.Move:
                _clickCounter.Move(position);
                break;
            case PointerEventKind.Up:
                clickCount = Math.Max(1, _clickCounter.Release(time, pointerType, button));
                break;
            case PointerEventKind.Cancel:
                _clickCounter.Cancel();
                break;
        }

        PointerEvent pointerEvent = new(kind, position, button)
        {
            PointerType = pointerType,
            PointerId = pointerId,
            ClickCount = clickCount,
            Modifiers = modifiers,
        };
        _events.OnPointer(in pointerEvent);
    }

    private static PointerButton ButtonFromState(MotionEvent ev)
    {
        int btn = (int)ev.ActionButton;
        if (btn == (int)MotionEventButtonState.Secondary)
            return PointerButton.Secondary;
        if (btn == (int)MotionEventButtonState.Tertiary)
            return PointerButton.Middle;

        int state = (int)ev.ButtonState;
        if ((state & (int)MotionEventButtonState.Secondary) != 0)
            return PointerButton.Secondary;
        if ((state & (int)MotionEventButtonState.Tertiary) != 0)
            return PointerButton.Middle;
        return PointerButton.Primary;
    }

    internal bool OnKey(KeyEventKind kind, AndroidKeyEvent ev)
    {
        if (_closed)
            return false;
        if (ev.KeyCode == AndroidKeycode.Back && OnBackKey(kind))
            return true;

        FujuKeyEvent keyEvent = AndroidKeyMap.Translate(ev, kind);
        bool handled = _events.OnKey(keyEvent);

        if (!handled && kind == KeyEventKind.Down && !_closed && _textInput.IsActive &&
            keyEvent.Key.IsCharacter && (keyEvent.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0)
        {
            Rune rune = new(keyEvent.Key.CodePoint);
            Span<char> chars = stackalloc char[2];
            int count = rune.EncodeToUtf16(chars);
            _events.OnTextInput(chars[..count]);
            return true;
        }

        return handled;
    }

    internal IInputConnection? CreateInputConnection(EditorInfo? outAttrs)
    {
        if (_closed)
            return null;
        if (outAttrs is not null)
        {
            TextInputContent content = _textInput.Content;
            outAttrs.InputType = FujuInputConnection.InputTypeFor(_textInput.Purpose, ShowsText);
            outAttrs.ImeOptions = FujuInputConnection.ImeOptionsFor(_textInput.Purpose);
            if (ShowsText)
            {
                // The selection and a window of text around it, so that the input method starts knowing both.
                outAttrs.InitialSelStart = content.SelectionStart;
                outAttrs.InitialSelEnd = content.SelectionEnd;
                (int start, int end) = FujuInputConnection.WindowAround(content, FujuInputConnection.ReadLimit);
                outAttrs.SetInitialSurroundingSubText(ReadText(start, end - start), start);
                _reportedSelection = (content.SelectionStart, content.SelectionEnd, content.CompositionStart, content.CompositionEnd);
            }
        }
        return _inputConnection ??= new FujuInputConnection(_view, this);
    }

    // ---- The text as the input method sees it ----

    /// <summary>Whether the input method sees the text box's text; otherwise (a password box) only its composition.</summary>
    internal bool ShowsText => _textInput.IsActive && _textInput.Content.IsAvailable;

    /// <summary>The text box's length, selection, composition and version, as the core last reported them.</summary>
    internal TextInputContent TextContent => _textInput.Content;

    internal TextInputPurpose TextPurpose => _textInput.Purpose;

    /// <summary>The characters of a range of the text box's text.</summary>
    internal string ReadText(int start, int length) => _closed || length <= 0 ? "" : _events.ReadText(start, length);

    /// <summary>Marks a call from the input method, for <see cref="ReportSelection"/>.</summary>
    internal InputMethodCall FromInputMethod() => new(this);

    internal readonly ref struct InputMethodCall
    {
        private readonly AndroidWindow _window;

        public InputMethodCall(AndroidWindow window)
        {
            _window = window;
            window._imeCalls++;
        }

        public void Dispose() => _window._imeCalls--;
    }

    /// <summary>Committed text; <paramref name="always"/> reports empty text too, which deletes what a composition replaced.</summary>
    internal void OnInputMethodCommit(ReadOnlySpan<char> text, bool endComposition, bool always = false)
    {
        if (_closed)
            return;
        if (!text.IsEmpty || always)
            _events.OnTextInput(text);
        if (endComposition && !_closed)
            _events.OnCompositionEnd();
    }

    /// <summary>The input method moves the selection.</summary>
    internal void OnInputMethodSelect(int anchor, int caret)
    {
        if (!_closed)
            _events.OnTextSelect(anchor, caret);
    }

    /// <summary>The input method replaces a range of the text around the caret, or deletes it.</summary>
    internal void OnInputMethodReplace(int start, int length, ReadOnlySpan<char> text)
    {
        if (!_closed)
            _events.OnTextReplace(start, length, text);
    }

    internal void OnInputMethodCompositionStart()
    {
        if (!_closed)
            _events.OnCompositionStart();
    }

    internal void OnInputMethodCompositionUpdate(ReadOnlySpan<char> text, int caret, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        if (!_closed)
            _events.OnCompositionUpdate(text, caret, selectionLength, clauses);
    }

    internal void OnInputMethodCompositionEnd()
    {
        if (!_closed)
            _events.OnCompositionEnd();
    }

    internal void OnInputMethodCommand(TextCommand command)
    {
        if (!_closed)
            _events.OnTextCommand(command, extendSelection: false);
    }

    internal void OnInputMethodEnter()
    {
        if (_closed)
            return;
        var down = new FujuKeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None);
        var up = new FujuKeyEvent(KeyEventKind.Up, KeyCode.Enter, Key.Enter, KeyModifiers.None);
        _events.OnKey(down);
        if (!_closed)
            _events.OnKey(up);
    }

    // ---- Helpers ----

    private static (nint NativeWindow, WGPUSurface Surface, WgpuContext Context) CreateContextAndSurface(ISurfaceHolder holder)
    {
        AndroidSurface? surface = holder.Surface;
        if (surface is null || !surface.IsValid)
            throw new InvalidOperationException("Android SurfaceHolder has no valid surface.");

        nint nativeWindow = AndroidNative.ANativeWindow_fromSurface(JniEnvironment.EnvironmentPointer, surface.Handle);
        if (nativeWindow == 0)
            throw new InvalidOperationException("ANativeWindow_fromSurface returned null.");

        WgpuContext? context = null;
        try
        {
            WGPUSurfaceSourceAndroidNativeWindow source = new()
            {
                Chain = new WGPUChainedStruct { SType = WGPUSType.SurfaceSourceAndroidNativeWindow },
                Window = (void*)nativeWindow,
            };
            context = WgpuContext.ForSurface(WgpuDisplay.None, &source.Chain, out WGPUSurface wgpuSurface);
            return (nativeWindow, wgpuSurface, context);
        }
        catch
        {
            context?.Dispose();
            AndroidNative.ANativeWindow_release(nativeWindow);
            throw;
        }
    }

    private void ReleaseNativeWindow()
    {
        nint window = _nativeWindow;
        _nativeWindow = 0;
        if (window != 0)
            AndroidNative.ANativeWindow_release(window);
    }

    private static float ReadScale(View view)
    {
        float density = view.Resources?.DisplayMetrics?.Density ?? 1f;
        return density > 0 && float.IsFinite(density) ? density : 1f;
    }

    private sealed class FrameCallback(AndroidWindow window) : Java.Lang.Object, Choreographer.IFrameCallback
    {
        public void DoFrame(long frameTimeNanos) => window.DoFrame(frameTimeNanos);
    }
}
