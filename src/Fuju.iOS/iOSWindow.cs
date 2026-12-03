extern alias ios;

using ios::CoreAnimation;
using ios::CoreGraphics;
using ios::Foundation;
using ios::ObjCRuntime;
using Fuju.Apple.Metal;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.iOS.Input;
using Fuju.Platform;
using ios::UIKit;
using FujuKeyEvent = Fuju.Platform.KeyEvent;
using FujuPoint = Fuju.Point;
using FujuSize = Fuju.Size;

namespace Fuju.iOS;

/// <summary>
/// The iOS main <see cref="UIWindow"/> hosting <see cref="FujuMetalView"/>, <see cref="MetalRenderer"/> and
/// <see cref="CADisplayLink"/> frame pacing.
/// </summary>
internal sealed partial class iOSWindow : IPlatformWindow
{
    private readonly iOSPlatform _platform;
    private readonly UIWindow _uiWindow;
    private readonly FujuViewController _viewController;
    private readonly FujuMetalView _view;
    private readonly MetalRenderer _renderer;
    private readonly IWindowEvents _events;
    private readonly Dictionary<nint, uint> _touchIds = new();

    private CADisplayLink? _displayLink;
    private float _highestFrameRate = 60; // The screen's, for FrameRateCategory.High.
    private NSObject? _kbWillChangeObserver;
    private NSObject? _kbWillHideObserver;
    private iOSAccessibility? _accessibility;

    private FujuSize _size;
    private float _scale;
    private PixelSize _pixelSize;
    private Edges _safeAreaInsets;
    private Edges _keyboardInsets;
    private TextInputState _textInput;
    private TextInputContent _keyboardKnows; // The text as the keyboard last saw it, after its own calls.
    private int _keyboardCalls; // Inside a call from the keyboard, whose own changes it is not told about.
    private string _marked = "";
    private int _markedSelectionStart;
    private int _markedSelectionLength;
    private uint _nextTouchId = 1;
    private nint _systemPastePress; // The ⌘V press left to the system (IsSystemPaste).
    private TapCounter _taps;
    private bool _focused;
    private bool _frameRequested;
    private bool _closed;
    private bool _disposed;

    public iOSWindow(iOSPlatform platform, UIWindow uiWindow, FujuViewController viewController, FujuMetalView view, in WindowOptions options, IWindowEvents events)
    {
        _platform = platform;
        _uiWindow = uiWindow;
        _viewController = viewController;
        _view = view;
        _events = events;

        ReadGeometry(out _size, out _scale, out _pixelSize);
        CAMetalLayer layer = _view.MetalLayer;
        layer.ContentsScale = _scale;

        _renderer = MetalRenderer.ForLayer((nint)layer.Handle, transparent: false);
        _renderer.ContentsLost = () => _events.OnRendererReset();
        _renderer.Resize(_pixelSize);

        _highestFrameRate = Math.Max(60, uiWindow.Screen.MaximumFramesPerSecond);
        _displayLink = CreateDisplayLink(OnDisplayLink);

        _kbWillChangeObserver = UIKeyboard.Notifications.ObserveWillChangeFrame(OnKeyboardFrameChanged);
        _kbWillHideObserver = UIKeyboard.Notifications.ObserveWillHide(OnKeyboardHidden);

        _view.AttachWindow(this);
        ReadSafeArea(notify: false);
        _focused = uiWindow.IsKeyWindow;
    }

    /// <inheritdoc/>
    public FujuSize Size => _size;

    /// <inheritdoc/>
    public float Scale => _scale;

    /// <inheritdoc/>
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc/>
    public IRenderer Renderer => _renderer;

    /// <inheritdoc/>
    public nint NativeHandle => _uiWindow.Handle;

    /// <inheritdoc/>
    public bool IsFocused => _focused;

    /// <inheritdoc/>
    public Edges SafeAreaInsets => _safeAreaInsets;

    /// <inheritdoc/>
    public Edges KeyboardInsets => _keyboardInsets;

    /// <summary>
    /// A paused display link on the main run loop, which runs only while a frame is wanted, so that a still window lets
    /// a ProMotion display slow down. It starts at an ordinary animation's rate (<see cref="SetFrameRateHint"/>).
    /// </summary>
    internal static CADisplayLink CreateDisplayLink(Action onFrame)
    {
        var link = CADisplayLink.Create(onFrame);
        link.PreferredFrameRateRange = FrameRateRange(FrameRateCategory.Normal, 0, 60);
        link.Paused = true;
        link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
        return link;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The display link's preferred frame rate range. Rates above 60 need <c>CADisableMinimumFrameDurationOnPhone</c> in
    /// the Info.plist (build/Fuju.iOS.Scene.plist); Core Animation takes the range as a hint and decides.
    /// </remarks>
    public void SetFrameRateHint(FrameRateCategory category, float framesPerSecond)
    {
        if (_displayLink is not null)
            _displayLink.PreferredFrameRateRange = FrameRateRange(category, framesPerSecond, _highestFrameRate);
    }

    /// <summary>The range to ask for, from Apple's "Optimizing iPhone and iPad apps to support ProMotion displays".</summary>
    private static CAFrameRateRange FrameRateRange(FrameRateCategory category, float framesPerSecond, float highest) => category switch
    {
        FrameRateCategory.High => CAFrameRateRange.Create(Math.Min(80, highest), highest, highest), // Source: Apple's range for high-impact animations, "minimum:80, maximum:120, preferred:120".
        FrameRateCategory.Content => CAFrameRateRange.Create(framesPerSecond, framesPerSecond, framesPerSecond), // Ours: the content's own rate; Apple asks for "the best possible frame rate for your content".
        _ => CAFrameRateRange.Create(30, 60, 60), // Ours: an ordinary animation at 60, Android's "Normal", no lower than 30; Apple: "choose the lowest frame rate that achieve's your desired visual flow".
    };

    /// <inheritdoc/>
    /// <remarks>A medium impact, what UIKit's context menus give when a long press opens them.</remarks>
    public void PerformLongPressFeedback()
    {
        using UIImpactFeedbackGenerator generator = UIImpactFeedbackGenerator.GetFeedbackGenerator(UIImpactFeedbackStyle.Medium, _view);
        generator.ImpactOccurred();
    }

    /// <inheritdoc/>
    public void RequestFrame()
    {
        if (_closed)
            return;
        _frameRequested = true;
        if (_displayLink is not null && _displayLink.Paused)
            _displayLink.Paused = false;
    }

    /// <inheritdoc/>
    public void Close()
    {
        if (_closed)
            return;
        _closed = true;
        _frameRequested = false;
        ClosePopups();
        StopDisplayLink();
        StopDelayTimer();
        _view.DetachWindow();
        if (_popupOwner is not null)
        {
            DetachFromOwner();
            RemoveMaterial();
            _view.RemoveFromSuperview();
        }
        try
        {
            _events.OnClosed();
        }
        finally
        {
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

        _kbWillChangeObserver?.Dispose();
        _kbWillHideObserver?.Dispose();
        _kbWillChangeObserver = _kbWillHideObserver = null;

        _accessibility?.Dispose();
        _accessibility = null;

        _renderer.Dispose();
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

    /// <summary>Applies a text-input state to this window's view: its own content's, or one of its popups'.</summary>
    private void ApplyTextInput(in TextInputState state)
    {
        if (_closed)
            return;
        TextInputState previous = _textInput;
        _textInput = state;

        if (state.IsActive)
        {
            if (!previous.IsActive || state.Purpose != previous.Purpose || state.Content.IsAvailable != previous.Content.IsAvailable)
            {
                _view.ApplyTextTraits(state.Purpose, state.Content.IsAvailable);
                if (previous.IsActive && _view.IsFirstResponder)
                    _view.ReloadInputViews();
            }
            // Becoming first responder brings up the on-screen keyboard, which waits for ShowSoftKeyboard; with a
            // hardware keyboard there is none to bring up, and text is typed at once.
            if (!_view.IsFirstResponder && ios::GameController.GCKeyboard.CoalescedKeyboard is not null)
                _view.BecomeFirstResponder();
            else if (_view.IsFirstResponder && _keyboardCalls == 0)
                TellKeyboard(previous, state);
        }
        else if (previous.IsActive)
        {
            if (_marked.Length > 0)
            {
                // The core has already ended the composition on its side.
                _marked = "";
                _view.NotifyDocumentChanged();
            }
            if (_view.IsFirstResponder)
                _view.ResignFirstResponder();
        }

        if (_keyboardCalls == 0)
            _keyboardKnows = state.Content;
    }

    /// <summary>
    /// Tells the keyboard what changed that it did not do itself: the text (a binding, an undo, a paste), or the
    /// selection (a tap, a key), so that it reads them again. What it changed through its own calls it knows already.
    /// </summary>
    private void TellKeyboard(in TextInputState previous, in TextInputState state)
    {
        TextInputContent known = _keyboardKnows, now = state.Content;
        if (!now.IsAvailable)
        {
            if (state.CaretBounds != previous.CaretBounds)
                _view.NotifySelectionChanged();
            return;
        }

        if (_marked.Length > 0 && now.CompositionLength == 0)
        {
            // The core ended the composition (a tap elsewhere): the keyboard's marked text is gone.
            _marked = "";
            _markedSelectionStart = _markedSelectionLength = 0;
            _view.NotifyDocumentChanged();
        }
        else if (now.Version != known.Version || now.Length != known.Length || !known.IsAvailable)
        {
            _view.NotifyDocumentChanged();
        }
        else if (now.Anchor != known.Anchor || now.Caret != known.Caret)
        {
            _view.NotifySelectionChanged();
        }
    }

    /// <inheritdoc/>
    public void ShowSoftKeyboard()
    {
        if (_popupOwner is { } owner)
            owner.ShowSoftKeyboard();
        else if (!_closed && _textInput.IsActive && !_view.IsFirstResponder)
            _view.BecomeFirstResponder();
    }

    /// <inheritdoc/>
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (!iOSAccessibility.IsSupported || _closed)
            return null;
        if (_accessibility is null)
        {
            _accessibility = new iOSAccessibility(tree, _view, _scale);
            _view.AttachAccessibility(_accessibility);
        }
        return _accessibility;
    }

    /// <inheritdoc/>
    public void SetAppearance(bool isDark)
    {
        if (_closed || _popupOwner is not null)
            return;
        _uiWindow.OverrideUserInterfaceStyle = isDark ? UIUserInterfaceStyle.Dark : UIUserInterfaceStyle.Light;
        _viewController.SetStatusBarAppearance(isDark);
    }

    // ---- Geometry & lifecycle ----

    internal void OnViewDidAppear()
    {
        if (_closed)
            return;
        if (iOSAccessibility.IsSupported)
            _accessibility?.ViewDidAppear();
        OnGeometryChanged();
        OnSafeAreaInsetsChanged();
    }

    internal void OnSceneActiveChanged(bool active)
    {
        if (_closed)
            return;
        if (!active && _displayLink is not null)
            _displayLink.Paused = true;
        else if (active && _frameRequested && _displayLink is not null)
            _displayLink.Paused = false;

        if (_focused != active)
        {
            _focused = active;
            _events.OnFocusChanged(active);
        }
    }

    internal void OnGeometryChanged()
    {
        if (_closed)
            return;
        ReadGeometry(out FujuSize size, out float scale, out PixelSize pixelSize);
        if (size == _size && scale == _scale && pixelSize == _pixelSize)
            return;

        bool scaleChanged = scale != _scale;
        _size = size;
        _scale = scale;
        _pixelSize = pixelSize;
        if (scaleChanged)
        {
            _view.MetalLayer.ContentsScale = scale;
            if (iOSAccessibility.IsSupported)
                _accessibility?.OnScaleChanged(scale);
        }

        _renderer.Resize(_pixelSize);
        if (_popupOwner is null)
            RequestPopupsClose(); // As a desktop window's popups close when it is resized: the device turned.
        _events.OnResize(_size, _scale);
    }

    internal void OnSafeAreaInsetsChanged()
    {
        if (!_closed && _popupOwner is null)
            ReadSafeArea(notify: true);
    }

    private void ReadSafeArea(bool notify)
    {
        UIEdgeInsets insets = _view.SafeAreaInsets;
        Edges next = new((float)insets.Left, (float)insets.Top, (float)insets.Right, (float)insets.Bottom);
        if (next == _safeAreaInsets)
            return;
        _safeAreaInsets = next;
        if (notify)
            OnWorkAreaChanged();
    }

    private void OnKeyboardFrameChanged(object? sender, UIKeyboardEventArgs args)
    {
        if (_closed)
            return;
        CGRect endFrame = args.FrameEnd;
        CGRect converted = _view.ConvertRectFromView(endFrame, null);
        float bottomOverlap = (float)Math.Max(0.0, _view.Bounds.Height - converted.Top);
        Edges next = new(0, 0, 0, bottomOverlap);
        if (next == _keyboardInsets)
            return;
        _keyboardInsets = next;
        OnWorkAreaChanged();
    }

    private void OnKeyboardHidden(object? sender, UIKeyboardEventArgs args)
    {
        if (_closed || _keyboardInsets == default)
            return;
        _keyboardInsets = default;
        OnWorkAreaChanged();
    }

    private void OnWorkAreaChanged()
    {
        _events.OnSafeAreaChanged();
        if (!_closed)
            PlacePopupsAgain();
    }

    private void OnDisplayLink()
    {
        if (_closed)
        {
            StopDisplayLink();
            return;
        }
        if (!_frameRequested)
        {
            if (_displayLink is not null)
                _displayLink.Paused = true;
            return;
        }

        _frameRequested = false;
        double timestamp = _displayLink?.TargetTimestamp ?? CAAnimation.CurrentMediaTime();
        _events.OnFrame(TimeSpan.FromSeconds(timestamp));
        if (_popupOwner is not null && _view.Hidden && !_closed)
        {
            _view.Hidden = false; // A popup shows once it has drawn its first frame, and its material with it.
            _material?.OnPopupShown();
        }
        if (!_frameRequested && _displayLink is not null)
            _displayLink.Paused = true;
    }

    private void StopDisplayLink()
    {
        if (_displayLink is null)
            return;
        _displayLink.Invalidate();
        _displayLink.Dispose();
        _displayLink = null;
    }

    // ---- Input: touch, hover, scroll, hardware keys, software keyboard ----

    internal void OnTouches(NSSet touches, UIEvent? evt, PointerEventKind kind)
    {
        if (_closed)
            return;

        KeyModifiers modifiers = evt is not null ? iOSKeyMap.Modifiers(evt.ModifierFlags) : KeyModifiers.None;
        foreach (NSObject obj in touches)
        {
            if (obj is not UITouch touch)
                continue;

            CGPoint loc = touch.LocationInView(_view);
            FujuPoint position = new((float)loc.X, (float)loc.Y);
            PointerType pointerType = (int)touch.Type switch
            {
                (int)UITouchType.Stylus => PointerType.Pen,
                (int)UITouchType.IndirectPointer => PointerType.Mouse,
                _ => PointerType.Touch,
            };

            uint pointerId;
            if (pointerType == PointerType.Mouse)
            {
                pointerId = 0;
            }
            else if (kind == PointerEventKind.Down)
            {
                pointerId = _nextTouchId++;
                _touchIds[touch.Handle] = pointerId;
            }
            else if (!_touchIds.TryGetValue(touch.Handle, out pointerId))
            {
                pointerId = _nextTouchId++;
                if (kind == PointerEventKind.Move)
                    _touchIds[touch.Handle] = pointerId;
            }

            if (kind is PointerEventKind.Up or PointerEventKind.Cancel)
                _touchIds.Remove(touch.Handle);

            PointerButton button = kind is PointerEventKind.Down or PointerEventKind.Up
                ? PointerButton.Primary
                : PointerButton.None;

            // A pointer's clicks are counted the system's way; a finger's and a pencil's taps as a phone counts them
            // (TapCounter), which UITouch.tapCount does not: it takes a touch after a held or dragged one as a second tap.
            int clickCount = 0;
            if (pointerType == PointerType.Mouse)
            {
                if (kind is PointerEventKind.Down or PointerEventKind.Up)
                    clickCount = (int)touch.TapCount;
            }
            else
            {
                TimeSpan time = TimeSpan.FromSeconds(touch.Timestamp);
                switch (kind)
                {
                    case PointerEventKind.Down:
                        clickCount = _taps.Press(time, position, pointerType, button);
                        break;
                    case PointerEventKind.Move:
                        _taps.Move(position);
                        break;
                    case PointerEventKind.Up:
                        clickCount = Math.Max(1, _taps.Release(time, pointerType, button));
                        break;
                    case PointerEventKind.Cancel:
                        _taps.Cancel();
                        break;
                }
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
    }

    internal void OnHover(UIGestureRecognizerState state, CGPoint point)
    {
        if (_closed)
            return;

        PointerEventKind kind = state is UIGestureRecognizerState.Ended or UIGestureRecognizerState.Cancelled
            ? PointerEventKind.Leave
            : PointerEventKind.Move;
        PointerEvent pointerEvent = new(kind, new FujuPoint((float)point.X, (float)point.Y), PointerButton.None)
        {
            PointerType = PointerType.Mouse,
            PointerId = 0,
        };
        _events.OnPointer(in pointerEvent);
    }

    internal void OnScroll(UIPanGestureRecognizer recognizer, CGPoint location, CGPoint delta)
    {
        if (_closed)
            return;

        ScrollPhase phase = (int)recognizer.State switch
        {
            (int)UIGestureRecognizerState.Began => ScrollPhase.Began,
            (int)UIGestureRecognizerState.Changed => ScrollPhase.Changed,
            (int)UIGestureRecognizerState.Ended => ScrollPhase.Ended,
            (int)UIGestureRecognizerState.Cancelled or (int)UIGestureRecognizerState.Failed => ScrollPhase.Cancelled,
            _ => ScrollPhase.None,
        };
        var scrollEvent = new ScrollEvent(new FujuPoint((float)location.X, (float)location.Y), -(float)delta.X, -(float)delta.Y)
        {
            IsPrecise = true,
            Phase = phase,
        };
        _events.OnScroll(scrollEvent);
    }

    internal bool OnPresses(NSSet<UIPress> presses, KeyEventKind kind)
    {
        if (_closed)
            return false;

        bool anyHandled = false;
        foreach (UIPress press in presses)
        {
            if (press.Key is not { } uiKey)
                continue;

            FujuKeyEvent keyEvent = iOSKeyMap.Translate(uiKey, kind);
            if (IsSystemPaste(press, keyEvent))
                continue;
            bool handled = _events.OnKey(keyEvent);
            anyHandled |= handled;
        }
        return anyHandled;
    }

    /// <summary>
    /// Whether a press is ⌘V left to the system, which turns it into its <c>paste:</c> action and sends that to the
    /// view (<see cref="PerformEditAction"/>), as it does for a text field: the paste is then the system's own, not one
    /// the application made from a key. It applies while the view can paste (<see cref="CanPerformEditAction"/>);
    /// otherwise ⌘V goes to the core as any other key. Its release goes the same way as its press.
    /// </summary>
    private bool IsSystemPaste(UIPress press, in FujuKeyEvent keyEvent)
    {
        nint handle = press.Handle;
        if (keyEvent.Kind != KeyEventKind.Down)
        {
            if (handle != _systemPastePress)
                return false;
            _systemPastePress = 0;
            return true;
        }

        const KeyModifiers Chord = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;
        if (keyEvent.Key != Key.FromCodePoint('v') || (keyEvent.Modifiers & Chord) != KeyModifiers.Meta ||
            CanPerformEditAction(new Selector("paste:")) != true)
            return false;
        _systemPastePress = handle;
        return true;
    }

    // ---- Text and input methods (UITextInput) ----

    /// <summary>Whether an input method is composing: marked text is in progress.</summary>
    internal bool IsComposing => _marked.Length > 0;

    /// <summary>
    /// Whether the keyboard sees the element's text: its document is then the whole text, offsets the core's. Otherwise
    /// (a password box) the document is the marked text alone.
    /// </summary>
    internal bool ShowsText => _textInput.IsActive && _textInput.Content.IsAvailable;

    /// <summary>The length of the keyboard's document.</summary>
    internal int DocumentLength => ShowsText ? _textInput.Content.Length : _marked.Length;

    /// <summary>The selection in the keyboard's document.</summary>
    internal (int Start, int End) SelectedRange => ShowsText
        ? (_textInput.Content.SelectionStart, _textInput.Content.SelectionEnd)
        : (_markedSelectionStart, _markedSelectionStart + _markedSelectionLength);

    /// <summary>The marked text's range in the keyboard's document; empty (start -1) when there is none.</summary>
    internal (int Start, int End) MarkedRange
    {
        get
        {
            if (_marked.Length == 0)
                return (-1, -1);
            TextInputContent content = _textInput.Content;
            if (!ShowsText)
                return (0, _marked.Length);
            return content.CompositionLength > 0 ? (content.CompositionStart, content.CompositionEnd) : (-1, -1);
        }
    }

    /// <summary>The caret the core reported, in the view's coordinates (logical pixels from the window's top-left).</summary>
    internal Rect CaretBounds => _textInput.CaretBounds;

    /// <summary><c>textInRange:</c>: the characters of a range of the keyboard's document.</summary>
    internal string TextIn(int start, int end)
    {
        if (!ShowsText)
        {
            start = Math.Clamp(start, 0, _marked.Length);
            return _marked[start..Math.Clamp(end, start, _marked.Length)];
        }

        return _closed || end <= start ? "" : _events.ReadText(start, end - start);
    }

    /// <summary>Marks a call from the keyboard: the state the core reports during it is the keyboard's own doing.</summary>
    private KeyboardCall FromKeyboard() => new(this);

    private readonly ref struct KeyboardCall
    {
        private readonly iOSWindow _window;

        public KeyboardCall(iOSWindow window)
        {
            _window = window;
            window._keyboardCalls++;
        }

        public void Dispose()
        {
            if (--_window._keyboardCalls == 0)
                _window._keyboardKnows = _window._textInput.Content;
        }
    }

    /// <summary><c>insertText:</c>: committed text, which ends a composition.</summary>
    internal void OnTextInsert(string text)
    {
        if (_closed || !_textInput.IsActive)
            return;
        using KeyboardCall call = FromKeyboard();
        bool composing = _marked.Length > 0;
        _marked = "";
        _markedSelectionStart = _markedSelectionLength = 0;
        if (text == "\n" && !composing)
        {
            _events.OnKey(new FujuKeyEvent(KeyEventKind.Down, KeyCode.Enter, Key.Enter, KeyModifiers.None));
            if (!_closed)
                _events.OnKey(new FujuKeyEvent(KeyEventKind.Up, KeyCode.Enter, Key.Enter, KeyModifiers.None));
            return;
        }

        if (text.Length > 0 || composing)
            _events.OnTextInput(text.AsSpan()); // Empty text in place of marked text deletes it.
        if (composing && !_closed)
            _events.OnCompositionEnd();
    }

    /// <summary>
    /// <c>replaceRange:withText:</c>: an autocorrection, a suggestion, a dictation result. Without the text it is
    /// committed text at the caret.
    /// </summary>
    internal void OnReplaceRange(int start, int end, string text)
    {
        if (_closed || !_textInput.IsActive)
            return;
        if (!ShowsText || (_marked.Length > 0 && (start, end) == MarkedRange))
        {
            OnTextInsert(text); // The marked text's replacement is its commit.
            return;
        }

        using KeyboardCall call = FromKeyboard();
        CommitMarkedText();
        if (!_closed)
            _events.OnTextReplace(start, end - start, text.AsSpan());
    }

    /// <summary><c>setSelectedTextRange:</c>: inside the marked text it moves the composition's own selection.</summary>
    internal void OnSelectRange(int start, int end)
    {
        if (_closed || !_textInput.IsActive)
            return;
        (int markedStart, int markedEnd) = MarkedRange;
        if (_marked.Length > 0 && start >= markedStart && end <= markedEnd)
        {
            SelectInMarkedText(start - markedStart, end - start);
            return;
        }

        if (!ShowsText)
            return;
        using KeyboardCall call = FromKeyboard();
        CommitMarkedText();
        if (!_closed)
            _events.OnTextSelect(start, end);
    }

    /// <summary>The marked text, as it stands, becomes text: the keyboard left it (it moved the selection or replaced other text).</summary>
    private void CommitMarkedText()
    {
        if (_marked.Length == 0)
            return;
        string text = _marked;
        _marked = "";
        _markedSelectionStart = _markedSelectionLength = 0;
        _events.OnTextInput(text.AsSpan());
        if (!_closed)
            _events.OnCompositionEnd();
    }

    /// <summary><c>setMarkedText:selectedRange:</c>: the composition changed; empty text ends it.</summary>
    internal void OnSetMarkedText(string text, int selectionStart, int selectionLength)
    {
        if (_closed || !_textInput.IsActive)
            return;
        using KeyboardCall call = FromKeyboard();
        bool composing = _marked.Length > 0;
        _marked = text;
        if (text.Length == 0)
        {
            _markedSelectionStart = _markedSelectionLength = 0;
            if (composing)
            {
                // Empty marked text replaces the marked text: what it replaced is gone, as in a text view.
                _events.OnTextInput(default);
                if (!_closed)
                    _events.OnCompositionEnd();
            }
            return;
        }

        _markedSelectionStart = Math.Clamp(selectionStart, 0, text.Length);
        _markedSelectionLength = Math.Clamp(selectionLength, 0, text.Length - _markedSelectionStart);
        if (!composing)
            _events.OnCompositionStart();
        if (!_closed)
            _events.OnCompositionUpdate(text.AsSpan(), _markedSelectionStart, _markedSelectionLength);
    }

    /// <summary><c>unmarkText</c>: the input method accepts the composition as it stands.</summary>
    internal void OnUnmarkText()
    {
        if (_closed || _marked.Length == 0)
            return;
        using KeyboardCall call = FromKeyboard();
        CommitMarkedText();
    }

    /// <summary>The keyboard moved the selection inside the marked text (the space bar's cursor control).</summary>
    internal void SelectInMarkedText(int start, int length)
    {
        if (_closed || _marked.Length == 0)
            return;
        using KeyboardCall call = FromKeyboard();
        _markedSelectionStart = Math.Clamp(start, 0, _marked.Length);
        _markedSelectionLength = Math.Clamp(length, 0, _marked.Length - _markedSelectionStart);
        _events.OnCompositionUpdate(_marked.AsSpan(), _markedSelectionStart, _markedSelectionLength);
    }

    /// <summary><c>deleteBackward</c> outside a composition (the input method edits its own marked text).</summary>
    internal void OnTextDeleteBackward()
    {
        if (_closed || !_textInput.IsActive)
            return;
        using KeyboardCall call = FromKeyboard();
        _events.OnTextCommand(TextCommand.DeleteBackward, extendSelection: false);
    }

    private void ReadGeometry(out FujuSize size, out float scale, out PixelSize pixelSize)
    {
        CGRect bounds = _view.Bounds;
        // The display's scale, not the view's ContentScaleFactor: a view backed by its own layer starts at 1, and the
        // drawable would be a quarter (or a ninth) of the display's pixels.
        nfloat displayScale = _view.TraitCollection.DisplayScale;
        if (!(displayScale > 0))
            displayScale = _uiWindow.Screen.Scale;
        scale = (float)displayScale;
        if (!(scale > 0) || !float.IsFinite(scale))
            scale = 1f;
        if (_view.ContentScaleFactor != scale)
            _view.ContentScaleFactor = scale;

        size = new FujuSize(Math.Max(1f, (float)bounds.Width), Math.Max(1f, (float)bounds.Height));
        pixelSize = new PixelSize(
            Math.Max(1, (int)MathF.Round(size.Width * scale)),
            Math.Max(1, (int)MathF.Round(size.Height * scale)));
    }
}
