using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Web.Graphics.WebGl;
using Fuju.Web.Graphics.WebGpu;
using Fuju.Web.Input;
using Fuju.Web.Interop;

namespace Fuju.Web;

/// <summary>
/// A window of <see cref="WebPlatform"/>: a canvas (the main window fills the host element; others float over the
/// page), the hidden text input elements at the caret, and the renderer that draws into the canvas.
/// </summary>
internal sealed unsafe partial class WebWindow : IPlatformWindow, IWebSurface, IWebPopupOwner
{
    private readonly WebPlatform _platform;
    private readonly IWindowEvents _events;
    private readonly List<WebPopup> _popups = [];
    private IRenderer _renderer = null!;
    private string _canvasId = "";
    private Size _size;
    private float _scale;
    private PixelSize _pixelSize;
    private bool _focused;
    private bool _closed;
    private bool _disposed;
    private Point _pointer;
    private TapCounter _clicks;
    private TextInputState _textInput;
    private TextInputState _ownTextInput;
    private WebPopup? _textInputPopup;
    private CursorShape _cursor;
    private Edges _safeAreaInsets;
    private Edges _keyboardInsets;
    private WindowState _state;
    private WebAccessibility? _accessibility;

    public WebWindow(WebPlatform platform, int id, in WindowOptions options, IWindowEvents events, bool isMain)
    {
        _platform = platform;
        _events = events;
        Id = id;
        IsMain = isMain;
        _canvasId = "fuju-canvas-" + platform.NextCanvasId().ToString();

        string title = options.Title ?? "";
        double* metrics = stackalloc double[6];
        int flags = (isMain ? 1 : 0) | (options.ShowInactive ? 2 : 0);
        fixed (char* canvas = _canvasId)
        fixed (char* text = title)
        {
            Browser.fuju_web_window_create(id, canvas, _canvasId.Length, text, title.Length,
                options.Size.Width, options.Size.Height, flags, metrics);
        }
        _size = new Size((float)metrics[0], (float)metrics[1]);
        _pixelSize = new PixelSize((int)metrics[2], (int)metrics[3]);
        _scale = (float)metrics[4];
        _focused = metrics[5] != 0;
        try
        {
            CreateRenderer();
        }
        catch
        {
            Browser.fuju_web_window_destroy(id);
            throw;
        }
    }

    /// <summary>The page's number for this window.</summary>
    public int Id { get; }

    public WebDropTarget? DropTarget { get; set; }

    public int RootWindowId => Id;

    public int ZIndex => IsMain ? 0 : 1000 + Id;

    public bool IsClosed => _closed;

    /// <summary>Whether this is the window that fills the host element.</summary>
    public bool IsMain { get; }

    /// <summary>The element id of the canvas.</summary>
    public string CanvasId => _canvasId;

    /// <summary>The backend of this window's renderer.</summary>
    public WebBackend Backend => _renderer is WebGpuRenderer ? WebBackend.WebGpu : WebBackend.WebGl;

    /// <summary>The text input state last set by the core.</summary>
    public TextInputState TextInput => _textInput;

    /// <summary>The cursor last set by the core.</summary>
    public CursorShape Cursor => _cursor;

    /// <inheritdoc />
    public Size Size => _size;

    /// <inheritdoc />
    /// <remarks>The page's <c>devicePixelRatio</c>.</remarks>
    public float Scale => _scale;

    /// <inheritdoc />
    /// <remarks>The canvas's size in device pixels, from <c>devicePixelContentBoxSize</c> where the browser reports it.</remarks>
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc />
    public IRenderer Renderer => _renderer;

    /// <inheritdoc />
    public nint NativeHandle => _closed ? 0 : (nint)Id;

    /// <inheritdoc />
    public Edges SafeAreaInsets => _safeAreaInsets;

    /// <inheritdoc />
    public Edges KeyboardInsets => _keyboardInsets;

    /// <inheritdoc />
    /// <remarks>True while one of the window's text input elements has the focus and the page is the active document.</remarks>
    public bool IsFocused => _focused;

    /// <inheritdoc />
    /// <remarks>
    /// While the page is hidden (<c>document.visibilityState</c>): another tab is shown, the browser is minimised, or
    /// the screen is locked. Every window of the page is occluded together.
    /// </remarks>
    public bool IsOccluded => _platform.IsPageHidden;

    /// <inheritdoc />
    public void RequestFrame()
    {
        if (_closed || _platform.IsStopped)
            return;
        Browser.fuju_web_window_request_frame(Id);
    }

    /// <inheritdoc />
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed || _platform.IsStopped)
            return;
        if (delay <= TimeSpan.Zero)
            Browser.fuju_web_window_request_frame(Id);
        else
            Browser.fuju_web_window_request_frame_after(Id, delay.TotalMilliseconds);
    }

    /// <inheritdoc />
    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_closed || _platform.IsStopped)
            return null;
        return _platform.CreatePopup(this, request, events);
    }

    /// <inheritdoc />
    public IPlatformAccessibility? ConnectAccessibility(AccessibilityTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if (_closed)
            return null;
        if (AppContext.TryGetSwitch("Fuju.Accessibility.IsSupported", out bool supported) && !supported)
            return null;
        _accessibility = new WebAccessibility(this, tree, _platform.PrimaryModifier == KeyModifiers.Meta);
        return _accessibility;
    }

    /// <inheritdoc />
    /// <remarks><see cref="WindowState.FullScreen"/> while the host element is the page's full-screen element; otherwise normal.</remarks>
    public WindowState State => _state;

    /// <inheritdoc />
    /// <remarks>
    /// Full screen is the host element's, through the page's Fullscreen API, which allows it only after a click or a key
    /// press; any other state leaves full screen, and only the main window has one. The state the window ends up in
    /// is reported in every case, so a refused request puts the core's state back.
    /// </remarks>
    public void SetState(WindowState state)
    {
        if (!_closed)
            Browser.fuju_web_window_set_state(Id, (int)state);
    }

    /// <inheritdoc />
    public void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (_closed)
            return;
        fixed (char* text = title)
            Browser.fuju_web_window_set_title(Id, text, title.Length);
    }

    /// <inheritdoc />
    /// <remarks>Removes the window's elements and reports <see cref="IWindowEvents.OnClosed"/>.</remarks>
    public void Close()
    {
        if (_closed)
            return;
        _closed = true;
        CloseChildPopups();
        ReleaseSurface();
        Browser.fuju_web_window_destroy(Id);
        _platform.OnWindowClosed(this);
        _events.OnClosed();
    }

    /// <summary>Closed by the platform when it stops: the same as <see cref="Close"/>, with errors contained.</summary>
    internal void CloseFromPlatform()
    {
        try
        {
            Close();
        }
        catch (Exception e)
        {
            WebPlatform.ReportCallbackError(e);
        }
    }

    /// <inheritdoc />
    /// <remarks>The canvas's CSS <c>cursor</c>; <see cref="CursorShape.Hidden"/> is <c>none</c>.</remarks>
    public void SetCursor(CursorShape cursor)
    {
        _cursor = cursor;
        if (!_closed)
            Browser.fuju_web_window_set_cursor(Id, (int)cursor);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Active text input makes the element text is typed into editable, with an <c>inputmode</c> for the purpose: the
    /// focused field's accessibility mirror when it is a text field of the kind (it holds the field's text and the
    /// selection passed here, and its caret is put at the core's), else a hidden text element (a password field for
    /// <see cref="TextInputPurpose.Password"/>, which turns input methods off) moved to the caret, so that a candidate
    /// window opens there. A composition in progress when text input ends or changes purpose is discarded without
    /// being reported.
    /// </remarks>
    public void SetTextInput(in TextInputState state)
    {
        _ownTextInput = state;
        if (_closed || _textInputPopup is not null)
            return;
        ApplyOwnTextInput(state);
    }

    public void RegisterPopup(WebPopup popup) => _popups.Add(popup);

    public void UnregisterPopup(WebPopup popup)
    {
        _popups.Remove(popup);
        if (ReferenceEquals(_textInputPopup, popup))
        {
            _textInputPopup = null;
            if (!_closed)
                ApplyOwnTextInput(_ownTextInput);
        }
    }

    public void ForwardPopupTextInput(WebPopup sourcePopup, in TextInputState state, Point surfaceOffsetInRoot)
    {
        if (_closed)
            return;
        if (state.IsActive)
        {
            _textInputPopup = sourcePopup;
            Rect caret = state.CaretBounds;
            ApplyOwnTextInput(state with { CaretBounds = new Rect(caret.X + surfaceOffsetInRoot.X, caret.Y + surfaceOffsetInRoot.Y, caret.Width, caret.Height) });
        }
        else if (ReferenceEquals(_textInputPopup, sourcePopup))
        {
            _textInputPopup = null;
            ApplyOwnTextInput(_ownTextInput);
        }
    }

    private void ApplyOwnTextInput(in TextInputState state)
    {
        _textInput = state;
        if (_closed)
            return;
        Rect caret = state.CaretBounds;
        TextInputContent content = state.Content;
        bool known = content.IsAvailable;
        Browser.fuju_web_window_set_text_input(Id, state.IsActive ? 1 : 0, (int)state.Purpose, caret.X, caret.Y, caret.Width, caret.Height,
            known ? content.Anchor : -1, known ? content.Caret : -1, known ? content.Length : -1);
    }

    private void CloseChildPopups()
    {
        if (_popups.Count == 0)
            return;
        WebPopup[] copy = [.. _popups];
        for (int i = copy.Length - 1; i >= 0; i--)
            copy[i].CloseFromOwner();
        _popups.Clear();
    }

    private void RequestChildPopupsClose()
    {
        if (_popups.Count == 0)
            return;
        WebPopup[] copy = [.. _popups];
        for (int i = copy.Length - 1; i >= 0; i--)
            copy[i].DeliverCloseRequested();
    }

    /// <summary>Releases the renderer.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (!_closed)
            Close();
        _renderer.Dispose();
    }

    // ---- From the page ----

    public void DeliverFrame(TimeSpan time)
    {
        if (!_closed)
            _events.OnFrame(time);
    }

    public void DeliverResize(double cssWidth, double cssHeight, int pixelWidth, int pixelHeight, double ratio)
    {
        if (_closed)
            return;
        var size = new Size((float)cssWidth, (float)cssHeight);
        var pixels = new PixelSize(Math.Max(0, pixelWidth), Math.Max(0, pixelHeight));
        float scale = (float)ratio;
        if (size == _size && pixels == _pixelSize && scale == _scale)
            return;
        _size = size;
        _pixelSize = pixels;
        _scale = scale;
        _renderer.Resize(pixels);
        _events.OnResize(size, scale);
        RequestChildPopupsClose();
    }

    public void DeliverPointer(int kind, uint pointerId, int type, int button, int clickCount, double x, double y, int modifiers, TimeSpan time)
    {
        if (_closed)
            return;
        var position = new Point((float)x, (float)y);
        var pointerKind = (PointerEventKind)kind;
        var pointerType = (PointerType)type;
        var pointerButton = (PointerButton)button;
        if (pointerKind == PointerEventKind.Down)
        {
            // Mouse presses arrive with the browser's count (UIEvent.detail); touch and pen are counted here.
            int count = clickCount > 0 ? clickCount : _clicks.Press(TimeSpan.FromMilliseconds(Environment.TickCount64), position, pointerType, pointerButton);
            if (clickCount > 0)
                _clicks = default;
            clickCount = count;
        }
        else if (pointerKind == PointerEventKind.Up)
        {
            if (clickCount <= 0)
                clickCount = Math.Max(1, _clicks.Release(TimeSpan.FromMilliseconds(Environment.TickCount64), pointerType, pointerButton));
        }
        else
        {
            if (pointerKind == PointerEventKind.Move)
                _clicks.Move(position);
            else if (pointerKind == PointerEventKind.Cancel)
                _clicks.Cancel();
            clickCount = 0;
            pointerButton = PointerButton.None;
        }

        if (pointerKind == PointerEventKind.Leave)
            position = _pointer;
        else
            _pointer = position;

        var pointerEvent = new PointerEvent(pointerKind, position, pointerButton)
        {
            ClickCount = clickCount,
            Modifiers = KeyMap.Modifiers(modifiers),
            PointerType = pointerType,
            PointerId = pointerType == PointerType.Mouse ? 0 : pointerId,
            Time = time,
        };
        _events.OnPointer(pointerEvent);
    }

    public void DeliverWheel(double x, double y, double deltaX, double deltaY, int deltaMode, bool notched, int modifiers, TimeSpan time)
    {
        if (_closed)
            return;
        var position = new Point((float)x, (float)y);
        _pointer = position;
        ScrollEvent scroll = WheelMapping.Map(position, deltaX, deltaY, deltaMode, notched, KeyMap.Modifiers(modifiers), _size.Height) with { Time = time };
        _events.OnScroll(scroll);
    }

    public void DeliverPinch(in PinchEvent pinchEvent)
    {
        if (_closed)
            return;
        _pointer = pinchEvent.Position;
        _events.OnPinch(pinchEvent);
    }

    internal bool DeliverKey(bool up, ReadOnlySpan<char> code, ReadOnlySpan<char> key, int modifierBits, bool repeat)
    {
        if (_closed)
            return false;
        KeyModifiers modifiers = KeyMap.Modifiers(modifierBits);
        var keyEvent = new KeyEvent(up ? KeyEventKind.Up : KeyEventKind.Down, KeyMap.Code(code), KeyMap.Key(key, code, modifiers), modifiers, repeat && !up);
        return _events.OnKey(keyEvent);
    }

    internal void DeliverText(int kind, ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        if (_closed || !_textInput.IsActive)
            return;
        switch (kind)
        {
            case 0:
                if (!text.IsEmpty)
                    _events.OnTextInput(text);
                break;
            case 1:
                _events.OnCompositionStart();
                break;
            case 2:
                _events.OnCompositionUpdate(text, Math.Clamp(selectionStart, 0, text.Length), Math.Clamp(selectionLength, 0, text.Length - Math.Clamp(selectionStart, 0, text.Length)));
                break;
            case 3:
                _events.OnCompositionEnd();
                break;
            case 4:
                // The input method's text is about to replace a range: it becomes the selection.
                _events.OnTextSelect(selectionStart, selectionStart + selectionLength);
                break;
            case 5:
                // From the browser's own menu; the clipboard answers with what was pasted.
                _events.OnTextCommand(TextCommand.Paste, extendSelection: false);
                break;
        }
    }

    internal void DeliverFocus(bool focused)
    {
        if (_closed || focused == _focused)
            return;
        _focused = focused;
        _events.OnFocusChanged(focused);
    }

    public void DeliverContext(bool restored)
    {
        if (_closed || _renderer is not WebGlRenderer gl)
            return;
        if (!restored)
        {
            gl.OnContextLost();
            return;
        }
        gl.OnContextRestored();
        _events.OnRendererReset();
        RequestFrame();
    }

    public void DeliverCloseRequested()
    {
        if (!_closed)
            _events.OnCloseRequested();
    }

    /// <summary>The page reported the window's state: after a request, or when the user left full screen.</summary>
    internal void DeliverOcclusion(bool occluded)
    {
        if (!_closed)
            _events.OnOcclusionChanged(occluded);
    }

    internal void DeliverState(WindowState state)
    {
        if (_closed)
            return;
        _state = state;
        _events.OnStateChanged(state);
    }

    internal void DeliverSafeArea(Edges safeArea, Edges keyboard)
    {
        if (_closed || (safeArea == _safeAreaInsets && keyboard == _keyboardInsets))
            return;
        _safeAreaInsets = safeArea;
        _keyboardInsets = keyboard;
        _events.OnSafeAreaChanged();
    }

    internal void DeliverAccessibilityAction(ulong elementId, int actionKind, ReadOnlySpan<char> payload) =>
        _accessibility?.PerformAction(elementId, actionKind, payload);

    public void OnGpuLost()
    {
    }

    public void OnGpuRestored()
    {
        if (_closed || _renderer is not WebGpuRenderer gpu)
            return;
        gpu.Recreate();
        _events.OnRendererReset();
        RequestFrame();
    }

    public void OnEffectValidationFailed()
    {
        if (_closed || _renderer is not WebGpuRenderer)
            return;
        _events.OnEffectSupportChanged();
        RequestFrame();
    }

    private void CreateRenderer()
    {
        WebGpuDevice? gpu = _platform.Gpu;
        if (_platform.Backend == WebBackend.WebGpu && gpu is not null)
        {
            WebGpuRenderer renderer = WebGpuRenderer.ForCanvas(gpu, _canvasId, _pixelSize);
            if (renderer.HasSurface)
            {
                _renderer = renderer;
                return;
            }

            // The browser refused a WebGPU context on this canvas. A canvas that has been asked for one kind of
            // context cannot get another, so WebGL 2 needs a new element.
            renderer.Dispose();
            _canvasId = "fuju-canvas-" + _platform.NextCanvasId().ToString();
            fixed (char* canvas = _canvasId)
                Browser.fuju_web_window_replace_canvas(Id, canvas, _canvasId.Length);
        }

        _renderer = WebGlRenderer.ForCanvas(_canvasId, _pixelSize, hasSurface: true, out string reason)
            ?? throw new NotSupportedException("This browser offers neither WebGPU nor WebGL 2: " + reason + ".");
    }

    private void ReleaseSurface()
    {
        if (_renderer is WebGpuRenderer gpu)
            gpu.ReleaseSurface();
    }
}
