using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Fuju.Imaging;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;
using Fuju.Typography;
using Fuju.Web.Graphics.WebGpu;
using Fuju.Web.Imaging;
using Fuju.Web.Input;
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
public sealed partial class WebPlatform : IPlatform, IPlatformLocale, IPlatformUriLauncher, IPlatformSettingsStore, IPlatformStorageAccess, IDisposable
{
    private const int InitialScratchChars = 256;

    private static readonly Task<bool> s_uriOpened = Task.FromResult(true);
    private static readonly Task<bool> s_uriRefused = Task.FromResult(false);

    private static WebPlatform? s_current;

    private ITextSystem? _textSystem;
    private Typography.WebTextSystem? _ownedTextSystem;
    private readonly WebBackend _preferredBackend;
    private readonly Dictionary<int, WebWindow> _windows = [];
    private readonly Dictionary<int, IWebSurface> _surfaces = [];
    private string? _settingsPrefix;
    private readonly Dictionary<int, TaskCompletionSource<(int Status, byte[]? Bytes)>> _pendingFetches = [];
    private readonly Dictionary<int, PendingImageDecode> _pendingImages = [];
    private readonly WebImageDecoder _imageDecoder;
    private readonly Lock _postLock = new();
    private readonly Queue<Action> _posted = new();
    private readonly TaskCompletionSource<int> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WebClipboard? _clipboard;
    private readonly WebFiles _files;
    private Browser.PageFlags _page;
    private bool _pageHidden; // document.visibilityState is "hidden": every window is occluded.
    private Action<bool>? _suspension;
    private unsafe char* _scratch;
    private int _scratchChars;
    private bool _drainPending;
    private bool _started;
    private bool _stopped;
    private bool _disposed;
    private int _nextWindowId;
    private int _nextCanvasId;
    private int _nextFetchId;
    private int _nextImageId;
    private Action? _appearanceChanged;
    private ExceptionDispatchInfo? _error;

    /// <summary>Creates the platform. Call <see cref="StartAsync"/> before creating windows.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, which stays the caller's to dispose. When
    /// <see langword="null"/>, a <see cref="Typography.WebTextSystem"/> is created and populated from bundled fonts.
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
        _imageDecoder = new WebImageDecoder(this);
        _files = new WebFiles(this);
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
            using AppSession session = App.Start(app, platform);
            session.OpenMainWindow();
            int endedCode = await platform.WhenEnded.ConfigureAwait(false);
            return session.ExitCode != 0 ? session.ExitCode : endedCode;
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
    public IImageDecoder? ImageDecoder => _imageDecoder;

    /// <inheritdoc />
    public ITextSystem TextSystem => EnsureTextSystem();

    private ITextSystem EnsureTextSystem()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_textSystem is not null)
            return _textSystem;
        _ownedTextSystem ??= new Typography.WebTextSystem();
        _textSystem = _ownedTextSystem;
        return _textSystem;
    }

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
    public UiLocale Locale
    {
        get
        {
            if (IsDisconnected)
                return UiLocale.System;
            int length = Browser.fuju_web_locale();
            if (length <= 0)
                return UiLocale.System;
            string[] fields = new string(Scratch(0, length)).Split(',');
            return UiLocale.FromPreferences(fields.AsSpan(2).ToArray(), fields[0], fields[1] == "24");
        }
    }

    /// <inheritdoc/>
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

    /// <inheritdoc />
    /// <remarks>
    /// Suspended when the browser freezes the page (its <c>freeze</c> event, in Chromium, for a page hidden a while or
    /// to save power) or keeps it in its back-forward cache as the user navigates away (<c>pagehide</c> with
    /// <c>persisted</c>); resumed on <c>resume</c> and on <c>pageshow</c> with <c>persisted</c>.
    /// </remarks>
    public void ObserveSuspension(Action<bool>? changed) => _suspension = changed;

    private Action? _termination;

    /// <inheritdoc />
    /// <remarks>
    /// The page being unloaded (<c>pagehide</c> that does not keep it in the back-forward cache): the user closed the tab,
    /// navigated away or reloaded. Only synchronous work is done before the page goes. A browser gives no notice when it
    /// discards a hidden tab, and a phone's may give none when the user leaves the browser.
    /// </remarks>
    public void ObserveTermination(Action? terminating) => _termination = terminating;

    /// <inheritdoc />
    /// <remarks>
    /// Tokens of the items of the File System Access API's pickers: <see cref="StorageItem.Remember"/> stores the
    /// browser's handle in an IndexedDB database named after the application, under a key the token carries. A handle
    /// comes back unless the user has refused access to it or the page may read it and it is gone. The browser usually
    /// asks the user again for access in a later visit: the item is returned anyway, and its first read or write asks,
    /// which the browser allows only shortly after a click or a key press (outside one it throws
    /// <see cref="UnauthorizedAccessException"/>). Clearing the site's data forgets every handle. Items without a handle
    /// (from an <c>&lt;input type="file"&gt;</c>, a download) give no token.
    /// </remarks>
    public Task<StorageItem?> RestoreAsync(string token, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        return _files.RestoreAsync(token, cancellationToken);
    }

    /// <summary>The device the WebGPU renderers share, when <see cref="Backend"/> is <see cref="WebBackend.WebGpu"/>.</summary>
    internal WebGpuDevice? Gpu { get; private set; }

    /// <summary>The open windows, for tests.</summary>
    internal IReadOnlyCollection<WebWindow> Windows => _windows.Values;

    /// <summary>Whether the page is hidden: another tab is shown, the browser is minimised, or the screen is locked.</summary>
    internal bool IsPageHidden => _pageHidden;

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
                gpu.EffectValidationFailedCallback = OnEffectValidationFailed;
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
        await LoadBundledFontsAsync().ConfigureAwait(false);
        _started = true;
    }

    private async Task LoadBundledFontsAsync()
    {
        (int status, byte[]? manifest) = await FetchBytesAsync("./fuju-fonts.json").ConfigureAwait(false);
        if (status == 404 || manifest is null || manifest.Length == 0)
            return;
        if (status != 0)
        {
            Browser.Log(1, $"Fuju: Failed to load fuju-fonts.json (status {status}).");
            return;
        }

        List<string> urls = ParseFontManifest(manifest);
        if (urls.Count == 0)
            return;

        ITextSystem textSystem = EnsureTextSystem();
        var tasks = new Task<(int Status, byte[]? Bytes)>[urls.Count];
        for (int i = 0; i < urls.Count; i++)
            tasks[i] = FetchBytesAsync(urls[i]);
        (int Status, byte[]? Bytes)[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
        for (int i = 0; i < results.Length; i++)
        {
            (int fontStatus, byte[]? bytes) = results[i];
            if (fontStatus != 0 || bytes is null || bytes.Length == 0)
            {
                Browser.Log(1, $"Fuju: Failed to load bundled font '{urls[i]}' (status {fontStatus}).");
                continue;
            }

            textSystem.AddFont(bytes);
            if (textSystem is not Typography.WebTextSystem)
                global::Fuju.Imaging.SvgFontFamilies.AddFontData(bytes);
        }
    }

    private static List<string> ParseFontManifest(byte[] json)
    {
        var urls = new List<string>();
        try
        {
            var reader = new System.Text.Json.Utf8JsonReader(json);
            if (!reader.Read() || reader.TokenType != System.Text.Json.JsonTokenType.StartArray)
                return urls;
            while (reader.Read() && reader.TokenType != System.Text.Json.JsonTokenType.EndArray)
            {
                if (reader.TokenType == System.Text.Json.JsonTokenType.String && reader.GetString() is { Length: > 0 } url)
                    urls.Add(url);
            }
        }
        catch (System.Text.Json.JsonException e)
        {
            Browser.Log(1, "Fuju: Invalid fuju-fonts.json manifest: " + e.Message);
        }

        return urls;
    }

    internal unsafe Task<(int Status, byte[]? Bytes)> FetchBytesAsync(string url)
    {
        ArgumentException.ThrowIfNullOrEmpty(url);
        ObjectDisposedException.ThrowIf(_disposed, this);
        int id = ++_nextFetchId;
        var tcs = new TaskCompletionSource<(int Status, byte[]? Bytes)>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFetches.Add(id, tcs);
        fixed (char* ptr = url)
            Browser.fuju_web_fetch_bytes(id, ptr, url.Length);
        return tcs.Task;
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
        _surfaces.Add(id, window);
        return window;
    }

    internal WebPopup CreatePopup(IWebPopupOwner owner, in PopupRequest request, IWindowEvents events)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        int id = ++_nextWindowId;
        var popup = new WebPopup(this, owner, id, request, events);
        _surfaces.Add(id, popup);
        return popup;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The browser's event loop cannot be entered from here: this method calls <paramref name="onReady"/> without
    /// blocking and returns at once. Use <see cref="RunAsync(App)"/> or <see cref="RunAsync(Action)"/> for the
    /// browser's asynchronous lifetime.
    /// </remarks>
    public void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_started)
            throw new InvalidOperationException("Await WebPlatform.StartAsync before running.");
        Guard(onReady);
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
        foreach (TaskCompletionSource<(int Status, byte[]? Bytes)> pending in _pendingFetches.Values)
            pending.TrySetCanceled();
        _pendingFetches.Clear();
        foreach (PendingImageDecode pending in _pendingImages.Values)
            pending.Cancel();
        _pendingImages.Clear();
        _files.CancelAll();
        _ownedTextSystem?.Dispose();
        _ownedTextSystem = null;
        if (Gpu is { } gpu)
        {
            gpu.LostCallback = null;
            gpu.EffectValidationFailedCallback = null;
            gpu.Dispose();
            Gpu = null;
        }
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

    /// <summary>Whether the page cannot be called: before <see cref="StartAsync"/> or after <see cref="Dispose"/>.</summary>
    internal unsafe bool IsDisconnected => _scratch == null || _disposed;

    /// <summary>The page's files: pickers, reads, writes and remembered handles.</summary>
    internal WebFiles Files => _files;

    /// <summary>A name of the application's own in the page's storage: its identifier, a dot and <paramref name="suffix"/>.</summary>
    internal string StorageName(string suffix) => (_settingsPrefix ??= ResolveSettingsPrefix()) + "." + suffix;

    internal int NextCanvasId() => ++_nextCanvasId;

    internal unsafe string? ReadSetting(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (_disposed || _scratch == null)
            return null;
        string storageKey = SettingsKey(key);
        int length;
        fixed (char* ptr = storageKey)
            length = Browser.fuju_web_storage_get(ptr, storageKey.Length);
        return length < 0 ? null : new string(Scratch(0, length));
    }

    internal unsafe void WriteSetting(string key, string? value)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (_disposed || _scratch == null)
            return;
        string storageKey = SettingsKey(key);
        if (value is null)
        {
            fixed (char* ptr = storageKey)
                Browser.fuju_web_storage_remove(ptr, storageKey.Length);
            return;
        }

        fixed (char* kPtr = storageKey)
        fixed (char* vPtr = value)
            Browser.fuju_web_storage_set(kPtr, storageKey.Length, vPtr, value.Length);
    }

    string? IPlatformSettingsStore.ReadSetting(string key) => ReadSetting(key);

    void IPlatformSettingsStore.WriteSetting(string key, string? value) => WriteSetting(key, value);

    internal string SettingsKey(string key) => (_settingsPrefix ??= ResolveSettingsPrefix()) + ".settings." + key;

    internal static string ResolveSettingsPrefix()
    {
        Assembly? entry = Assembly.GetEntryAssembly();
        if (entry is not null)
        {
            foreach (AssemblyMetadataAttribute attr in entry.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (string.Equals(attr.Key, "Fuju.Web.ApplicationId", StringComparison.Ordinal) &&
                    !string.IsNullOrWhiteSpace(attr.Value))
                    return attr.Value.Trim();
            }

            string? name = entry.GetName().Name;
            if (!string.IsNullOrWhiteSpace(name) && !string.Equals(name, "Fuju", StringComparison.OrdinalIgnoreCase))
                return name;
        }

        return "app";
    }

    internal void OnWindowClosed(WebWindow window)
    {
        _windows.Remove(window.Id);
        _surfaces.Remove(window.Id);
    }

    internal void OnSurfaceClosed(int id) => _surfaces.Remove(id);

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
        callbacks[Browser.Callbacks.Pointer] = (delegate* unmanaged<int, int, int, int, int, int, double, double, int, double, void>)&OnPointer;
        callbacks[Browser.Callbacks.Wheel] = (delegate* unmanaged<int, double, double, double, double, int, int, int, double, void>)&OnWheel;
        callbacks[Browser.Callbacks.Key] = (delegate* unmanaged<int, int, int, int, int, int, int>)&OnKey;
        callbacks[Browser.Callbacks.Text] = (delegate* unmanaged<int, int, int, int, int, void>)&OnText;
        callbacks[Browser.Callbacks.Focus] = (delegate* unmanaged<int, int, void>)&OnFocus;
        callbacks[Browser.Callbacks.Clipboard] = (delegate* unmanaged<int, int, int, void>)&OnClipboard;
        callbacks[Browser.Callbacks.Posted] = (delegate* unmanaged<void>)&OnPosted;
        callbacks[Browser.Callbacks.Context] = (delegate* unmanaged<int, int, void>)&OnContext;
        callbacks[Browser.Callbacks.Scratch] = (delegate* unmanaged<int, nint>)&OnScratch;
        callbacks[Browser.Callbacks.Appearance] = (delegate* unmanaged<void>)&OnAppearance;
        callbacks[Browser.Callbacks.Fetch] = (delegate* unmanaged<int, int, int, void>)&OnFetch;
        callbacks[Browser.Callbacks.Image] = (delegate* unmanaged<int, int, int, int, int, int, int, int, void>)&OnImage;
        callbacks[Browser.Callbacks.CloseRequested] = (delegate* unmanaged<int, void>)&OnCloseRequested;
        callbacks[Browser.Callbacks.SafeArea] = (delegate* unmanaged<int, double, double, double, double, double, double, double, double, void>)&OnSafeArea;
        callbacks[Browser.Callbacks.Accessibility] = (delegate* unmanaged<int, int, int, int, int, void>)&OnAccessibility;
        callbacks[Browser.Callbacks.State] = (delegate* unmanaged<int, int, void>)&OnState;
        callbacks[Browser.Callbacks.File] = (delegate* unmanaged<int, int, int, double, int, void>)&OnFile;
        callbacks[Browser.Callbacks.Lifecycle] = (delegate* unmanaged<int, int, void>)&OnLifecycle;
        callbacks[Browser.Callbacks.Pinch] = (delegate* unmanaged<int, int, double, double, double, double, double, void>)&OnPinch;
        callbacks[Browser.Callbacks.Permission] = (delegate* unmanaged<int, int, void>)&OnPermission;
        callbacks[Browser.Callbacks.Drop] = (delegate* unmanaged<int, int, double, double, int, int, int, int>)&OnDrop;
        _page = Browser.fuju_web_init(callbacks, Browser.Callbacks.Count, _scratch, _scratchChars);
        _pageHidden = (_page & Browser.PageFlags.Hidden) != 0;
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
        foreach (IWebSurface surface in _surfaces.Values)
            surface.OnGpuLost();
        Post(RecoverGpu);
    }

    private void OnEffectValidationFailed()
    {
        if (_stopped || _disposed)
            return;
        foreach (IWebSurface surface in _surfaces.Values)
            surface.OnEffectValidationFailed();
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
            foreach (IWebSurface surface in _surfaces.Values)
                surface.OnGpuRestored();
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    private static IWebSurface? Surface(int id)
    {
        WebPlatform? platform = s_current;
        if (platform is null || platform._stopped)
            return null;
        return platform._surfaces.TryGetValue(id, out IWebSurface? surface) ? surface : null;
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
            Surface(id)?.DeliverFrame(PageTime(time));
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
            Surface(id)?.DeliverResize(cssWidth, cssHeight, pixelWidth, pixelHeight, ratio);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnPointer(int id, int kind, int pointerId, int pointerType, int button, int clickCount, double x, double y, int modifiers, double time)
    {
        try
        {
            Surface(id)?.DeliverPointer(kind, (uint)pointerId, pointerType, button, clickCount, x, y, modifiers, TimeSpan.FromMilliseconds(time));
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnWheel(int id, double x, double y, double deltaX, double deltaY, int deltaMode, int notched, int modifiers, double time)
    {
        try
        {
            Surface(id)?.DeliverWheel(x, y, deltaX, deltaY, deltaMode, notched != 0, modifiers, TimeSpan.FromMilliseconds(time));
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnPinch(int id, int phase, double x, double y, double scale, double rotation, double time)
    {
        try
        {
            var at = new Point((float)x, (float)y);
            PinchEvent pinchEvent = phase switch
            {
                0 => new PinchEvent(PinchPhase.Started, at, 1),
                1 => new PinchEvent(PinchPhase.Changed, at, (float)scale, (float)(rotation * (Math.PI / 180))),
                _ => new PinchEvent(PinchPhase.Ended, at, (float)scale, (float)(rotation * (Math.PI / 180))),
            };
            Surface(id)?.DeliverPinch(pinchEvent with { Time = TimeSpan.FromMilliseconds(time) });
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
            Surface(id)?.DeliverContext(restored != 0);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnCloseRequested(int id)
    {
        try
        {
            Surface(id)?.DeliverCloseRequested();
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnSafeArea(int id, double sTop, double sRight, double sBottom, double sLeft, double kTop, double kRight, double kBottom, double kLeft)
    {
        try
        {
            Window(id)?.DeliverSafeArea(
                new Edges((float)sLeft, (float)sTop, (float)sRight, (float)sBottom),
                new Edges((float)kLeft, (float)kTop, (float)kRight, (float)kBottom));
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnLifecycle(int kind, int value)
    {
        try
        {
            if (s_current is not { _disposed: false } platform)
                return;
            if (kind == 0)
                platform.OnPageHidden(value != 0);
            else if (kind == 1)
                platform._suspension?.Invoke(value != 0);
            else
                platform.OnPageUnloading();
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    /// <summary>The page is being unloaded: the application ends in this last notice, then the loop.</summary>
    private void OnPageUnloading()
    {
        _termination?.Invoke();
        Quit();
    }

    private void OnPageHidden(bool hidden)
    {
        if (hidden == _pageHidden)
            return;
        _pageHidden = hidden;
        WebWindow[] windows = new WebWindow[_windows.Count];
        _windows.Values.CopyTo(windows, 0);
        foreach (WebWindow window in windows)
            window.DeliverOcclusion(hidden);
    }

    [UnmanagedCallersOnly]
    private static void OnState(int id, int state)
    {
        try
        {
            Window(id)?.DeliverState((WindowState)state);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAccessibility(int id, int idLow, int idHigh, int actionKind, int payloadLength)
    {
        try
        {
            WebWindow? window = Window(id);
            if (window is null)
                return;
            WebPlatform platform = s_current!;
            ulong elementId = ((ulong)(uint)idHigh << 32) | (uint)idLow;
            window.DeliverAccessibilityAction(elementId, actionKind, payloadLength > 0 ? platform.Scratch(0, payloadLength) : default);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    [UnmanagedCallersOnly]
    private static int OnDrop(int id, int phase, double x, double y, int allowed, int modifiers, int length)
    {
        try
        {
            if (Surface(id) is { IsClosed: false, DropTarget: { } target } && s_current is { } platform)
            {
                StorageItem[]? files = length > 0 ? platform._files.Items(new string(platform.Scratch(0, length))) : null;
                return (int)target.Deliver(phase, new Point((float)x, (float)y), (DragEffects)allowed, KeyMap.Modifiers(modifiers), files);
            }
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }

        return 0;
    }

    [UnmanagedCallersOnly]
    private static void OnFile(int request, int status, int handle, double number, int length)
    {
        try
        {
            WebPlatform? platform = s_current;
            platform?._files.Complete(request, status, handle, number, length > 0 ? platform.Scratch(0, length) : default);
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

    [UnmanagedCallersOnly]
    private static unsafe void OnFetch(int request, int status, int byteLength)
    {
        try
        {
            WebPlatform? platform = s_current;
            if (platform is null || !platform._pendingFetches.Remove(request, out TaskCompletionSource<(int Status, byte[]? Bytes)>? pending))
                return;
            byte[]? bytes = null;
            if (status == 0 && platform._scratch != null && byteLength >= 0)
            {
                bytes = byteLength == 0
                    ? []
                    : new ReadOnlySpan<byte>((byte*)platform._scratch, byteLength).ToArray();
            }

            pending.TrySetResult((status, bytes));
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    internal unsafe Task<ImageInfo> ReadImageInfoAsync(ReadOnlyMemory<byte> data, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        token.ThrowIfCancellationRequested();
        int id = ++_nextImageId;
        var pending = PendingImageDecode.ForInfo(token, () => _pendingImages.Remove(id));
        _pendingImages.Add(id, pending);
        fixed (byte* ptr = data.Span)
            Browser.fuju_web_image_info(id, ptr, data.Length);
        return pending.InfoTask;
    }

    internal unsafe Task<DecodedImage> DecodeImageAsync(ReadOnlyMemory<byte> data, PixelSize desiredSize, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        token.ThrowIfCancellationRequested();
        int id = ++_nextImageId;
        var pending = PendingImageDecode.ForDecode(token, () => _pendingImages.Remove(id));
        _pendingImages.Add(id, pending);
        fixed (byte* ptr = data.Span)
            Browser.fuju_web_image_decode(id, ptr, data.Length, desiredSize.Width, desiredSize.Height);
        return pending.DecodeTask;
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnImage(int request, int kind, int a, int b, int c, int d, int e, int f)
    {
        try
        {
            WebPlatform? platform = s_current;
            if (platform is null || !platform._pendingImages.TryGetValue(request, out PendingImageDecode? pending))
                return;
            pending.Handle(platform, request, kind, a, b, c, d, e, f);
        }
        catch (Exception ex)
        {
            ReportCallbackError(ex);
        }
    }

    private sealed class PendingImageDecode
    {
        private readonly CancellationTokenRegistration _registration;
        private readonly Action _remove;
        private readonly TaskCompletionSource<ImageInfo>? _infoTcs;
        private readonly TaskCompletionSource<DecodedImage>? _decodeTcs;
        private int _width;
        private int _height;
        private int _intrinsicWidth;
        private int _intrinsicHeight;
        private int _loopCount;
        private ImageFrame[]? _frames;
        private int _finished;

        private PendingImageDecode(CancellationToken token, Action remove, TaskCompletionSource<ImageInfo>? infoTcs, TaskCompletionSource<DecodedImage>? decodeTcs)
        {
            _remove = remove;
            _infoTcs = infoTcs;
            _decodeTcs = decodeTcs;
            if (token.CanBeCanceled)
                _registration = token.Register(Cancel);
        }

        public Task<ImageInfo> InfoTask => _infoTcs!.Task;

        public Task<DecodedImage> DecodeTask => _decodeTcs!.Task;

        public static PendingImageDecode ForInfo(CancellationToken token, Action remove) =>
            new(token, remove, new TaskCompletionSource<ImageInfo>(TaskCreationOptions.RunContinuationsAsynchronously), null);

        public static PendingImageDecode ForDecode(CancellationToken token, Action remove) =>
            new(token, remove, null, new TaskCompletionSource<DecodedImage>(TaskCreationOptions.RunContinuationsAsynchronously));

        public void Cancel()
        {
            if (Interlocked.Exchange(ref _finished, 1) != 0)
                return;
            _remove();
            _registration.Dispose();
            _infoTcs?.TrySetCanceled();
            _decodeTcs?.TrySetCanceled();
        }

        public unsafe void Handle(WebPlatform platform, int request, int kind, int a, int b, int c, int d, int e, int f)
        {
            if (Volatile.Read(ref _finished) != 0)
                return;
            try
            {
                switch (kind)
                {
                    case 0:
                        string msg = a > 0 ? new string(platform.Scratch(0, a)) : "The image could not be decoded.";
                        FinishError(new ImageDecodeException(msg));
                        break;

                    case 1:
                        FinishInfo(new ImageInfo(a, b, c != 0));
                        break;

                    case 2:
                        _width = a;
                        _height = b;
                        _intrinsicWidth = c;
                        _intrinsicHeight = d;
                        int frameCount = Math.Max(1, e);
                        _loopCount = Math.Max(0, f);
                        _frames = new ImageFrame[frameCount];
                        break;

                    case 3:
                        if (_frames is null || (uint)a >= (uint)_frames.Length)
                            throw new ImageDecodeException("Invalid decoded frame index.");
                        int expectedBytes = checked(_width * _height * 4);
                        if (c != expectedBytes || platform._scratch == null)
                            throw new ImageDecodeException("Decoded frame buffer size mismatch.");
                        var pixels = new byte[expectedBytes];
                        new ReadOnlySpan<byte>((byte*)platform._scratch, expectedBytes).CopyTo(pixels);
                        ImagePixels.Premultiply(pixels);
                        int duration = _frames.Length > 1 ? ImagePixels.FrameDuration(b) : 0;
                        _frames[a] = new ImageFrame(pixels, duration);
                        break;

                    case 4:
                        if (_frames is null || Array.IndexOf(_frames, null) >= 0)
                            throw new ImageDecodeException("The decoded image has missing frames.");
                        FinishDecode(new DecodedImage(_width, _height, _intrinsicWidth, _intrinsicHeight, _frames, _loopCount));
                        break;
                }
            }
            catch (Exception ex) when (ex is ImageDecodeException)
            {
                FinishError(ex);
            }
            catch (Exception ex)
            {
                FinishError(new ImageDecodeException("The image could not be decoded.", ex));
            }

            void FinishInfo(ImageInfo info)
            {
                if (Interlocked.Exchange(ref _finished, 1) != 0)
                    return;
                platform._pendingImages.Remove(request);
                _registration.Dispose();
                _infoTcs?.TrySetResult(info);
            }

            void FinishDecode(DecodedImage image)
            {
                if (Interlocked.Exchange(ref _finished, 1) != 0)
                    return;
                platform._pendingImages.Remove(request);
                _registration.Dispose();
                _decodeTcs?.TrySetResult(image);
            }

            void FinishError(Exception err)
            {
                if (Interlocked.Exchange(ref _finished, 1) != 0)
                    return;
                platform._pendingImages.Remove(request);
                _registration.Dispose();
                _infoTcs?.TrySetException(err);
                _decodeTcs?.TrySetException(err);
            }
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
