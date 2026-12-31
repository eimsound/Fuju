using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography;
using Fuju.Windows.Win32;

namespace Fuju.Windows;

/// <summary>
/// The <see cref="IPlatform"/> of Windows: Win32 windows whose content is drawn by
/// <see cref="Direct3D.D3D11Renderer"/>, a message loop, and frames paced by the compositor clock.
/// </summary>
/// <remarks>
/// <para>
/// <b>Threads.</b> The thread that creates the platform is its UI thread: every member except
/// <see cref="Post"/> must be called on it, and its windows belong to it. Creating the platform makes the
/// process per-monitor DPI aware (v2), and the UI thread too, in case the process's awareness had already
/// been fixed otherwise. The platform neither needs nor creates a console.
/// </para>
/// <para>
/// <b>Frames.</b> <see cref="IPlatformWindow.RequestFrame"/> wakes a pacing thread that waits for the next
/// tick of the compositor clock and posts one message to the UI thread, which delivers
/// <see cref="IWindowEvents.OnFrame"/> to every window that asked. When no window has asked, nothing runs:
/// the pacing thread is blocked on an event and the UI thread in <c>GetMessage</c>.
/// </para>
/// <para>
/// <b>Errors.</b> Exceptions thrown by the application inside platform callbacks (<see cref="IWindowEvents"/>,
/// posted actions, the <c>onReady</c> callback of <see cref="Run"/>) never reach native code: the first one
/// stops the message loop and is rethrown, with its original stack trace, by <see cref="Run"/>.
/// </para>
/// </remarks>
public sealed unsafe partial class WindowsPlatform : IPlatform, IPlatformScrollBarWatch, IPlatformSettingsStore, IPlatformTrayIcons, IPlatformNotifications, IPlatformUriLauncher, IPlatformOpenRequests, IDisposable
{
    /// <summary>Posted to the message window to deliver the ready callback of <see cref="Run"/>.</summary>
    private const uint MessageReady = User32.WM_APP + 1;

    /// <summary>Posted to the message window when posted actions are waiting.</summary>
    private const uint MessagePosted = User32.WM_APP + 2;

    /// <summary>Posted by the frame pacer at a display refresh; the LPARAM is the time.</summary>
    private const uint MessageTick = User32.WM_APP + 3;

    private readonly ITextSystem? _givenTextSystem;
    private DirectWriteTextSystem? _ownTextSystem;
    private readonly SystemFallbacks _forcedFallbacks;
    private readonly uint _threadId;
    private readonly List<Win32Window> _windows = [];
    private Win32Window[] _tickTargets = new Win32Window[4];
    private readonly Lock _postLock = new();
    private readonly Queue<Action> _posted = new();
    private bool _drainPending;
    private GCHandle _self;
    private nint _messageWindow;
    private FramePacer? _pacer;
    private IDisposable? _notifications; // Typed as IDisposable so that Dispose, which every application calls, keeps none of the notifications' code.
    private bool _tickPending;
    private bool _running;
    private bool _stopping;
    private bool _disposed;
    private Action? _onReady;
    private ExceptionDispatchInfo? _pendingError;
    private Win32Clipboard? _clipboard;
    private nint _cloakHook;
    private Action? _appearanceChanged;
    private SystemAppearance _reportedAppearance;

    /// <summary>Creates the platform on the calling thread, which becomes its UI thread.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, which stays the caller's to dispose, or
    /// <see langword="null"/> for a <see cref="DirectWriteTextSystem"/> that the platform creates on first
    /// use and disposes with itself.
    /// </param>
    public WindowsPlatform(ITextSystem? textSystem = null)
        : this(textSystem, SystemFallbacks.None)
    {
    }

    /// <summary>
    /// Creates the platform with the routes of a system that lacks some of Windows 11's capabilities taken whether or not
    /// this one has them, for tests.
    /// </summary>
    internal WindowsPlatform(ITextSystem? textSystem, SystemFallbacks forcedFallbacks)
    {
        _givenTextSystem = textSystem;
        _forcedFallbacks = forcedFallbacks;
        _threadId = Kernel32.GetCurrentThreadId();

        // Per-monitor v2: the client area is measured in device pixels and WM_DPICHANGED arrives when the
        // window moves to a monitor with another scale. Setting the process's awareness fails if it has
        // already been set (by a manifest, an earlier call, or the session); the thread's awareness, which
        // windows take when they are created, is set regardless.
        User32.SetProcessDpiAwarenessContext(User32.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        User32.SetThreadDpiAwarenessContext(User32.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

        WindowClass.EnsureRegistered();
        _self = GCHandle.Alloc(this);
        fixed (char* className = WindowClass.Name)
        {
            _messageWindow = User32.CreateWindowExW(0, className, null, 0, 0, 0, 0, 0, User32.HWND_MESSAGE, 0,
                Kernel32.GetModuleHandleW(null), (void*)GCHandle.ToIntPtr(_self));
        }
        if (_messageWindow == 0)
        {
            int error = Marshal.GetLastPInvokeError();
            _self.Free();
            throw new InvalidOperationException("Could not create the platform's message window (error " + error.ToString() + ").");
        }

        // Cloaking (another virtual desktop, a window the shell hides) of this thread's windows, delivered through
        // its message loop. Presenting to a cloaked window does not report occlusion, so frames would go on. Without
        // the hook (zero when it could not be set) the windows still notice: each reads its cloaked state before a
        // frame, and only then runs a timer of its own while a frame waits for the cloak to end.
        if ((forcedFallbacks & SystemFallbacks.CloakEvents) == 0)
        {
            _cloakHook = User32.SetWinEventHook(User32.EVENT_OBJECT_CLOAKED, User32.EVENT_OBJECT_UNCLOAKED, 0, &OnCloakEvent,
                Kernel32.GetCurrentProcessId(), _threadId, User32.WINEVENT_OUTOFCONTEXT);
        }
    }

    /// <summary>A window of the UI thread was cloaked or uncloaked.</summary>
    [UnmanagedCallersOnly]
    private static void OnCloakEvent(nint hook, uint winEvent, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (objectId != User32.OBJID_WINDOW || window == 0)
            return;
        nint owner = User32.GetWindowLongPtrW(window, User32.GWLP_USERDATA);
        if (owner == 0)
            return;
        try
        {
            // The events can arrive late and out of order (windows are cloaked while they are created): the state
            // is read again rather than taken from the event.
            if (GCHandle.FromIntPtr(owner).Target is Win32Window target)
                target.OnCloakChanged(Dwmapi.IsCloaked(window));
        }
        catch (Exception e)
        {
            WindowClass.Report(owner, e);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Unless one was passed to the constructor, this is a <see cref="DirectWriteTextSystem"/> owned by the
    /// platform and created by the first read.
    /// </remarks>
    public ITextSystem TextSystem
    {
        get
        {
            if (_givenTextSystem is not null)
                return _givenTextSystem;
            RequireUiThread();
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _ownTextSystem ??= new DirectWriteTextSystem(
                withoutFactory8: (_forcedFallbacks & SystemFallbacks.TextFactory) != 0,
                withoutDeviceContext7: (_forcedFallbacks & SystemFallbacks.ColorGlyphDrawing) != 0) { DrawsColorGlyphsInBackground = true };
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Text, HTML and other formats, and images on the Win32 clipboard, owned by the platform's message window. Every
    /// operation completes before it returns; opening the clipboard is retried for a short while when another
    /// process holds it (see <see cref="Win32Clipboard"/>).
    /// </remarks>
    public IClipboard? Clipboard
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _clipboard ??= new Win32Clipboard(_messageWindow);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A <see cref="Imaging.WicDecoder"/>, created on first use. It holds no per-platform state (WIC's factory is
    /// shared by the process), so it stays usable after the platform is disposed.
    /// </remarks>
    public Fuju.Imaging.IImageDecoder? ImageDecoder => SharedImageDecoder.Instance;

    /// <summary>The decoder, in a class of its own so that a platform that never decodes keeps not even a field for it.</summary>
    private static class SharedImageDecoder
    {
        public static readonly Imaging.WicDecoder Instance = new();
    }

    /// <inheritdoc />
    /// <remarks><see cref="KeyModifiers.Control"/>: Windows' own shortcuts use <c>Ctrl</c>.</remarks>
    public KeyModifiers PrimaryModifier => KeyModifiers.Control;

    /// <inheritdoc />
    /// <remarks>On Windows a context menu opens when the secondary button is released (<c>WM_CONTEXTMENU</c> follows <c>WM_RBUTTONUP</c>).</remarks>
    public bool OpensContextMenuOnRelease => true;

    /// <inheritdoc />
    public ScrollProfile WheelScrollProfile => ScrollProfile.Windows;

    /// <inheritdoc />
    /// <remarks>
    /// Dark from the <c>AppsUseLightTheme</c> registry value (the app mode chosen in Settings), the accent from the
    /// shell's accent palette (the colorization colour where there is none), "Always show scrollbars" from the
    /// accessibility key (read once a scroll bar asks via <see cref="IPlatformScrollBarWatch"/>), high contrast from
    /// <c>SPI_GETHIGHCONTRAST</c> with the contrast theme's system colours (<c>GetSysColor</c>), and reduced motion from
    /// <c>SPI_GETCLIENTAREAANIMATION</c>; see <see cref="Win32Appearance"/>.
    /// </remarks>
    public SystemAppearance Appearance => ReadCurrentAppearance();

    /// <inheritdoc/>
    /// <remarks>The longer of <paramref name="original"/> and "Dismiss notifications after" (<c>SPI_GETMESSAGEDURATION</c>).</remarks>
    public TimeSpan RecommendedTimeout(TimeSpan original, Fuju.Accessibility.TimeoutContent content)
    {
        TimeSpan user = Win32Settings.MessageDuration();
        return user > original ? user : original;
    }

    /// <inheritdoc />
    /// <remarks>A string value in the registry; see <see cref="Win32AppSettings"/>.</remarks>
    public string? ReadSetting(string key) => Win32AppSettings.Read(key);

    /// <inheritdoc />
    public void WriteSetting(string key, string? value) => Win32AppSettings.Write(key, value);

    /// <inheritdoc/>
    /// <remarks>
    /// The small-icon size (<c>SM_CXSMICON</c>) at the primary monitor's DPI, where the taskbar with the notification
    /// area is.
    /// </remarks>
    public PixelSize TrayIconPixelSize
    {
        get
        {
            int size = Win32TrayIcon.IconSize(out _);
            return new PixelSize(size, size);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The primary monitor's DPI over 96.</remarks>
    public float TrayIconScale
    {
        get
        {
            Win32TrayIcon.IconSize(out float scale);
            return scale;
        }
    }

    /// <inheritdoc/>
    /// <remarks>An icon in the taskbar's notification area, with a hidden window of its own; see <see cref="Win32TrayIcon"/>.</remarks>
    public IPlatformTrayIcon CreateTrayIcon(ITrayIconEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new Win32TrayIcon(this, events);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <see langword="true"/> until setting up the notification centre for the application has failed; see
    /// <see cref="Win32Notifications"/>.
    /// </remarks>
    public bool CanShowNotifications => _notifications is not Win32Notifications { IsAvailable: false };

    /// <inheritdoc/>
    /// <remarks>
    /// A toast in the notification centre under the executable's name and icon. The first one registers the
    /// application for the current user under <c>HKEY_CURRENT_USER\Software\Classes\AppUserModelId</c>, with a copy
    /// of the icon as <c>%LOCALAPPDATA%\&lt;id&gt;\NotificationIcon.png</c>; disposing the platform removes both when no
    /// notification of the application is left in the notification centre. See <see cref="Win32Notifications"/>.
    /// </remarks>
    public IPlatformNotification? ShowNotification(string title, string? body, INotificationEvents events) =>
        ShowNotification(new NotificationRequest(title) { Body = body }, events);

    /// <inheritdoc/>
    public IPlatformNotification? ShowNotification(NotificationRequest request, INotificationEvents events)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(events);
        return RequireNotifications().Show(request, events);
    }

    /// <inheritdoc/>
    public bool ShowsNotificationImages => true;

    /// <inheritdoc/>
    /// <remarks>Five, the most a toast takes.</remarks>
    public int MaximumNotificationButtons => Win32Notifications.MaximumButtons;

    /// <inheritdoc/>
    public PixelSize NotificationImagePixelSize => new(Win32Notifications.ImagePixels, Win32Notifications.ImagePixels);

    /// <inheritdoc/>
    /// <remarks>A PNG in the application's folder of local application data; see <see cref="Win32Notifications"/>.</remarks>
    public object? PrepareNotificationImage(DecodedImage image) =>
        Win32Notifications.ImageFolder is { } folder ? NotificationImageFile.Write(folder, image) : null;

    /// <summary>The notifications, created on first use.</summary>
    internal Win32Notifications RequireNotifications()
    {
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_notifications is not Win32Notifications notifications)
            _notifications = notifications = new Win32Notifications(this);
        return notifications;
    }

    /// <summary>The notifications, once one has been shown; for tests.</summary>
    internal Win32Notifications? Notifications => _notifications as Win32Notifications;

    /// <inheritdoc/>
    public bool CanOpenUris => true;

    /// <inheritdoc/>
    /// <remarks>
    /// <c>ShellExecuteExW</c> opens it in the program registered for the scheme, without UI of the shell's own when
    /// none is; the task is complete when it is returned. See <see cref="Win32UriLauncher"/>.
    /// </remarks>
    public Task<bool> OpenUriAsync(Uri uri, IPlatformWindow? owner)
    {
        ArgumentNullException.ThrowIfNull(uri);
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Win32UriLauncher.Open(uri, owner?.NativeHandle ?? 0);
    }

    private OpenRequestQueue? _openRequests;

    /// <inheritdoc />
    /// <remarks>
    /// The arguments of the command line that name existing files or folders (<see cref="OpenRequestQueue.FromArguments"/>),
    /// read when the core first observes: Explorer's "Open with" and a double-click on a file associated with the
    /// application pass its path there. Each launch is a process of its own, which opens its own window, as Windows
    /// applications without an installer do; nothing is forwarded to a running instance, so there are no requests while
    /// the application runs.
    /// </remarks>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested)
    {
        RequireUiThread();
        if (_openRequests is null)
        {
            _openRequests = new OpenRequestQueue();
            string[] arguments = Environment.GetCommandLineArgs();
            _openRequests.Deliver(OpenRequestQueue.FromArguments(arguments.AsSpan(Math.Min(1, arguments.Length))));
        }

        _openRequests.Observe(requested);
    }

    /// <inheritdoc />
    /// <remarks>Answered by each window's <c>WM_QUERYENDSESSION</c> (<c>Win32Window.Session.cs</c>).</remarks>
    public void ObserveQuitRequests(Action? requested) => SessionEnd = requested is null ? null : Win32Window.CreateSessionEnd(this, requested);

    /// <summary>
    /// What answers the session's end while the core observes quit requests, else <see langword="null"/>; abstract so
    /// that an application that never asks keeps none of it (see <c>Win32Window.Session.cs</c>).
    /// </summary>
    internal Win32Window.SessionEndHandler? SessionEnd { get; private set; }

    private nint _sessionWindow;
    private Action? _termination;

    /// <inheritdoc />
    /// <remarks>
    /// The notice is <c>WM_ENDSESSION</c> saying that the session ends (log-off, restart, shutdown): once the
    /// application's windows have returned from it the system may end the process, so the callback runs inside the
    /// message. It comes to a top-level window the platform keeps for it, never shown, so that an application without
    /// a window is told as well, and once, however many windows it has. Ending the process from the Task Manager, or
    /// <c>TerminateProcess</c>, gives no notice.
    /// </remarks>
    public void ObserveTermination(Action? terminating)
    {
        RequireUiThread();
        _termination = terminating;
        if (terminating is null)
        {
            if (_sessionWindow != 0)
            {
                User32.DestroyWindow(_sessionWindow);
                _sessionWindow = 0;
            }

            return;
        }

        if (_sessionWindow != 0)
            return;
        fixed (char* className = WindowClass.Name)
        {
            _sessionWindow = User32.CreateWindowExW(User32.WS_EX_TOOLWINDOW, className, null, User32.WS_POPUP, 0, 0, 0, 0, 0, 0,
                Kernel32.GetModuleHandleW(null), (void*)GCHandle.ToIntPtr(_self));
        }
    }

    /// <summary>The window that receives the session's end while the core observes termination, or zero; for tests.</summary>
    internal nint SessionWindow => _sessionWindow;

    private Action<bool>? _suspension;
    private bool _suspended;

    /// <inheritdoc />
    /// <remarks>
    /// Suspended from <c>PBT_APMSUSPEND</c> to <c>PBT_APMRESUMEAUTOMATIC</c> (or <c>PBT_APMRESUMESUSPEND</c>), which
    /// Windows broadcasts in <c>WM_POWERBROADCAST</c> to the top-level windows: each open window passes them on, and the
    /// callback runs once per change. The system gives the application about two seconds before it sleeps. With no
    /// window open, sleep is not reported.
    /// </remarks>
    public void ObserveSuspension(Action<bool>? changed)
    {
        RequireUiThread();
        _suspension = changed;
    }

    /// <summary>A window received <c>WM_POWERBROADCAST</c>.</summary>
    internal void OnPowerBroadcast(nint kind)
    {
        bool suspended;
        if (kind == User32.PBT_APMSUSPEND)
            suspended = true;
        else if (kind is User32.PBT_APMRESUMEAUTOMATIC or User32.PBT_APMRESUMESUSPEND)
            suspended = false;
        else
            return;
        if (suspended == _suspended)
            return;
        _suspended = suspended;
        _suspension?.Invoke(suspended);
    }

    /// <inheritdoc />
    /// <remarks>The system's low-memory notification, reported as critical; see <see cref="Win32Memory"/>.</remarks>
    public void ObserveMemoryPressure(Action<bool>? warned)
    {
        RequireUiThread();
        Win32Memory.Observe(this, warned);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The system broadcasts changes to top-level windows (<c>WM_SETTINGCHANGE</c>, <c>WM_SYSCOLORCHANGE</c>,
    /// <c>WM_THEMECHANGED</c>, <c>WM_DWMCOLORIZATIONCOLORCHANGED</c>); each open window passes them on, and the
    /// callback runs once per actual change. "Always show scrollbars" is announced by none of them, so its registry key
    /// is read and watched while the callback is set, once a scroll bar has asked for the setting
    /// (<see cref="IPlatformScrollBarWatch"/>). With no window open, changes are not observed; the next read of
    /// <see cref="Appearance"/> still returns the current settings.
    /// </remarks>
    public void ObserveAppearance(Action? changed)
    {
        RequireUiThread();
        _appearanceChanged = changed;
        Win32TextScale.Observe(this, changed is not null); // "Text size" is announced by its own event, not a broadcast.
        if (changed is not null)
        {
            _reportedAppearance = ReadCurrentAppearance();
            _startScrollBarWatch?.Invoke(); // "Always show scrollbars" is announced by no broadcast.
        }
        else
        {
            _stopScrollBarWatch?.Invoke();
        }
    }

    // The scroll-bar read and registry watcher, reached only through WatchScrollBars, which only an application that shows a scroll bar calls.
    private Func<bool>? _scrollBarsAlwaysShown; // A bool, not the enum: FUJU0205.
    private Action? _startScrollBarWatch, _stopScrollBarWatch;

    /// <inheritdoc/>
    void IPlatformScrollBarWatch.WatchScrollBars()
    {
        RequireUiThread();
        if (_startScrollBarWatch is not null)
            return;
        _scrollBarsAlwaysShown = static () => Win32Appearance.IsScrollBarsAlwaysShown();
        _startScrollBarWatch = () => RegistryWatcher.Start(this);
        _stopScrollBarWatch = () => RegistryWatcher.Stop(this);
        if (_appearanceChanged is not null)
        {
            _startScrollBarWatch();
            OnSystemSettingsChanged(); // Re-read now that DynamicScrollbars is enabled, in case it is AlwaysShown.
        }
    }

    /// <summary>Reads the appearance; tests replace it to simulate a change of the user's settings.</summary>
    internal Func<SystemAppearance>? ReadAppearance { get; set; }

    private SystemAppearance ReadCurrentAppearance() =>
        ReadAppearance is { } read ? read() : Win32Appearance.ReadWithScrollBars(_scrollBarsAlwaysShown);

    /// <summary>A window received one of the broadcasts that announce a change of appearance settings.</summary>
    internal void OnSystemSettingsChanged()
    {
        if (_appearanceChanged is not { } changed)
            return;
        SystemAppearance now = ReadCurrentAppearance();
        if (now == _reportedAppearance)
            return;
        _reportedAppearance = now;
        changed();
    }

    /// <summary>
    /// Opens every window as <see cref="WindowOptions.ShowInactive"/> does, whatever its options say. For tests that
    /// open windows through the core, which does not pass that option on, and must never take the focus.
    /// </summary>
    internal bool OpensWindowsInactive { get; set; }

    /// <summary>The input method context windows created from now on use; tests replace it with a scripted one.</summary>
    internal InputMethodContext InputMethod { get; set; } = new();

    /// <summary>Whether <see cref="Run"/> is executing.</summary>
    internal bool IsRunning => _running;

    /// <summary>The open windows, for tests.</summary>
    internal IReadOnlyList<Win32Window> Windows => _windows;

    /// <summary>The frame pacer, once a frame has been requested; for tests and measurements.</summary>
    internal FramePacer? Pacer => _pacer;

    /// <summary>The fallbacks taken whatever the system has, for tests.</summary>
    internal SystemFallbacks ForcedFallbacks => _forcedFallbacks;

    /// <summary>
    /// Whether the cloak WinEvent hook is installed, so windows hear when they are uncloaked; without it
    /// (<c>SetWinEventHook</c> failed, or <see cref="SystemFallbacks.CloakEvents"/> is forced) a cloaked window with a
    /// frame pending reads its cloaked state on a timer.
    /// </summary>
    internal bool HasCloakHook => _cloakHook != 0;

    /// <summary>How many pacer ticks the UI thread has handled, for tests of idle behaviour.</summary>
    internal int TicksHandled { get; private set; }

    /// <inheritdoc />
    /// <remarks>
    /// The window is a normal resizable top-level window, centred on the monitor Windows opens it on, and
    /// activated when shown, so it takes the keyboard focus, unless <see cref="WindowOptions.ShowInactive"/> is set
    /// (or <see cref="OpensWindowsInactive"/>, for tests). Its renderer is a <see cref="Direct3D.D3D11Renderer"/> with a
    /// flip-model swap chain. <see cref="IWindowEvents.OnResize"/> is called only for changes after creation.
    /// </remarks>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        Win32Window window = new(this, options, events, InputMethod);
        _windows.Add(window);
        return window;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Runs the message loop of the UI thread. <paramref name="onReady"/> is called from inside the loop.
    /// Returns after <see cref="Quit"/>, after the last window has closed, or when an exception thrown by a
    /// callback ends the loop, which this method then rethrows. It may be called again after it has returned.
    /// </remarks>
    public void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_running)
            throw new InvalidOperationException("The event loop is already running.");

        ThrowPendingError();
        _onReady = onReady;
        _running = true;
        _stopping = false;
        try
        {
            User32.PostMessageW(_messageWindow, MessageReady, 0, 0);
            MSG message;
            while (true)
            {
                int result = User32.GetMessageW(&message, 0, 0, 0);
                if (result == 0)
                    break; // WM_QUIT
                if (result == -1)
                    throw new InvalidOperationException("GetMessageW failed with error " + Marshal.GetLastPInvokeError().ToString() + ".");
                User32.TranslateMessage(&message);
                User32.DispatchMessageW(&message);
            }
        }
        finally
        {
            _running = false;
            _onReady = null;
        }
        ThrowPendingError();
    }

    /// <inheritdoc />
    /// <remarks>Does nothing when the loop is not running.</remarks>
    public void Quit()
    {
        RequireUiThread();
        RequestStop();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Actions are queued and the UI thread's message window is woken with one posted message, which every
    /// message loop on the thread dispatches, including the modal loops of window moves, resizes and
    /// menus. Actions posted while <see cref="Run"/> is not executing wait until a message loop runs again.
    /// An exception thrown by an action is handled like one thrown by any other callback. After the
    /// platform has been disposed, posted actions are dropped.
    /// </remarks>
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        bool wake;
        lock (_postLock)
        {
            if (_disposed)
                return;
            _posted.Enqueue(action);
            wake = !_drainPending;
            _drainPending = true;
        }
        // One wake-up message per batch: the thread's posted-message quota is never at risk.
        if (wake)
            User32.PostMessageW(_messageWindow, MessagePosted, 0, 0);
    }

    /// <summary>
    /// Stops the frame pacer, disposes the text system if the platform created it, and destroys the
    /// message window. Windows are not closed by this method.
    /// </summary>
    /// <remarks>Call it on the UI thread after <see cref="Run"/> has returned.</remarks>
    public void Dispose()
    {
        _stopScrollBarWatch?.Invoke();
        Win32Memory.Observe(this, null);
        if (_appearanceChanged is not null)
            Win32TextScale.Observe(this, false);
        lock (_postLock)
        {
            if (_disposed)
                return;
            _disposed = true;
            _posted.Clear();
        }
        _notifications?.Dispose();
        _notifications = null;
        DroppedFiles.DeleteAll();
        _pacer?.Dispose();
        _pacer = null;
        if (_cloakHook != 0)
        {
            User32.UnhookWinEvent(_cloakHook);
            _cloakHook = 0;
        }
        _ownTextSystem?.Dispose();
        _ownTextSystem = null;
        if (_sessionWindow != 0)
        {
            User32.DestroyWindow(_sessionWindow);
            _sessionWindow = 0;
        }
        if (_messageWindow != 0)
        {
            User32.DestroyWindow(_messageWindow);
            _messageWindow = 0;
        }
        _self.Free();
    }

    /// <summary>The time reported to frames delivered now.</summary>
    internal static TimeSpan Now() => Stopwatch.GetElapsedTime(0, Stopwatch.GetTimestamp());

    /// <summary>A window wants a frame: makes sure the pacer delivers a tick at the next refresh.</summary>
    internal void RequestTick()
    {
        if (_tickPending || _disposed)
            return;
        _tickPending = true;
        _pacer ??= new FramePacer(_messageWindow, MessageTick, (_forcedFallbacks & SystemFallbacks.CompositorClock) != 0);
        _pacer.Wake();
    }

    /// <summary>Starts delivering frames to a window created other than through <see cref="CreateWindow"/>: a popup.</summary>
    internal void AddWindow(Win32Window window) => _windows.Add(window);

    /// <summary>
    /// The icons in the notification area (<see cref="Win32TrayIcon"/>): while there is one, closing the last window does
    /// not end the message loop.
    /// </summary>
    internal int TrayIconCount { get; set; }

    /// <summary>
    /// Called by a window once it has closed. The last window to close ends the message loop, unless a tray icon is
    /// shown: then the core decides when the application ends.
    /// </summary>
    internal void OnWindowClosed(Win32Window window)
    {
        _windows.Remove(window);
        if (_windows.Count == 0 && TrayIconCount == 0)
            RequestStop();
    }

    /// <summary>Records an exception caught at a callback boundary and ends the message loop.</summary>
    internal void ReportCallbackError(Exception exception)
    {
        _pendingError ??= ExceptionDispatchInfo.Capture(exception);
        RequestStop();
    }

    /// <summary>The platform's part of the window procedure: its message-only window.</summary>
    internal nint HandleMessage(nint window, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case MessageReady:
            {
                Action? onReady = _onReady;
                _onReady = null;
                onReady?.Invoke();
                return 0;
            }
            case MessagePosted:
                RunPostedActions();
                return 0;
            case MessageTick:
                DeliverFrames(Stopwatch.GetElapsedTime(0, lParam));
                return 0;
            case User32.WM_ENDSESSION when wParam != 0 && window == _sessionWindow:
                _termination?.Invoke();
                return 0;
        }
        return User32.DefWindowProcW(window, message, wParam, lParam);
    }

    private void DeliverFrames(TimeSpan timestamp)
    {
        _tickPending = false;
        TicksHandled++;

        // A snapshot: callbacks may close windows or open new ones.
        int count = _windows.Count;
        if (_tickTargets.Length < count)
            _tickTargets = new Win32Window[Math.Max(count, _tickTargets.Length * 2)];
        _windows.CopyTo(_tickTargets);
        try
        {
            for (int i = 0; i < count; i++)
            {
                if (_pendingError is not null)
                    break;
                _tickTargets[i].DeliverFrame(timestamp);
            }
        }
        finally
        {
            Array.Clear(_tickTargets, 0, count);
        }
    }

    private void RunPostedActions()
    {
        // Only what was queued when this pass began runs now; later posts wait for the next message.
        // Dequeuing one at a time keeps the order intact even if an action runs a nested message loop
        // that drains the queue as well.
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
                if (!_posted.TryDequeue(out action))
                    return;
            }
            try
            {
                action();
            }
            catch (Exception e)
            {
                ReportCallbackError(e);
            }
        }
    }

    private void RequestStop()
    {
        if (!_running || _stopping)
            return;
        _stopping = true;
        User32.PostQuitMessage(0);
    }

    private void ThrowPendingError()
    {
        ExceptionDispatchInfo? pending = _pendingError;
        _pendingError = null;
        pending?.Throw();
    }

    private void RequireUiThread()
    {
        if (Kernel32.GetCurrentThreadId() != _threadId)
            throw new InvalidOperationException("WindowsPlatform must be used from the thread that created it.");
    }
}
