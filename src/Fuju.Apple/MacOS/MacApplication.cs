using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// The process's <c>NSApplication</c>, its delegate, its main menu and its event loop.
/// </summary>
/// <remarks>
/// There is one per process because there is one <c>NSApplication</c>. Everything runs on the main
/// thread; the entry points check that.
/// </remarks>
internal sealed unsafe partial class MacApplication
{
    private static MacApplication? s_instance;

    private readonly List<MacWindow> _windows = [];
    private GCHandle _self;
    private nint _app;
    private nint _delegate;
    private bool _launched;
    private bool _running;
    private bool _stopping;
    private Action? _onReady;

    private MacApplication()
    {
    }

    /// <summary>The application object of this process.</summary>
    internal static MacApplication Instance => s_instance ??= new MacApplication();

    /// <summary>Whether <see cref="Run"/> is executing.</summary>
    internal bool IsRunning => _running;

    /// <summary>The open windows, for tests.</summary>
    internal IReadOnlyList<MacWindow> Windows => _windows;

    /// <summary>The shared <c>NSApplication</c>; zero until the first window or run creates it.</summary>
    internal nint NativeApplication
    {
        get
        {
            EnsureApplication();
            return _app;
        }
    }

    /// <summary><c>applicationDidBecomeActive:</c> and <c>applicationDidResignActive:</c>.</summary>
    internal void OnActiveChanged()
    {
        for (int i = 0; i < _windows.Count; i++)
            _windows[i].OnFocusMayHaveChanged();
    }

    /// <summary>Runs the AppKit event loop until <see cref="Quit"/>; see <see cref="IPlatform.Run"/>.</summary>
    internal void Run(Action onReady)
    {
        ArgumentNullException.ThrowIfNull(onReady);
        RequireMainThread();
        if (_running)
            throw new InvalidOperationException("The event loop is already running.");

        CallbackErrors.ThrowPending();
        _onReady = onReady;
        _running = true;
        _stopping = false;
        CallbackErrors.SetStopHandler(RequestStop);
        try
        {
            using (ObjC.AutoreleasePool())
            {
                EnsureApplication();
                if (_launched)
                {
                    // applicationDidFinishLaunching: is sent once per process. Later runs get their
                    // ready callback from the run loop as soon as the loop is running.
                    Msg.Void(_delegate, AppKit.Sel.PerformSelectorWithObjectAfterDelay, MacClasses.Sel.FujuReady, 0, 0.0);
                }
                Msg.Void(_app, AppKit.Sel.Run);
            }
        }
        finally
        {
            _running = false;
            _onReady = null;
            CallbackErrors.SetStopHandler(null);
        }
        CallbackErrors.ThrowPending();
    }

    /// <summary>Ends the event loop; see <see cref="IPlatform.Quit"/>. Does nothing when it is not running.</summary>
    internal void Quit()
    {
        RequireMainThread();
        RequestStop();
    }

    /// <summary>Opens a window; see <see cref="IPlatform.CreateWindow"/>.</summary>
    internal MacWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        RequireMainThread();
        using (ObjC.AutoreleasePool())
        {
            EnsureApplication();
            MacWindow window = new(this, options, events);
            _windows.Add(window);
            return window;
        }
    }

    /// <summary>Tracks a window created other than through <see cref="CreateWindow"/>: a popup.</summary>
    internal void AddWindow(MacWindow window) => _windows.Add(window);

    /// <summary>Never activates the application when a window opens, whatever its options say; for tests, which must not take the focus.</summary>
    internal static bool OpensWindowsInactive { get; set; }

    /// <summary>The status items shown (<see cref="MacStatusItem"/>): while there is one, closing the last window does not end the event loop.</summary>
    internal int StatusItemCount { get; set; }

    /// <summary>
    /// Called by a window once it has closed. Under the core, which routes the Dock's reopen request from the start
    /// (<see cref="ReopenObserver"/>), the application runs on as macOS applications do and the core decides when it
    /// ends. Run without the core, the last window to close ends the event loop, unless a status item is shown.
    /// </summary>
    internal void OnWindowClosed(MacWindow window)
    {
        _windows.Remove(window);
        if (_windows.Count == 0 && StatusItemCount == 0 && ReopenObserver is null)
            RequestStop();
    }

    /// <summary>
    /// How long the application stays out of the Dock before it is put back, in seconds. An application that comes back
    /// while the Dock still takes its icon away gets the new icon a moment later, even if it has left again or ended by
    /// then: the Dock keeps that icon, shown as running, until it is clicked. Ours: the Dock takes about half a second;
    /// twice that leaves room on a busy system.
    /// </summary>
    internal const double DockReturnSeconds = 1;

    private bool _outOfDock;
    private bool _dockReturnPending;
    private double _leftDockAt = double.NegativeInfinity;

    /// <summary>
    /// Whether the application is shown in the Dock: the regular activation policy, or the accessory one (no Dock icon,
    /// no menu bar, not in Cmd+Tab); see <see cref="IPlatform.SetShowsInDock"/>. Set before the application object
    /// exists, it is applied when it is created. Leaving the Dock takes effect at once, coming back no sooner than
    /// <see cref="DockReturnSeconds"/> after leaving. Read from AppKit once the application object exists, except that a
    /// return still to come reads <see langword="true"/>.
    /// </summary>
    internal bool ShowsInDock
    {
        get => _app == 0 || _dockReturnPending ? !_outOfDock : ActivationPolicy == AppKit.ActivationPolicyRegular;
        set
        {
            _outOfDock = !value;
            if (_app != 0)
                ApplyDock();
        }
    }

    private long ActivationPolicy => Msg.Int(_app, DockSel.ActivationPolicy);

    private void ApplyDock()
    {
        long policy = ActivationPolicy;
        if (_outOfDock)
        {
            if (policy == AppKit.ActivationPolicyRegular)
                _leftDockAt = QuartzCore.CACurrentMediaTime();
            Msg.Bool(_app, AppKit.Sel.SetActivationPolicy, AppKit.ActivationPolicyAccessory);
            return;
        }

        if (policy == AppKit.ActivationPolicyRegular || _dockReturnPending)
            return;
        double wait = _leftDockAt + DockReturnSeconds - QuartzCore.CACurrentMediaTime();
        if (wait <= 0)
        {
            Msg.Bool(_app, AppKit.Sel.SetActivationPolicy, AppKit.ActivationPolicyRegular);
            return;
        }

        _dockReturnPending = true;
        Msg.Void(_delegate, AppKit.Sel.PerformSelectorWithObjectAfterDelay, MacClasses.Sel.FujuReturnToDock, 0, wait);
    }

    /// <summary>The wait of a return to the Dock is over; the application may have left again meanwhile.</summary>
    internal void OnReturnToDock()
    {
        _dockReturnPending = false;
        ApplyDock();
    }

    private static class DockSel
    {
        internal static readonly nint ActivationPolicy = ObjC.Sel("activationPolicy"u8);
    }

    /// <summary><c>applicationDidFinishLaunching:</c>.</summary>
    internal void OnLaunched()
    {
        _launched = true;
        OnReady();
    }

    /// <summary>Delivers the ready callback of the current <see cref="Run"/>, once.</summary>
    internal void OnReady()
    {
        Action? onReady = _onReady;
        _onReady = null;
        onReady?.Invoke();
    }

    private void RequestStop()
    {
        if (!_running || _stopping || _app == 0)
            return;
        _stopping = true;

        // -[NSApplication stop:] takes effect only after the current event has been handled, and a
        // display-link or timer callback is not an event: post an empty one to wake the loop.
        Msg.Void(_app, AppKit.Sel.Stop, 0);
        nint wake = Msg.Id(ObjC.Class("NSEvent"u8), AppKit.Sel.OtherEvent,
            AppKit.EventTypeApplicationDefined, default(CGPoint), (nuint)0, 0.0, 0, 0, (short)0, 0, 0);
        Msg.Void(_app, AppKit.Sel.PostEventAtStart, wake, (byte)1);
    }

    private void EnsureApplication()
    {
        if (_app != 0)
            return;

        AppKit.EnsureLoaded();
        _app =Msg.Id(ObjC.Class("NSApplication"u8), AppKit.Sel.SharedApplication);
        Msg.Bool(_app, AppKit.Sel.SetActivationPolicy, _outOfDock ? AppKit.ActivationPolicyAccessory : AppKit.ActivationPolicyRegular);

        _self = GCHandle.Alloc(this);
        _delegate = Msg.Id(Msg.Id(MacClasses.ApplicationDelegate, Foundation.Sel.Alloc), Foundation.Sel.Init);
        MacClasses.SetApplicationOwner(_delegate, GCHandle.ToIntPtr(_self));
        Msg.Void(_app, AppKit.Sel.SetDelegate, _delegate);

        nint menu = CreateMainMenu();
        Msg.Void(_app, AppKit.Sel.SetMainMenu, menu);
        ObjC.Release(menu);
    }

    /// <summary>A main menu with one application menu holding Quit (Cmd+Q).</summary>
    private static nint CreateMainMenu()
    {
        nint menuClass = ObjC.Class("NSMenu"u8);
        nint itemClass = ObjC.Class("NSMenuItem"u8);

        nint menuBar = Msg.Id(Msg.Id(menuClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
        nint applicationItem = Msg.Id(Msg.Id(itemClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Void(menuBar, AppKit.Sel.AddItem, applicationItem);

        nint applicationMenu = Msg.Id(Msg.Id(menuClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
        nint quitTitle = Foundation.NewString("Quit " + ApplicationName);
        nint quitKey = Foundation.NewString("q");
        nint quitItem = Msg.Id(Msg.Id(itemClass, Foundation.Sel.Alloc), AppKit.Sel.InitWithTitleActionKeyEquivalent,
            quitTitle, AppKit.Sel.Terminate, quitKey);
        Msg.Void(applicationMenu, AppKit.Sel.AddItem, quitItem);
        Msg.Void(applicationItem, AppKit.Sel.SetSubmenu, applicationMenu);

        ObjC.Release(quitItem);
        ObjC.Release(quitKey);
        ObjC.Release(quitTitle);
        ObjC.Release(applicationMenu);
        ObjC.Release(applicationItem);
        return menuBar;
    }

    /// <summary>The runtime configuration option (RuntimeHostConfigurationOption) that carries <c>FujuAppName</c>.</summary>
    internal const string AppNameConfiguration = "Fuju.Apple.AppName";

    /// <summary>
    /// The name the application menu's items carry; see <see cref="ResolveApplicationName"/>. Read on the main thread.
    /// </summary>
    internal static string ApplicationName
    {
        get
        {
            using (ObjC.AutoreleasePool())
            {
                string? displayName = null, bundleName = null;
                nint bundle = Msg.Id(ObjC.Class("NSBundle"u8), AppKit.Sel.MainBundle);
                if (bundle != 0 && IsApplicationBundle(Foundation.ToManaged(Msg.Id(bundle, AppKit.Sel.BundlePath))))
                {
                    displayName = InfoString(bundle, "CFBundleDisplayName");
                    bundleName = InfoString(bundle, "CFBundleName");
                }

                string processName = Foundation.ToManaged(Msg.Id(Msg.Id(ObjC.Class("NSProcessInfo"u8), AppKit.Sel.ProcessInfo), AppKit.Sel.ProcessName)) ?? "";
                return ResolveApplicationName(displayName, bundleName, AppContext.GetData(AppNameConfiguration) as string, processName);
            }
        }
    }

    /// <summary>
    /// The application's name, in order: the bundle's <c>CFBundleDisplayName</c> and <c>CFBundleName</c> when it runs
    /// from an application bundle (packaging writes <c>FujuAppName</c> into both), the <c>FujuAppName</c> the build
    /// compiled into the executable, and the process's name, which is the executable's file name.
    /// </summary>
    internal static string ResolveApplicationName(string? bundleDisplayName, string? bundleName, string? configured, string processName)
    {
        if (!string.IsNullOrWhiteSpace(bundleDisplayName))
            return bundleDisplayName;
        if (!string.IsNullOrWhiteSpace(bundleName))
            return bundleName;
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;
        return processName;
    }

    /// <summary>Whether the main bundle's path is an application bundle (<c>.app</c>); a plain executable's is its directory.</summary>
    internal static bool IsApplicationBundle(string? bundlePath) =>
        bundlePath is not null && bundlePath.TrimEnd('/').EndsWith(".app", StringComparison.OrdinalIgnoreCase);

    private static string? InfoString(nint bundle, string key)
    {
        nint name = Foundation.NewString(key);
        nint value = Msg.Id(bundle, AppKit.Sel.ObjectForInfoDictionaryKey, name);
        ObjC.Release(name);
        return value == 0 || Msg.Bool(value, Foundation.Sel.IsKindOfClass, ObjC.Class("NSString"u8)) == 0 ? null : Foundation.ToManaged(value);
    }

    private static void RequireMainThread()
    {
        if (!LibSystem.IsMainThread)
            throw new InvalidOperationException("AppKit must be used from the main thread.");
    }
}
