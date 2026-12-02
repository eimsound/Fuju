using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Fuju.Platform;
using Fuju.Theming;
using Fuju.Typography;
using Fuju.Web.Graphics.WebGpu;
using Fuju.Web.Interop;

namespace Fuju.Web;

/// <summary>
/// The <see cref="IPlatform"/> of the browser: a Fuju application running as WebAssembly in a page, drawing into
/// canvases with WebGPU or, where the page has none, WebGL 2.
/// </summary>
/// <remarks>
/// <para>
/// <b>Windows.</b> The first window is the page's application area: a canvas that fills the host element
/// (<c>id="fuju"</c>, else an element with a <c>data-fuju</c> attribute, else the body) whatever size was asked
/// for, and whose title is the document's. Every further window is an element of the requested size centred
/// over the page, above the windows before it, with the title as its accessible name. A page offers no system
/// close button: <see cref="IWindowEvents.OnCloseRequested"/> is never called, and closing the tab ends the page
/// without callbacks. <see cref="IPlatformWindow.Close"/> removes the window's elements.
/// </para>
/// <para>
/// <b>The event loop</b> is the browser's. Nothing blocks: <see cref="RunAsync(App)"/> returns a task that
/// completes when the application ends, which is what the browser's <c>Main</c> returns (the generated entry
/// point). <see cref="Quit"/> ends it: frames, input and posted actions stop, the remaining windows are closed, the
/// page is told (<c>fuju:exit</c>), and the task completes. The page stays loaded.
/// </para>
/// <para>
/// <b>Threads.</b> The browser runtime of .NET 11 is single-threaded: the UI thread is the page's main thread,
/// and the thread pool, timers and every continuation run on it too. "Any thread" for <see cref="Post"/>
/// therefore means any context on that thread (a thread-pool callback, a timer, a runtime callback such as a
/// Hot Reload update); <see cref="Post"/> is still never inline and runs actions in order, each pass as one new
/// browser task.
/// </para>
/// <para>
/// <b>Frames.</b> <see cref="IPlatformWindow.RequestFrame"/> asks for one <c>requestAnimationFrame</c> callback;
/// when no window has asked, no callback is pending and nothing runs. Sizes come from a <c>ResizeObserver</c>
/// with <c>devicePixelContentBoxSize</c>, exact in device pixels where the browser reports it; a resize that
/// arrives with a frame pending draws that frame at once, so a canvas is never shown cleared.
/// </para>
/// <para>
/// <b>Errors.</b> An exception thrown by the application inside a platform callback (window events, posted
/// actions) never reaches JavaScript: the first one stops the platform, is reported to the page
/// (<c>fuju:error</c>) and faults the task of <see cref="RunAsync(App)"/>, keeping its stack trace.
/// </para>
/// <para>
/// <b>Device and context loss.</b> When the browser loses and restores the GPU or WebGL context, the renderers
/// recreate their objects and empty textures under their existing <see cref="Fuju.Graphics.TextureId"/>s, and each
/// window notifies the core through <see cref="IWindowEvents.OnRendererReset"/> before requesting a frame so atlases
/// are uploaded again.
/// </para>
/// </remarks>
public sealed class WebPlatform : IPlatform, IPlatformUriLauncher, IDisposable
{
    private const int InitialScratchChars = 256;

    private static readonly Task<bool> s_uriOpened = Task.FromResult(true);
    private static readonly Task<bool> s_uriRefused = Task.FromResult(false);

    private static WebPlatform? s_current;

    private readonly ITextSystem? _textSystem;
    private readonly WebBackend _preferredBackend;
    private readonly Dictionary<int, WebWindow> _windows = [];
    private readonly Lock _postLock = new();
    private readonly Queue<Action> _posted = new();
    private readonly TaskCompletionSource<int> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WebClipboard? _clipboard;
    private Browser.PageFlags _page;
    private unsafe char* _scratch;
    private int _scratchChars;
    private bool _drainPending;
    private bool _started;
    private bool _stopped;
    private bool _disposed;
    private int _nextWindowId;
    private int _nextCanvasId;
    private Action? _deferredReady;
    private Action? _appearanceChanged;
    private ExceptionDispatchInfo? _error;

    /// <summary>Creates the platform. Call <see cref="StartAsync"/> before creating windows.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, which stays the caller's to dispose. Without one,
    /// <see cref="TextSystem"/> throws <see cref="NotSupportedException"/>.
    /// </param>
    /// <param name="backend">
    /// Which graphics API to use. The page's <c>fuju-backend</c> query parameter (<c>webgpu</c>, <c>webgl</c>) and
    /// then the host element's <c>data-fuju-backend</c> attribute take precedence, so that a page can be tested
    /// with either API.
    /// </param>
    public WebPlatform(ITextSystem? textSystem = null, WebBackend backend = WebBackend.Automatic)
    {
        if (s_current is not null && !s_current._disposed)
            throw new InvalidOperationException("A page has one WebPlatform; dispose the current one first.");
        _textSystem = textSystem;
        _preferredBackend = backend;
        s_current = this;
    }

    /// <summary>
    /// Runs an application in the page: starts the platform, opens the application's main window and returns a
    /// task that completes with zero when the application ends (its last window closed, or
    /// <see cref="Quit"/>). The generated entry point of a browser application returns this task from <c>Main</c>.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The exit code: zero. Faulted with the first exception a callback threw.</returns>
    public static Task<int> RunAsync(App app) => RunAsync(app, null);

    /// <summary>Runs an application in the page with a text system; see <see cref="RunAsync(App)"/>.</summary>
    /// <param name="app">The application.</param>
    /// <param name="textSystem">The text system, which stays the caller's to dispose.</param>
    /// <returns>The exit code: zero. Faulted with the first exception a callback threw.</returns>
    public static async Task<int> RunAsync(App app, ITextSystem? textSystem)
    {
        ArgumentNullException.ThrowIfNull(app);
        var platform = new WebPlatform(textSystem);
        try
        {
            await platform.StartAsync().ConfigureAwait(false);

            // App.Run cannot keep its stack frame while the browser's event loop runs, so with the current core
            // Run records onReady and returns at once, App.Run ends its session, and the window opens afterwards
            // on the platform's own loop. The core needs App.RunAsync to keep the session (dispatcher, error
            // handler, Hot Reload hooks) for the life of the application; see the assembly's documentation.
            App.Run(app, platform);
            platform.RunDeferredReady();
            return await platform.WhenEnded.ConfigureAwait(false);
        }
        catch (Exception e)
        {
            if (platform._error is null)
                platform.ReportFailure(e);
            throw;
        }
        finally
        {
            platform.Dispose();
        }
    }

    /// <summary>The active graphics API; <see cref="WebBackend.Automatic"/> until <see cref="StartAsync"/> has completed.</summary>
    public WebBackend Backend { get; private set; }

    /// <summary>Why the backend was chosen: empty for WebGPU, otherwise why WebGPU was not used.</summary>
    public string BackendReason { get; private set; } = "";

    /// <summary>Whether the page is a secure context (HTTPS or localhost), the condition for WebGPU and the asynchronous clipboard.</summary>
    public bool IsSecureContext => (_page & Browser.PageFlags.SecureContext) != 0;

    /// <summary>A task that completes when the application ends: after <see cref="Quit"/>, or faulted by the first callback error.</summary>
    public Task<int> WhenEnded => _ended.Task;

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">No text system was passed to the constructor.</exception>
    public ITextSystem TextSystem =>
        _textSystem ?? throw new NotSupportedException(
            "Fuju.Web has no text system of its own yet: text on the web is shaped with HarfRust, rasterised by Fuju's " +
            "C# rasteriser and drawn from fonts bundled with the application. Pass an ITextSystem to WebPlatform.");

    /// <inheritdoc />
    public IClipboard? Clipboard => _clipboard;

    /// <inheritdoc />
    public bool CanOpenUris => true;

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// An <c>http</c> or <c>https</c> URI opens in a new tab (<c>window.open</c> with <c>noopener,noreferrer</c>):
    /// the tab has no reference to the application's page and is not told the page's address. Any other scheme, such as
    /// <c>mailto</c>, is handed to the browser's handler for it through a hidden frame of the page, so the page stays
    /// where it is and no empty tab is left behind an external mail program.
    /// </para>
    /// <para>
    /// A <c>javascript:</c> URI is refused whatever the caller allowed: it is code to run in the page, not a location
    /// to open. Browsers open a tab only while the page handles user input and do not tell the page when they blocked
    /// one, so <see langword="true"/> means the browser was asked. <see langword="false"/> as well before
    /// <see cref="StartAsync"/> and after <see cref="Dispose"/>.
    /// </para>
    /// </remarks>
    public unsafe Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (_scratch == null || _disposed || !uri.IsAbsoluteUri || string.Equals(uri.Scheme, "javascript", StringComparison.OrdinalIgnoreCase))
            return s_uriRefused;
        string text = uri.AbsoluteUri;
        int result;
        fixed (char* chars = text)
            result = Browser.fuju_web_open_uri(chars, text.Length);
        return result > 0 ? s_uriOpened : s_uriRefused;
    }

    /// <inheritdoc />
    /// <remarks><see cref="KeyModifiers.Meta"/> when the user agent runs on an Apple system, otherwise <see cref="KeyModifiers.Control"/>.</remarks>
    public KeyModifiers PrimaryModifier => (_page & Browser.PageFlags.ApplePlatform) != 0 ? KeyModifiers.Meta : KeyModifiers.Control;

    /// <inheritdoc />
    public ScrollProfile WheelScrollProfile => PrimaryModifier == KeyModifiers.Meta ? ScrollProfile.MacOS : ScrollProfile.Windows;

    /// <inheritdoc />
    /// <remarks>
    /// From the page's media queries: dark for <c>prefers-color-scheme: dark</c>; high contrast for
    /// <c>prefers-contrast: more</c> or <c>forced-colors: active</c>; reduced motion for
    /// <c>prefers-reduced-motion: reduce</c>. The accent colour is the CSS <c>AccentColor</c> keyword where the browser
    /// knows it (not Chrome); under forced colours, the high-contrast palette is the CSS system colours (Canvas,
    /// CanvasText, ButtonFace, ButtonText, Highlight, HighlightText, GrayText, and LinkText as the hot-light colour).
    /// Before <see cref="StartAsync"/>, the contract's default.
    /// </remarks>
    public unsafe SystemAppearance Appearance
    {
        get
        {
            if (_scratch == null || _disposed)
                return default;
            double* v = stackalloc double[Browser.AppearanceValues];
            new Span<double>(v, Browser.AppearanceValues).Clear();
            Browser.fuju_web_appearance(v);
            int flags = (int)v[0];
            Color At(int index) => new((float)v[1 + index * 4], (float)v[2 + index * 4], (float)v[3 + index * 4], (float)v[4 + index * 4]);
            HighContrastColors? palette = (flags & 4) == 0 ? null : new HighContrastColors(At(1), At(2), At(3), At(4), At(5), At(6), At(7), At(8));
            return new SystemAppearance(
                IsDark: (flags & 1) != 0,
                IsHighContrast: (flags & 2) != 0,
                ReducesMotion: (flags & 8) != 0,
                AccentColor: (flags & 16) != 0 ? At(0) : null,
                HighContrastColors: palette);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The <c>change</c> events of the four media queries call <paramref name="changed"/> on the page's thread. Before
    /// <see cref="StartAsync"/> the callback is kept and observation begins with it.
    /// </remarks>
    public unsafe void ObserveAppearance(Action? changed)
    {
        _appearanceChanged = changed;
        if (_scratch != null && !_disposed)
            Browser.fuju_web_observe_appearance(changed is null ? 0 : 1);
    }

    /// <summary>The device the WebGPU renderers share, when <see cref="Backend"/> is <see cref="WebBackend.WebGpu"/>.</summary>
    internal WebGpuDevice? Gpu { get; private set; }

    /// <summary>The open windows, for tests.</summary>
    internal IReadOnlyCollection<WebWindow> Windows => _windows.Values;

    /// <summary>The platform of the page, if one exists.</summary>
    internal static WebPlatform? Current => s_current;

    /// <summary>
    /// Connects to the page and chooses the graphics API: WebGPU when the browser provides an adapter and a
    /// device, otherwise WebGL 2 (or as the preference says). Completes once windows can be created; calling it
    /// again returns at once.
    /// </summary>
    /// <exception cref="NotSupportedException">WebGPU was required and is not available.</exception>
    public async Task StartAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
            return;
        Connect();

        WebBackend preference = Browser.fuju_web_backend_preference() switch
        {
            1 => WebBackend.WebGpu,
            2 => WebBackend.WebGl,
            _ => _preferredBackend,
        };

        string reason = "";
        if (preference != WebBackend.WebGl && (_page & Browser.PageFlags.NavigatorGpu) == 0)
        {
            // Browsers expose WebGPU to secure contexts only (HTTPS, localhost): a page served over plain HTTP on a
            // LAN address has no navigator.gpu at all.
            reason = IsSecureContext
                ? "this browser offers no WebGPU (navigator.gpu is missing)"
                : "the page is not a secure context (plain HTTP on a non-local address), and WebGPU needs one";
            if (preference == WebBackend.WebGpu)
                throw new NotSupportedException("WebGPU was required (fuju-backend=webgpu) and is not available: " + reason + ".");
        }
        else if (preference != WebBackend.WebGl)
        {
            (WebGpuDevice? gpu, string failure) = await WebGpuDevice.CreateAsync().ConfigureAwait(false);
            if (gpu is not null)
            {
                Gpu = gpu;
                gpu.LostCallback = OnGpuLost;
                Backend = WebBackend.WebGpu;
            }
            else if (preference == WebBackend.WebGpu)
            {
                throw new NotSupportedException("WebGPU was required (fuju-backend=webgpu) and is not available: " + failure + ".");
            }
            else
            {
                reason = failure;
            }
        }
        else
        {
            reason = "WebGL 2 was requested";
        }

        if (Backend == WebBackend.Automatic)
            Backend = WebBackend.WebGl;
        BackendReason = reason;
        ReportBackend(Backend, reason);
        _started = true;
    }

    private static unsafe void ReportBackend(WebBackend backend, string reason)
    {
        fixed (char* text = reason)
            Browser.fuju_web_report_backend(backend == WebBackend.WebGpu ? 1 : 2, text, reason.Length);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The first window fills the host element; later windows are centred over the page at their requested size
    /// (see the class remarks). Its renderer draws with the active backend; if the browser refuses a WebGPU
    /// context on the canvas, the window gets a new canvas and WebGL 2.
    /// </remarks>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_started)
            throw new InvalidOperationException("Await WebPlatform.StartAsync before creating windows.");
        int id = ++_nextWindowId;
        var window = new WebWindow(this, id, options, events, isMain: _windows.Count == 0);
        _windows.Add(id, window);
        return window;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The browser's event loop cannot be entered from here: this method records <paramref name="onReady"/> and
    /// returns. <see cref="RunAsync(App)"/> calls it once <c>App.Run</c> has returned; <see cref="RunAsync(Action)"/>
    /// is the form a core that awaits the loop will use.
    /// </remarks>
    public void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_started)
            throw new InvalidOperationException("Await WebPlatform.StartAsync before running.");
        _deferredReady = onReady;
    }

    /// <summary>
    /// Hands control to the browser's event loop: calls <paramref name="onReady"/> and returns a task that completes
    /// when the loop ends (<see cref="Quit"/>), or faults with the first exception a callback threw. This is the
    /// shape of the proposed <c>IPlatform.RunAsync</c>.
    /// </summary>
    public Task RunAsync(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_started)
            throw new InvalidOperationException("Await WebPlatform.StartAsync before running.");
        Guard(onReady);
        return _ended.Task;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Ends the loop: frames, input and posted actions stop, open windows are closed, the page receives
    /// <c>fuju:exit</c> and <see cref="WhenEnded"/> completes. The page itself stays.
    /// </remarks>
    public unsafe void Quit()
    {
        if (_stopped)
            return;
        Stop();
        CloseAllWindows();
        Browser.fuju_web_report_exit(0, 0, null, 0);
        _ended.TrySetResult(0);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Actions are queued and the page is woken with one message per batch (a <c>MessageChannel</c>, which, unlike
    /// <c>setTimeout</c>, has no minimum delay). Actions posted after the platform stopped are dropped.
    /// </remarks>
    public unsafe void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        bool wake;
        lock (_postLock)
        {
            if (_stopped || _disposed)
                return;
            _posted.Enqueue(action);
            wake = !_drainPending;
            _drainPending = true;
        }
        if (wake && _scratch != null)
            Browser.fuju_web_post_wake();
    }

    /// <summary>Stops the platform if it is running, releases the GPU device and the page connection.</summary>
    public unsafe void Dispose()
    {
        if (_disposed)
            return;
        Stop();
        CloseAllWindows();
        if (_scratch != null && _appearanceChanged is not null)
            Browser.fuju_web_observe_appearance(0);
        _appearanceChanged = null;
        _disposed = true;
        Gpu?.Dispose();
        Gpu = null;
        if (_scratch != null)
        {
            NativeMemory.Free(_scratch);
            _scratch = null;
        }
        if (s_current == this)
            s_current = null;
    }

    // ---- For the windows and the callbacks ----

    /// <summary>The time frames and clicks are measured against: milliseconds of the page's clock.</summary>
    internal static TimeSpan PageTime(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    internal bool IsStopped => _stopped;

    internal int NextCanvasId() => ++_nextCanvasId;

    internal void OnWindowClosed(WebWindow window) => _windows.Remove(window.Id);

    /// <summary>The scratch buffer the page writes strings into.</summary>
    internal unsafe ReadOnlySpan<char> Scratch(int start, int length) =>
        start < 0 || length < 0 || start + length > _scratchChars ? default : new ReadOnlySpan<char>(_scratch + start, length);

    /// <summary>Records the first exception a callback threw and stops the platform.</summary>
    internal static void ReportCallbackError(Exception exception)
    {
        WebPlatform? platform = s_current;
        if (platform is null)
        {
            Browser.Log(2, "Fuju: " + exception.ToString());
            return;
        }
        platform.Fail(exception);
    }

    private void Fail(Exception exception)
    {
        if (_error is not null)
            return;
        _error = ExceptionDispatchInfo.Capture(exception);
        Stop();
        ReportFailure(exception);
        _ended.TrySetException(exception);
    }

    private unsafe void ReportFailure(Exception exception)
    {
        string message = exception.ToString();
        fixed (char* text = message)
            Browser.fuju_web_report_exit(1, 1, text, message.Length);
    }

    private void Stop()
    {
        lock (_postLock)
        {
            _stopped = true;
            _posted.Clear();
        }
    }

    private void CloseAllWindows()
    {
        if (_windows.Count == 0)
            return;
        WebWindow[] open = new WebWindow[_windows.Count];
        _windows.Values.CopyTo(open, 0);
        foreach (WebWindow window in open)
            window.CloseFromPlatform();
    }

    private void RunDeferredReady()
    {
        Action? ready = _deferredReady;
        _deferredReady = null;
        if (ready is not null)
            Guard(ready);
    }

    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    private unsafe void Connect()
    {
        if (_scratch != null)
            return;
        _scratch = (char*)NativeMemory.Alloc(InitialScratchChars, sizeof(char));
        _scratchChars = InitialScratchChars;
        void** callbacks = stackalloc void*[Browser.Callbacks.Count];
        callbacks[Browser.Callbacks.Frame] = (delegate* unmanaged<int, double, void>)&OnFrame;
        callbacks[Browser.Callbacks.Resize] = (delegate* unmanaged<int, double, double, int, int, double, void>)&OnResize;
        callbacks[Browser.Callbacks.Pointer] = (delegate* unmanaged<int, int, int, int, int, int, double, double, int, void>)&OnPointer;
        callbacks[Browser.Callbacks.Wheel] = (delegate* unmanaged<int, double, double, double, double, int, int, int, void>)&OnWheel;
        callbacks[Browser.Callbacks.Key] = (delegate* unmanaged<int, int, int, int, int, int, int>)&OnKey;
        callbacks[Browser.Callbacks.Text] = (delegate* unmanaged<int, int, int, int, int, void>)&OnText;
        callbacks[Browser.Callbacks.Focus] = (delegate* unmanaged<int, int, void>)&OnFocus;
        callbacks[Browser.Callbacks.Clipboard] = (delegate* unmanaged<int, int, int, void>)&OnClipboard;
        callbacks[Browser.Callbacks.Posted] = (delegate* unmanaged<void>)&OnPosted;
        callbacks[Browser.Callbacks.Context] = (delegate* unmanaged<int, int, void>)&OnContext;
        callbacks[Browser.Callbacks.Scratch] = (delegate* unmanaged<int, nint>)&OnScratch;
        callbacks[Browser.Callbacks.Appearance] = (delegate* unmanaged<void>)&OnAppearance;
        _page = Browser.fuju_web_init(callbacks, Browser.Callbacks.Count, _scratch, _scratchChars);
        _clipboard = new WebClipboard(this);
        if (_appearanceChanged is not null)
            Browser.fuju_web_observe_appearance(1);
    }

    private void RunPostedActions()
    {
        // Only what was queued when this pass began runs now; later posts wake the page again.
        int count;
        lock (_postLock)
        {
            _drainPending = false;
            count = _posted.Count;
        }

        for (int i = 0; i < count; i++)
        {
            Action? action;
            lock (_postLock)
            {
                if (_stopped || !_posted.TryDequeue(out action))
                    return;
            }
            action();
        }
    }

    private void OnGpuLost()
    {
        foreach (WebWindow window in _windows.Values)
            window.OnGpuLost();
        Post(RecoverGpu);
    }

    private async void RecoverGpu()
    {
        WebGpuDevice? gpu = Gpu;
        if (gpu is null || _stopped)
            return;
        try
        {
            string? failure = await gpu.RecoverAsync().ConfigureAwait(false);
            if (_stopped || _disposed)
                return;
            if (failure is not null)
                throw new InvalidOperationException("The WebGPU device was lost and no new one could be acquired: " + failure + ".");
            foreach (WebWindow window in _windows.Values)
                window.OnGpuRestored();
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    private static WebWindow? Window(int id)
    {
        WebPlatform? platform = s_current;
        if (platform is null || platform._stopped)
            return null;
        return platform._windows.TryGetValue(id, out WebWindow? window) ? window : null;
    }

    // ---- Callbacks from fuju_web.lib.js, on the page's main thread. None lets an exception escape. ----

    [UnmanagedCallersOnly]
    private static void OnFrame(int id, double time)
    {
        try
        {
            Window(id)?.DeliverFrame(PageTime(time));
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnResize(int id, double cssWidth, double cssHeight, int pixelWidth, int pixelHeight, double ratio)
    {
        try
        {
            Window(id)?.DeliverResize(cssWidth, cssHeight, pixelWidth, pixelHeight, ratio);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnPointer(int id, int kind, int pointerId, int pointerType, int button, int clickCount, double x, double y, int modifiers)
    {
        try
        {
            Window(id)?.DeliverPointer(kind, (uint)pointerId, pointerType, button, clickCount, x, y, modifiers);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnWheel(int id, double x, double y, double deltaX, double deltaY, int deltaMode, int notched, int modifiers)
    {
        try
        {
            Window(id)?.DeliverWheel(x, y, deltaX, deltaY, deltaMode, notched != 0, modifiers);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static int OnKey(int id, int up, int codeLength, int keyLength, int modifiers, int repeat)
    {
        try
        {
            WebWindow? window = Window(id);
            if (window is null)
                return 0;
            WebPlatform platform = s_current!;
            return window.DeliverKey(up != 0, platform.Scratch(0, codeLength), platform.Scratch(codeLength, keyLength), modifiers, repeat != 0) ? 1 : 0;
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static void OnText(int id, int kind, int length, int selectionStart, int selectionLength)
    {
        try
        {
            WebWindow? window = Window(id);
            window?.DeliverText(kind, s_current!.Scratch(0, length), selectionStart, selectionLength);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnFocus(int id, int focused)
    {
        try
        {
            Window(id)?.DeliverFocus(focused != 0);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnClipboard(int request, int status, int length)
    {
        try
        {
            WebPlatform? platform = s_current;
            platform?._clipboard?.Complete(request, status, platform.Scratch(0, length));
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnPosted()
    {
        try
        {
            s_current?.RunPostedActions();
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnContext(int id, int restored)
    {
        try
        {
            Window(id)?.DeliverContext(restored != 0);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAppearance()
    {
        try
        {
            WebPlatform? platform = s_current;
            if (platform is not null && !platform._stopped)
                platform._appearanceChanged?.Invoke();
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    /// <summary>Grows the scratch buffer to at least <paramref name="chars"/> characters; returns its address, or zero.</summary>
    [UnmanagedCallersOnly]
    private static unsafe nint OnScratch(int chars)
    {
        WebPlatform? platform = s_current;
        if (platform is null || chars <= 0)
            return 0;
        try
        {
            int capacity = Math.Max(chars, platform._scratchChars * 2);
            char* scratch = (char*)NativeMemory.Realloc(platform._scratch, (nuint)capacity * sizeof(char));
            platform._scratch = scratch;
            platform._scratchChars = capacity;
            return (nint)scratch;
        }
        catch (OutOfMemoryException)
        {
            return 0;
        }
    }
}
