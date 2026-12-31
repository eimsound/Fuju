using System.Diagnostics;
using System.Numerics;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// Owns one window's node tree and drives it from the platform's callbacks.
/// </summary>
/// <remarks>
/// <para>
/// A frame (<see cref="IWindowEvents.OnFrame"/>) flushes state changes, lays out what needs it,
/// paints into the window's <see cref="Scene"/> if anything needs painting, finishes the scene and
/// hands it to the renderer. Frames are requested only when something is dirty: a computation owned by
/// this window, a node needing layout or paint, a resize or a scale change. An idle window requests
/// nothing.
/// </para>
/// <para>
/// Pointer input is hit-tested against the last layout in reverse paint order. The deepest node under
/// the pointer and its ancestors are hovered. A primary press captures the pointer to the node under
/// it until release; its ancestors are pressed while the pointer stays over them. A release over the
/// same clickable node that received the press is a click, delivered to the innermost enabled
/// clickable node containing both. If the pressed node or an ancestor follows the pointer (a scroll
/// bar's thumb or track), it receives the press, every move until release, and the release.
/// </para>
/// <para>
/// Focus, keyboard routing, shortcuts, scroll routing, text input and the cursor follow the rules
/// described on <see cref="InputModifiers"/>.
/// </para>
/// <para>
/// The window's <see cref="Theme"/> follows <see cref="AppTheme"/> and the platform's
/// <see cref="IPlatform.Appearance"/>; a change repaints, and lays out only the text whose metrics differ. Its
/// <see cref="Clock"/> advances animations at the start of each frame and keeps frames coming while any runs.
/// </para>
/// </remarks>
public sealed partial class WindowHost : IWindowEvents
{
    private readonly IPlatform _platform;
    private readonly Window _description;
    private readonly Scope _rootScope;
    private readonly List<Node> _layoutRoots = [];
    private readonly AnimationClock _clock = new();
    private readonly PaintEnvironment _paintEnvironment = new();
    private AppearanceMonitor? _appearance;
    private Theme _theme = Theme.Light;
    private ThemeTransition? _themeTransition;

    private SceneState? _sceneState;

    private IPlatformWindow? _window;
    private IPaintSink? _sink;
    private UIDispatcher? _dispatcher; // Set when the window, not App.Run, provides the UI dispatcher.
    private PaintContext? _paint;
    private SinkPaintTarget? _sinkTarget;
    private LayoutPass? _layout;

    /// <summary>The window's layout pass, once it has one.</summary>
    internal LayoutPass? LayoutPass => _layout;
    private Node? _root;

    private sealed class SceneState
    {
        public ScenePaintTarget Target = null!;
        public Scene Scene = new();
        public Scene NextScene = new();
        public readonly Scene PatchScene = new();
        public readonly PatchDamage PatchDamage = new();
        public readonly DamageTracker Damage = new();
        public ExternalTextureRegistry? ExternalTextures;
        public VideoTextureRegistry? VideoTextures;
        public GlyphAtlas? Atlas;
        public ImageAtlas? Images;
    }

    private Size _size;
    private float _scale = 1;
    private LayoutDirection _direction;
    private bool _attached;
    private bool _closed;
    private bool _frameRequested;
    private long _lastFrameStarted; // Stopwatch.GetTimestamp() when the last frame started; 0 before the first.
    private TimeSpan _lastFrameTimestamp; // That frame's timestamp, which the clock has not reached until the frame advances it.
    private long _delayedFrameAt = long.MaxValue; // The delayed frame asked for since the last frame (RequestFrameAt).
    private bool _inputSinceFrame; // A pointer or scroll event arrived since the last frame: the user is moving something.
    private FrameRateCategory _frameRateCategory; // What the platform was last told (IPlatformWindow.SetFrameRateHint),
    private float _frameRateFps; // with the content's rate.
    private long _frameRateLowersAt; // When a lower need is passed on, on FrameClockNow; 0 while none waits.
    private bool _inFrame;
    private bool _needsPaint = true;
    private bool _repaintAll = true;
    private bool _rootNeedsLayout = true;

    private Node? _hovered;
    private Node? _captured;
    private bool _pointerOver; // A mouse or pen is over the window: hover follows what is under PointerPosition.
    private bool _contentMoved; // A layout ran or a container scrolled since the last frame (ContentMoved).

    // A touch moves focus when it lifts as a tap, not when it lands: a touch that becomes a scroll (CancelPress) or
    // is cancelled moves none, so starting a scroll on a text box neither focuses it nor brings up the keyboard.
    private bool _touchFocusPending;
    private Node? _touchFocusTarget;
    private uint _capturedPointerId;
    private byte _capturedPointerType; // Stored as byte of PointerType to avoid enum equality helpers (FUJU0204).
    private IPointerTracker? _tracker; // What follows the pointer during the current press, if anything.
    private Node? _trackerNode; // The node it belongs to.
    private ScrollBar? _pointerBar; // The scroll bar the pointer rests on, if any.
    private KeyModifiers _pressModifiers;
    private int _pressClickCount;
    private int _pointerEventDepth;
    private bool _handlingPrimaryDown; // A primary press is being handled: its handlers run before the window captures it.
    private PointerType _handlingPointerType; // The pointer of the event being handled.
    private uint _handlingPointerId;

    internal KeyModifiers PressModifiers => _pressModifiers;

    /// <summary>The scroll container the window's current trackpad gesture is latched to, if any.</summary>
    internal Scroller? LatchedScroller { get; set; }

    /// <summary>Whether a finger is on the window, whatever it presses or scrolls: from a touch's press to its lift or cancel.</summary>
    internal bool IsTouchDown { get; private set; }

    internal int PressClickCount => _pressClickCount;

    private WindowHost(IPlatform platform, Window description, Scope? parentScope = null)
    {
        _platform = platform;
        _description = description;
        _direction = description.Direction;
        _explicitDirection = description.HasDirection;
        _rootScope = new Scope(parentScope) { Host = this };
        Input = new WindowInput(this);
    }

    /// <summary>Raised once the window is gone and the tree has been torn down.</summary>
    public event Action<WindowHost>? Closed;

    /// <summary>The root of the tree, or <see langword="null"/> once the window is closed.</summary>
    public Node? Root => _root;

    /// <summary>The platform window.</summary>
    public IPlatformWindow Window => _window ?? throw new InvalidOperationException("The window is not open.");

    /// <summary>Whether the window has closed.</summary>
    public bool IsClosed => _closed;

    /// <summary>The content size in logical pixels.</summary>
    public Size Size => _size;

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale => _scale;

    /// <summary>The size of the window's surface in device pixels, as the platform reports it.</summary>
    public PixelSize PixelSize => _window?.PixelSize ?? default;

    /// <summary>The node that has focus in this window, if any.</summary>
    public Node? FocusedNode => Input.Focused;

    /// <summary>Whether the window has keyboard focus: it is the window that receives key presses.</summary>
    public bool IsFocused => Input.WindowFocused;

    /// <summary>The system clipboard, or <see langword="null"/> where the platform has none.</summary>
    public IClipboard? Clipboard => _platform.Clipboard;

    /// <summary>
    /// The theme of the window: <see cref="AppTheme"/>'s choice for the system's appearance. Subtrees can use
    /// another with the <c>.Theme(...)</c> modifier.
    /// </summary>
    public Theme Theme => _theme;

    /// <summary>
    /// Whether translucent surfaces in this window fall back to solid fills: the system's reduced-transparency setting,
    /// or <see cref="AppTheme.ReducesTransparency"/> when set.
    /// </summary>
    public bool ReducesTransparency { get; private set; }

    /// <summary>The theme currently painted: a blend while a theme transition runs, else <see cref="Theme"/>.</summary>
    internal Theme PaintTheme => _themeTransition is { IsActive: true } transition ? transition.Current : _theme;

    /// <summary>The interpolated bare-blur tint while a theme transition runs.</summary>
    internal bool TryGetTransitionBlurTint(out Color tint)
    {
        if (_themeTransition is { IsActive: true } transition)
            return transition.TryGetBlurTint(out tint);
        tint = default;
        return false;
    }

    /// <summary>The language of the window's text: <see cref="Window.Language"/>, or for a popup the language where it is declared.</summary>
    internal string? Language => _extensions?.PopupLanguage ?? _description.Language ?? _interfaceLanguage;

    /// <summary>The clock that advances this window's animations and transitions.</summary>
    public AnimationClock Clock => _clock;

    internal NativeGraphicsDevice GraphicsDevice =>
        SceneRendering.IsSupported && _sink is null && _window is { Renderer: var renderer } ? renderer.NativeDevice : default;

    internal nint NativeHandle => _window is { } window && !_closed ? window.NativeHandle : 0;

    internal bool SupportsExternalTexture(ExternalTextureKind kind) =>
        SceneRendering.IsSupported && _sink is null && (_window?.Renderer.SupportsExternalTexture(kind) ?? false);

    internal ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat) =>
        SceneRendering.IsSupported && _sink is null && _window is { } window ? window.Renderer.GetDmaBufModifiers(pixelFormat) : [];

    internal ExternalTexture CreateExternalTexture(in ExternalTextureDescriptor descriptor) =>
        !SceneRendering.IsSupported || _sink is not null
            ? throw new NotSupportedException("External textures require a renderer-backed window with scene rendering enabled.")
            : (_sceneState?.ExternalTextures ?? throw new InvalidOperationException("The window is not open.")).Create(descriptor);

    internal bool SupportsVideoTexture => SceneRendering.IsSupported && _sink is null && (_sceneState?.VideoTextures?.IsSupported ?? false);

    internal bool SupportsVideoHardwareBuffers => SceneRendering.IsSupported && _sink is null && (_sceneState?.VideoTextures?.IsHardwareBufferSupported ?? false);

    internal VideoTexture CreateVideoTexture(int width, int height, VideoPixelFormat format) =>
        !SceneRendering.IsSupported || _sink is not null
            ? throw new NotSupportedException("Video textures require a renderer-backed window with scene rendering enabled.")
            : (_sceneState?.VideoTextures ?? throw new InvalidOperationException("The window is not open.")).Create(width, height, format);

    internal IDisposable OnFrameTick(Func<long, bool> callback, float framesPerSecond = float.PositiveInfinity)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (!(framesPerSecond > 0))
            throw new ArgumentOutOfRangeException(nameof(framesPerSecond), framesPerSecond, "A rate of frames a second is positive.");

        var subscription = new FrameTickSubscription(_clock, callback, framesPerSecond);
        _clock.Add(subscription);
        return subscription;
    }

    private sealed class FrameTickSubscription : ISlottedAnimator, IFrameRateHint, IDisposable
    {
        private readonly AnimationClock _clock;
        private readonly Func<long, bool> _callback;
        private bool _active = true;
        private bool _inTick;

        public FrameTickSubscription(AnimationClock clock, Func<long, bool> callback, float framesPerSecond)
        {
            _clock = clock;
            _callback = callback;
            FramesPerSecond = framesPerSecond;
        }

        public float FramesPerSecond { get; }

        // Without a rate of its own, it is as fast as the display goes, as it always was.
        public FrameRateCategory FrameRateCategory => float.IsPositiveInfinity(FramesPerSecond) ? FrameRateCategory.High : FrameRateCategory.Content;

        public int ClockSlot { get; set; } = -1;

        public bool Tick(TimeSpan now, bool reduceMotion)
        {
            if (!_active)
                return false;

            _inTick = true;
            bool keep;
            try
            {
                keep = _callback(now.Ticks);
            }
            finally
            {
                _inTick = false;
            }

            if (!keep || !_active)
            {
                _active = false;
                return false;
            }

            return true;
        }

        public void Dispose()
        {
            if (!_active)
                return;

            _active = false;
            if (!_inTick)
                _clock.Remove(this);
        }
    }

    /// <summary>
    /// The layout direction of the whole window: what the root inherits, and with it every node that
    /// does not set its own. Starts as <see cref="Fuju.Window.Direction"/>; changing it lays the tree out
    /// again. <see cref="LayoutDirection.Inherit"/> counts as left to right.
    /// </summary>
    public LayoutDirection Direction
    {
        get => _direction;
        set
        {
            _explicitDirection = true;
            SetDirection(value);
        }
    }

    private void SetDirection(LayoutDirection value)
    {
        if (value == _direction)
            return;
        _direction = value;
        _rootNeedsLayout = true;
        _needsPaint = true;
        RequestFrame();
        _extensions?.OnDirectionChanged();
    }

    /// <summary>The scope of the window's tree: what is started in it lives as long as the window.</summary>
    public Scope RootScope => _rootScope;

    /// <summary>The platform the window belongs to (for the image loader's decoder).</summary>
    internal IPlatform Platform => _platform;

    /// <summary>
    /// Whether the application can open another window now (<see cref="Platform.IPlatform.SupportsMultipleWindows"/>):
    /// <see langword="false"/> on an iPhone and on an Android phone showing one application, where the window fills the
    /// screen. There a window declared with <see cref="UI.ShowWindow"/> does not open and <see cref="OpenWindow"/>
    /// throws, so an application offers another way to what such a window shows.
    /// </summary>
    public bool CanOpenWindows => _platform.SupportsMultipleWindows;

    /// <summary>What nodes inherit while the window paints.</summary>
    internal PaintEnvironment PaintEnvironment => _paintEnvironment;

    /// <summary>Whether the window's tree has been built and mounted: nodes mounted from now on enter.</summary>
    public bool IsShowing => (_attached || (_extensions is { IsMountingPopupContent: true })) && !_closed;

    internal WindowInput Input { get; }

    /// <summary>
    /// The text editing conventions the window follows: <see cref="Editing.TextEditingConvention.Mac"/> where the
    /// platform's shortcuts use <c>Command</c> (macOS, iOS, the web on Apple's systems), else
    /// <see cref="Editing.TextEditingConvention.Windows"/>.
    /// </summary>
    public Editing.TextEditingConvention EditingConvention =>
        Input.PrimaryModifier == KeyModifiers.Meta ? Editing.TextEditingConvention.Mac : Editing.TextEditingConvention.Windows;

    /// <summary>The node whose cursor applies: the one that captured the pointer, else the hovered one.</summary>
    internal Node? PointerTarget => _captured ?? _hovered;

    /// <summary>The scene of the last frame that painted.</summary>
    internal Scene Scene => SceneRendering.IsSupported && _sceneState is { } s ? s.Scene : throw new InvalidOperationException("The window has no scene.");

    /// <summary>
    /// The text system of the window's platform: what a node lays its text out with (a layout pass gives the same one,
    /// <see cref="LayoutPass.TextSystem"/>), here for one that lays text out outside a pass, as an editor given a key
    /// before its first frame does. Windows of one platform share it.
    /// </summary>
    public Typography.ITextSystem TextSystem => _platform.TextSystem;

    internal GlyphAtlas? Atlas => SceneRendering.IsSupported ? _sceneState?.Atlas : null;

    internal ImageAtlas? Images => SceneRendering.IsSupported ? _sceneState?.Images : null;

    internal IPaintSink? PaintSink => _sink;

    internal bool UsesPaintSink => _sink is not null;

    internal int MaxImageSize => _sink is { } sink ? sink.MaxImageSize : (SceneRendering.IsSupported ? Window.Renderer.MaxTextureSize : 8192);

    internal void OnAfterSinkPaint() => _extensions?.OnAfterPaint();

    /// <summary>Whether what the window's sink holds now draws <paramref name="bitmap"/>, so that new pixels of it need a frame.</summary>
    internal bool ShowsInSink(Bitmap bitmap) => _paint is not { } paint || paint.Shows(bitmap);

    /// <summary>A node unmounted from the window dropped the bitmaps it drew into the window's sink.</summary>
    internal void OnSinkImagesReleased(Node node) => _paint?.OnImagesReleased(node);

    /// <summary>The number of frames that painted and rendered.</summary>
    internal int RenderedFrames { get; private set; }

    /// <summary>Opens a window and builds its content.</summary>
    /// <param name="platform">The platform to open the window on.</param>
    /// <param name="description">What to open.</param>
    public static WindowHost Open(IPlatform platform, Window description) => Open(platform, description, null);

    /// <summary>
    /// Opens a new top-level window on the same platform as this window. Unlike a window declared with
    /// <see cref="UI.ShowWindow"/>, it is independent of this window's lifetime and stays open if this window closes;
    /// when an <see cref="App"/> session is running, it is tracked alongside the application's other windows. Opened from
    /// a window on another platform than the application's (<see cref="App.OpenMainWindow(IPlatform)"/>), it is closed
    /// when the application ends but, like that window, is outside the application's lifetime.
    /// </summary>
    /// <param name="description">What to open.</param>
    /// <exception cref="NotSupportedException">The platform has one window (<see cref="CanOpenWindows"/>).</exception>
    public WindowHost OpenWindow(Window description)
    {
        ArgumentNullException.ThrowIfNull(description);
        if (!CanOpenWindows)
            throw new NotSupportedException("This system gives an application one window, which fills the screen: check WindowHost.CanOpenWindows before opening another.");
        WindowHost host = Open(_platform, description);
        App.TrackWindow(host);
        return host;
    }

    /// <summary>Opens a window whose tree is built in <paramref name="parentScope"/>.</summary>
    internal static WindowHost Open(IPlatform platform, Window description, Scope? parentScope)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(description);

        var host = new WindowHost(platform, description, parentScope);
        return OpenCore(host, platform, description);
    }

    /// <summary>Opens a window declared with <c>ShowWindow</c>, whose <paramref name="opener"/> continues context lookups.</summary>
    internal static WindowHost OpenDeclared(IPlatform platform, Window description, Scope? parentScope, Node opener)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(description);

        var host = new WindowHost(platform, description, parentScope);
        host.EnsureExtensions().Opener = opener;
        return OpenCore(host, platform, description);
    }

    private static WindowHost OpenCore(WindowHost host, IPlatform platform, Window description)
    {
        host._dispatcher = UIDispatcher.AcquireForWindow(platform);
        WindowOptions options = description.ToOptions();
        host.OpenHidden(options.Hidden);
        IPlatformWindow window = platform.CreateWindow(options, host);
        description.Control?.Binding.Attach(host, window, options);
        options.AttachExtensions(host);
        host.Attach(window);
        description.Closing?.Opened(host);
        return host;
    }

    /// <summary>Closes the window. The tree is torn down when the platform reports it closed.</summary>
    public void Close()
    {
        if (_closed)
            return;
        _extensions?.ClosePopups();
        _window?.Close();
    }

    /// <summary>Moves focus to the next (or previous) focusable node in traversal order, as <c>Tab</c> does.</summary>
    /// <returns>Whether any node could take focus.</returns>
    public bool MoveFocus(bool backward = false) => Input.MoveFocus(backward);

    /// <summary>The deepest visible node under a point in logical window coordinates, if any.</summary>
    public Node? HitTest(Point point) =>
        _extensions is { } ext && ext.TryHitTestOverlays(point, out Node? hit) ? hit : _root?.HitTest(point.X, point.Y);

    private void Attach(IPlatformWindow window)
    {
        _window = window;
        StartLifecycle(window);
        _size = window.Size;
        _scale = window.Scale;
        if (window.PaintSink is { } sink)
            AttachSink(sink);
        else
            AttachScene(window, popup: false);
        _layout = new LayoutPass(_platform.TextSystem, this);
        _clock.FrameNeeded = RequestFrame;
        _appearance = AppearanceMonitor.Attach(_platform, this);
        AppTheme.Changed += OnAppearanceChanged;
        UpdateTheme();
        OnLocaleChanged();

        Scope.Activation activation = _rootScope.Enter();
        Node root;
        try
        {
            if (Opener is { } opener)
            {
                Binding<UiLocale>.Start(this, () => UiLocale.Key.Get(opener),
                    static (target, choice) =>
                    {
                        var host = (WindowHost)target;
                        host.ApplyWindowLocale(choice, host.LocalePreferences);
                    });
            }
            root = _description.Content() ?? throw new InvalidOperationException("The window content was null.");
        }
        finally
        {
            Scope.Exit(activation);
        }

        _root = root;
        Input.Attach(window, _platform);
        root.Mount(this);
        _attached = true;
        ConnectSemantics(window);
        RequestFrame();
    }

    // ---- Frame requests ----

    /// <summary>A computation owned by this window became dirty.</summary>
    internal void RequestFlush()
    {
        if (!_closed && _attached && HoldFrame())
            return; // Off the screen: the effects run from the platform's queue.
        RequestFrame();
    }

    /// <summary>Paints the window's content into <paramref name="sink"/> instead of scenes.</summary>
    internal void AttachSink(IPaintSink sink)
    {
        _sink = sink;
        _sinkTarget = new SinkPaintTarget(sink, this);
        _paint = new PaintContext(_sinkTarget) { Environment = _paintEnvironment };
    }

    /// <summary>Paints the window's content into scenes drawn by its renderer.</summary>
    /// <remarks>
    /// A window without a sink has a renderer; what its <see cref="IPlatformWindow.Renderer"/> throws reaches the caller
    /// as it is.
    /// </remarks>
    /// <exception cref="NotSupportedException">Scene rendering is turned off (<c>FujuSceneRendering=false</c>).</exception>
    internal void AttachScene(IPlatformWindow window, bool popup)
    {
        if (!SceneRendering.IsSupported)
            throw new NotSupportedException(
                "The platform window has no PaintSink, and scene rendering is turned off (FujuSceneRendering=false), so the "
                + "window cannot be painted. A window of such an application must return a sink from IPlatformWindow.PaintSink.");
        IRenderer renderer = window.Renderer;
        var state = _sceneState = new SceneState();
        var textures = new TrackingRenderer(renderer, state.Damage);
        state.Atlas = popup
            ? new GlyphAtlas(textures, _platform.TextSystem) { ColorGlyphArrived = ColorGlyphArrived }
            : new GlyphAtlas(new TrackingRenderer(renderer, state.Damage, exclusive: true), _platform.TextSystem) { ColorGlyphArrived = ColorGlyphArrived };
        state.Images = new ImageAtlas(textures, InvalidatePaint, RequestPaint);
        if (!popup)
        {
            state.ExternalTextures = new ExternalTextureRegistry(textures, state.Damage);
            state.VideoTextures = new VideoTextureRegistry(textures);
        }

        state.Target = new ScenePaintTarget(state.Atlas, state.Images, renderer) { DefersColorGlyphs = true };
        _paint = new PaintContext(state.Target) { Environment = _paintEnvironment };
    }

    /// <summary>A colour glyph a frame went without is rasterised: on any thread. The nodes that lack one paint again.</summary>
    private void ColorGlyphArrived() => _platform.Post(() =>
    {
        if (!_closed)
            _sceneState?.Target.RepaintMissingGlyphs();
    });

    /// <summary>
    /// Something that is not one node's property changed how the window paints: every node paints again
    /// in the next frame. A change that belongs to a node goes through <see cref="Node.InvalidateOwnPaint"/>,
    /// which repaints only that node and replays the rest.
    /// </summary>
    internal void InvalidatePaint()
    {
        _repaintAll = true;
        if (SceneRendering.IsSupported && _sink is null)
            _sceneState?.Damage.InvalidateAll();
        RequestPaint();
    }

    /// <summary>A node was marked as needing paint.</summary>
    internal void RequestPaint()
    {
        _needsPaint = true;
        RequestFrame();
    }

    /// <summary>The paint context, for tests that count painted and replayed nodes.</summary>
    internal PaintContext? PaintContext => _paint;

    /// <summary>What the window's content is painted into when a renderer draws it; null for a window that paints into a sink.</summary>
    internal ScenePaintTarget? SceneTarget => _sceneState?.Target;

    /// <summary>A node whose layout cannot affect its parent's, or the root, needs layout.</summary>
    internal void ScheduleLayout(Node node)
    {
        if (node == _root)
            _rootNeedsLayout = true;
        else
            _layoutRoots.Add(node);
        _needsPaint = true;
        RequestFrame();
    }

    /// <summary>
    /// Now, on the clock of frame timestamps: the platform's (<see cref="IPlatformWindow.FrameClockNow"/>), else the last
    /// frame's timestamp and the time since, by a stopwatch. A wait that starts on an input event counts from it, not
    /// from the last frame, which may be long past in a window that has been still. Within a frame it is never earlier
    /// than the frame's timestamp, also before the clock has advanced to it: a wait asked for again as the frame starts
    /// (<see cref="WindowDelays.Wake"/>) counts from this frame, not from the one before, which may be long past.
    /// </summary>
    internal TimeSpan FrameClockNow()
    {
        TimeSpan last = _clock.Now > _lastFrameTimestamp ? _clock.Now : _lastFrameTimestamp;
        if (_window?.FrameClockNow is { } now)
            return now > last ? now : last;
        return _lastFrameStarted == 0 ? last : last + Stopwatch.GetElapsedTime(_lastFrameStarted);
    }

    private long _inputTicks; // The time of the input event being handled, on the clock of frame timestamps; 0 outside one.

    /// <summary>
    /// The time of the input event being handled, in ticks on the clock of frame timestamps: the system's own where the
    /// platform gave it (<see cref="PointerEvent.Time"/>), never later than <see cref="FrameClockNow"/>, else the moment
    /// the window took the event. Outside an input event, now. What a pointer's velocity is measured with and what an
    /// event's arguments carry.
    /// </summary>
    internal long InputNow => _inputTicks != 0 ? _inputTicks : FrameClockNow().Ticks;

    /// <summary>An input event that happened at <paramref name="time"/> is handled from here on; returns what <see cref="EndInput"/> takes.</summary>
    private long BeginInput(TimeSpan time)
    {
        long previous = _inputTicks;
        long now = FrameClockNow().Ticks;
        long ticks = time.Ticks;
        _inputTicks = ticks > 0 && ticks < now ? ticks : now;
        return previous;
    }

    private void EndInput(long previous) => _inputTicks = previous;

    /// <summary>A long press took effect: the platform's feedback for it (<see cref="IPlatformWindow.PerformLongPressFeedback"/>).</summary>
    internal void PerformLongPressFeedback() => _window?.PerformLongPressFeedback();

    private void RequestFrame()
    {
        // Within a frame, before painting, whatever gets dirty is handled by the same frame.
        if (_frameRequested || _inFrame || !_attached || _closed || HoldFrame())
            return;
        _frameRequested = true;
        _window!.RequestFrame();
    }

    // ---- IWindowEvents ----

    /// <inheritdoc/>
    public void OnFrame(TimeSpan timestamp)
    {
        _frameRequested = false;
        if (_closed || _root is null)
            return;
        _lastFrameStarted = Stopwatch.GetTimestamp();
        _lastFrameTimestamp = timestamp;
        _delayedFrameAt = long.MaxValue;

        _inFrame = true;
        using HandlingScope handling = Handle(); // Timers, animations' ends and effects are the window's code too.
        try
        {
            _extensions?.OnFrameStart(timestamp);
            if (_closed || _root is null)
                return;
            _clock.Advance(timestamp);
            if (HotReload.IsSupported)
                HotReload.ApplyPending();
            if (_closed || _root is null)
                return;

            Reactive.Flush();
            // A rebuild during the flush can remove this window (a popup whose anchor was rebuilt closes now):
            // nothing of this frame remains to lay out or paint.
            if (_closed || _root is null)
                return;
            Layout();
            _extensions?.OnAfterLayout();
            if (_closed || _root is null)
                return;
            if (_contentMoved)
                RehoverAfterLayout();
            if (_needsPaint)
                Paint();
            if (_closed || _root is null)
                return;
            Input.AfterFrame();
            ActiveSemantics?.AfterFrame();
        }
        finally
        {
            _inFrame = false;
        }

        // Anything made dirty after the point where this frame would have handled it.
        if (Reactive.HasPendingWork || _needsPaint || _rootNeedsLayout || _layoutRoots.Count > 0 || _clock.IsRunning)
            RequestFrame();
        UpdateFrameRateHint();
    }

    /// <summary>How long a lower frame rate need lasts before the platform hears of it.</summary>
    internal static readonly TimeSpan FrameRateLowerDelay = TimeSpan.FromSeconds(1); // Ours: Android asks apps not to change a surface's frame rate "multiple times per second".

    /// <summary>
    /// Tells the platform what the content needs (<see cref="IPlatformWindow.SetFrameRateHint"/>): the display's full
    /// rate while the user's input moves it, else what the running animations need, which is nothing once all is
    /// still. A higher need is passed on at once, a lower one once it has lasted <see cref="FrameRateLowerDelay"/>, so a
    /// pause between a finger's moves does not slow the display, and the rate changes about once a second at most.
    /// </summary>
    private void UpdateFrameRateHint()
    {
        float fps = 0;
        FrameRateCategory needed = _inputSinceFrame ? FrameRateCategory.High : _clock.NeededFrameRate(out fps);
        _inputSinceFrame = false;
        if (_window is not { } window || _closed)
            return;
        if (needed == _frameRateCategory && fps == _frameRateFps)
        {
            _frameRateLowersAt = 0;
            return;
        }

        if (RateOf(needed, fps) < RateOf(_frameRateCategory, _frameRateFps))
        {
            long now = FrameClockNow().Ticks;
            if (_frameRateLowersAt == 0)
                _frameRateLowersAt = now + FrameRateLowerDelay.Ticks;
            if (now < _frameRateLowersAt)
            {
                RequestFrameAt(_frameRateLowersAt); // A frame then, in a window that may have none to draw by then.
                return;
            }
        }

        _frameRateLowersAt = 0;
        _frameRateCategory = needed;
        _frameRateFps = fps;
        window.SetFrameRateHint(needed, fps);
    }

    private static float RateOf(FrameRateCategory category, float fps) => category switch
    {
        FrameRateCategory.High => float.PositiveInfinity,
        FrameRateCategory.Normal => AnimationClock.NormalFramesPerSecond,
        FrameRateCategory.Content => fps,
        _ => 0,
    };

    /// <inheritdoc/>
    public void OnResize(Size size, float scale)
    {
        if (_closed)
            return;
        _extensions?.OnResized(size);
        bool resized = size != _size;

        // The platform has already resized the surface (see IPlatformWindow), so the last frame no
        // longer fits it, even where only the size in device pixels changed.
        _size = size;
        if (scale != _scale)
            OnScaleChanged(scale);

        // Layout is in logical pixels on the grid of device pixels: a change of size lays out, and so does a change of
        // scale (above); anything else repaints. Whatever the surface shows is drawn again whole: a platform reports a
        // resize also when the surface may have lost its last frame.
        if (resized)
            _rootNeedsLayout = true;
        if (SceneRendering.IsSupported && _sink is null)
            _sceneState?.Damage.InvalidateAll();
        _needsPaint = true;
        RequestFrame();
    }

    /// <summary>
    /// Takes a new scale. Every node is laid out again, since every size and position is rounded to the device pixel
    /// grid, and so is every text line's extent around its baseline.
    /// </summary>
    internal void OnScaleChanged(float scale)
    {
        _scale = scale;
        _rootNeedsLayout = true;
        _root?.MarkSubtreeForLayout();
        if (_extensions?.ActiveLayers is { } layers)
        {
            ReadOnlySpan<Node> roots = layers.RootsSpan;
            for (int i = 0; i < roots.Length; i++)
                roots[i].MarkSubtreeForLayout();
        }

        RequestFrame();
    }

    /// <inheritdoc/>
    public void OnPointer(in PointerEvent pointerEvent)
    {
        _inputSinceFrame = true;
        _extensions?.ClearPointerForwarded();
        using HandlingScope handling = Handle();
        long previous = BeginInput(pointerEvent.Time);
        _pointerEventDepth++;
        bool outerDown = _handlingPrimaryDown;
        _handlingPrimaryDown = pointerEvent.Kind == PointerEventKind.Down && pointerEvent.Button == PointerButton.Primary;
        _handlingPointerType = pointerEvent.PointerType;
        _handlingPointerId = pointerEvent.PointerId;
        bool completed = false;
        try
        {
            HandlePointer(pointerEvent);
            completed = true;
        }
        finally
        {
            EndInput(previous);
            _pointerEventDepth--;
            _handlingPrimaryDown = outerDown;
            if (_pointerEventDepth == 0 && _givingPress)
            {
                _givingPress = false;
                if (completed)
                    CancelGivenPress();
            }
        }
    }

    /// <summary>
    /// The window whose event is being handled now, if any: whatever reached the window from the platform (pointer,
    /// keys and shortcuts, scrolling, text input, a drop, an assistive technology's action, a close request, focus) and
    /// its frames (timers, animations' ends, effects). See <see cref="Ambient"/>.
    /// </summary>
    internal static WindowHost? Handling => t_handling;

    [ThreadStatic]
    private static WindowHost? t_handling; // Windows live on the UI thread.

    /// <summary>
    /// Makes this the window being handled until the result is disposed; see <see cref="Handling"/>. An event that arrives
    /// while no other is handled and outside a frame first runs the work the application left pending
    /// (<see cref="Reactive.Flush"/>), as the next frame would have, so that it applies to what the application last
    /// set: a key typed after a button cleared a field edits the cleared text.
    /// </summary>
    internal HandlingScope Handle()
    {
        bool outermost = t_handling is null;
        var scope = new HandlingScope(this);
        if (outermost && !_inFrame && Reactive.HasPendingWork)
        {
            try
            {
                Reactive.Flush();
            }
            catch
            {
                scope.Dispose();
                throw;
            }
        }

        return scope;
    }

    /// <summary>Restores the window that was being handled before, when disposed.</summary>
    internal readonly ref struct HandlingScope
    {
        private readonly WindowHost? _outer;

        public HandlingScope(WindowHost host)
        {
            _outer = t_handling;
            t_handling = host;
        }

        public void Dispose() => t_handling = _outer;
    }

    /// <summary>Makes <paramref name="host"/> the window being handled, if it is not null; returns the one to restore with <see cref="ExitHandling"/>.</summary>
    internal static WindowHost? EnterHandling(WindowHost? host)
    {
        WindowHost? outer = t_handling;
        if (host is not null)
            t_handling = host;
        return outer;
    }

    /// <summary>Restores what <see cref="EnterHandling"/> returned.</summary>
    internal static void ExitHandling(WindowHost? outer) => t_handling = outer;

    /// <summary>
    /// A continuation whose scope has ended still belongs to the original window. An unrelated
    /// window pumping events while it resumes must never become its owner.
    /// </summary>
    internal static WindowHost? Ambient => Scope.Current is { IsDisposed: true } ended
        ? ended.ContinuationWindow
        : Scope.Current?.Host ?? t_handling;

    /// <summary>
    /// The current scope's window or the window whose event is being handled. Code in a popup sees the
    /// popup itself. After its scope ends, a continuation sees the original <see cref="TopLevel"/>
    /// window if still open. Returns <see langword="null"/> outside any window.
    /// </summary>
    public static WindowHost? Current => Ambient;

    /// <summary>The node that last had focus and is still in the window: where focus goes back to when an overlay closes.</summary>
    public Node? LastFocused => Input.LastFocused;

    /// <summary>
    /// Tells the window that a mounted subtree is about to be removed, so that nothing keeps pointing into it: focus leaves
    /// it (for <paramref name="parent"/>, or where it was before), and so do a press and the pointer. Removing a child does
    /// this itself; a control that takes nodes out in its own way calls it first.
    /// </summary>
    /// <param name="subtree">The subtree's root.</param>
    /// <param name="parent">The node it is removed from, or null.</param>
    public void ReleaseSubtree(Node subtree, Node? parent) => Input.OnSubtreeRemoving(subtree, parent);

    /// <summary>Wakes <paramref name="animator"/> at a moment of the window's clock: it goes back on the clock in the first frame at or after it.</summary>
    /// <param name="animator">What to wake; while it waits, the window asks for no frames for it.</param>
    /// <param name="moment">The moment, in the clock's time (<see cref="AnimationClock.Now"/>).</param>
    public void WakeAt(IAnimator animator, TimeSpan moment) => Delays.WakeAt(animator, moment.Ticks);

    /// <summary>Forgets a wait that <see cref="WakeAt"/> started.</summary>
    public void CancelWake(IAnimator animator) => Delays.Cancel(animator);
    /// <summary>A pointer event from the platform, or passed on from the margin of one of this window's popups.</summary>
    private void HandlePointer(in PointerEvent pointerEvent)
    {
        if (_closed || _root is null || TakeGivenRelease(pointerEvent))
            return;
        if (pointerEvent.Kind == PointerEventKind.Down && _extensions is { } observers)
        {
            observers.OnPointerPressed(pointerEvent); // Before anything can handle it or a popup can swallow it.
            if (_closed)
                return;
        }

        if (_extensions is { } ext && ext.HandlePointer(pointerEvent))
            return;
        if (pointerEvent.Kind is PointerEventKind.Move or PointerEventKind.Down)
            PointerPosition = pointerEvent.Position;

        // Whether the press in progress is a finger's: set before anything sees the press, cleared by any lift, whoever
        // takes the event (a pan, a pinch).
        if (pointerEvent.PointerType == PointerType.Touch)
        {
            if (pointerEvent.Kind == PointerEventKind.Down && pointerEvent.Button == PointerButton.Primary)
                IsTouchDown = true;
            else if (pointerEvent.Kind is PointerEventKind.Up or PointerEventKind.Cancel)
                IsTouchDown = false;
        }
        else if (pointerEvent.Kind is PointerEventKind.Down or PointerEventKind.Cancel)
        {
            IsTouchDown = false;
        }

        PointerRouting.Installed?.OnPointer(this, pointerEvent);
        if (_closed)
            return;
        if (PinchRouting.Installed is { } pinch && pinch.OnPointer(this, pointerEvent))
            return;
        if (ContextRouting.Installed is { } context && context.OnPointer(this, pointerEvent))
            return;
        if (TouchScrollRouting.Installed is { } touchScroll && touchScroll.OnPointer(this, pointerEvent))
            return;

        bool isTouch = pointerEvent.PointerType == PointerType.Touch;
        switch (pointerEvent.Kind)
        {
            case PointerEventKind.Move:
            {
                Node? hit = HitTest(pointerEvent.Position);
                if (!isTouch)
                    HoverAt(hit);
                if (_captured is not null && IsCapturedPointer(pointerEvent))
                {
                    UpdatePressed(hit);
                    TrackerMoved(pointerEvent.Position);
                }
                else if (_captured is null && !isTouch)
                {
                    TrackerMoved(pointerEvent.Position);
                }

                if (!isTouch)
                    UpdateScrollIndicators(hit);
                break;
            }

            case PointerEventKind.Down when pointerEvent.Button == PointerButton.Primary:
            {
                if (_captured is not null && isTouch)
                    break; // Ignore secondary touch contacts while a pointer already holds capture.
                Node? hit = HitTest(pointerEvent.Position);
                if (isTouch)
                    EndHover();
                else
                    HoverAt(hit);
                bool pressed = false;
                if (_captured is null && hit is not null)
                {
                    _captured = hit;
                    _capturedPointerId = pointerEvent.PointerId;
                    _capturedPointerType = (byte)pointerEvent.PointerType;
                    UpdatePressed(hit);
                    pressed = true;
                    _pressModifiers = pointerEvent.Modifiers;
                    _pressClickCount = pointerEvent.ClickCount;
                }

                if (isTouch)
                {
                    _touchFocusPending = true;
                    _touchFocusTarget = hit;
                    Input.OnTouchDown();
                }
                else
                {
                    Input.OnPointerPressed(hit);
                }

                if (pressed && _captured == hit && PointerTracking.Find(hit, out Node? owner) is { } tracker)
                {
                    _tracker = tracker;
                    _trackerNode = owner;
                    TrackerPressed(tracker, owner!, pointerEvent);
                }

                break;
            }

            case PointerEventKind.Up when pointerEvent.Button == PointerButton.Primary:
            {
                if (_captured is not null && !IsCapturedPointer(pointerEvent))
                    break;
                if (isTouch && _touchFocusPending)
                {
                    Node? target = _touchFocusTarget;
                    _touchFocusPending = false;
                    _touchFocusTarget = null;
                    SelectionHandleLayer.Find(this)?.OnTap(target); // A tap elsewhere lets a finger's selection go.
                    Input.OnPointerPressed(target);
                }

                Node? hit = HitTest(pointerEvent.Position);
                Node? clicked = null;
                if (_captured is not null)
                {
                    clicked = FindClick(_captured, hit);
                    UpdatePressed(null);
                    _captured = null;
                    _capturedPointerId = 0;
                    _capturedPointerType = 0;
                }

                IPointerTracker? released = _tracker;
                Node? releasedNode = _trackerNode;
                _tracker = null;
                _trackerNode = null;
                if (released is not null && TrackerReleased(released, releasedNode!, pointerEvent.Position))
                    clicked = null; // The press became a drag.
                if (isTouch)
                {
                    EndHover();
                    UpdateScrollIndicators(null);
                }
                else
                {
                    HoverAt(hit);
                }

                try
                {
                    if (clicked?.InteractionState?.Click is { } click)
                        Handlers.Invoke(clicked, click);
                }
                finally
                {
                    _pressModifiers = KeyModifiers.None;
                    _pressClickCount = 0;
                }
                break;
            }

            case PointerEventKind.Leave:
                EndHover();
                UpdateScrollIndicators(null);
                if (_captured is not null)
                    UpdatePressed(null);
                break;

            case PointerEventKind.Cancel:
                if (_captured is not null && _capturedPointerType == (byte)PointerType.Touch &&
                    pointerEvent.PointerId != 0 && pointerEvent.PointerId != _capturedPointerId)
                {
                    break;
                }

                _touchFocusPending = false;
                _touchFocusTarget = null;

                UpdatePressed(null);
                _captured = null;
                _capturedPointerId = 0;
                _capturedPointerType = 0;
                _pressModifiers = KeyModifiers.None;
                _pressClickCount = 0;
                CancelTracker();
                EndHover();
                break;
        }

        if (!_closed && !isTouch)
            Input.UpdateCursor(PointerTarget);
    }

    private bool IsCapturedPointer(in PointerEvent pointerEvent) =>
        _capturedPointerType == (byte)pointerEvent.PointerType &&
        (pointerEvent.PointerType != PointerType.Touch || pointerEvent.PointerId == _capturedPointerId);

    /// <inheritdoc/>
    public bool OnKey(in KeyEvent keyEvent)
    {
        using HandlingScope handling = Handle();
        return HandleKey(keyEvent);
    }

    private bool HandleKey(in KeyEvent keyEvent)
    {
        if (_closed)
            return false;
        WindowHost target = KeyboardTarget();
        if (target != this)
            return target._extensions!.OnPopupKey(keyEvent);
        if (_extensions is { } observers)
        {
            // Before anything can handle it.
            if (keyEvent.Kind == KeyEventKind.Down)
                observers.OnKeyDown(keyEvent);
            observers.Observers?.Key(keyEvent);
            if (_closed)
                return false;
        }

        if (Input.OnKey(keyEvent))
            return true;
        // A light-dismissed popup that leaves the keyboard to the window still goes on an Escape the window leaves.
        return keyEvent.Kind == KeyEventKind.Down && keyEvent.Key.Named == NamedKey.Escape && _extensions is { } ext && ext.DismissOnEscape();
    }

    /// <inheritdoc/>
    public void OnTextInput(ReadOnlySpan<char> text)
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnTextInput(text);
    }

    /// <inheritdoc/>
    public void OnCompositionStart()
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnCompositionStart();
    }

    /// <inheritdoc/>
    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength)
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnCompositionUpdate(text, selectionStart, selectionLength);
    }

    /// <inheritdoc/>
    public void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses)
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnCompositionUpdate(text, selectionStart, selectionLength, clauses);
    }

    /// <inheritdoc/>
    public void OnCompositionEnd()
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnCompositionEnd();
    }

    /// <inheritdoc/>
    public bool OnTextCommand(TextCommand command, bool extendSelection)
    {
        using HandlingScope handling = Handle();
        return !_closed && KeyboardTarget().Input.OnTextCommand(command, extendSelection);
    }

    /// <inheritdoc/>
    public string ReadText(int start, int length) => _closed ? "" : KeyboardTarget().Input.ReadText(start, length);

    /// <inheritdoc/>
    public void OnTextReplace(int start, int length, ReadOnlySpan<char> text)
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnTextReplace(start, length, text);
    }

    /// <inheritdoc/>
    public void OnTextSelect(int anchor, int caret)
    {
        using HandlingScope handling = Handle();
        if (!_closed)
            KeyboardTarget().Input.OnTextSelect(anchor, caret);
    }

    /// <inheritdoc/>
    public Rect ReadTextBounds(int start, int length) => _closed ? default : KeyboardTarget().Input.ReadTextBounds(start, length);

    /// <inheritdoc/>
    public int HitTestText(Point point) => _closed ? -1 : KeyboardTarget().Input.HitTestText(point);

    /// <summary>
    /// Has the platform window that delivered the key press being handled (this one, or the owner of this popup)
    /// interpret it now; see <see cref="IPlatformWindow.InterpretKey"/>.
    /// </summary>
    internal bool InterpretKey() => (t_handling ?? this)._window?.InterpretKey() ?? false;

    /// <inheritdoc/>
    public void OnScroll(in ScrollEvent scrollEvent)
    {
        _inputSinceFrame = true;
        using HandlingScope handling = Handle();
        if (_closed || _root is null)
            return;
        long previous = BeginInput(scrollEvent.Time);
        try
        {
            _extensions?.Observers?.Scroll(scrollEvent);
            if (!_closed)
                Input.OnScroll(scrollEvent);
        }
        finally
        {
            EndInput(previous);
        }
    }

    /// <inheritdoc/>
    public void OnPinch(in PinchEvent pinchEvent)
    {
        _inputSinceFrame = true;
        using HandlingScope handling = Handle();
        if (_closed || _root is null)
            return;
        long previous = BeginInput(pinchEvent.Time);
        try
        {
            _extensions?.Observers?.Pinch(pinchEvent);
            if (!_closed)
                PinchRouting.Installed?.OnTrackpadPinch(this, pinchEvent);
        }
        finally
        {
            EndInput(previous);
        }
    }

    /// <inheritdoc/>
    public void OnFocusChanged(bool focused)
    {
        using HandlingScope handling = Handle();
        if (!_closed)
        {
            if (focused)
                OnLocaleChanged();
            Input.OnFocusChanged(focused);
            _extensions?.OnFocusChanged(focused);
            _lifecycle?.Update();
        }
    }

    /// <inheritdoc/>
    public void OnCloseRequested()
    {
        using HandlingScope handling = Handle();
        if (!_closed)
        {
            if (_extensions is { } ext && ext.OnCloseRequested())
                return; // The system dismissed the popup.
            if (_description.Hiding is { } hiding)
                hiding.Hide(this);
            else if (_description.Closing is { } question)
                question.OnCloseRequested(this);
            else
                _window?.Close();
        }
    }

    /// <inheritdoc/>
    public void OnClosed()
    {
        if (_closed)
            return;
        _extensions?.OnClosing(); // A popup closes before its owner, and overlays before teardown.
        _closed = true;
        EndLifecycle();
        CloseSemantics();

        Node? root = _root;
        _root = null;
        _hovered = _captured = null;
        IsTouchDown = false;
        _capturedPointerId = 0;
        _capturedPointerType = 0;
        _tracker = null;
        _trackerNode = null;
        _pointerBar = null;
        _themeTransition?.Stop(_clock);
        Input.Detach();
        AppTheme.Changed -= OnAppearanceChanged;
        _appearance?.Detach(this);
        _appearance = null;
        root?.Unmount();
        _rootScope.Dispose();
        _layoutRoots.Clear();
        if (SceneRendering.IsSupported && _sceneState is { } sceneState)
        {
            sceneState.Atlas?.Dispose();
            sceneState.Images?.Dispose();
            sceneState.ExternalTextures?.Dispose();
            sceneState.ExternalTextures = null;
            sceneState.VideoTextures?.Dispose();
            sceneState.VideoTextures = null;
        }

        _paint?.ForgetImages();
        IPlatformWindow? window = _window;
        _window = null;
        window?.Dispose();
        if (_dispatcher is { } dispatcher)
        {
            _dispatcher = null;
            UIDispatcher.ReleaseForWindow(dispatcher);
        }

        if (_extensions is { } ext)
        {
            ext.OnClosed();
            _extensions = null;
        }

        Closed?.Invoke(this);
    }

    // ---- Pipeline ----

    private void Layout()
    {
        LayoutPass layout = _layout!;
        Node root = _root!;
        Edges insets = ContentInsets();
        var constraints = Constraints.Tight(new Size(
            Math.Max(0f, _size.Width - insets.Left - insets.Right),
            Math.Max(0f, _size.Height - insets.Top - insets.Bottom)));
        WindowExtensions? ext = _extensions;
        if (ext is null || !ext.LayoutPopup())
        {
            if (_rootNeedsLayout || root.NeedsLayout || root.LastConstraints != constraints)
            {
                _rootNeedsLayout = false;
                layout.Run(root, constraints);
                root.SetPosition(new Point(insets.Left, insets.Top));
            }
        }

        ext?.LayoutOverlays(layout, _size);

        // Relayout boundaries: their size is fixed by their constraints, so they are laid out again
        // in place. One that an earlier pass already reached is clean by now and is skipped.
        for (int i = 0; i < _layoutRoots.Count; i++)
        {
            Node node = _layoutRoots[i];
            if (node.NeedsLayout && node.Host == this)
                layout.Run(node, node.LastConstraints);
        }

        _layoutRoots.Clear();
    }

    /// <summary>
    /// What the root keeps clear of (<see cref="Window.EdgeToEdge"/>): the parts of the window outside the safe area
    /// (system bars, a display cutout, rounded corners) and an on-screen keyboard, which the content shrinks above so
    /// that what is being typed stays in view. The background still fills the whole window.
    /// </summary>
    private Edges ContentInsets()
    {
        if (_description.EdgeToEdge || _window is not { } window)
            return default;
        Edges safe = window.SafeAreaInsets;
        Edges keyboard = window.KeyboardInsets;
        return new Edges(
            Math.Max(safe.Left, keyboard.Left), Math.Max(safe.Top, keyboard.Top),
            Math.Max(safe.Right, keyboard.Right), Math.Max(safe.Bottom, keyboard.Bottom));
    }

    private void Paint()
    {
        _needsPaint = false;
        if (!SceneRendering.IsSupported || _sink is not null)
        {
            if (_rendererReset)
            {
                _rendererReset = false;
                _repaintAll = true;
            }

            bool sinkReuse = !_repaintAll;
            _repaintAll = false;
            _paintEnvironment.Reset(PaintTheme, ReducesTransparency);
            _paint!.SetReducesTransparency(ReducesTransparency);
            WindowExtensions? sinkExt = _extensions;
            sinkExt?.OnBeforePaint();
            _sinkTarget!.Paint(_root!, sinkExt?.ActiveLayers, _size, _scale, ClearColor(sinkExt), sinkReuse);
            RenderedFrames++;
            return;
        }

        SceneState state = _sceneState!;
        if (_rendererReset)
        {
            // Every texture lost its contents: what the atlases hold is written again, and nothing replays (the last
            // scene's sprites point at slots the atlases have just forgotten).
            _rendererReset = false;
            state.Atlas?.ResetContents();
            state.Images?.ResetContents();
            state.ExternalTextures?.ResetContents();
            state.VideoTextures?.ResetContents();
            _repaintAll = true;
            state.Damage.InvalidateAll();
        }

        bool reuse = !_repaintAll;
        _repaintAll = false;
        _paintEnvironment.Reset(PaintTheme, ReducesTransparency);
        _paint!.SetReducesTransparency(ReducesTransparency);
        WindowExtensions? ext = _extensions;
        ext?.OnBeforePaint();
        ScenePaintTarget target = state.Target;
        target.Surface = _window!.PixelSize;

        // A frame that changes a few nodes writes what they paint now over what they painted in the last scene, in place;
        // anything else builds a new scene, replaying what did not change.
        if (reuse && PatchesFrames && target.TryPatch(_root!, ext?.ActiveLayers, state.Scene, state.PatchScene, _scale, state.PatchDamage))
        {
            ext?.OnAfterPaint();
            Color clearColor = ClearColor(ext);
            state.Damage.ComputePatched(state.Scene, _window.PixelSize, clearColor, state.PatchDamage);
            _window.Renderer.Render(state.Scene, clearColor, new FrameDamage(state.Damage));
            PatchedFrames++;
            RenderedFrames++;
            return;
        }

        Scene scene = state.NextScene;
        scene.Clear();
        _paintEnvironment.Reset(PaintTheme, ReducesTransparency);
        target.Paint(_root!, ext?.ActiveLayers, scene, state.Scene, _scale, reuse);
        scene.Finish();
        ext?.OnAfterPaint(); // Before the frame is presented, so that the material moves with it.
        Present(state, scene, ClearColor(ext));
        state.NextScene = state.Scene;
        state.Scene = scene;
        RenderedFrames++;
    }

    /// <summary>
    /// Whether frames that change a few nodes patch the last scene in place (the default), or are always built in full: for
    /// tests of how a full frame replays and repaints.
    /// </summary>
    internal bool PatchesFrames { get; set; } = true;

    /// <summary>The number of frames made by patching the last scene in place, for tests.</summary>
    internal int PatchedFrames { get; private set; }

    /// <summary>
    /// Hands a finished frame to the renderer with what it changes (<see cref="FrameDamage"/>): some rectangles, the whole
    /// surface, or nothing, which a renderer that keeps what it drew does not draw or present.
    /// </summary>
    private void Present(SceneState state, Scene scene, Color clear)
    {
        state.Damage.Compute(scene, _window!.PixelSize, clear);
        _window.Renderer.Render(scene, clear, new FrameDamage(state.Damage));
    }

    /// <summary>What the window's frames change on its surface, for tests.</summary>
    internal DamageTracker Damage => SceneRendering.IsSupported && _sceneState is { } s ? s.Damage : throw new InvalidOperationException("The window has no damage tracker.");

    // ---- Theme ----

    /// <summary>The system's appearance or the application's theme settings may have changed.</summary>
    internal void OnAppearanceChanged()
    {
        if (!_closed)
        {
            OnLocaleChanged();
            UpdateTheme();
        }
    }

    private void UpdateTheme()
    {
        UpdateScrollBars();
        bool textChanged = UpdateTextSettings();
        bool motionBefore = _clock.ReducesMotion;
        bool transparencyBefore = ReducesTransparency;
        WindowExtensions? ext = _extensions;
        Theme? popupTheme = ext?.ResolvePopupTheme();
        Theme theme;
        if (popupTheme is not null)
        {
            theme = popupTheme;
        }
        else
        {
            SystemAppearance appearance = _appearance?.Appearance ?? default;
            _clock.ReducesMotion = AppTheme.ResolveReducesMotion(appearance);
            ReducesTransparency = AppTheme.ResolveReducesTransparency(appearance);
            theme = AppTheme.Resolve(appearance);
            SendAppearance(theme.IsDark);
        }

        bool motionChanged = _clock.ReducesMotion != motionBefore;
        bool transparencyChanged = ReducesTransparency != transparencyBefore;
        if (motionChanged && _clock.ReducesMotion && _themeTransition is { IsActive: true })
        {
            _themeTransition.Stop(_clock);
            InvalidatePaint();
        }
        else if (transparencyChanged)
        {
            InvalidatePaint();
        }

        if (ReferenceEquals(theme, _theme))
        {
            if (textChanged)
            {
                // The system's text scale or interface font: the same theme, but every text lays out again.
                _root?.InvalidateInheritedText();
                InvalidatePaint();
            }

            if (textChanged || motionChanged || transparencyChanged)
                ext?.OnPopupsThemeChanged();
            return;
        }
        Theme old = _theme;
        _theme = theme;

        Motion transition = AppTheme.Transition;
        bool animate = _root is not null && !_closed && transition.Duration > TimeSpan.Zero && !_clock.ReducesMotion &&
            old.Variant != ThemeVariant.HighContrast && theme.Variant != ThemeVariant.HighContrast;
        if (animate)
            (_themeTransition ??= new ThemeTransition(this)).Start(old, theme, transition, _clock);
        else
            _themeTransition?.Stop(_clock);

        // Colours are resolved when painting, so a repaint is all most changes need; text is laid out again
        // only if the type ramp or a length differs, or the system's text settings did.
        if (textChanged || !old.HasSameMetrics(theme))
            _root?.InvalidateInheritedText();
        InvalidatePaint();
        ext?.OnThemeChanged();
    }

    // ---- Interaction ----

    /// <summary>The pointer (a mouse or pen) is over the window, above <paramref name="hit"/>.</summary>
    private void HoverAt(Node? hit)
    {
        _pointerOver = true;
        UpdateHover(hit);
    }

    /// <summary>The pointer has left the window's content (or is a finger): nothing is hovered until it moves over it again.</summary>
    internal void EndHover()
    {
        _pointerOver = false;
        UpdateHover(null);
    }

    /// <summary>
    /// Content may have moved under the pointer: a layout ran or a container scrolled. The next frame, once laid out,
    /// hit-tests the pointer's place again (<see cref="RehoverAfterLayout"/>).
    /// </summary>
    internal void ContentMoved() => _contentMoved = true;

    /// <summary>Whether a layout ran or a container scrolled since the last frame was laid out; read it in <see cref="WindowExtension.OnAfterLayout"/>.</summary>
    internal bool HasContentMoved => _contentMoved;

    /// <summary>
    /// Hovers what is under a pointer that stayed where it was while content moved under it, as a move there would: a
    /// node scrolled away from the pointer is no longer hovered (its tooltip closes), and the one scrolled under it is.
    /// </summary>
    private void RehoverAfterLayout()
    {
        _contentMoved = false;
        if (!_pointerOver)
            return;
        Node? hit = HitTest(PointerPosition);
        if (hit == _hovered)
            return;
        UpdateHover(hit);
        Input.UpdateCursor(PointerTarget);
    }

    private void UpdateHover(Node? hit)
    {
        Node? old = _hovered;
        if (old == hit)
            return;
        _hovered = hit;

        // A handler may take nodes out, which moves what is hovered: the rest of the walk is then no longer true.
        for (Node? node = old; node is not null; node = node.Parent)
        {
            if (node.InteractionState is { IsHovered: true } interaction && !node.IsAncestorOrSelf(hit))
                interaction.SetHovered(node, false);
        }

        for (Node? node = hit; node is not null && _hovered == hit; node = node.Parent)
            node.InteractionState?.SetHovered(node, true);
    }

    /// <summary>
    /// The pointer moved: every scrolling container under it shows its scroll indicators, and the scroll bar under it,
    /// if any, knows the pointer rests on it (Windows 11's auto-hiding scroll bars).
    /// </summary>
    internal void UpdateScrollIndicators(Node? hit)
    {
        ScrollBar? bar = null;
        for (Node? node = hit; node is not null; node = node.Parent)
        {
            if (node is ScrollBar b)
                bar ??= b;
            else if (node is Scroller source && node.IsEffectivelyEnabled)
                source.ShowScrollIndicators();
        }

        if (bar != _pointerBar)
        {
            _pointerBar?.SetPointerOver(false);
            _pointerBar = bar;
            bar?.SetPointerOver(true);
        }

        bar?.UpdatePointerPosition(PointerPosition);
    }

    /// <summary>Marks the captured node's ancestors pressed while <paramref name="hit"/> is inside them.</summary>
    private void UpdatePressed(Node? hit)
    {
        for (Node? node = _captured; node is not null; node = node.Parent)
        {
            if (node.InteractionState is not { } interaction)
                continue;
            bool pressed = hit is not null && node.IsAncestorOrSelf(hit);
            if (pressed == interaction.IsPressed)
                continue;
            interaction.IsPressed = pressed;
            interaction.OnStateChanged(node, interaction.Pressed);
        }
    }

    /// <summary>The node whose click a release over <paramref name="hit"/> delivers, if any.</summary>
    private static Node? FindClick(Node captured, Node? hit)
    {
        if (hit is null)
            return null;
        for (Node? node = captured; node is not null; node = node.Parent)
        {
            if (node.InteractionState?.Click is not null && node.IsAncestorOrSelf(hit))
                return node.IsEffectivelyEnabled ? node : null;
        }

        return null;
    }

    /// <summary>
    /// Called before a mounted subtree is removed, so that hover and capture never point into a
    /// detached subtree. Both move to the nearest ancestor that stays.
    /// </summary>
    internal void OnSubtreeRemoving(Node subtree, Node parent)
    {
        if (_touchFocusTarget is { } touchTarget && subtree.IsAncestorOrSelf(touchTarget))
            _touchFocusTarget = parent;
        Input.OnSubtreeRemoving(subtree, parent);

        if (subtree.IsAncestorOrSelf(_hovered))
        {
            Node? hovered = _hovered;
            _hovered = parent;
            for (Node? node = hovered; node is not null && node != parent; node = node.Parent)
                node.InteractionState?.SetHovered(node, false);
        }

        if (subtree.IsAncestorOrSelf(_captured))
        {
            for (Node? node = _captured; node is not null && node != parent; node = node.Parent)
            {
                if (node.InteractionState is { } interaction)
                    interaction.IsPressed = false;
            }

            _captured = parent;
        }

        if (_trackerNode is { } tracking && subtree.IsAncestorOrSelf(tracking))
            CancelTracker();
        if (_pointerBar is { } bar && subtree.IsAncestorOrSelf(bar))
            _pointerBar = null;
    }

    /// <summary>Ends the current press as if the platform had cancelled it: nothing is clicked when it is released.</summary>
    public void CancelPress()
    {
        _touchFocusPending = false;
        _touchFocusTarget = null;
        if (_captured is null && _tracker is null)
            return;
        UpdatePressed(null);
        _captured = null;
        _capturedPointerId = 0;
        _capturedPointerType = 0;
        _pressModifiers = KeyModifiers.None;
        _pressClickCount = 0;
        CancelTracker();
    }

    /// <summary>Where the pointer last moved or pressed in the window, in logical pixels of its content (a tooltip opens there).</summary>
    internal Point PointerPosition { get; private set; }

    private void CancelTracker()
    {
        IPointerTracker? tracker = _tracker;
        _tracker = null;
        _trackerNode = null;
        tracker?.PointerCancelled();
    }

    /// <summary>
    /// Drives a smooth colour/stroke/elevation blend between themes across frames without replacing
    /// <see cref="Theme"/> or rebuilding/laying out the tree.
    /// </summary>
    private sealed class ThemeTransition(WindowHost host) : ISlottedAnimator
    {
        private Track _track;
        private int _slot = -1;
        private bool _active;
        private Theme? _from;
        private Theme? _to;
        private Theme? _current;
        private float _progress;
        private Theme? _blendA;
        private Theme? _blendB;
        private bool _useBlendB;
        private Theme? _snapA;
        private Theme? _snapB;
        private bool _useSnapB;
        private Color _fromBlurTint;
        private Color _toBlurTint;

        public bool IsActive => _active;

        public Theme Current => _current ?? host._theme;

        int ISlottedAnimator.ClockSlot
        {
            get => _slot;
            set => _slot = value;
        }

        public bool TryGetBlurTint(out Color tint)
        {
            if (!_active)
            {
                tint = default;
                return false;
            }

            tint = Theme.LerpColor(_fromBlurTint, _toBlurTint, _progress);
            return true;
        }

        public void Start(Theme oldTheme, Theme newTheme, Motion motion, AnimationClock clock)
        {
            Theme from;
            if (_active && _current is { } activeCurrent)
            {
                Theme snap = _useSnapB
                    ? (_snapB ??= Theme.CreateBlendBuffer(activeCurrent))
                    : (_snapA ??= Theme.CreateBlendBuffer(activeCurrent));
                _useSnapB = !_useSnapB;
                snap.CopyFrom(activeCurrent);
                from = snap;
                _fromBlurTint = Theme.LerpColor(_fromBlurTint, _toBlurTint, _progress);
            }
            else
            {
                from = oldTheme;
                _fromBlurTint = BlurTintColor(oldTheme.IsDark);
            }

            _from = from;
            _to = newTheme;
            _toBlurTint = BlurTintColor(newTheme.IsDark);
            _progress = 0;
            _active = true;
            _track.StartTween(Vector4.Zero, Vector4.UnitX, motion);
            WriteBlend(0);
            clock.Add(this);
        }

        public void Stop(AnimationClock clock)
        {
            if (!_active && _slot < 0)
                return;
            _active = false;
            _progress = 1;
            _track.Stop();
            clock.Remove(this);
            _from = null;
            _to = null;
            _current = null;
        }

        bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
        {
            if (!_active || _from is null || _to is null)
                return false;

            if (_track.Advance(now, reduceMotion))
            {
                _progress = Math.Clamp(_track.Value.X, 0f, 1f);
                WriteBlend(_progress);
                host.InvalidatePaint();
                return true;
            }

            _active = false;
            _progress = 1;
            _current = _to;
            _from = null;
            _to = null;
            host.InvalidatePaint();
            return false;
        }

        private void WriteBlend(float t)
        {
            Theme buffer = _useBlendB
                ? (_blendB ??= Theme.CreateBlendBuffer(_to!))
                : (_blendA ??= Theme.CreateBlendBuffer(_to!));
            _useBlendB = !_useBlendB;
            buffer.UpdateBlend(_from!, _to!, t);
            _current = buffer;
        }

        private static Color BlurTintColor(bool isDark)
        {
            MaterialTint tint = FluentAcrylic.Tint(isDark);
            return tint.TintColor.WithAlpha(tint.LuminosityOpacity);
        }
    }
}
