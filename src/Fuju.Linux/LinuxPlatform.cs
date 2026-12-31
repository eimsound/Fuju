using System.Runtime.ExceptionServices;
using Fuju.Linux.Platform;
using Fuju.Linux.Wayland;
using Fuju.Linux.X11;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Linux;

/// <summary>
/// The <see cref="IPlatform"/> of Linux: Wayland or X11 windows whose content is drawn by
/// <see cref="Wgpu.WgpuRenderer"/>, one event loop, and frames paced by the window system.
/// </summary>
/// <remarks>
/// <para>
/// <b>Window system.</b> Chosen when the platform is created: Wayland when <c>WAYLAND_DISPLAY</c> (or
/// <c>WAYLAND_SOCKET</c>) is set and the compositor accepts the connection, X11 through <c>DISPLAY</c> otherwise.
/// <c>FUJU_LINUX_BACKEND=wayland</c> or <c>x11</c> forces one. The libraries of each window system are opened at run
/// time, so a machine without X11's libraries runs on Wayland and the other way round; when neither connects, the
/// constructor throws with the reason for each.
/// </para>
/// <para>
/// <b>Threads.</b> The thread that creates the platform is its UI thread: every member except <see cref="Post"/> must
/// be called on it, and its windows belong to it.
/// </para>
/// <para>
/// <b>Frames.</b> <see cref="IPlatformWindow.RequestFrame"/> is answered at the next point the window system says the
/// window may draw: a Wayland frame callback, an X11 Present completion. A window that has not drawn for a while gets
/// its first frame at once. When no window has asked, nothing runs: the UI thread sleeps in <c>poll</c>.
/// </para>
/// <para>
/// <b>Errors.</b> Exceptions thrown by the application inside platform callbacks (<see cref="IWindowEvents"/>, posted
/// actions, the <c>onReady</c> callback of <see cref="Run"/>) never reach native code: the first one stops the event
/// loop and is rethrown, with its original stack trace, by <see cref="Run"/>.
/// </para>
/// <para>
/// <b>Text.</b> <see cref="Typography.LinuxTextSystem"/> (fontconfig, HarfRust, the core's rasteriser), created on first
/// use and disposed with the platform, unless one was passed to the constructor.
/// </para>
/// <para>
/// <b>Images.</b> <see cref="Imaging.NativeImageDecoder"/>: PNG in C#, JPEG, WebP and GIF through the native library.
/// </para>
/// </remarks>
public sealed partial class LinuxPlatform : IPlatform, IDisposable
{
    private ITextSystem? _textSystem;
    private Typography.LinuxTextSystem? _ownTextSystem;
    private readonly string? _displayName;
    private readonly int _threadId;
    private readonly EventLoop _loop;
    private readonly DisplayBackend _backend;
    private readonly List<IPlatformWindow> _windows = [];
    private readonly Lock _postLock = new();
    private readonly Queue<Action> _posted = new();
    private bool _drainPending;
    private readonly List<LinuxWindow> _dueFrames = [];
    private LinuxWindow[] _frameTargets = new LinuxWindow[4];
    private bool _running;
    private bool _stopping;
    private bool _disposed;
    private Action? _onReady;
    private DesktopAppearance? _appearance;
    private ExceptionDispatchInfo? _pendingError;
    private Action? _endTray; // Removes the tray icons; set by the first use of the tray.

    /// <summary>Creates the platform on the calling thread, which becomes its UI thread, and connects to the window system.</summary>
    /// <param name="textSystem">
    /// The text system to expose as <see cref="TextSystem"/>, which stays the caller's to dispose. Without one, the
    /// platform creates a <see cref="Typography.LinuxTextSystem"/> on first use and disposes it with itself.
    /// </param>
    /// <exception cref="NotSupportedException">Neither Wayland nor X11 could be reached; the message says why for each.</exception>
    public LinuxPlatform(ITextSystem? textSystem = null)
        : this(textSystem, null, null)
    {
    }

    /// <summary>Creates the platform on one window system, for tests and measurements.</summary>
    /// <param name="textSystem">As for the public constructor.</param>
    /// <param name="backend">The window system; null chooses as the public constructor does.</param>
    /// <param name="displayName">
    /// The connection to open instead of the environment's: a Wayland socket name or absolute path, or an X11 display
    /// name. Requires <paramref name="backend"/>.
    /// </param>
    internal LinuxPlatform(ITextSystem? textSystem, LinuxBackend? backend, string? displayName)
    {
        _displayName = displayName;
        _textSystem = textSystem;
        _threadId = Environment.CurrentManagedThreadId;
        _loop = new EventLoop();
        try
        {
            _backend = Connect(backend ?? RequestedBackend());
        }
        catch
        {
            _loop.Dispose();
            throw;
        }
    }

    /// <summary>Which window system the platform is connected to.</summary>
    public LinuxBackend Backend => _backend.Kind;

    /// <inheritdoc />
    /// <remarks>The one passed to the constructor, else a <see cref="Typography.LinuxTextSystem"/> made on first use.</remarks>
    public ITextSystem TextSystem => _textSystem ??= CreateTextSystem();

    private Typography.LinuxTextSystem CreateTextSystem()
    {
        _ownTextSystem = new Typography.LinuxTextSystem();
        if (_appearance is { } appearance)
            _ownTextSystem.SetInterfaceFamily(appearance.InterfaceFontFamily); // Read already: the desktop's font from the start.
        return _ownTextSystem;
    }

    /// <inheritdoc />
    /// <remarks>
    /// <see cref="Imaging.NativeImageDecoder"/>: PNG in C#; JPEG, WebP and GIF through Fuju's native library.
    /// </remarks>
    public Imaging.IImageDecoder? ImageDecoder => SharedImageDecoder.Instance;

    /// <summary>The decoder, in a class of its own so that a platform that never decodes keeps not even a field for it.</summary>
    private static class SharedImageDecoder
    {
        public static readonly Imaging.NativeImageDecoder Instance = new();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Wayland: the <c>wl_data_device</c> selection; X11: the <c>CLIPBOARD</c> selection. Text, other formats and
    /// PNG images. Both need the serial or time of a recent input event, which the platform keeps; call them from an
    /// input handler.
    /// </remarks>
    public IClipboard? Clipboard => _backend.Clipboard;

    /// <inheritdoc />
    /// <remarks><see cref="KeyModifiers.Control"/>.</remarks>
    public KeyModifiers PrimaryModifier => KeyModifiers.Control;

    /// <inheritdoc />
    public ScrollProfile WheelScrollProfile => ScrollProfile.Linux;

    /// <inheritdoc />
    /// <remarks>
    /// Source: libinput.h, on a finger's scroll: "libinput guarantees that a scroll sequence is terminated with a scroll
    /// value of 0. A caller may use this information to decide on whether kinetic scrolling should be triggered". Neither
    /// a Wayland compositor nor the X server sends momentum; GTK and Firefox decelerate by themselves.
    /// </remarks>
    public bool FlingsScrollGestures => true;

    /// <inheritdoc />
    /// <remarks>
    /// From the XDG desktop portal's settings (<c>org.freedesktop.appearance</c>: colour scheme, contrast, accent colour)
    /// over the session bus, read on first use and followed afterwards; reduced motion from GNOME's
    /// <c>enable-animations</c> or KDE's animation speed; the interface font and text scale from GNOME's <c>font-name</c>
    /// and <c>text-scaling-factor</c> or KDE's general font, the font also given to the platform's own text system. Without
    /// a portal: light, no accent colour, fontconfig's <c>sans-serif</c> at the designed sizes.
    /// </remarks>
    public SystemAppearance Appearance
    {
        get
        {
            RequireUiThread();
            DesktopAppearance source = AppearanceSource;
            source.ScaleIncludesTextScaling = _backend.Kind == LinuxBackend.X11;
            SystemAppearance appearance = source.Current;
            // The text system resolves the interface font before the core lays text out again for a new one.
            _ownTextSystem?.SetInterfaceFamily(appearance.InterfaceFontFamily);
            return appearance;
        }
    }

    /// <inheritdoc />
    /// <remarks>Called on the UI thread when the portal reports a change to one of the settings above.</remarks>
    public void ObserveAppearance(Action? changed)
    {
        RequireUiThread();
        AppearanceSource.Observe(changed);
    }

    private DesktopAppearance AppearanceSource => _appearance ??= new DesktopAppearance(this);

    /// <summary>Why the desktop's appearance could not be read, if it could not; for tests.</summary>
    internal string? AppearanceProblem => AppearanceSource.Problem;

    /// <summary>The desktop's drag threshold through the settings portal, or null where it reports none (Wayland's source of it).</summary>
    internal float? DesktopDragThreshold => AppearanceSource.DragThreshold;

    /// <summary>The desktop's double-click time in milliseconds through the settings portal, or null where it reports none.</summary>
    internal int? DesktopDoubleClickTime => AppearanceSource.DoubleClickTime;

    /// <summary>Whether <see cref="Run"/> is executing.</summary>
    internal bool IsRunning => _running;

    /// <summary>The connection, for tests.</summary>
    internal DisplayBackend Connection => _backend;

    /// <summary>The event loop, for tests and the backends' sources.</summary>
    internal EventLoop Loop => _loop;

    /// <summary>The open windows, for tests.</summary>
    internal IReadOnlyList<IPlatformWindow> Windows => _windows;

    /// <summary>How many frames have been delivered, for tests of idle behaviour.</summary>
    internal long FramesDelivered { get; private set; }

    /// <inheritdoc />
    /// <remarks>
    /// A normal top-level window: decorated by the window manager or compositor (on Wayland compositors without
    /// server-side decorations, by a minimal frame of the platform's own), shown and, unless
    /// <see cref="WindowOptions.ShowInactive"/> is set, offered the keyboard focus as far as the window system lets an
    /// application ask for it. Its renderer is a <see cref="Wgpu.WgpuRenderer"/> on the window's surface.
    /// <see cref="IWindowEvents.OnResize"/> is called only for changes after creation.
    /// </remarks>
    public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        RequireUiThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        IPlatformWindow window = _backend.CreateWindow(options, events);
        _windows.Add(window);
        return window;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Runs the event loop of the UI thread. <paramref name="onReady"/> is called from inside the loop. Returns after
    /// <see cref="Quit"/>, after the last window has closed, when the connection to the window system breaks (which
    /// it then reports as an exception), or when an exception thrown by a callback ends the loop, which this method
    /// then rethrows. It may be called again after it has returned.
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
            Guard(static self =>
            {
                Action? ready = self._onReady;
                self._onReady = null;
                ready?.Invoke();
            });

            while (!_stopping)
                RunPass(-1);
        }
        finally
        {
            _running = false;
            _onReady = null;
        }
        ThrowPendingError();
    }

    /// <summary>
    /// Runs passes of the event loop, waiting at most <paramref name="timeoutMilliseconds"/> in all, until
    /// <paramref name="condition"/> holds; returns whether it did. For tests, outside <see cref="Run"/>; an exception
    /// from a callback is rethrown.
    /// </summary>
    internal bool Pump(Func<bool> condition, int timeoutMilliseconds)
    {
        RequireUiThread();
        if (_running)
            throw new InvalidOperationException("The event loop is already running.");
        long deadline = Interop.Libc.MonotonicNanoseconds() + (long)timeoutMilliseconds * 1_000_000L;
        _running = true;
        _stopping = false;
        try
        {
            while (!condition())
            {
                _stopping = false; // Closing the last window does not end a pump.
                long remainingNs = deadline - Interop.Libc.MonotonicNanoseconds();
                if (remainingNs <= 0 || _pendingError is not null)
                    break;
                // Cap each poll wait so conditions updated by worker threads or child processes never sleep the whole timeout.
                long leftMs = (remainingNs + 999_999L) / 1_000_000L;
                RunPass((int)Math.Min(leftMs, 10));
            }
        }
        finally
        {
            _running = false;
        }
        ThrowPendingError();
        return condition();
    }

    /// <summary>
    /// Runs passes of the event loop for the full <paramref name="milliseconds"/> in a single poll while idle,
    /// for tests that assert idle wake-up counts.
    /// </summary>
    internal void PumpIdle(int milliseconds)
    {
        RequireUiThread();
        if (_running)
            throw new InvalidOperationException("The event loop is already running.");
        long deadline = Interop.Libc.MonotonicNanoseconds() + (long)milliseconds * 1_000_000L;
        _running = true;
        _stopping = false;
        try
        {
            while (true)
            {
                _stopping = false;
                long remainingNs = deadline - Interop.Libc.MonotonicNanoseconds();
                if (remainingNs <= 0 || _pendingError is not null)
                    break;
                long leftMs = (remainingNs + 999_999L) / 1_000_000L;
                RunPass((int)Math.Min(leftMs, int.MaxValue));
            }
        }
        finally
        {
            _running = false;
        }
        ThrowPendingError();
    }

    /// <summary>One pass of the loop: prepare, wait at most <paramref name="timeout"/> ms (-1: no limit), dispatch.</summary>
    private void RunPass(int timeout)
    {
        short events = _backend.BeforePoll();
        if (_stopping)
        {
            _backend.AfterPoll(0); // Gives up the prepared read.
            return;
        }
        bool posted;
        lock (_postLock)
            posted = _posted.Count > 0;
        if (_dueFrames.Count > 0 || posted)
            timeout = 0;
        short revents = _loop.Poll(_backend.Fd, events, timeout, out _);
        _backend.AfterPoll(revents);
        _loop.DispatchSources();
        RunPostedActions();
        DeliverDueFrames();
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
    /// Actions are queued and the loop is woken through an eventfd, once per batch. Actions posted while
    /// <see cref="Run"/> is not executing wait until it runs again. An exception thrown by an action is handled like one
    /// thrown by any other callback. After the platform has been disposed, posted actions are dropped.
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
        if (wake)
            _loop.Wake();
    }

    /// <summary>Closes the windows that are still open, which draw through the connection to the window system, then the connection.</summary>
    /// <remarks>Call it on the UI thread after <see cref="Run"/> has returned.</remarks>
    public void Dispose()
    {
        lock (_postLock)
        {
            if (_disposed)
                return;
            _disposed = true;
            _posted.Clear();
        }
        foreach (IPlatformWindow window in _windows.ToArray())
            window.Dispose();
        _terminationSignals?.Dispose();
        _portal?.Dispose();
        _endTray?.Invoke();
        DisposeSessionBus();
        CloseSystemBus();
        _backend.Dispose();
        DroppedFiles.DeleteAll();
        _loop.Dispose();
        _ownTextSystem?.Dispose();
    }

    // ---- For the backends and their windows ----

    /// <summary>The time reported to frames and events delivered now.</summary>
    internal static TimeSpan Now() => Interop.Libc.MonotonicNow();

    private Fuju.Input.EventClock _inputClock;

    /// <summary>
    /// When the input event being dispatched happened, on the clock of frame timestamps (<see cref="Now"/>), or zero
    /// outside one and for an event the display server gives no time: what a window's pointer, scroll and pinch events
    /// carry as their time.
    /// </summary>
    internal TimeSpan InputTime { get; private set; }

    /// <summary>The events reported until <see cref="EndInput"/> happened at the display server's <paramref name="milliseconds"/>.</summary>
    internal void BeginInput(uint milliseconds) => InputTime = _inputClock.At(milliseconds, Now());

    /// <summary>The input event that had a time has been dispatched.</summary>
    internal void EndInput() => InputTime = default;

    /// <summary>Queues a frame for delivery at the end of the current pass of the loop.</summary>
    internal void QueueFrame(LinuxWindow window)
    {
        if (!_dueFrames.Contains(window))
            _dueFrames.Add(window);
    }

    /// <summary>Adds a window the platform did not create through <see cref="CreateWindow"/> (a popup) to the open windows.</summary>
    internal void AddWindow(IPlatformWindow window) => _windows.Add(window);

    /// <summary>
    /// The directory remembered placements are kept in instead of <c>$XDG_STATE_HOME/&lt;id&gt;/placements</c>, for tests;
    /// null for the default.
    /// </summary>
    internal string? PlacementDirectory { get; set; }

    /// <summary>
    /// Called by a window once it has closed. The last window to close ends the loop, unless a tray icon has an image:
    /// then the core decides when the application ends.
    /// </summary>
    internal void OnWindowClosed(IPlatformWindow window)
    {
        _windows.Remove(window);
        if (window is LinuxWindow linux)
            _dueFrames.Remove(linux);
        if (_windows.Count == 0 && TrayIconsWithImage == 0)
            RequestStop();
    }

    /// <summary>Whether an exception from a callback is waiting to be rethrown; callbacks are not delivered meanwhile.</summary>
    internal bool HasPendingError => _pendingError is not null;

    /// <summary>Records an exception caught at a callback boundary and ends the loop.</summary>
    internal void ReportCallbackError(Exception exception)
    {
        _pendingError ??= ExceptionDispatchInfo.Capture(exception);
        RequestStop();
    }

    /// <summary>Runs a callback into the application, turning an exception into a pending error.</summary>
    internal void Guard(Action<LinuxPlatform> callback)
    {
        if (_pendingError is not null)
            return;
        try
        {
            callback(this);
        }
        catch (Exception e)
        {
            ReportCallbackError(e);
        }
    }

    /// <summary>Ends the loop because the connection to the window system failed.</summary>
    internal void ReportConnectionLost(string reason) =>
        ReportCallbackError(new InvalidOperationException("The connection to the " + (_backend?.Kind == LinuxBackend.X11 ? "X server" : "Wayland compositor") + " was lost: " + reason));

    /// <summary>Throws unless called on the UI thread.</summary>
    internal void RequireUiThread()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
            throw new InvalidOperationException("LinuxPlatform must be used from the thread that created it.");
    }

    private void DeliverDueFrames()
    {
        int count = _dueFrames.Count;
        if (count == 0)
            return;
        if (_frameTargets.Length < count)
            _frameTargets = new LinuxWindow[Math.Max(count, _frameTargets.Length * 2)];
        _dueFrames.CopyTo(_frameTargets);
        _dueFrames.Clear();
        TimeSpan now = Now();
        try
        {
            for (int i = 0; i < count; i++)
            {
                if (_pendingError is not null)
                    break;
                FramesDelivered++;
                _frameTargets[i].DeliverFrame(now);
            }
        }
        finally
        {
            Array.Clear(_frameTargets, 0, count);
        }
    }

    private void RunPostedActions()
    {
        // Only what was queued when this pass began runs now; later posts wait for the next pass.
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
            if (_pendingError is not null)
                continue;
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
    }

    private void ThrowPendingError()
    {
        ExceptionDispatchInfo? pending = _pendingError;
        _pendingError = null;
        pending?.Throw();
    }

    private static LinuxBackend? RequestedBackend()
    {
        string? requested = Environment.GetEnvironmentVariable("FUJU_LINUX_BACKEND");
        return requested switch
        {
            null or "" => null,
            "wayland" => LinuxBackend.Wayland,
            "x11" => LinuxBackend.X11,
            _ => throw new ArgumentException("FUJU_LINUX_BACKEND must be 'wayland' or 'x11', not '" + requested + "'."),
        };
    }

    private DisplayBackend Connect(LinuxBackend? backend)
    {
        if (backend == LinuxBackend.Wayland)
            return WaylandDisplay.Connect(this, _displayName, out string? error) ?? throw new NotSupportedException("Wayland: " + error);
        if (backend == LinuxBackend.X11)
            return X11Display.Connect(this, _displayName, out string? error) ?? throw new NotSupportedException("X11: " + error);
        if (_displayName is not null)
            throw new ArgumentException("A display name requires a backend.");

        string? waylandError;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_SOCKET")))
        {
            DisplayBackend? wayland = WaylandDisplay.Connect(this, null, out waylandError);
            if (wayland is not null)
                return wayland;
        }
        else
        {
            waylandError = "WAYLAND_DISPLAY is not set";
        }

        string? x11Error;
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            DisplayBackend? x11 = X11Display.Connect(this, null, out x11Error);
            if (x11 is not null)
                return x11;
        }
        else
        {
            x11Error = "DISPLAY is not set";
        }
        throw new NotSupportedException("No window system could be reached. Wayland: " + waylandError + ". X11: " + x11Error + ".");
    }
}
