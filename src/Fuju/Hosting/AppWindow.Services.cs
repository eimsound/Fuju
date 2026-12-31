using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju;

public sealed partial class AppWindow
{
    private Backdrop _backdrop;
    private Theme? _theme;
    private byte _direction; // A LayoutDirection; see _state.
    private bool _hasDirection;
    private Insets _titleBarInsets;
    private Insets _safeAreaInsets;
    private Insets _keyboardInsets;
    private bool _systemDrawsButtons = true;
    private Point _windowButtonsOffset;

    /// <summary>
    /// The window whose code is running now: the window of the current component's scope (its <c>Build</c>, its bindings
    /// and effects, an <c>await</c> continuation in it), else the window whose event is being handled. Every handler the
    /// framework invokes (a click, a key, a shortcut, a menu item, an accessibility action, a context request, a scroll)
    /// runs with one. In a popup's content it is the window that opened the popup. An <c>await</c>
    /// continuation keeps the original window after unmount, until that window closes. Use
    /// <see cref="TryGetCurrent"/> when the window may have closed.
    /// </summary>
    /// <exception cref="InvalidOperationException">No window's code is running: code outside every window, a thread pool thread, or an application that has not opened a window yet.</exception>
    public static AppWindow Current => WindowHost.Ambient?.AppWindow ??
        throw new InvalidOperationException(
            "No window's code is running. AppWindow.Current is read in code the framework runs for a window: a component's Build, a binding, an event handler, or an await continuation in one of them. Elsewhere use AppWindow.Of(node).");

    /// <summary>
    /// Gives the window whose code is running now, as <see cref="Current"/> does, and says whether there is one: code
    /// that also runs outside every window asks here instead of catching <see cref="Current"/>'s exception.
    /// </summary>
    /// <param name="window">The window whose code is running, or <see langword="null"/> when none is.</param>
    /// <returns>Whether a window's code is running.</returns>
    public static bool TryGetCurrent([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out AppWindow? window)
    {
        window = WindowHost.Ambient?.AppWindow;
        return window is not null;
    }

    /// <summary>The window a node is in (for a node in a popup, the window that opened the popup).</summary>
    /// <exception cref="InvalidOperationException">The node is in no window: it is not mounted yet (a node created in <c>Build</c> is mounted after <c>Build</c> returns; use <see cref="Current"/> there) or it has been removed.</exception>
    public static AppWindow Of(Node node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.Host?.AppWindow ?? throw new InvalidOperationException(
            "The node is in no window: it is not mounted yet (nodes created in Build are mounted after Build returns; use AppWindow.Current there) or it has been removed.");
    }

    /// <summary>The window a scope belongs to: the window of the component, <c>Show</c> branch or <c>For</c> item that owns it.</summary>
    /// <exception cref="InvalidOperationException">The scope belongs to no window, or has been disposed.</exception>
    public static AppWindow Of(Scope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return scope.Host?.AppWindow ?? throw new InvalidOperationException(
            scope.IsDisposed ? "The scope has been disposed." : "The scope belongs to no window.");
    }

    /// <summary>The window's host while it is open.</summary>
    internal WindowHost OpenHost => _host is { IsClosed: false } host ? host : throw new InvalidOperationException("The window is not open.");

    /// <summary>
    /// Closes the window as its close button would: asks <see cref="Window.CanClose"/> or <see cref="Window.CanCloseAsync"/>
    /// first, and closes it if the answer is yes. The window's tree is torn down once the platform reports it closed.
    /// </summary>
    /// <returns>Whether the window closed (or was closed already); <see langword="false"/> if it refused.</returns>
    /// <remarks>To close the last window is to quit when the main window is the last one; <see cref="App.Quit"/> asks every window.</remarks>
    public Task<bool> Close() => _host is { } host ? host.RequestClose() : WindowHost.Yes;

    /// <summary>The system clipboard, or <see langword="null"/> where the platform has none or the window is not open.</summary>
    /// <remarks>Reading it is asynchronous on every system (the web may ask the user): <c>await window.Clipboard!.SetTextAsync(text)</c>.</remarks>
    public IClipboard? Clipboard => _host is { IsClosed: false } host ? host.Clipboard : null;

    /// <summary>
    /// Announces a message to assistive technologies (a screen reader reads it) without moving focus: "Saved",
    /// "3 results". Does nothing while no assistive technology is attached or the window is not open.
    /// </summary>
    /// <param name="message">What to say.</param>
    /// <param name="urgency">Whether to wait until the user is idle (<see cref="LiveRegion.Polite"/>) or interrupt (<see cref="LiveRegion.Assertive"/>).</param>
    public void Announce(string message, LiveRegion urgency = LiveRegion.Polite)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (_host is { IsClosed: false } host)
            host.Announce(message, urgency);
    }

    /// <summary>
    /// How long a message that goes away by itself (a snack bar, a toast, a status that clears) should stay: the
    /// user's accessibility timeout where the system has one and it is longer than <paramref name="original"/> (on
    /// Android, by what the message shows; on Windows, "Dismiss notifications after"), else
    /// <paramref name="original"/>, as on the other systems and in a window that is not open.
    /// </summary>
    /// <param name="original">How long the application would show it.</param>
    /// <param name="content">What it shows: a message with controls may be given longer than one of text.</param>
    public TimeSpan RecommendedTimeout(TimeSpan original, TimeoutContent content) =>
        _host is { IsClosed: false } host ? host.Platform.RecommendedTimeout(original, content) : original;

    /// <summary>The window's semantic tree as assistive technologies see it; see <see cref="WindowHost.ReadAccessibility"/>.</summary>
    public AccessibleElement? ReadAccessibility() => _host is { IsClosed: false } host ? host.ReadAccessibility() : null;

    /// <summary>The node that has focus in the window, if any. Not tracked.</summary>
    public Node? FocusedNode => _host?.FocusedNode;

    /// <summary>Whether the window has keyboard focus: it is the window that receives key presses. Not tracked.</summary>
    public bool IsFocused => _host is { IsClosed: false } host && host.IsFocused;

    /// <summary>Moves focus to the next (or previous) focusable node in traversal order, as <c>Tab</c> does.</summary>
    /// <returns>Whether any node could take focus.</returns>
    public bool MoveFocus(bool backward = false) => _host is { IsClosed: false } host && host.MoveFocus(backward);

    /// <summary>
    /// The layout direction of the whole window: what its root inherits; tracked. Starts as <see cref="Window.Direction"/>;
    /// setting it lays the window out again, mirrored.
    /// </summary>
    public LayoutDirection Direction
    {
        get => (LayoutDirection)Get(ref _direction);
        set
        {
            _hasDirection = true;
            if (_host is { IsClosed: false } host)
                host.Direction = value; // Comes back through OnDirectionChanged.
            else
                Set(ref _direction, (byte)value);
        }
    }

    /// <summary>
    /// The window's theme now: the application's theme (<see cref="AppTheme"/>) for the system's appearance; tracked, so a
    /// binding that reads it follows light, dark and high contrast. A subtree under <c>.Theme(...)</c> uses another.
    /// </summary>
    /// <example><c>.Height(() =&gt; AppWindow.Current.Theme.Get(MyTokens.RowHeight))</c></example>
    public Theme Theme => Get(ref _theme) ?? Theme.Light;

    /// <summary>
    /// What shows behind the content (see <see cref="Fuju.Backdrop"/>); tracked. Starts as
    /// <see cref="Window.Backdrop"/>; setting it changes the material while the window is open.
    /// </summary>
    public Backdrop Backdrop
    {
        get => Get(ref _backdrop);
        set
        {
            if (!Set(ref _backdrop, value))
                return;
            if (_host is { IsClosed: false } host)
                host.SetBackdrop(value);
            else
                _earlyBackdrop = new EarlyBackdrop(value); // What the window opens with.
        }
    }

    private OptionsPart? _earlyBackdrop;
    private OptionsPart? _earlyButtonsOffset;
    private OptionsPart? _early;

    /// <summary>A placement or the title was written: it is what the window opens with, the next time it opens.</summary>
    private void MarkEarly() => _early ??= new EarlyOptions(this);

    /// <summary>The placement and title written before the window opened; see <see cref="OptionsPart"/>.</summary>
    private sealed class EarlyOptions(AppWindow control) : OptionsPart
    {
        public override WindowOptions Apply(WindowOptions options) => options with
        {
            State = control._hasState ? (WindowState)control._state : options.State,
            AlwaysOnTop = control._hasAlwaysOnTop ? control._alwaysOnTop : options.AlwaysOnTop,
            Size = control._hasSize ? control._size : options.Size,
            Position = control._hasPosition ? control._position : options.Position,
            MinSize = control._hasLimits ? control._minSize : options.MinSize,
            MaxSize = control._hasLimits ? control._maxSize : options.MaxSize,
            Title = control._hasTitle ? control._title : options.Title,
        };
    }

    /// <summary>
    /// A part of the options set before the window opened, applied when it opens; abstract, so that a window whose
    /// backdrop is not set this way keeps none of the code that asks the platform for one.
    /// </summary>
    private abstract class OptionsPart
    {
        public abstract WindowOptions Apply(WindowOptions options);
    }

    private sealed class EarlyBackdrop(Backdrop backdrop) : OptionsPart
    {
        public override WindowOptions Apply(WindowOptions options) => options with { Backdrop = backdrop };
    }

    private sealed class EarlyButtonsOffset(Point offset) : OptionsPart
    {
        public override WindowOptions Apply(WindowOptions options) => options with { WindowButtonsOffset = offset };
    }

    /// <summary>
    /// With a custom title bar, how far the system's own window buttons are moved from where the system puts them, in
    /// logical pixels: <see cref="Point.X"/> inward from the edge they sit at, <see cref="Point.Y"/> downward; tracked.
    /// Starts as <see cref="Window.WindowButtonsOffset"/>; setting it moves them while the window is open, and
    /// <see cref="TitleBarInsets"/> follows. On macOS it moves the traffic lights; elsewhere it does nothing.
    /// </summary>
    public Point WindowButtonsOffset
    {
        get => Get(ref _windowButtonsOffset);
        set
        {
            if (!Set(ref _windowButtonsOffset, value))
                return;
            if (_host is { IsClosed: false } host)
            {
                host.PlatformWindow?.SetWindowButtonsOffset(value);
                UpdateTitleBar();
            }
            else
            {
                _earlyButtonsOffset = new EarlyButtonsOffset(value); // What the window opens with.
            }
        }
    }

    /// <summary>Who draws the title bar: <see cref="Window.TitleBar"/>, fixed when the window opens.</summary>
    public TitleBarStyle TitleBar => _host?.TitleBarStyle ?? TitleBarStyle.System;

    /// <summary>
    /// With a custom title bar, how much of the title bar's start and end the system's own window buttons cover, which
    /// the application's title bar keeps clear of (macOS's traffic lights: start in left-to-right layout, end when
    /// mirrored); tracked, as it changes with full screen and the direction. Only <see cref="Insets.Start"/> and
    /// <see cref="Insets.End"/> are used. Zero where the application draws every button or the system draws the title bar.
    /// </summary>
    public Insets TitleBarInsets => Get(ref _titleBarInsets);

    /// <summary>
    /// The area along each edge of the window obscured by system bars, display cutouts or rounded corners, in logical
    /// pixels, resolved for the window's <see cref="Direction"/>; tracked.
    /// </summary>
    public Insets SafeAreaInsets => Get(ref _safeAreaInsets);

    /// <summary>
    /// The area along each edge of the window currently covered by an on-screen keyboard, in logical pixels, resolved
    /// for the window's <see cref="Direction"/>; tracked.
    /// </summary>
    public Insets KeyboardInsets => Get(ref _keyboardInsets);

    /// <summary>
    /// Whether the system draws the window's buttons (close, minimise, maximise): always with the system's title bar, and
    /// with a custom one where the system keeps its own (macOS). Where it is <see langword="false"/>, a custom title bar
    /// draws them itself with <c>.WindowButton(...)</c>. <see langword="true"/> also where windows have no such buttons
    /// (Android, iOS), so that a custom title bar draws none there. Tracked.
    /// </summary>
    public bool SystemDrawsWindowButtons => Get(ref _systemDrawsButtons);

    /// <summary>
    /// Whether an assistive technology (a screen reader, voice control, switch access) reads the window; tracked. For what
    /// the accessibility tree cannot do by itself: leaving controls on screen that otherwise hide after a while, or
    /// offering a list beside a canvas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It becomes <see langword="true"/> when one first asks the window for its elements, so shortly after the window opens
    /// or the screen reader starts, and says that something reads the window, not what: other programs that use the
    /// system's accessibility interface (test tools, password managers) count too. It goes back to <see langword="false"/>
    /// when the window closes, and where the system says that they have gone (Linux does, macOS and Windows never do).
    /// </para>
    /// <para>
    /// Always <see langword="false"/> in a browser, which does not tell a page, and in an application that keeps no
    /// accessibility (<c>FujuAccessibility</c> is <c>false</c>). So never hide from everyone else what a user of a screen
    /// reader needs, and do not make the interface poorer while this is <see langword="true"/>.
    /// </para>
    /// </remarks>
    public bool HasAssistiveTechnology => Get(ref _assistiveTechnology);

    private bool _assistiveTechnology;

    /// <summary>The window's theme changed (or it opened).</summary>
    private void OnThemeChanged()
    {
        if (_host is { } host)
            Set(ref _theme, host.Theme);
    }

    private void OnDirectionChanged()
    {
        if (_host is { } host)
        {
            Set(ref _direction, (byte)host.Direction);
            UpdateTitleBar();
            UpdateSafeArea();
        }
    }

    private void OnSafeAreaChanged() => UpdateSafeArea();

    private static Insets ResolveInsets(Edges edges, bool rightToLeft) => rightToLeft
        ? new Insets(edges.Right, edges.Top, edges.Left, edges.Bottom)
        : new Insets(edges.Left, edges.Top, edges.Right, edges.Bottom);

    private void UpdateSafeArea(IPlatformWindow? opening = null)
    {
        if (_host is not { } host || (host.PlatformWindow ?? opening) is not { } window)
            return;
        bool rtl = host.Direction == LayoutDirection.RightToLeft;
        Set(ref _safeAreaInsets, ResolveInsets(window.SafeAreaInsets, rtl));
        Set(ref _keyboardInsets, ResolveInsets(window.KeyboardInsets, rtl));
    }

    /// <summary>
    /// Reads what the system's window buttons cover now. <paramref name="opening"/> is the platform window while the
    /// control is attached to a window being opened, before its host holds it.
    /// </summary>
    private void UpdateTitleBar(IPlatformWindow? opening = null)
    {
        if (_host is not { } host || (host.PlatformWindow ?? opening) is not { } window)
            return;
        bool custom = host.TitleBarStyle == TitleBarStyle.Custom;
        Rect controls = custom ? window.SystemTitleBarControls : default;
        Insets insets = default;
        if (!controls.IsEmpty)
        {
            float width = window.Size.Width;
            bool atLeft = controls.X + controls.Width / 2 < width / 2;
            float left = atLeft ? controls.Right : 0;
            float right = atLeft ? 0 : width - controls.X;
            insets = host.Direction == LayoutDirection.RightToLeft ? new Insets(right, 0, left, 0) : new Insets(left, 0, right, 0);
        }

        Set(ref _titleBarInsets, insets);
        Set(ref _systemDrawsButtons, !custom || !controls.IsEmpty || !host.Platform.HasWindowButtons);
    }

    /// <summary>
    /// The native graphics device backing this window while it is open, or <see langword="default"/> when unavailable.
    /// </summary>
    public NativeGraphicsDevice GraphicsDevice => _host is { IsClosed: false } host ? host.GraphicsDevice : default;

    /// <summary>
    /// The operating system's native handle for this window (<c>HWND</c> on Windows, <c>NSWindow</c> on macOS, the
    /// <c>wl_surface</c> under Wayland and the window's XID under X11),
    /// or <c>0</c> when unavailable or closed.
    /// </summary>
    public nint NativeHandle => _host is { IsClosed: false } host ? host.NativeHandle : 0;

    /// <summary>
    /// The window system's objects behind this window while it is open: a <see cref="Win32NativeWindow"/>,
    /// <see cref="AppKitNativeWindow"/>, <see cref="X11NativeWindow"/> or <see cref="WaylandNativeWindow"/>, for calling
    /// the system's own interfaces. <see langword="null"/> where the platform offers none (iOS, Android, the web, a test
    /// platform) and while the window is not open.
    /// </summary>
    public NativeWindow? Native => _host is { IsClosed: false } host ? host.PlatformWindow?.Native : null;

    /// <summary>
    /// Queues an action to run on the UI thread. May be called from any thread. For native code that reports on threads
    /// of its own (an engine's event loop, a decoder), the action runs outside any component's scope.
    /// It can run for as long as the application runs, including after this window has closed.
    /// </summary>
    /// <remarks>Actions run in the order they were posted, and never inline, even when posted from the UI thread.</remarks>
    /// <param name="action">The work. An exception it throws ends the event loop, as one from an event handler does.</param>
    /// <exception cref="InvalidOperationException">The window was never opened.</exception>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        WindowHost host = _host ?? throw new InvalidOperationException("The window is not open.");
        host.Platform.Post(action);
    }

    /// <summary>Reports whether this window's renderer can import external GPU surfaces of the given kind.</summary>
    /// <param name="kind">The native shared-handle kind to check.</param>
    public bool SupportsExternalTexture(ExternalTextureKind kind) =>
        _host is { IsClosed: false } host && host.SupportsExternalTexture(kind);

    /// <summary>
    /// The DRM format modifiers with which this window's renderer imports a <see cref="ExternalTextureKind.DmaBuf"/> of a
    /// format, for a component to offer its producer (PipeWire's format negotiation, say): on Linux, where the renderer is
    /// on Vulkan and the driver imports DMA-BUFs. Empty when it imports none.
    /// </summary>
    /// <param name="pixelFormat">The surface's format.</param>
    public ulong[] GetDmaBufModifiers(ExternalTexturePixelFormat pixelFormat) =>
        _host is { IsClosed: false } host ? host.GetDmaBufModifiers(pixelFormat) : [];

    /// <summary>Imports a native GPU surface into this window's renderer for zero-copy drawing.</summary>
    /// <param name="descriptor">Descriptor of the external surface handle and format.</param>
    /// <returns>An <see cref="ExternalTexture"/> that can be updated in place and drawn in a canvas.</returns>
    public ExternalTexture CreateExternalTexture(in ExternalTextureDescriptor descriptor) =>
        OpenHost.CreateExternalTexture(in descriptor);

    /// <summary>Whether this window's renderer draws <see cref="VideoTexture"/>s (on Linux and Android, wgpu's).</summary>
    public bool SupportsVideoTexture => _host is { IsClosed: false } host && host.SupportsVideoTexture;

    /// <summary>
    /// Whether this window's <see cref="VideoTexture"/>s also take Android hardware buffers
    /// (<see cref="VideoTexture.Update(nint, PixelRect, VideoColorimetry)"/>): on Android, where the renderer is on Vulkan.
    /// </summary>
    public bool SupportsVideoHardwareBuffers => _host is { IsClosed: false } host && host.SupportsVideoHardwareBuffers;

    /// <summary>Creates a texture for video frames written as NV12 or YUY2 samples and turned into RGB on the GPU.</summary>
    /// <param name="width">The width of the frames, in pixels.</param>
    /// <param name="height">The height of the frames, in pixels.</param>
    /// <param name="format">How the frames' samples are laid out.</param>
    /// <returns>A <see cref="VideoTexture"/> to write frames into and draw in a canvas.</returns>
    /// <exception cref="NotSupportedException"><see cref="SupportsVideoTexture"/> is not set.</exception>
    public VideoTexture CreateVideoTexture(int width, int height, VideoPixelFormat format = VideoPixelFormat.Nv12)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (format is not (VideoPixelFormat.Nv12 or VideoPixelFormat.Yuy2))
            throw new ArgumentOutOfRangeException(nameof(format));
        return OpenHost.CreateVideoTexture(width, height, format);
    }

    /// <summary>
    /// Registers a frame-tick callback driven by the window's VSync animation loop.
    /// </summary>
    /// <param name="callback">
    /// Invoked once per frame with monotonic clock ticks (<see cref="TimeSpan.Ticks"/> scale). Return
    /// <see langword="true"/> to stay subscribed for subsequent frames or <see langword="false"/> to stop.
    /// </param>
    /// <returns>A handle that unregisters the callback when disposed.</returns>
    public IDisposable OnFrameTick(Func<long, bool> callback) => OpenHost.OnFrameTick(callback);

    /// <summary>
    /// Registers a frame-tick callback for content that changes at a rate of its own (a video): while it is all that
    /// moves, the window asks the display for that many frames a second and no more, and a display that adapts its
    /// refresh rate slows down to match (see <see cref="Platform.IPlatformWindow.SetFrameRateHint"/>). While anything else
    /// moves too, the rate is what that needs, if more.
    /// </summary>
    /// <param name="callback">As for <see cref="OnFrameTick(Func{long, bool})"/>.</param>
    /// <param name="framesPerSecond">The frames a second the content changes at: a video's frame rate.</param>
    /// <returns>A handle that unregisters the callback when disposed.</returns>
    public IDisposable OnFrameTick(Func<long, bool> callback, float framesPerSecond) => OpenHost.OnFrameTick(callback, framesPerSecond);
}
