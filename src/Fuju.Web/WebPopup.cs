using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Web.Graphics.WebGl;
using Fuju.Web.Graphics.WebGpu;
using Fuju.Web.Input;
using Fuju.Web.Interop;

namespace Fuju.Web;

/// <summary>
/// A popup surface (<see cref="IPlatformPopup"/>) hosted in a fixed-position overlay element above its owner without
/// ever taking keyboard focus.
/// </summary>
internal sealed unsafe class WebPopup : IPlatformPopup, IWebSurface, IWebPopupOwner
{
    private readonly WebPlatform _platform;
    private readonly IWebPopupOwner _owner;
    private readonly IWindowEvents _events;
    private readonly List<WebPopup> _popups = [];
    private IRenderer _renderer = null!;
    private string _canvasId;
    private PopupPlacement _placement;
    private Point _surfaceOriginInOwner;
    private Size _size;
    private float _scale;
    private PixelSize _pixelSize;
    private bool _shown;
    private bool _closed;
    private bool _disposed;
    private Point _pointer;
    private TapCounter _clicks;
    private CursorShape _cursor;

    public WebPopup(WebPlatform platform, IWebPopupOwner owner, int id, in PopupRequest request, IWindowEvents events)
    {
        _platform = platform;
        _owner = owner;
        _events = events;
        Id = id;
        ZIndex = owner.ZIndex + 10;
        _canvasId = "fuju-canvas-" + platform.NextCanvasId().ToString();

        Resolve(request, out double left, out double top, out double width, out double height);
        double* metrics = stackalloc double[6];
        fixed (char* canvas = _canvasId)
            Browser.fuju_web_popup_create(id, owner.Id, canvas, _canvasId.Length, left, top, width, height, ZIndex, metrics);

        _size = new Size((float)metrics[0], (float)metrics[1]);
        _pixelSize = new PixelSize((int)metrics[2], (int)metrics[3]);
        _scale = (float)metrics[4];
        try
        {
            CreateRenderer(request.Opaque);
        }
        catch
        {
            Browser.fuju_web_popup_destroy(id);
            throw;
        }

        _owner.RegisterPopup(this);
    }

    public int Id { get; }

    public WebDropTarget? DropTarget { get; set; }

    public int RootWindowId => _owner.RootWindowId;

    public int ZIndex { get; }

    public bool IsClosed => _closed;

    public PopupPlacement Placement => _placement;

    public Size Size => _size;

    public float Scale => _scale;

    public PixelSize PixelSize => _pixelSize;

    public IRenderer Renderer => _renderer;

    public bool IsFocused => false;

    public void RequestFrame()
    {
        if (_closed || _platform.IsStopped)
            return;
        Browser.fuju_web_window_request_frame(Id);
    }

    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed || _platform.IsStopped)
            return;
        if (delay <= TimeSpan.Zero)
            Browser.fuju_web_window_request_frame(Id);
        else
            Browser.fuju_web_window_request_frame_after(Id, delay.TotalMilliseconds);
    }

    public void SetCursor(CursorShape cursor)
    {
        _cursor = cursor;
        if (!_closed)
            Browser.fuju_web_window_set_cursor(Id, (int)cursor);
    }

    public void SetTextInput(in TextInputState state)
    {
        if (_closed)
            return;
        _owner.ForwardPopupTextInput(this, state, _surfaceOriginInOwner);
    }

    public IPlatformPopup? CreatePopup(in PopupRequest request, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (_closed || _platform.IsStopped)
            return null;
        return _platform.CreatePopup(this, request, events);
    }

    public void Place(in PopupRequest request)
    {
        if (_closed)
            return;
        Resolve(request, out double left, out double top, out double width, out double height);
        double* metrics = stackalloc double[6];
        Browser.fuju_web_popup_move(Id, left, top, width, height, metrics);
        ApplyMetrics((float)metrics[0], (float)metrics[1], (int)metrics[2], (int)metrics[3], (float)metrics[4]);
    }

    public void Close()
    {
        if (_closed)
            return;
        _closed = true;
        CloseChildPopups();
        ReleaseSurface();
        Browser.fuju_web_popup_destroy(Id);
        _owner.UnregisterPopup(this);
        _platform.OnSurfaceClosed(Id);
        _events.OnClosed();
    }

    internal void CloseFromOwner() => Close();

    internal void RequestChildPopupsClose()
    {
        if (_popups.Count == 0)
            return;
        WebPopup[] copy = [.. _popups];
        for (int i = copy.Length - 1; i >= 0; i--)
            copy[i].DeliverCloseRequested();
    }

    public void RegisterPopup(WebPopup popup) => _popups.Add(popup);

    public void UnregisterPopup(WebPopup popup) => _popups.Remove(popup);

    public void ForwardPopupTextInput(WebPopup sourcePopup, in TextInputState state, Point surfaceOffsetInRoot)
    {
        if (_closed)
            return;
        var combined = new Point(surfaceOffsetInRoot.X + _surfaceOriginInOwner.X, surfaceOffsetInRoot.Y + _surfaceOriginInOwner.Y);
        _owner.ForwardPopupTextInput(sourcePopup, state, combined);
    }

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
        if (_closed)
            return;
        _events.OnFrame(time);
        if (!_shown && !_closed)
        {
            _shown = true;
            Browser.fuju_web_popup_show(Id);
        }
    }

    public void DeliverResize(double cssWidth, double cssHeight, int pixelWidth, int pixelHeight, double ratio)
    {
        if (_closed)
            return;
        ApplyMetrics((float)cssWidth, (float)cssHeight, pixelWidth, pixelHeight, (float)ratio);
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
        if (_closed)
            return;
        _events.OnCloseRequested();
    }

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

    private void Resolve(in PopupRequest request, out double surfaceLeft, out double surfaceTop, out double surfaceWidth, out double surfaceHeight)
    {
        double* ownerRect = stackalloc double[6];
        Browser.fuju_web_window_viewport_rect(_owner.Id, ownerRect);
        float ownerLeft = (float)ownerRect[0];
        float ownerTop = (float)ownerRect[1];
        float viewportWidth = Math.Max(1f, (float)ownerRect[4]);
        float viewportHeight = Math.Max(1f, (float)ownerRect[5]);

        Rect a = request.Anchor;
        var anchorInViewport = new Rect(ownerLeft + a.X, ownerTop + a.Y, Math.Max(0, a.Width), Math.Max(0, a.Height));
        var workArea = new Rect(0, 0, viewportWidth, viewportHeight);
        PopupPlacement placed = PopupPositioner.Place(request, anchorInViewport, workArea, unitsPerLogicalPixel: 1f, stepsPerUnit: _owner.Scale);

        float margin = Math.Max(0, request.Margin);
        surfaceLeft = placed.Bounds.X - margin;
        surfaceTop = placed.Bounds.Y - margin;
        surfaceWidth = Math.Max(1, placed.Bounds.Width + 2 * margin);
        surfaceHeight = Math.Max(1, placed.Bounds.Height + 2 * margin);

        _surfaceOriginInOwner = new Point((float)surfaceLeft - ownerLeft, (float)surfaceTop - ownerTop);
        _placement = new PopupPlacement(
            new Rect(placed.Bounds.X - ownerLeft, placed.Bounds.Y - ownerTop, placed.Bounds.Width, placed.Bounds.Height),
            placed.Side);
    }

    private void ApplyMetrics(float cssWidth, float cssHeight, int pixelWidth, int pixelHeight, float ratio)
    {
        var size = new Size(cssWidth, cssHeight);
        var pixels = new PixelSize(Math.Max(0, pixelWidth), Math.Max(0, pixelHeight));
        if (size == _size && pixels == _pixelSize && ratio == _scale)
            return;
        _size = size;
        _pixelSize = pixels;
        _scale = ratio;
        _renderer.Resize(pixels);
        _events.OnResize(size, ratio);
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

    private void CreateRenderer(bool opaque)
    {
        WebGpuDevice? gpu = _platform.Gpu;
        if (_platform.Backend == WebBackend.WebGpu && gpu is not null)
        {
            WebGpuRenderer renderer = WebGpuRenderer.ForCanvas(gpu, _canvasId, _pixelSize, opaque);
            if (renderer.HasSurface)
            {
                _renderer = renderer;
                return;
            }

            renderer.Dispose();
            _canvasId = "fuju-canvas-" + _platform.NextCanvasId().ToString();
            fixed (char* canvas = _canvasId)
                Browser.fuju_web_window_replace_canvas(Id, canvas, _canvasId.Length);
        }

        _renderer = WebGlRenderer.ForCanvas(_canvasId, _pixelSize, hasSurface: true, out string reason, opaque)
            ?? throw new NotSupportedException("This browser offers neither WebGPU nor WebGL 2: " + reason + ".");
    }

    private void ReleaseSurface()
    {
        if (_renderer is WebGpuRenderer gpu)
            gpu.ReleaseSurface();
    }
}
