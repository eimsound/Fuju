using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A running application session started by <see cref="App.Start"/>, for platforms whose event loop is owned by
/// the host rather than entered through <see cref="App.Run"/>. Disposing it tears down any open windows and
/// restores process-wide state.
/// </summary>
public sealed class AppSession : IDisposable
{
    private readonly App.Session _session;
    private bool _disposed;

    internal AppSession(App.Session session)
    {
        _session = session;
    }

    /// <summary>The exit code passed to <see cref="App.Quit"/>, or zero.</summary>
    public int ExitCode => _session.ExitCode;

    /// <summary>
    /// Opens the application's main window from <see cref="App.MainWindow"/> and calls <see cref="App.OnStarted"/>
    /// once the platform is ready. On a platform without windows of its own (<see cref="IPlatform.HasWindows"/> is
    /// <see langword="false"/>) it starts the application without one: it calls <see cref="App.OnStarted"/> outside
    /// every window. Calling it again does nothing.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The session has been disposed.</exception>
    public void OpenMainWindow()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _session.OnReady();
    }

    /// <summary>
    /// Opens another window from <see cref="App.MainWindow"/>, beside the windows already open, for a system that asks
    /// the application for a new window of its own accord: the user opens a new window of the application from iPadOS's
    /// menus, or the system brings back a window the application did not ask for. Before the main window has opened it
    /// opens the main window, as <see cref="OpenMainWindow"/> does. The window is one of the application's windows like
    /// any other: the application ends when the last of them closes. On a platform without windows of its own it opens
    /// nothing.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The session has been disposed.</exception>
    public void OpenNewWindow()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _session.OpenNewWindow();
    }

    /// <summary>
    /// Ends the session: raises <see cref="App.Ending"/>, tears down any open windows and restores process-wide state.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _session.Stop();
    }
}

public abstract partial class App
{
    private static Session? s_session; // One application runs at a time, on the UI thread.

    /// <summary>The application that is running (inside <see cref="Run"/>).</summary>
    /// <exception cref="InvalidOperationException">No application is running: before <see cref="Run"/>, after it returned, or in a test that mounts a tree without one.</exception>
    public static App Current => s_session?.App ??
        throw new InvalidOperationException("No application is running: App.Current is read while App.Run runs.");

    /// <summary>
    /// Called once, on the UI thread, when the application has started: the platform is ready and the main window is
    /// open (its content built, its first frame not yet shown). Code here runs in the main window's scope, as its
    /// <c>Build</c> does: <see cref="AppWindow.Current"/> is the main window, and an <c>await</c> resumes on the UI thread
    /// for as long as the main window is open. The default does nothing.
    /// </summary>
    /// <remarks>
    /// <para>Load what the application needs and open further windows here; the main window's description is <see cref="MainWindow"/>.</para>
    /// <para>
    /// On a platform without windows of its own (<see cref="IPlatform.HasWindows"/> is <see langword="false"/>, a server
    /// whose windows are other platforms'), no main window opens: this runs outside every window, as code after the last
    /// window closed does. <see cref="AppWindow.Current"/> throws there; an <c>await</c> resumes on the UI thread until the
    /// application ends; an effect started here runs again when its state changes, with or without a window open. A
    /// dialog and a file picker without an owner throw there, as anywhere outside a window: they are shown from a window's
    /// code, such as one opened with <see cref="OpenMainWindow(IPlatform)"/>. The menu bar, tray icons, notifications and
    /// links are the platform's, and where it has none their <c>IsSupported</c> is <see langword="false"/>.
    /// </para>
    /// </remarks>
    protected virtual void OnStarted()
    {
    }

    /// <summary>
    /// Asks every window to close as its close button would (each window's <see cref="Window.CanClose"/> or
    /// <see cref="Window.CanCloseAsync"/>, the most recently opened first, one at a time) and, if all agree, ends the
    /// application: the windows close and <see cref="Run"/> returns. If one refuses, nothing closes and the task's
    /// result is <see langword="false"/>. Quitting while a quit is being asked returns the same task. Cmd+Q and the
    /// Dock's Quit on macOS, and a log-off on Windows, come here when any window has a question to ask.
    /// </summary>
    /// <param name="exitCode">What <see cref="Run"/> returns, the process's exit code, if the application quits.</param>
    /// <returns>Whether the application is quitting.</returns>
    public Task<bool> Quit(int exitCode = 0) => Running.Quit(exitCode);

    /// <summary>
    /// Whether the application ends when its last window closes on a system whose convention is to keep it running
    /// (macOS, where it otherwise stays in the Dock until the user quits it). Override it to return
    /// <see langword="true"/> for a utility that has nothing to do without its window. On Windows, Linux and the web the
    /// application ends with its last window either way, unless a shown <see cref="TrayIcon"/> has
    /// <see cref="TrayIcon.KeepsApplicationRunning"/>. <see langword="false"/> by default.
    /// </summary>
    protected virtual bool QuitsWithLastWindow => false;

    /// <summary>
    /// Whether the application has a window open (shown or hidden): <see langword="false"/> while it runs without one, on
    /// macOS after its last window closed or kept alive by a tray icon elsewhere, and while no application runs.
    /// <see cref="OnLastWindowClosed"/> and <see cref="OnWindowReopened"/> are called when it changes. Not tracked.
    /// </summary>
    public bool HasOpenWindows => s_session is { } session && session.App == this && session.HasWindows;

    /// <summary>
    /// Called on the UI thread when the application's last window has closed and the application runs on without one (on
    /// macOS by default, elsewhere while a tray icon keeps it running); outside every window's code. The default does
    /// nothing. An application that lives in the menu bar sets <see cref="ShowsInDock"/> to <see langword="false"/> here.
    /// </summary>
    protected virtual void OnLastWindowClosed()
    {
    }

    /// <summary>
    /// Called on the UI thread when a window opens while the application had none: the main window opened again by
    /// <see cref="ShowMainWindow"/> or by a click on the Dock icon on macOS. It runs in the new main window's scope,
    /// before the window is brought to the front. The default does nothing.
    /// </summary>
    protected virtual void OnWindowReopened()
    {
    }

    /// <summary>
    /// Brings the main window to the user: activates it (<see cref="AppWindow.Activate"/>) if it is open, shown or
    /// hidden, and otherwise opens it again from <see cref="MainWindow"/>, with the state the application keeps (its
    /// <see cref="Window.Control"/> and its components' own state are whatever the description gives), and brings it to
    /// the front. What a tray icon's "Show" and a click on the Dock icon do. On a platform without windows of its own
    /// (<see cref="IPlatform.HasWindows"/> is <see langword="false"/>) it does nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">This application is not running.</exception>
    public void ShowMainWindow() => Running.ShowMainWindow();

    /// <summary>
    /// Opens the window <see cref="MainWindow"/> describes on another platform beside the application's own, for a
    /// platform package that shows the application somewhere else as well (in a browser, say); call it while the
    /// application runs, typically from <see cref="OnStarted"/>. The other platform runs its work on the UI thread through
    /// the main window's <see cref="AppWindow.Post"/> (on a platform without windows of its own, through that platform's
    /// <see cref="IPlatform.Post"/>), and its window has its own text system, clipboard, appearance and input.
    /// </summary>
    /// <remarks>
    /// The window, and every window opened from it (<see cref="WindowHost.OpenWindow"/>, a window declared with
    /// <see cref="UI.ShowWindow"/>, its popups), stays on that platform. Such windows are outside the application's
    /// lifetime: closing them never ends the application or calls <see cref="OnLastWindowClosed"/>; while only they are
    /// open the application behaves as if it had no window (<see cref="HasOpenWindows"/> is <see langword="false"/>);
    /// <see cref="Quit"/> does not ask them <see cref="Window.CanClose"/> or <see cref="Window.CanCloseAsync"/>; and
    /// <see cref="ShowMainWindow"/> and a click on the Dock icon do not bring them forward. They are closed, and their
    /// scopes disposed, when the application ends, after <see cref="Ending"/> and before the application's own windows.
    /// The package may lay text out and decode images with the application's platform's <see cref="TextSystem"/> and
    /// <see cref="ImageDecoder"/>. Settings, tray icons and the menu bar stay the application's
    /// platform's; a link opened (<see cref="UriLauncher"/>), a notification shown (<see cref="SystemNotification"/>) or
    /// a stored item restored (<see cref="StorageItem.RestoreAsync"/>) from such a window's code goes to its platform
    /// where that platform offers it.
    /// </remarks>
    /// <param name="platform">The other platform, supplied by a platform package.</param>
    /// <returns>The window opened.</returns>
    /// <exception cref="ArgumentException"><paramref name="platform"/> is the application's own platform.</exception>
    /// <exception cref="InvalidOperationException">This application is not running, or is ending.</exception>
    public WindowHost OpenMainWindow(IPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(platform);
        return Running.OpenGuest(platform);
    }

    /// <summary>
    /// The text system of the platform the application runs on, the very instance its own windows lay text out with, for
    /// a platform package that shows the application on another platform (<see cref="OpenMainWindow(IPlatform)"/>) and
    /// measures with the system's fonts what its own text system lacks (Chinese, Japanese, Korean, emoji). Reachable
    /// while the application runs, with or without a window open.
    /// </summary>
    /// <remarks>
    /// Like every text system it is called on the UI thread only. Windows of several platforms may shape with it in the
    /// same frame: each window's frame runs to its end before the next one's starts, as for several windows of one
    /// platform. Its <see cref="Typography.FontId"/> values are its own numbers. The core gives it the fonts the
    /// application loads (<see cref="Theming.FontFamily.FromBytes"/>), so a text system that forwards to it does not
    /// forward <see cref="Typography.ITextSystem.AddFont"/>. It stays usable until the application has ended: the
    /// application's windows on other platforms are closed (see <see cref="Ending"/>) before the platform that owns it
    /// is disposed, which the generated <c>Main</c> does after <see cref="Run"/> returns, and a host that called
    /// <see cref="Start"/>, such as the web's, after <see cref="AppSession.Dispose"/>. Read it once while the
    /// application runs and keep the instance; reading it after the application has ended throws.
    /// </remarks>
    /// <exception cref="InvalidOperationException">This application is not running.</exception>
    public Typography.ITextSystem TextSystem => Running.Platform.TextSystem;

    /// <summary>
    /// The image decoder of the platform the application runs on (<see cref="IPlatform.ImageDecoder"/>), the very instance
    /// its own windows decode with, or <see langword="null"/> where that platform has none; for a platform package that
    /// shows the application on another platform (<see cref="OpenMainWindow(IPlatform)"/>) and decodes its windows'
    /// images with the system's decoder. Reachable while the application runs, with or without a window open.
    /// </summary>
    /// <remarks>
    /// It is called as <see cref="Imaging.IImageDecoder"/> states: its synchronous methods on thread-pool threads, never
    /// on the UI thread, and from several at once. Fuju's platforms do not dispose their decoder when they are disposed.
    /// Read it once while the application runs and keep the instance; reading it after the application has ended throws.
    /// </remarks>
    /// <exception cref="InvalidOperationException">This application is not running.</exception>
    public Imaging.IImageDecoder? ImageDecoder => Running.Platform.ImageDecoder;

    /// <summary>
    /// Raised on the UI thread when the application ends, before the windows still open close, for a platform package that
    /// shows the application on another platform (<see cref="OpenMainWindow(IPlatform)"/>) and tells its user so (a last
    /// message to a browser page while the connection is open) rather than that one window was closed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The application ends the same way whatever ends it: <see cref="Quit"/>, its last window closing where that ends
    /// it, the system's own quit request (Cmd+Q on macOS), the system ending it (see below), the event loop ending
    /// otherwise, or <see cref="AppSession.Dispose"/>. In that order: this event is raised; the windows on other platforms close, the
    /// most recently opened first (each <see cref="IPlatformWindow.Close"/>, then their trees are torn down), so a
    /// package that has seen the event knows why its windows close; the application's own windows close; tray icons are
    /// removed; awaits in the application's code that have not resumed never do; and <see cref="Current"/> throws from
    /// then on. Under <see cref="Run"/> the event loop has already ended, so an action posted to the UI thread (through
    /// <see cref="AppWindow.Post"/>, say) from a handler does not run. Last, after <see cref="Run"/> returns or <see cref="AppSession.Dispose"/>
    /// has, the application's platform is disposed with its text system. A window closed before the event (by the
    /// application's code, by the package, or the application's own last window whose closing ends it) was not closed by
    /// the end of the application.
    /// </para>
    /// <para>
    /// <b>When the system ends the application.</b> Where the system says so, the application ends inside the system's
    /// notice, in the order above, and the process may be gone as soon as the handlers and the windows' clean-up have
    /// returned: save what must be kept synchronously, within a second or two. The notices are: the end of the user's
    /// session on macOS (a log-out, restart or shutdown) and on Windows (<c>WM_ENDSESSION</c>); on Linux the end of the
    /// session where the desktop's portal announces it; <c>SIGTERM</c>, <c>SIGINT</c> and <c>SIGHUP</c> on macOS and
    /// Linux, after which <see cref="Run"/> returns; on iOS the user removing the application from the switcher while it
    /// runs (<c>applicationWillTerminate:</c>); on the web the page being unloaded (<c>pagehide</c>).
    /// </para>
    /// <para>
    /// <b>No system promises the notice.</b> iOS and Android end an application in the background without one, a browser
    /// discards a hidden tab without one, and on every system a process can be killed outright (a forced quit, the
    /// computer losing power). What must survive is saved when it changes, or when <see cref="AppLifecycle.State"/>
    /// drops to <see cref="AppState.Background"/>, which every system reports before it may end the application; this
    /// event is for what is only worth doing at the end.
    /// </para>
    /// <para>
    /// The handlers stay subscribed after the application has ended. An exception thrown by one leaves the end of the
    /// application as an exception thrown by a window's tear-down does.
    /// </para>
    /// </remarks>
    public event Action? Ending;

    /// <summary>The session of this application, which must be running.</summary>
    private Session Running =>
        s_session is { } session && session.App == this ? session : throw new InvalidOperationException("This application is not running.");

    private bool _showsInDock = true;

    /// <summary>
    /// On macOS, whether the application is shown in the Dock, the application switcher (Cmd+Tab) and, while it is in
    /// front, the menu bar; <see langword="true"/> by default. Set it before the application runs (in the constructor) to
    /// start out of the Dock, or while it runs to change it. Out of the Dock (AppKit's accessory activation policy) the
    /// application has no Dock icon and no menu bar of its own, and the Dock's reopen request cannot come; its windows
    /// still show, and <see cref="AppWindow.Activate"/> still brings one to the front when the user asks through a tray
    /// icon or a notification. On Windows, Linux and the web, where an application is shown by its windows, setting it
    /// does nothing and it reads <see langword="true"/> while the application runs.
    /// </summary>
    public bool ShowsInDock
    {
        get => RunningPlatform is { HasDock: false } ? true : _showsInDock;
        set
        {
            if (_showsInDock == value)
                return;
            _showsInDock = value;
            if (s_session is { } session && session.App == this && session.Platform.HasDock)
                session.Platform.SetShowsInDock(value);
        }
    }

    /// <summary>The platform of the running application, if one runs.</summary>
    internal static IPlatform? RunningPlatform => s_session?.Platform;

    /// <summary>
    /// The platform that serves a system service (<typeparamref name="T"/>) to the code running now: the platform of the
    /// window it runs in when that platform offers the service, so that a window on another platform than the
    /// application's (<see cref="OpenMainWindow(IPlatform)"/>) is served by its own; otherwise the running application's
    /// platform, or with none the window's or the UI dispatcher's.
    /// </summary>
    internal static T? WindowService<T>()
        where T : class =>
        WindowHost.Ambient?.Platform as T ?? (RunningPlatform ?? WindowHost.Ambient?.Platform ?? UIDispatcher.Current?.Platform) as T;

    /// <summary>A window with <see cref="Window.CanClose"/> or <see cref="Window.CanCloseAsync"/> opened.</summary>
    internal static void OnCloseQuestionOpened(WindowHost host) => s_session?.OnCloseQuestionOpened(host);

    /// <summary>Registers a top-level window opened via <see cref="WindowHost.OpenWindow"/> with the active session.</summary>
    internal static void TrackWindow(WindowHost host) => s_session?.TrackWindow(host);

    /// <summary>
    /// Something the application shows outside its windows (a <see cref="TrayIcon"/>): it may keep the application
    /// running after the last window has closed, and it is removed when the application ends. Abstract, so that an
    /// application that has none keeps none of their code.
    /// </summary>
    internal abstract class Resident
    {
        /// <summary>Whether the application keeps running without a window while this exists.</summary>
        internal abstract bool KeepsRunning { get; }

        /// <summary>The application is ending: remove what is shown.</summary>
        internal abstract void OnApplicationEnding();

        /// <summary>The application opened a window from its main window's description.</summary>
        internal virtual void OnMainWindowOpened(WindowHost host)
        {
        }
    }

    /// <summary>Registers a resident with the running application, if one runs.</summary>
    internal static void AddResident(Resident resident) => s_session?.AddResident(resident);

    /// <summary>Unregisters a resident; the application ends if it was all that kept it running.</summary>
    internal static void RemoveResident(Resident resident) => s_session?.RemoveResident(resident);

    /// <summary>A resident's <see cref="Resident.KeepsRunning"/> may have changed; the application ends if nothing keeps it running.</summary>
    internal static void OnResidentChanged() => s_session?.QuitIfIdle();

    /// <summary>
    /// A window was hidden or shown again (<see cref="AppWindow.IsVisible"/>). A hidden window stays among the open
    /// windows, so the application does not end; the first one hidden starts routing the system's requests to show the
    /// application (a click on its Dock icon on macOS) to its hidden windows.
    /// </summary>
    internal static void OnWindowVisibilityChanged(WindowHost host, bool visible) => s_session?.OnVisibilityChanged(host, visible);

    internal sealed partial class Session
    {
        private List<WindowHost>? _asking; // Open windows that ask before they close, in the order they opened.
        private QuitRoute? _quitRoute; // Set while the platform's quit requests come to Quit.
        private Task<bool>? _quitting;
        private List<Resident>? _residents;
        private List<WindowHost>? _hidden; // Open windows that are hidden, in the order they were hidden.

        public void AddResident(Resident resident) => (_residents ??= []).Add(resident);

        public void RemoveResident(Resident resident)
        {
            if (_residents is not null && _residents.Remove(resident))
                QuitIfIdle();
        }

        /// <summary>Ends the event loop when no window is open and no resident keeps the application running.</summary>
        public void QuitIfIdle()
        {
            if (_opened && _windows.Count == 0 && !KeptRunning())
                platform.Quit();
        }

        public bool HasWindows => _windows.Count > 0;

        public bool KeptRunning()
        {
            if (platform.RunsWithoutWindows && !app.QuitsWithLastWindow)
                return true; // The system's convention (macOS): the application runs on until the user quits it.
            if (_residents is { } residents)
            {
                for (int i = 0; i < residents.Count; i++)
                {
                    if (residents[i].KeepsRunning)
                        return true;
                }
            }

            return false;
        }

        /// <summary>A main window opened: every resident is told.</summary>
        private void OnMainWindowOpened(WindowHost host)
        {
            if (_residents is not { } residents)
                return;
            for (int i = 0; i < residents.Count; i++)
                residents[i].OnMainWindowOpened(host);
        }

        /// <summary>The application ends: every resident removes what it shows.</summary>
        private void EndResidents()
        {
            if (_residents is not { } residents)
                return;
            _residents = null;
            for (int i = residents.Count - 1; i >= 0; i--)
                residents[i].OnApplicationEnding();
        }

        public void OnVisibilityChanged(WindowHost host, bool visible)
        {
            if (!IsOwn(host))
                return; // The user's request for the application never brings back a window on another platform.
            if (visible)
            {
                _hidden?.Remove(host);
                return;
            }

            _hidden ??= [];
            _reopenRoute ??= new PlatformReopenRoute(this);

            if (_hidden.Contains(host))
                return;
            _hidden.Add(host);
            host.Closed += closed => _hidden?.Remove(closed);
        }

        /// <summary>
        /// The user asked for the application while none of its windows shows (its Dock icon on macOS): the main window
        /// comes forward if it is hidden, else the window hidden last. Whether one did.
        /// </summary>
        private bool Reopen()
        {
            if (_windows.Count == 0 && _opened)
            {
                ShowMainWindow(); // macOS: the application ran on without a window; the Dock icon opens it again.
                return true;
            }

            if (_hidden is not { Count: > 0 } hidden)
                return false;
            WindowHost host = _windows.Count > 0 && hidden.Contains(_windows[0]) ? _windows[0] : hidden[^1];
            host.AppWindow.Activate();
            return true;
        }

        /// <summary>Routes the system's reopen request to the application from the start, where the application runs without windows.</summary>
        public void ObserveReopenFromStart()
        {
            if (platform.RunsWithoutWindows)
                _reopenRoute ??= new PlatformReopenRoute(this);
        }

        public void ShowMainWindow()
        {
            if (!platform.HasWindows)
                return; // The application has no window of its own to show.
            if (_windows.Count > 0)
            {
                _windows[0].AppWindow.Activate();
                return;
            }

            WindowHost host = OpenMain();
            Scope.Activation activation = host.RootScope.Enter();
            WindowHost? outer = WindowHost.EnterHandling(host);
            try
            {
                app.OnWindowReopened();
            }
            finally
            {
                WindowHost.ExitHandling(outer);
                Scope.Exit(activation);
            }

            if (!host.IsClosed)
                host.AppWindow.Activate();
        }

        /// <summary>The last window closed and the application runs on: the application is told.</summary>
        private void OnLastWindowClosed()
        {
            Scope.Activation activation = Scope.EnterNone();
            try
            {
                app.OnLastWindowClosed();
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        private void StopObservingReopen()
        {
            _reopenRoute?.Stop();
            _reopenRoute = null;
            _hidden = null;
        }

        private ReopenRoute? _reopenRoute;

        /// <summary>The platform's requests to show the application, routed to its hidden windows; abstract so that an application that never hides a window keeps none of it.</summary>
        private abstract class ReopenRoute
        {
            public abstract void Stop();
        }

        private sealed class PlatformReopenRoute : ReopenRoute
        {
            private readonly IPlatform _platform;

            public PlatformReopenRoute(Session session)
            {
                _platform = session.Platform;
                _platform.ObserveReopenRequests(session.Reopen);
            }

            public override void Stop() => _platform.ObserveReopenRequests(null);
        }

        /// <summary>The main window is open: the application's start-up hook runs in its scope.</summary>
        private void Started(WindowHost main)
        {
            Scope.Activation activation = main.RootScope.Enter();
            WindowHost? outer = WindowHost.EnterHandling(main);
            try
            {
                app.OnStarted();
            }
            finally
            {
                WindowHost.ExitHandling(outer);
                Scope.Exit(activation);
            }
        }

        /// <summary>The platform is ready and has no windows of its own: the application's start-up hook runs outside every window.</summary>
        private void StartedWithoutWindow()
        {
            Scope.Activation activation = Scope.EnterNone();
            try
            {
                app.OnStarted();
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        private void StopObservingQuit()
        {
            StopObservingReopen();
            _quitRoute?.Stop();
            _quitRoute = null;
            _asking = null;
        }

        public void OnCloseQuestionOpened(WindowHost host)
        {
            if (!IsOwn(host))
                return; // Quitting does not ask a window on another platform: whoever could answer may not be there.
            (_asking ??= []).Add(host);
            host.Closed += closed => _asking?.Remove(closed);
            _quitRoute ??= new PlatformQuitRoute(this);
        }

        /// <summary>What <see cref="Run"/> returns.</summary>
        public int ExitCode { get; private set; }

        public Task<bool> Quit(int exitCode = 0)
        {
            if (_quitting is { IsCompleted: false } quitting)
                return quitting;
            Scope.Activation activation = Scope.EnterNone(); // Resumes on the UI thread whatever window asked.
            try
            {
                _quitting = AskAndQuit(exitCode);
            }
            finally
            {
                Scope.Exit(activation);
            }

            return _quitting;
        }

        private async Task<bool> AskAndQuit(int exitCode)
        {
            if (_asking is { } asking)
            {
                WindowHost[] windows = asking.ToArray();
                for (int i = windows.Length - 1; i >= 0; i--)
                {
                    WindowHost host = windows[i];
                    if (!host.IsClosed && !await host.AskToClose())
                        return false;
                }
            }

            ExitCode = exitCode;
            platform.Quit(); // Stop closes what is still open, without asking again.
            return true;
        }

        /// <summary>The platform's quit requests, routed to <see cref="Quit"/>; abstract so that an application whose windows never ask keeps none of it.</summary>
        private abstract class QuitRoute
        {
            public abstract void Stop();
        }

        private sealed class PlatformQuitRoute : QuitRoute
        {
            private readonly IPlatform _platform;

            public PlatformQuitRoute(Session session)
            {
                _platform = session.Platform;
                _platform.ObserveQuitRequests(() => _ = session.Quit());
            }

            public override void Stop() => _platform.ObserveQuitRequests(null);
        }
    }
}
