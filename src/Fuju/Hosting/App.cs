using Fuju.Platform;

namespace Fuju;

/// <summary>Describes a window an application wants: its title, initial size and content.</summary>
public sealed class Window
{
    /// <summary>The initial content size used when none is given, in logical pixels.</summary>
    public static readonly Size DefaultSize = new(640, 480);

    /// <summary>Describes a window of the default size.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="content">Creates the root node. Called once, when the window opens.</param>
    public Window(string title, Func<Node> content)
        : this(title, DefaultSize, content)
    {
    }

    /// <summary>Describes a window.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="size">The initial content size, in logical pixels.</param>
    /// <param name="content">Creates the root node. Called once, when the window opens.</param>
    public Window(string title, Size size, Func<Node> content)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(content);
        Title = title;
        Size = size;
        Content = content;
        _options = new WindowOptions(title, size);
    }

    private readonly WindowOptions _options;
    private readonly string? _language;

    /// <summary>The window title.</summary>
    public string Title { get; }

    /// <summary>The initial content size, in logical pixels.</summary>
    public Size Size { get; }

    /// <summary>Creates the root node.</summary>
    public Func<Node> Content { get; }

    /// <summary>
    /// The colour the window is cleared to behind its content, or <see langword="null"/> (the default) for the
    /// theme's <see cref="Theming.ThemeColors.WindowBackground"/>, which follows light and dark.
    /// </summary>
    public Color? Background { get; init; }

    /// <summary>
    /// The initial layout direction. When omitted it follows the interface language.
    /// </summary>
    public LayoutDirection Direction
    {
        get => field;
        init
        {
            field = value;
            HasDirection = true;
        }
    } = LayoutDirection.LeftToRight;

    internal bool HasDirection { get; private init; }

    /// <summary>
    /// The language of the window's text, as a BCP 47 tag such as <c>"ja"</c>, <c>"zh-Hans"</c> or <c>"en-GB"</c>;
    /// <see langword="null"/> (the default) for the user's own language as the system reports it.
    /// </summary>
    /// <remarks>
    /// It decides how characters that several languages share are drawn, above all which face Chinese, Japanese and
    /// Korean ideographs come from, so that the same text looks the same on every system. A subtree states its own with
    /// <see cref="Modifiers.Language{T}(T, string?)"/>, which also takes a tracked function for a language the user can
    /// change; popups take the language where they are declared.
    /// </remarks>
    /// <exception cref="ArgumentException">The tag has characters other than ASCII letters, digits, hyphens and underscores.</exception>
    public string? Language { get => _language; init => _language = Typography.TextLanguage.Normalize(value); }

    /// <summary>Opens the window without taking the keyboard focus; see <see cref="WindowOptions.ShowInactive"/>.</summary>
    public bool ShowInactive { get => _options.ShowInactive; init => _options = _options with { ShowInactive = value }; }

    /// <summary>The smallest content size the user may resize to, in logical pixels; zero in a direction for no limit.</summary>
    public Size MinSize { get => _options.MinSize; init => _options = _options with { MinSize = value }; }

    /// <summary>The largest content size the user may resize to, in logical pixels; zero in a direction for no limit.</summary>
    public Size MaxSize { get => _options.MaxSize; init => _options = _options with { MaxSize = value }; }

    /// <summary>Where the content opens; see <see cref="WindowOptions.Position"/>. Centred by default.</summary>
    public Point? Position { get => _options.Position; init => _options = _options with { Position = value }; }

    /// <summary>How the window opens: normally, maximised, minimised or full screen.</summary>
    public WindowState State { get => _options.State; init => _options = _options with { State = value }; }

    /// <summary>Whether the window stays above windows that are not.</summary>
    public bool AlwaysOnTop { get => _options.AlwaysOnTop; init => _options = _options with { AlwaysOnTop = value }; }

    /// <summary>
    /// A name under which the window's position, size and state are remembered across runs; see
    /// <see cref="WindowOptions.PlacementKey"/>. <see langword="null"/> remembers nothing.
    /// </summary>
    public string? PlacementKey { get => _options.PlacementKey; init => _options = _options with { PlacementKey = value }; }

    /// <summary>Who draws the title bar; see <see cref="TitleBarStyle.Custom"/> and <c>.WindowDrag()</c>.</summary>
    public TitleBarStyle TitleBar { get => _options.TitleBar; init => _options = _options with { TitleBar = value }; }

    /// <summary>
    /// What shows behind the content, per system (see <see cref="Fuju.Backdrop"/>). With no <see cref="Background"/>,
    /// the window is cleared to transparent when the backdrop is <see cref="Fuju.Backdrop.Transparent"/> or the
    /// platform shows the material stated for its system, so that the material (or the desktop) shows where the content
    /// does not paint; otherwise to the background colour, as for a solid backdrop.
    /// </summary>
    public Backdrop Backdrop { get => _options.Backdrop; init => _options = _options with { Backdrop = value }; }

    /// <summary>
    /// With a custom title bar (<see cref="TitleBar"/>), how far the system's own window buttons move from where the
    /// system puts them, in logical pixels: <see cref="Point.X"/> inward from the edge they sit at, <see cref="Point.Y"/>
    /// downward; see <see cref="WindowOptions.WindowButtonsOffset"/>. Zero (the default) leaves them where they are. On
    /// macOS it moves the traffic lights, and <see cref="AppWindow.TitleBarInsets"/> follows them; elsewhere it does
    /// nothing.
    /// </summary>
    public Point WindowButtonsOffset
    {
        get => _options.WindowButtonsOffset;
        init => _options = _options with { WindowButtonsOffset = value };
    }

    /// <summary>
    /// Whether the content fills the whole window, under the system bars, a display cutout and an on-screen keyboard,
    /// instead of the part clear of them. <see langword="false"/> (the default) lays the content out inside the safe
    /// area and above the keyboard, with the background behind the rest; <see langword="true"/> leaves keeping clear of
    /// them to the content, through <see cref="AppWindow.SafeAreaInsets"/> and <see cref="AppWindow.KeyboardInsets"/>.
    /// Only systems with such bars (Android, iOS) have a safe area; elsewhere the content always fills the window.
    /// </summary>
    public bool EdgeToEdge { get; init; }

    /// <summary>
    /// Opens the window hidden: it is open, its content is built and its code runs, but it is not on the screen until
    /// <see cref="AppWindow.Show"/> or <see cref="AppWindow.Activate"/>; <see cref="AppWindow.IsVisible"/> is
    /// <see langword="false"/> until then. The <see cref="State"/> and remembered placement apply when it is first
    /// shown. <see langword="false"/> by default.
    /// </summary>
    /// <remarks>A hidden window is an open window: the application does not end while it is open.</remarks>
    public bool Hidden { get => _options.Hidden; init => _options = _options with { Hidden = value }; }

    /// <summary>
    /// Whether the user's request to close the window (its close button, Alt+F4, Cmd+W, the taskbar's or the window
    /// manager's Close) hides it instead (<see cref="AppWindow.Hide"/>): the window stays open, with its content and
    /// state, until the application shows it again or closes it. <see cref="CanClose"/> and <see cref="CanCloseAsync"/>
    /// are not asked then, because nothing closes. <see cref="AppWindow.Close"/>, <see cref="App.Quit"/> and the
    /// system's requests to quit the application (Cmd+Q on macOS, a log-off on Windows) still close it, asking them
    /// first. <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    /// This is the application that stays in the tray: the window's close button puts it away, and a
    /// <see cref="TrayIcon"/>'s <see cref="TrayIcon.Activated"/> brings it back with <see cref="AppWindow.Activate"/>.
    /// </remarks>
    public bool HidesOnClose
    {
        get => _hiding is not null;
        init => _hiding = value ? new WindowHost.HideOnClose() : null;
    }

    private WindowHost.CloseHiding? _hiding;

    /// <summary>What the user's close request does instead of closing, if anything; created only by <see cref="HidesOnClose"/>.</summary>
    internal WindowHost.CloseHiding? Hiding => _hiding;

    /// <summary>The window's size, position and state as application state; one is created for it if none is given.</summary>
    public AppWindow? Control { get; init; }

    /// <summary>
    /// Asked before the window closes at anyone's request but the application's own tree: the user's (its close button,
    /// Alt+F4, Cmd+W), the application's (<see cref="AppWindow.Close"/>, <see cref="App.Quit"/>) and the system's (Cmd+Q
    /// or the Dock's Quit on macOS, a log-off on Windows). Returning <see langword="false"/> keeps it open.
    /// <see langword="null"/> (the default) lets it close. For a question that waits for the user, such as a dialog
    /// asking to save, use <see cref="CanCloseAsync"/> instead; a window has one or the other.
    /// </summary>
    public Func<bool>? CanClose
    {
        get => (_closing as WindowHost.SyncCloseQuestion)?.Question;
        init => SetCloseQuestion(value is null ? null : new WindowHost.SyncCloseQuestion(value));
    }

    /// <summary>
    /// <see cref="CanClose"/> as a conversation: asked in the window's scope, so it can show a dialog and await the
    /// answer (<c>CanCloseAsync = async () =&gt; await Dialog.Show(...) != ContentDialogResult.None</c>); the window closes
    /// if the task's result is <see langword="true"/>. A request that arrives while the question is being asked waits for
    /// the same answer instead of asking again. A failure goes to <see cref="App.OnUnhandledException"/> and keeps the
    /// window open.
    /// </summary>
    public Func<Task<bool>>? CanCloseAsync
    {
        get => (_closing as WindowHost.AsyncCloseQuestion)?.Question;
        init => SetCloseQuestion(value is null ? null : new WindowHost.AsyncCloseQuestion(value));
    }

    private WindowHost.CloseQuestion? _closing;

    /// <summary>What is asked before the window closes, if anything; created only by the two properties above.</summary>
    internal WindowHost.CloseQuestion? Closing => _closing;

    private void SetCloseQuestion(WindowHost.CloseQuestion? question)
    {
        if (question is not null && _closing is not null)
            throw new InvalidOperationException("A window has CanClose or CanCloseAsync, not both.");
        _closing = question;
    }

    /// <summary>
    /// The options the platform opens the window with. Each property above writes into them through its own
    /// <c>init</c>, so the window features of <see cref="WindowOptions"/> an application does not set are never asked for.
    /// </summary>
    internal WindowOptions ToOptions() => Control?.Binding.Apply(_options) ?? _options;
}

/// <summary>
/// An application. Derive from it, describe the main window in <see cref="MainWindow"/>, and start it
/// with <see cref="Run"/>.
/// </summary>
public abstract partial class App
{
    /// <summary>Describes the window the application opens at start.</summary>
    protected abstract Window MainWindow();

    /// <summary>Describes a window of the default size.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="content">Creates the root node, typically a component: <c>() =&gt; new Counter()</c>.</param>
    protected static Window Window(string title, Func<Node> content) => new(title, content);

    /// <summary>Describes a window.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="size">The initial content size, in logical pixels.</param>
    /// <param name="content">Creates the root node, typically a component: <c>() =&gt; new Counter()</c>.</param>
    protected static Window Window(string title, Size size, Func<Node> content) => new(title, size, content);

    /// <summary>
    /// Called on the UI thread with an exception that escaped asynchronous work: an asynchronous event
    /// handler, an asynchronous stream consumed through <see cref="Inbox.Consume{T}"/>, a callback
    /// registered on a scope's cancellation token. Cancellation of the work's own scope is not reported.
    /// </summary>
    /// <remarks>
    /// The default rethrows the exception, keeping its stack trace, so that it means what an exception
    /// thrown by a synchronous event handler means: it leaves the platform's callback, the event loop
    /// ends and <see cref="Run"/> throws. Override it to log or show the error and carry on instead.
    /// Errors of a <see cref="Command"/> and of a <see cref="Resource{T}"/> are not reported here: they
    /// are kept in their <c>Error</c> properties.
    /// </remarks>
    /// <param name="exception">The exception.</param>
    protected virtual void OnUnhandledException(Exception exception) =>
        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();

    /// <summary>
    /// Starts an application session on a platform without entering a blocking event loop, for hosts whose lifecycle
    /// is driven by the operating system (Android <c>Activity</c>, iOS <c>UIScene</c>, the browser). Call
    /// <see cref="AppSession.OpenMainWindow"/> once the platform is ready to create surfaces, and dispose the returned
    /// session when the host ends.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <param name="platform">The platform, supplied by a platform assembly.</param>
    /// <returns>The active session; dispose it to tear down open windows and uninstall the UI dispatcher.</returns>
    public static AppSession Start(App app, IPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(platform);

        if (s_session is not null)
            throw new InvalidOperationException("An application is already running.");
        var session = new Session(app, platform);
        try
        {
            session.Start();
        }
        catch
        {
            session.Stop();
            throw;
        }

        return new AppSession(session);
    }

    /// <summary>
    /// Runs an application on a platform: opens its main window once the platform is ready and returns
    /// when the event loop ends, which happens when the last window closes (unless a shown
    /// <see cref="TrayIcon"/> has <see cref="TrayIcon.KeepsApplicationRunning"/>) or when the platform is told to
    /// quit (<see cref="IPlatform.Quit"/>, or Cmd+Q on macOS). Windows still open at that point are closed
    /// and their trees torn down, and tray icons removed, before this method returns. On a platform without windows of
    /// its own (<see cref="IPlatform.HasWindows"/> is <see langword="false"/>) the application starts without a main
    /// window (see <see cref="OnStarted"/>) and runs until it quits or the platform's loop ends.
    /// </summary>
    /// <remarks>
    /// The calling thread is the UI thread while this runs: every <c>await</c> in application code
    /// resumes on it, state belongs to it, and exceptions from asynchronous work reach
    /// <see cref="OnUnhandledException"/> on it. Unmounting a component cancels its token and lets
    /// its methods finish. The event loop stops processing UI continuations when the application exits.
    /// </remarks>
    /// <param name="app">The application.</param>
    /// <param name="platform">The platform, supplied by a platform assembly.</param>
    /// <returns>The process exit code: what <see cref="Quit"/> was given, else zero.</returns>
    public static int Run(App app, IPlatform platform)
    {
        using AppSession session = Start(app, platform);
        platform.Run(session.OpenMainWindow);
        return session.ExitCode;
    }

    /// <summary>One run of an application: its open windows and the hooks it installs.</summary>
    internal sealed partial class Session(App app, IPlatform platform)
    {
        public App App => app;

        public IPlatform Platform => platform;

        private readonly List<WindowHost> _windows = [];
        private bool _opened; // The main window has opened: from then on, the last window to close ends the application.
        private bool _started; // The platform is ready: the main window has opened, or the application started without one.
        private UIDispatcher? _dispatcher;
        private Action<Exception>? _previousErrorHandler;
        private int _previousOwner;

        public void Start()
        {
            if (!app._showsInDock && platform.HasDock)
                platform.SetShowsInDock(false); // Stated before the application started.
            // The calling thread is the UI thread from here on: awaits resume on it, state belongs to it,
            // and unhandled asynchronous errors reach the application on it.
            _dispatcher = UIDispatcher.Install(platform, this, installContext: true);
            s_session = this;
            if (ThreadAccess.IsChecked)
                _previousOwner = ThreadAccess.Claim();
            _previousErrorHandler = AsyncErrors.Handler;
            AsyncErrors.Handler = app.OnUnhandledException;

            // Computations outside any window (an effect started by application code, say) are flushed in a frame of
            // any of the application's windows, or from the platform's queue while it has none.
            Reactive.WakeRequested = RequestAnyFrame;
            if (HotReload.IsSupported)
                HotReload.Attach(platform.Post, RequestAllFrames);
            // The system ending the application ends it here, inside the system's notice: nothing may run afterwards.
            platform.ObserveTermination(Stop);
        }

        private bool _stopping;
        private bool _stopped;

        public void Stop()
        {
            if (_stopped)
                return;
            _stopped = true;
            _stopping = true;
            // Every way the application ends comes here, so this is where a second platform learns it, before its
            // windows close.
            app.Ending?.Invoke();
            // The loop can end with windows open (Quit, or Cmd+Q on macOS). Closing them tears their
            // trees down and releases their platform windows, so nothing outlives Run. Windows on other platforms
            // close first, while the application's own are still open.
            if (_guests is { } guests)
            {
                for (int i = guests.Count - 1; i >= 0; i--)
                {
                    if (i < guests.Count)
                        guests[i].Close();
                }

                _guests = null;
            }

            for (int i = _windows.Count - 1; i >= 0; i--)
            {
                if (i < _windows.Count)
                    _windows[i].Close();
            }

            _windows.Clear();

            EndResidents();
            platform.ObserveTermination(null);
            LifecycleMonitor.Forget(platform);
            if (Reactive.WakeRequested == RequestAnyFrame)
                Reactive.WakeRequested = null;
            if (HotReload.IsSupported)
                HotReload.Detach();

            // The event loop has ended. No later application should receive this session's continuations.
            _dispatcher?.Uninstall();
            _dispatcher = null;
            StopObservingQuit();
            StopObservingOpenRequests();
            if (ReferenceEquals(s_session, this))
                s_session = null;
            AsyncErrors.Handler = _previousErrorHandler;
            if (ThreadAccess.IsChecked)
                ThreadAccess.Restore(_previousOwner);
        }

        public void OnReady()
        {
            if (_started || _stopping)
                return;
            _started = true;
            if (!platform.HasWindows)
            {
                StartedWithoutWindow();
                return;
            }

            WindowHost host = OpenMain();
            _opened = true;
            ObserveReopenFromStart();
            Started(host);
            ObserveOpenRequests();
        }

        /// <summary>Opens another window from the main window's description, at the system's request.</summary>
        public void OpenNewWindow()
        {
            if (_stopping)
                return;
            if (!_started)
            {
                OnReady();
                return;
            }

            if (platform.HasWindows)
                OpenMain();
        }

        /// <summary>Opens the main window from the application's description.</summary>
        private WindowHost OpenMain()
        {
            WindowHost host = WindowHost.Open(platform, app.MainWindow());
            host.Closed += OnWindowClosed;
            _windows.Add(host);
            OnMainWindowOpened(host);
            return host;
        }

        private void OnWindowClosed(WindowHost host)
        {
            _windows.Remove(host);
            if (_windows.Count > 0 || s_session != this)
                return;
            if (_stopping)
                return;
            if (_opened && KeptRunning())
                OnLastWindowClosed(); // The system's convention or a tray icon keeps the application running.
            else
                QuitIfIdle();
        }

        /// <summary>
        /// Registers an independently opened window with the running session: one on the session's platform takes part
        /// in the application's lifetime, one on another platform is only closed with the session.
        /// </summary>
        public void TrackWindow(WindowHost host)
        {
            if (_stopping || _stopped)
                return;
            if (!IsOwn(host))
            {
                if (_guests?.Contains(host) == true)
                    return;
                (_guests ??= []).Add(host);
                host.Closed += _onGuestClosed ??= OnGuestClosed;
                return;
            }

            if (_windows.Contains(host))
                return;
            host.Closed += OnWindowClosed;
            _windows.Add(host);
        }

        /// <summary>Opens the main window's description on another platform, as a window outside the application's lifetime.</summary>
        public WindowHost OpenGuest(IPlatform other)
        {
            if (ReferenceEquals(other, platform))
                throw new ArgumentException("The application's own platform opens its main window with ShowMainWindow.", nameof(other));
            if (_stopping)
                throw new InvalidOperationException("The application is ending.");
            WindowHost host = WindowHost.Open(other, app.MainWindow());
            TrackWindow(host);
            return host;
        }

        /// <summary>
        /// Whether a window is on the session's platform, and so one of the application's windows. A window on another
        /// platform (opened with <see cref="OpenGuest"/>, or from such a window) does not count for the application's
        /// lifetime, is not asked before quitting, and is not brought back when the user asks for the application.
        /// </summary>
        public bool IsOwn(WindowHost host) => ReferenceEquals(host.Platform, platform);

        private List<WindowHost>? _guests; // Open windows on other platforms, closed when the session stops.
        private Action<WindowHost>? _onGuestClosed;

        private void OnGuestClosed(WindowHost host) => _guests?.Remove(host);

        private bool _flushPosted;
        private Action? _flushPostedWork;

        /// <summary>
        /// Computations outside every window have work: a frame of one of the application's own windows runs it, since a
        /// flush is global. With none open (before the main window, on macOS after the last closed, on a platform without
        /// windows) it runs from the platform's queue, one post per wake: a window on another platform may not draw for a
        /// long time (a browser page in a background tab).
        /// </summary>
        private void RequestAnyFrame()
        {
            if (_windows.Count > 0)
            {
                _windows[0].RequestFlush();
                return;
            }

            if (_flushPosted || _stopping)
                return;
            _flushPosted = true;
            platform.Post(_flushPostedWork ??= FlushPosted);
        }

        private void FlushPosted()
        {
            _flushPosted = false;
            if (!_stopping)
                Reactive.Flush();
        }

        private void RequestAllFrames()
        {
            foreach (WindowHost host in _windows)
                host.RequestFlush();
            if (_guests is { } guests)
            {
                foreach (WindowHost host in guests)
                    host.RequestFlush();
            }
        }
    }
}
