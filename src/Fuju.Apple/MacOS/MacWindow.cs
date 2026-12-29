using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// An <c>NSWindow</c> whose content view hosts a <c>CAMetalLayer</c>, with a display link for frame
/// pacing and the view's mouse events translated into <see cref="PointerEvent"/>s. Keyboard, text
/// input, scrolling, the cursor and focus are in <c>MacWindow.Input.cs</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Frame pacing.</b> The view's <c>CADisplayLink</c> (<c>-[NSView displayLinkWithTarget:selector:]</c>)
/// follows the display the window is on. It is paused whenever no frame has been requested, so an
/// idle window costs nothing; <see cref="RequestFrame"/> unpauses it and the next callback delivers
/// exactly one <see cref="IWindowEvents.OnFrame"/>. If the frame callback requests another frame,
/// the link simply stays running.
/// </para>
/// <para>
/// <b>Live resize.</b> When the view's size changes during a live resize, the window reports the new
/// size through <see cref="IWindowEvents.OnResize"/> and, if that produced a frame request, delivers
/// the frame immediately, inside the resize. The layer presents with the Core Animation transaction
/// for the duration of the live resize, so the frame drawn for a size appears together with the
/// window frame of that size rather than a display refresh later.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow : IPlatformWindow
{
    private readonly MacApplication _application;
    private readonly IWindowEvents _events;
    private readonly MetalRenderer _renderer;
    private GCHandle _self;
    private nint _window;
    private nint _view;
    private nint _delegate;
    private nint _displayLink;
    private bool _linkPaused;
    private bool _frameRequested;
    private bool _closing;
    private bool _closed;
    private bool _disposed;
    private bool _constructed;
    private Size _size;
    private float _scale;
    private PixelSize _pixelSize;

    internal MacWindow(MacApplication application, in WindowOptions options, IWindowEvents events)
    {
        _application = application;
        _events = events;
        _self = GCHandle.Alloc(this);
        nint handle = GCHandle.ToIntPtr(_self);

        double width = Math.Max(1, options.Size.Width);
        double height = Math.Max(1, options.Size.Height);
        CGRect frame = new(0, 0, width, height);

        _window = Msg.Id(Msg.Id(MacClasses.Window, Foundation.Sel.Alloc), AppKit.Sel.InitWithContentRect, frame,
            StyleMaskFor(options), AppKit.BackingStoreBuffered, (byte)0);
        if (_window == 0)
            throw new InvalidOperationException("AppKit could not create a window.");

        // This object owns the window's +1 from alloc and releases it; closing must not release it too.
        Msg.Void(_window, AppKit.Sel.SetReleasedWhenClosed, (byte)0);
        nint title = Foundation.NewString(options.Title ?? string.Empty);
        Msg.Void(_window, AppKit.Sel.SetTitle, title);
        ObjC.Release(title);

        _delegate = Msg.Id(Msg.Id(MacClasses.WindowDelegate, Foundation.Sel.Alloc), Foundation.Sel.Init);
        MacClasses.SetWindowDelegateOwner(_delegate, handle);
        Msg.Void(_window, AppKit.Sel.SetDelegate, _delegate);

        // A layer-hosting view: the layer is assigned before wantsLayer, so AppKit leaves it to us.
        _view = Msg.Id(Msg.Id(MacClasses.View, Foundation.Sel.Alloc), AppKit.Sel.InitWithFrame, frame);
        MacClasses.SetViewOwner(_view, handle);
        nint layer = Msg.Id(ObjC.Class("CAMetalLayer"u8), AppKit.Sel.Layer);
        Msg.Void(_view, AppKit.Sel.SetLayer, layer);
        Msg.Void(_view, AppKit.Sel.SetWantsLayer, (byte)1);
        Msg.Void(_window, AppKit.Sel.SetContentView, _view);

        // Moves (with or without a button down) and exits, for the whole visible view.
        nint trackingArea = Msg.Id(Msg.Id(ObjC.Class("NSTrackingArea"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithRectOptionsOwnerUserInfo,
            default(CGRect),
            AppKit.TrackingMouseEnteredAndExited | AppKit.TrackingMouseMoved | AppKit.TrackingActiveAlways | AppKit.TrackingInVisibleRect,
            _view, 0);
        Msg.Void(_view, AppKit.Sel.AddTrackingArea, trackingArea);
        ObjC.Release(trackingArea);

        // Cursor updates as the pointer enters the view; AppKit does not send them to inactive applications.
        nint cursorArea = Msg.Id(Msg.Id(ObjC.Class("NSTrackingArea"u8), Foundation.Sel.Alloc), AppKit.Sel.InitWithRectOptionsOwnerUserInfo,
            default(CGRect), AppKit.TrackingCursorUpdate | AppKit.TrackingActiveInActiveApp | AppKit.TrackingInVisibleRect, _view, 0);
        Msg.Void(_view, AppKit.Sel.AddTrackingArea, cursorArea);
        ObjC.Release(cursorArea);

        // Key presses and text go to the content view.
        Msg.Bool(_window, AppKit.Sel.MakeFirstResponder, _view);

        _renderer = MetalRenderer.ForLayer(layer, transparent: ShowsBehind(options.Backdrop));
        _renderer.ContentsLost = OnRendererReset;
        ReadGeometry(out _size, out _scale, out _pixelSize);
        Msg.Void(layer, AppKit.Sel.SetContentsScale, (double)_scale);
        _renderer.Resize(_pixelSize);

        _displayLink = Msg.Id(_view, AppKit.Sel.DisplayLinkWithTargetSelector, _view, MacClasses.Sel.FujuDisplayLinkFired);
        Msg.Void(_displayLink, AppKit.Sel.SetPaused, (byte)1);
        _linkPaused = true;
        Msg.Void(_displayLink, AppKit.Sel.AddToRunLoopForMode, Foundation.MainRunLoop, Foundation.RunLoopCommonModes);

        ApplyOptions(options);
        Show(options);
        // Showing the window can place it on a screen with another scale. The values the window
        // starts with are reported through Size and Scale, not OnResize.
        ReadGeometry(out _size, out _scale, out _pixelSize);
        Msg.Void(layer, AppKit.Sel.SetContentsScale, (double)_scale);
        _renderer.Resize(_pixelSize);
        _focused = ReadFocused();
        _constructed = true;
    }

    /// <inheritdoc />
    public Size Size => _size;

    /// <inheritdoc />
    public float Scale => _scale;

    /// <inheritdoc />
    /// <remarks>The view's bounds converted to the backing store's coordinates, which is the drawable size.</remarks>
    public PixelSize PixelSize => _pixelSize;

    /// <inheritdoc />
    public IRenderer Renderer => _renderer;

    /// <inheritdoc />
    public nint NativeHandle => _window;

    private MacNativeWindow? _native;

    /// <inheritdoc />
    public Fuju.Platform.NativeWindow? Native => _native ??= new MacNativeWindow(this);

    private sealed class MacNativeWindow(MacWindow window) : AppKitNativeWindow
    {
        public override nint Window => window._closed ? 0 : window._window;
    }

    /// <summary>The <c>NSWindow</c>, for tests.</summary>
    internal nint NativeWindow => _window;

    /// <summary>The content view, for tests.</summary>
    internal nint NativeView => _view;

    /// <summary>How many times the display link has called back, for tests of idle behaviour.</summary>
    internal int DisplayLinkCallbacks { get; private set; }

    /// <summary>Whether the display link is currently paused, for tests of idle behaviour.</summary>
    internal bool IsDisplayLinkPaused => _linkPaused;

    /// <summary>The receiver of this window's events, for tests.</summary>
    internal IWindowEvents Events => _events;

    /// <inheritdoc />
    public void RequestFrame()
    {
        if (_closed)
            return;
        _frameRequested = true;
        if (_linkPaused)
        {
            Msg.Void(_displayLink, AppKit.Sel.SetPaused, (byte)0);
            _linkPaused = false;
        }
    }

    /// <inheritdoc />
    /// <remarks><see cref="IWindowEvents.OnClosed"/> is called before this method returns.</remarks>
    public void Close()
    {
        if (_closed)
            return;
        ClosePopups(); // Popups go before their owner.
        _closing = true;
        StopDisplayLink();
        ShowCursor();
        Msg.Void(_window, AppKit.Sel.Close);
        Finish();
    }

    /// <summary>Closes the window if it is open and releases its native objects.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        Close();
        _disposed = true;

        _renderer.Dispose();
        MacClasses.SetViewOwner(_view, 0);
        MacClasses.SetWindowDelegateOwner(_delegate, 0);
        Msg.Void(_window, AppKit.Sel.SetDelegate, 0);

        // Inside the event loop, this may run within one of the window's own callbacks; the objects
        // are released when the current event's autorelease pool drains, after AppKit is done with them.
        nint dispose = _application.IsRunning ? AppKit.Sel.Autorelease : AppKit.Sel.Release;
        Msg.Id(_view, dispose);
        Msg.Id(_window, dispose);
        Msg.Id(_delegate, dispose);
        if (_effectView != 0)
        {
            Msg.Id(_effectView, dispose);
            _effectView = 0;
        }

        _materialViews?.Release(dispose);
        _view = _window = _delegate = 0;
        _self.Free();
    }

    /// <summary>The close button: the core decides whether the window closes.</summary>
    internal void OnCloseButton()
    {
        if (!_closed)
            _events.OnCloseRequested();
    }

    /// <summary><c>windowWillClose:</c>, also sent when something other than <see cref="Close"/> closes the window.</summary>
    internal void OnWindowWillClose()
    {
        if (_closing)
            return;
        ClosePopups();
        _closing = true;
        StopDisplayLink();
        ShowCursor();
        Finish();
    }

    /// <summary>The view's size or backing scale may have changed.</summary>
    internal void OnGeometryChanged()
    {
        // AppKit resizes the view while the constructor is still assembling the window.
        if (_closed || !_constructed)
            return;
        KeepButtons();

        ReadGeometry(out Size size, out float scale, out PixelSize pixelSize);
        if (size == _size && scale == _scale && pixelSize == _pixelSize)
            return;

        if (scale != _scale)
            Msg.Void(Msg.Id(_view, AppKit.Sel.Layer), AppKit.Sel.SetContentsScale, (double)scale);
        _size = size;
        _scale = scale;
        _pixelSize = pixelSize;
        _accessibility?.OnScaleChanged(scale);
        _renderer.Resize(pixelSize);
        _events.OnResize(size, scale);

        // During a live resize, draw now, so that the frame is presented with the new window frame.
        if (_frameRequested && Msg.Bool(_view, AppKit.Sel.InLiveResize) != 0)
        {
            _frameRequested = false;
            _events.OnFrame(TimeSpan.FromSeconds(QuartzCore.CACurrentMediaTime()));
            PauseIfIdle();
        }
    }

    /// <summary>The animation into or out of full screen has finished.</summary>
    /// <remarks>
    /// AppKit resizes the view inside a live resize while it animates the window between its frame and the screen, and
    /// the frames drawn then belong to the animation: when it ends, the window shows its last frame stretched to the
    /// final size. Nothing in the tree has changed, so nothing would redraw it; it is repainted here, at the final size.
    /// </remarks>
    internal void OnFullScreenTransitionEnded()
    {
        OnStateMayHaveChanged();
        if (_closed || !_constructed)
            return;
        OnGeometryChanged();
        _events.OnResize(_size, _scale);
    }

    /// <summary>A live resize starts or ends.</summary>
    internal void OnLiveResize(bool active)
    {
        if (_closed)
            return;
        _renderer.PresentsWithTransaction = active;
        if (!active)
            OnGeometryChanged();
    }

    /// <summary>A display-link callback: delivers the requested frame, or pauses the link if there is none.</summary>
    internal void OnDisplayLink(nint displayLink)
    {
        DisplayLinkCallbacks++;
        if (_closed)
            return;
        if (!_frameRequested)
        {
            PauseIfIdle();
            return;
        }

        _frameRequested = false;
        double timestamp = Msg.Double(displayLink, AppKit.Sel.TargetTimestamp);
        _events.OnFrame(TimeSpan.FromSeconds(timestamp));
        _popupRole?.AfterFirstFrame();
        PauseIfIdle();
    }

    /// <summary>
    /// The clock of the frames' timestamps, now. A display link's frames carry the time they will be shown at
    /// (<c>targetTimestamp</c>), which is later than the time they are drawn at.
    /// </summary>
    public TimeSpan? FrameClockNow => TimeSpan.FromSeconds(QuartzCore.CACurrentMediaTime());

    /// <summary>
    /// When an event happened, on the clock of the frames' timestamps. Source: NSEvent's <c>timestamp</c>, "The time when
    /// the event occurred in seconds since system startup", the clock <c>CACurrentMediaTime</c> and a display link's
    /// timestamps count on (mach absolute time, which stops while the system sleeps).
    /// </summary>
    private static TimeSpan EventTime(nint ev) => TimeSpan.FromSeconds(Msg.Double(ev, AppKit.Sel.Timestamp));

    /// <summary>A mouse event on the view.</summary>
    /// <remarks>
    /// A <c>Control</c>-click is reported as what it is, a primary press with <see cref="KeyModifiers.Control"/>;
    /// AppKit itself turns it into a context-menu request only for views that have a menu.
    /// </remarks>
    internal void OnPointer(nint ev, PointerEventKind kind, PointerButton button)
    {
        if (_closed)
            return;
        if (TakeWindowDragEvent(kind))
            return;
        CGPoint inWindow = Msg.Point(ev, AppKit.Sel.LocationInWindow);
        CGPoint inView = Msg.Point(_view, AppKit.Sel.ConvertPointFromView, inWindow, 0);
        if (_frame is not null && kind is PointerEventKind.Down or PointerEventKind.Up && _frame.Handle(ev, kind, button, new Point((float)inView.X, (float)inView.Y)))
            return;
        if (kind is PointerEventKind.Down or PointerEventKind.Up && button == PointerButton.Primary && InputMethodTakesClick(ev, new Point((float)inView.X, (float)inView.Y)))
            return;
        PointerEvent pointerEvent = new(kind, new Point((float)inView.X, (float)inView.Y), button)
        {
            // clickCount is only defined for button events; asking an exit event for it raises.
            ClickCount = kind is PointerEventKind.Down or PointerEventKind.Up ? (int)Msg.Int(ev, AppKit.Sel.ClickCount) : 0,
            Modifiers = MacKeys.Modifiers(Msg.UInt(ev, AppKit.Sel.ModifierFlags)),
            Time = EventTime(ev),
        };
        if (kind == PointerEventKind.Leave)
            ShowCursor();
        nint outer = _pointerEvent;
        _pointerEvent = ev;
        try
        {
            _events.OnPointer(in pointerEvent);
        }
        finally
        {
            _pointerEvent = outer;
        }
    }

    private void PauseIfIdle()
    {
        if (!_frameRequested && !_linkPaused && _displayLink != 0)
        {
            Msg.Void(_displayLink, AppKit.Sel.SetPaused, (byte)1);
            _linkPaused = true;
        }
    }

    private void StopDisplayLink()
    {
        if (_displayLink == 0)
            return;
        // Invalidating removes the link from the run loop and releases its target, the view.
        Msg.Void(_displayLink, AppKit.Sel.Invalidate);
        _displayLink = 0;
        _linkPaused = true;
    }

    private void Finish()
    {
        if (_closed)
            return;
        _closed = true;
        _frameRequested = false;
        StopDelayTimer();
        _popupRole?.Detach();
        try
        {
            _events.OnClosed();
        }
        finally
        {
            _application.OnWindowClosed(this);
        }
    }

    private void ReadGeometry(out Size size, out float scale, out PixelSize pixelSize)
    {
        CGRect bounds = Msg.Rect(_view, AppKit.Sel.Bounds);
        size = new Size((float)bounds.Size.Width, (float)bounds.Size.Height);
        scale = (float)Msg.Double(_window, AppKit.Sel.BackingScaleFactor);

        // The backing rectangle is whole pixels for a view on pixel boundaries; rounding only removes
        // floating-point noise.
        CGRect backing = Msg.Rect(_view, AppKit.Sel.ConvertRectToBacking, bounds);
        pixelSize = new PixelSize((int)Math.Round(backing.Size.Width), (int)Math.Round(backing.Size.Height));
    }
}
