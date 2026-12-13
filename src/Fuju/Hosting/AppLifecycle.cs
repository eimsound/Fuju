using Fuju.Platform;

namespace Fuju;

/// <summary>
/// Where the application stands with the user and the system (<see cref="AppLifecycle.State"/>), from the least present
/// to the most: the values are ordered, so <c>State &gt;= AppState.Inactive</c> asks whether a window can be seen.
/// </summary>
public enum AppState : byte
{
    /// <summary>
    /// The system has stopped running the application's code, or is about to: the computer is going to sleep, or the
    /// browser freezes the page. Nothing of the application runs until it resumes.
    /// </summary>
    Suspended = 0,

    /// <summary>
    /// None of the application's windows can be seen: each is hidden, minimised, or occluded as the system reports it
    /// (<see cref="AppWindow.IsOnScreen"/>), or the application has none open. On iOS and Android, and in a browser, the
    /// system may suspend or end the application from here without further notice, so what must be kept is saved here.
    /// </summary>
    Background = 1,

    /// <summary>
    /// A window of the application can be seen, but none has the keyboard focus: another application is in front, or the
    /// system shows something over it (the control centre on iOS, the notification shade on Android).
    /// </summary>
    Inactive = 2,

    /// <summary>A window of the application can be seen and has the keyboard focus: the user is working with it.</summary>
    Active = 3,
}

/// <summary>
/// The application's lifecycle as its system reports it: whether the user can see it and is working with it, whether
/// the system has suspended it (<see cref="State"/>), and the system's warnings that memory is short
/// (<see cref="MemoryWarning"/>). Each window's own part is <see cref="AppWindow.IsOnScreen"/>.
/// </summary>
/// <remarks>
/// <para>
/// A component that holds something of the system's while it is seen (a camera, a sensor, a connection that only feeds
/// what is shown) follows <see cref="AppWindow.IsOnScreen"/> for its window, or <see cref="State"/> for the whole
/// application, in an effect: it releases the resource when the value drops and takes it again when it comes back.
/// A drop is reported at once, before the system's notice returns, with the effects that read it run by then, because
/// the system may stop running the application right after; a rise is reported once the events of the moment have
/// been handled, so that the focus moving from one of the application's windows to another reports no change.
/// </para>
/// <para>
/// Each platform the application runs windows on has its own lifecycle: code in a window shown on another platform
/// (<see cref="App.OpenMainWindow(IPlatform)"/>) reads that platform's. Code outside every window reads the running
/// application's platform's.
/// </para>
/// <para>
/// The end of the application is <see cref="App.Ending"/>, which is raised whatever ends it where the system says
/// that it does: the user quitting, the session ending on a desktop, a termination signal, the page unloading. No
/// system promises that notice: iOS, Android and the browsers end an application in the background without one. So
/// what must survive the system ending the application is saved when <see cref="State"/> drops to
/// <see cref="AppState.Background"/>, the last notice every system gives.
/// </para>
/// </remarks>
public static class AppLifecycle
{
    /// <summary>
    /// Where the application stands now: <see cref="AppState.Active"/> while one of its windows can be seen and has the
    /// keyboard focus, <see cref="AppState.Inactive"/> while one can be seen and none has it,
    /// <see cref="AppState.Background"/> while none can be seen, and <see cref="AppState.Suspended"/> while the system
    /// stops running it. Tracked; read on the UI thread. <see cref="AppState.Background"/> while no application or window
    /// runs.
    /// </summary>
    /// <remarks>
    /// What each system reports: macOS the occlusion of each window (covered, on another space, the application hidden
    /// with Cmd+H) and the computer's sleep; Windows a window cloaked (on another virtual desktop) or found occluded, and
    /// the computer's sleep; Linux a toplevel the compositor suspends (Wayland) or a window the window manager hides
    /// (X11), and the computer's sleep where logind tells it; iOS each scene's activation state; Android each activity's
    /// start and stop; the web the page's visibility, its freezing and its being kept in the back-forward cache. A window
    /// covered by others counts as seen on Windows, which does not report it, and on X11.
    /// </remarks>
    public static AppState State => LifecycleMonitor.Current is { } monitor ? monitor.State : AppState.Background;

    /// <summary>
    /// Raised on the UI thread when the system warns that memory is short, given whether the shortage is critical (the
    /// system is about to end applications to free memory). Give back what can be made again: caches, decoded images
    /// that are not shown, buffers kept for later. The core gives back the decoded images no node shows (half of them,
    /// or all of them when critical) before the handlers run.
    /// </summary>
    /// <remarks>
    /// macOS and iOS report the system's memory pressure, Windows its low-memory notification, Linux the desktop portal's
    /// memory monitor, and Android the levels of <c>onTrimMemory</c> and <c>onLowMemory</c>; the web reports nothing. A
    /// handler stays subscribed until it is removed, so a component removes its own when it goes.
    /// </remarks>
    public static event Action<bool>? MemoryWarning
    {
        add
        {
            s_memoryWarning += value;
            LifecycleMonitor.WatchMemory();
        }

        remove => s_memoryWarning -= value;
    }

    private static Action<bool>? s_memoryWarning;

    /// <summary>A platform warned that memory is short: the core gives back what it can, then the application's handlers run.</summary>
    internal static void OnMemoryWarning(bool critical)
    {
        LifecycleMonitor.CoreMemoryWarning?.Invoke(critical);
        s_memoryWarning?.Invoke(critical);
    }
}

/// <summary>
/// The lifecycle of one platform: the application's windows on it, whose focus and visibility make
/// <see cref="AppLifecycle.State"/>, the platform's suspension and its memory warnings.
/// </summary>
internal sealed class LifecycleMonitor : Observable
{
    private static LifecycleMonitor[] s_monitors = [];
    private static int s_count;
    private static bool s_watchingMemory;

    private readonly IPlatform _platform;
    private readonly List<WindowHost> _windows = [];
    private byte _state; // The AppState last reported; tracked. A byte, as an enum given to Set would keep Enum's formatting (FUJU0204).
    private bool _suspended;
    private bool _observingSuspension;
    private bool _updatePosted;
    private Action? _postedUpdate;
    private Action<bool>? _onSuspension;
    private Action<bool>? _onMemory;

    private LifecycleMonitor(IPlatform platform)
    {
        _platform = platform;
        _state = (byte)AppState.Background;
    }

    /// <summary>What the core reads again when the application becomes active (permissions), set by what reads something.</summary>
    internal static Action? BecameActive { get; set; }

    /// <summary>What the core gives back when memory is short (decoded images), set by what keeps something.</summary>
    internal static Action<bool>? CoreMemoryWarning { get; set; }

    /// <summary>The monitor of the platform whose code runs now: the current window's, else the running application's.</summary>
    public static LifecycleMonitor? Current =>
        (WindowHost.Ambient?.TopLevel.Platform ?? App.RunningPlatform ?? UIDispatcher.Current?.Platform) is { } platform ? For(platform) : null;

    /// <summary>The monitor of a platform, created the first time it is asked for.</summary>
    public static LifecycleMonitor For(IPlatform platform)
    {
        for (int i = 0; i < s_count; i++)
        {
            if (ReferenceEquals(s_monitors[i]._platform, platform))
                return s_monitors[i];
        }

        var monitor = new LifecycleMonitor(platform);
        if (s_count == s_monitors.Length)
            Array.Resize(ref s_monitors, Math.Max(4, s_count * 2));
        s_monitors[s_count++] = monitor;
        if (s_watchingMemory)
            monitor.ObserveMemory();
        return monitor;
    }

    /// <summary>Starts passing every platform's memory warnings to <see cref="AppLifecycle.OnMemoryWarning"/>.</summary>
    public static void WatchMemory()
    {
        if (s_watchingMemory)
            return;
        s_watchingMemory = true;
        for (int i = 0; i < s_count; i++)
            s_monitors[i].ObserveMemory();
    }

    private void ObserveMemory() => _platform.ObserveMemoryPressure(_onMemory ??= AppLifecycle.OnMemoryWarning);

    /// <summary>The application's state on this platform; the first read starts following the platform's suspension.</summary>
    public AppState State
    {
        get
        {
            Follow();
            return (AppState)Get(ref _state);
        }
    }

    /// <summary>Starts following the platform's suspension and working the state out, without reading it.</summary>
    public void Follow()
    {
        if (_observingSuspension)
            return;
        _observingSuspension = true;
        _platform.ObserveSuspension(_onSuspension ??= OnSuspension);
        _state = (byte)Compute(); // Nothing has read it yet, so nothing is told.
    }

    /// <summary>A window of the application opened on this platform.</summary>
    public void Add(WindowHost host)
    {
        _windows.Add(host);
        Update();
    }

    /// <summary>
    /// A window closed. The monitor of a platform with no window left goes, unless it is the running application's,
    /// which keeps its readers while the application runs without a window.
    /// </summary>
    public void Remove(WindowHost host)
    {
        _windows.Remove(host);
        Update();
        if (_windows.Count == 0 && !ReferenceEquals(_platform, App.RunningPlatform))
            Forget(_platform);
    }

    /// <summary>The application ended, or the platform's last window closed: the platform is no longer followed.</summary>
    public static void Forget(IPlatform platform)
    {
        for (int i = 0; i < s_count; i++)
        {
            LifecycleMonitor monitor = s_monitors[i];
            if (!ReferenceEquals(monitor._platform, platform))
                continue;
            if (monitor._observingSuspension)
                platform.ObserveSuspension(null);
            if (monitor._onMemory is not null)
                platform.ObserveMemoryPressure(null);
            s_monitors[i] = s_monitors[--s_count];
            s_monitors[s_count] = null!;
            return;
        }
    }

    private void OnSuspension(bool suspended)
    {
        if (_suspended == suspended)
            return;
        _suspended = suspended;
        Update();
    }

    /// <summary>
    /// A window's focus or visibility changed, or the platform's suspension: a drop is reported at once and its effects
    /// run before this returns, a rise once the events of the moment have been handled.
    /// </summary>
    public void Update()
    {
        if (!_observingSuspension)
            return; // Nothing has read the state: it is worked out when first read.
        AppState now = Compute();
        if (now == (AppState)_state)
            return;
        if (now < AppState.Inactive && now < (AppState)_state)
        {
            Set(ref _state, (byte)now);
            Reactive.Flush(); // The system may stop running the application once its notice returns.
            return;
        }

        if (_updatePosted)
            return;
        _updatePosted = true;
        _platform.Post(_postedUpdate ??= PostedUpdate);
    }

    private void PostedUpdate()
    {
        _updatePosted = false;
        AppState before = (AppState)_state, now = Compute();
        Set(ref _state, (byte)now);
        if (now == AppState.Active && before != AppState.Active)
            BecameActive?.Invoke();
    }

    private AppState Compute()
    {
        if (_suspended)
            return AppState.Suspended;
        bool seen = false;
        for (int i = 0; i < _windows.Count; i++)
        {
            WindowHost host = _windows[i];
            if (!host.IsOnScreen)
                continue;
            if (host.IsFocused)
                return AppState.Active;
            seen = true;
        }

        return seen ? AppState.Inactive : AppState.Background;
    }
}
