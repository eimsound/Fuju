using Fuju.Platform;

namespace Fuju;

/// <summary>Where a <see cref="SystemPermission"/> stands with the user and the system.</summary>
public enum PermissionStatus : byte
{
    /// <summary>The user has not been asked: <see cref="SystemPermission.RequestAsync"/> asks.</summary>
    NotDetermined = 0,

    /// <summary>The user allowed it, or the system asks nothing for it.</summary>
    Granted = 1,

    /// <summary>
    /// The user refused, or turned it off in the system's settings. Where the system lets an application ask again
    /// (Android, once more after a first refusal) <see cref="SystemPermission.RequestAsync"/> asks; elsewhere only the
    /// system's settings change it (<see cref="SystemPermission.OpenSettingsAsync"/>).
    /// </summary>
    Denied = 2,

    /// <summary>
    /// A policy the user cannot change refuses it: parental controls, the device's management, an administrator's
    /// setting for the whole computer.
    /// </summary>
    Restricted = 3,
}

/// <summary>
/// A component's own code for a permission on the system it runs on, where the system's framework has its own
/// question and answer (AVFoundation's and CoreLocation's authorisation on Apple's systems, a desktop portal on
/// Linux, a browser API whose use asks): <see cref="SystemPermission.Source"/>.
/// </summary>
/// <remarks>
/// A platform with a channel of its own for the permission answers before the source does (see
/// <see cref="SystemPermission"/>), and a test platform answers for every permission, so a component's tests never
/// reach its source.
/// </remarks>
public abstract class PermissionSource
{
    /// <summary>The status as the system has it now. Called on the UI thread; cheap.</summary>
    public abstract PermissionStatus Query();

    /// <summary>
    /// Asks the user where the system asks; completes, on any thread, with the status after the answer. The default
    /// asks nothing and answers <see cref="Query"/>.
    /// </summary>
    public virtual Task<PermissionStatus> RequestAsync() => Task.FromResult(Query());

    /// <summary>
    /// The system's settings page where the user changes the permission, opened by
    /// <see cref="SystemPermission.OpenSettingsAsync"/> where the platform has no page of its own for it; for
    /// example <c>x-apple.systempreferences:com.apple.preference.security?Privacy_Camera</c> on macOS. The default is
    /// <see langword="null"/>: none.
    /// </summary>
    public virtual Uri? SettingsUri => null;

    /// <summary>What reads the status again: the permissions this source answers for.</summary>
    internal event Action? Changed;

    /// <summary>
    /// Tells the permissions this source answers for that the system's status has changed, or that an answer
    /// <see cref="Query"/> was waiting for has arrived: each reads <see cref="Query"/> again. Call on the UI thread.
    /// </summary>
    protected void NotifyChanged() => Changed?.Invoke();
}

/// <summary>
/// A permission the user gives the application to reach something of theirs through the system: a camera, a
/// microphone, the location, notifications. Those four are <see cref="Camera"/>, <see cref="Microphone"/>,
/// <see cref="Location"/> and <see cref="Notifications"/>, which every system answers for; a component creates one
/// for any other kind, with its own <see cref="PermissionSource"/>, and keeps it for the application's run. Code
/// reads <see cref="Status"/> (tracked) before it uses what the permission covers.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who answers.</b> The platform answers first where its system has a channel that works by name
/// (<see cref="IPlatformPermissions"/>): Android for the names in <see cref="AndroidPermissions"/>, the web's
/// Permissions API for <see cref="WebPermission"/> (the status only: a browser asks when its API is used), Windows'
/// privacy settings for <see cref="WindowsCapability"/>, and a test platform for every permission by its
/// <see cref="Name"/>. Otherwise the component's <see cref="Source"/> answers, and for the kinds Fuju knows
/// (<see cref="Camera"/>, <see cref="Microphone"/>, <see cref="Location"/>, <see cref="Notifications"/>) the platform's
/// own code for the system's framework (<see cref="IPlatformPermissionSources"/>). With none of them, the system asks
/// nothing for the permission, and it is <see cref="PermissionStatus.Granted"/>.
/// </para>
/// <para>
/// <b>The status</b> is read from the system the first time it is read, after each request, when the system
/// announces a change, and whenever the application becomes active (<see cref="AppState.Active"/>), which is when a
/// change the user made in the system's settings shows.
/// </para>
/// <para>
/// <b>Asking.</b> <see cref="RequestAsync"/> asks the user where the system asks, once at a time: a request while
/// another is open returns the open one. Ask when the user does what needs the permission, so that the question
/// explains itself; a browser shows its question only during a click or a key press. Where the user refused for good,
/// <see cref="OpenSettingsAsync"/> shows the system's settings where they can change their mind.
/// </para>
/// <para>
/// The system lets the application ask only for what it declares: on Apple's systems a usage description in its
/// Info.plist (<c>NSCameraUsageDescription</c>; without it the system ends the process when asked), on Android the
/// permission in its manifest (a component's <c>[assembly: UsesPermission]</c> is merged into it).
/// </para>
/// </remarks>
public sealed class SystemPermission : Observable
{
    private static List<WeakReference<SystemPermission>>? s_started;
    private static readonly Task<bool> s_notOpened = Task.FromResult(false);

    private byte _status; // A PermissionStatus; tracked. A byte, as an enum given to Set would keep Enum's formatting (FUJU0204).
    private bool _started;
    private IPlatform? _platform; // The platform the status was last read from.
    private readonly Func<IPlatform, PermissionSource?>? _kind; // Reads the platform's own source for the kind; null for a component's permission.
    private PermissionSource? _system; // The platform's own source for the kind on _platform.
    private Action? _sourceChanged;
    private TaskCompletionSource<PermissionStatus>? _request; // The open request, on _platform.

    /// <summary>Creates a permission.</summary>
    /// <param name="name">
    /// A name for the permission's kind, the same on every system (<c>"camera"</c>, <c>"microphone"</c>,
    /// <c>"location"</c>), by which a test platform knows it.
    /// </param>
    /// <param name="source">The component's code for the permission on the system it runs on, or <see langword="null"/>.</param>
    public SystemPermission(string name, PermissionSource? source = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        Name = name;
        Source = source;
    }

    private SystemPermission(string name, Func<IPlatform, PermissionSource?> kind)
    {
        Name = name;
        _kind = kind;
    }

    private static SystemPermission? s_camera;
    private static SystemPermission? s_microphone;
    private static SystemPermission? s_location;
    private static SystemPermission? s_notifications;

    /// <summary>
    /// The permission to use a camera, answered by the system the application runs on: AVFoundation's authorisation on
    /// macOS and iOS, the runtime permission <c>android.permission.CAMERA</c>, the privacy setting of Windows (which
    /// asks a desktop application nothing), the camera portal in a Flatpak sandbox on Linux (outside one the desktop
    /// asks nothing), and the browser's question for <c>getUserMedia</c>. Named <c>"camera"</c>.
    /// </summary>
    /// <remarks>
    /// The application declares the use: <c>NSCameraUsageDescription</c> on macOS and iOS (a
    /// <c>FujuUsageDescription</c> item; without it the permission is <see cref="PermissionStatus.Denied"/> and nothing
    /// is asked) and <c>android.permission.CAMERA</c> in the Android manifest. The build adds the entitlement the
    /// hardened runtime of macOS needs when the application gives the usage description.
    /// </remarks>
    public static SystemPermission Camera => s_camera ??= new("camera", static platform => (platform as IPlatformPermissionSources)?.Camera)
    {
        AndroidPermissions = ["android.permission.CAMERA"],
        WebPermission = "camera",
        WindowsCapability = "webcam",
    };

    /// <summary>
    /// The permission to record sound, answered by the system the application runs on: AVFoundation's authorisation on
    /// macOS and iOS, the runtime permission <c>android.permission.RECORD_AUDIO</c>, the privacy setting of Windows,
    /// and the browser's question for <c>getUserMedia</c>. A Linux desktop asks nothing. Named <c>"microphone"</c>.
    /// </summary>
    /// <remarks>
    /// The application declares the use: <c>NSMicrophoneUsageDescription</c> on macOS and iOS (a
    /// <c>FujuUsageDescription</c> item; without it the permission is <see cref="PermissionStatus.Denied"/> and nothing
    /// is asked) and <c>android.permission.RECORD_AUDIO</c> in the Android manifest.
    /// </remarks>
    public static SystemPermission Microphone => s_microphone ??= new("microphone", static platform => (platform as IPlatformPermissionSources)?.Microphone)
    {
        AndroidPermissions = ["android.permission.RECORD_AUDIO"],
        WebPermission = "microphone",
        WindowsCapability = "microphone",
    };

    /// <summary>
    /// The permission to read the device's location while the application is in use, answered by the system the
    /// application runs on: CoreLocation's authorisation on macOS and iOS, the runtime permissions
    /// <c>ACCESS_FINE_LOCATION</c> and <c>ACCESS_COARSE_LOCATION</c> on Android (granted when the user gives either),
    /// the question Windows asks once for an application, the location portal in a Flatpak sandbox on Linux (outside
    /// one the desktop asks nothing), and the browser's question for the Geolocation API. Named <c>"location"</c>.
    /// </summary>
    /// <remarks>
    /// The application declares the use: <c>NSLocationWhenInUseUsageDescription</c> on iOS and
    /// <c>NSLocationUsageDescription</c> on macOS (<c>FujuUsageDescription</c> items; without them the permission is
    /// <see cref="PermissionStatus.Denied"/> and nothing is asked) and the two permissions in the Android manifest. The
    /// location while the application is in the background is another permission on iOS and Android, which this is not.
    /// </remarks>
    public static SystemPermission Location => s_location ??= new("location", static platform => (platform as IPlatformPermissionSources)?.Location)
    {
        AndroidPermissions = ["android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION"],
        WebPermission = "geolocation",
    };

    /// <summary>
    /// The permission to show the user notifications (<see cref="SystemNotification"/>), answered by the system the
    /// application runs on: the notification centre's authorisation on macOS and iOS, the runtime permission
    /// <c>android.permission.POST_NOTIFICATIONS</c> on Android (before Android 13, whether notifications are on), the notification setting of Windows for the
    /// application (which asks nothing), and the browser's question for the Notifications API. A Linux desktop asks
    /// nothing. Named <c>"notifications"</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="SystemNotification.Show"/> asks by itself where the user has not been asked; an application asks
    /// here to choose the moment, and reads <see cref="Status"/> to say that notifications are off. On macOS the
    /// notification centre serves application bundles only: in a program run outside one the permission is
    /// <see cref="PermissionStatus.Denied"/>.
    /// </remarks>
    public static SystemPermission Notifications => s_notifications ??= new("notifications", static platform => (platform as IPlatformPermissionSources)?.Notifications)
    {
        AndroidPermissions = ["android.permission.POST_NOTIFICATIONS"],
        WebPermission = "notifications",
    };

    /// <summary>The permission's name, the same on every system.</summary>
    public string Name { get; }

    /// <summary>The component's code for the permission on the system it runs on, or <see langword="null"/>.</summary>
    public PermissionSource? Source { get; }

    /// <summary>
    /// The Android runtime permissions it is, asked together (<c>android.permission.CAMERA</c>; for a location,
    /// <c>ACCESS_FINE_LOCATION</c> and <c>ACCESS_COARSE_LOCATION</c>). It is granted when the system grants any of
    /// them: the user may give an approximate location only. Each must also be in the application's manifest. Empty
    /// where Android has none for it.
    /// </summary>
    public IReadOnlyList<string> AndroidPermissions { get; init; } = [];

    /// <summary>
    /// The name the web's Permissions API knows it by (<c>"camera"</c>, <c>"microphone"</c>, <c>"geolocation"</c>), or
    /// <see langword="null"/>. A browser that does not know the name reports <see cref="PermissionStatus.NotDetermined"/>.
    /// </summary>
    public string? WebPermission { get; init; }

    /// <summary>
    /// The Windows capability whose privacy setting covers it (<c>"webcam"</c>, <c>"microphone"</c>, <c>"location"</c>),
    /// or <see langword="null"/>: Windows then asks nothing.
    /// </summary>
    public string? WindowsCapability { get; init; }

    /// <summary>
    /// Where the permission stands now. Tracked; read on the UI thread. The first read asks the system, and the status
    /// follows the system from then on (see the remarks of <see cref="SystemPermission"/>).
    /// </summary>
    public PermissionStatus Status
    {
        get
        {
            EnsureStarted();
            return (PermissionStatus)Get(ref _status);
        }
    }

    /// <summary>Whether the user has given the permission (<see cref="Status"/> is <see cref="PermissionStatus.Granted"/>). Tracked.</summary>
    public bool IsGranted => Status == PermissionStatus.Granted;

    /// <summary>
    /// Whether <see cref="OpenSettingsAsync"/> can show the system's settings for the permission: on Android, iOS and
    /// Windows (for a <see cref="WindowsCapability"/>) the platform's page, elsewhere the
    /// <see cref="PermissionSource.SettingsUri"/> of the source, where it has one.
    /// </summary>
    public bool CanOpenSettings =>
        CurrentPlatform is IPlatformPermissions channel && channel.CanOpenSettings(this)
        || SettingsUri is not null && UriLauncher.IsSupported;

    /// <summary>The settings page of the component's source, else of the platform's own for the kind.</summary>
    private Uri? SettingsUri
    {
        get
        {
            EnsureStarted();
            return Source?.SettingsUri ?? _system?.SettingsUri;
        }
    }

    /// <summary>
    /// Asks the system for the status again, and updates <see cref="Status"/>. For a component whose source learns of a
    /// change by itself (a system notice, a failed use), and for platforms. Call on the UI thread.
    /// </summary>
    public void Refresh()
    {
        if (!_started)
            return; // Read for the first time when it is first read.
        Set(ref _status, (byte)Query());
    }

    /// <summary>
    /// Asks the user for the permission where the system asks, and completes, on the UI thread, with the status after
    /// the answer; <see cref="Status"/> has it by then. Where the status is not <see cref="PermissionStatus.NotDetermined"/>
    /// the system may answer at once without asking. A request while another is open returns the open one.
    /// </summary>
    public Task<PermissionStatus> RequestAsync()
    {
        EnsureStarted();
        if (_request is { } open)
            return open.Task;

        IPlatform? platform = _platform;
        IPlatformWindow? window = WindowHost.Ambient?.TopLevel.PlatformWindow;
        Task<PermissionStatus> asked;
        try
        {
            asked = (platform as IPlatformPermissions)?.RequestAsync(this, window)
                ?? Source?.RequestAsync()
                ?? _system?.RequestAsync()
                ?? Task.FromResult(Query());
        }
        catch (Exception e)
        {
            asked = Task.FromException<PermissionStatus>(e);
        }

        var answer = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        _request = answer;
        if (asked.IsCompleted)
        {
            Complete(asked, answer);
            return answer.Task;
        }

        asked.ContinueWith(task =>
        {
            if (platform is null)
                Complete(task, answer);
            else
                platform.Post(() => Complete(task, answer));
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        return answer.Task;
    }

    /// <summary>
    /// Shows the system's settings where the user changes the permission (see <see cref="CanOpenSettings"/>); whether
    /// the system showed them. The status is read again when the application becomes active.
    /// </summary>
    public Task<bool> OpenSettingsAsync()
    {
        if (CurrentPlatform is IPlatformPermissions channel && channel.CanOpenSettings(this))
            return channel.OpenSettingsAsync(this);
        if (SettingsUri is { } uri)
            return UriLauncher.Open(uri, uri.Scheme);
        return s_notOpened;
    }

    private static IPlatform? CurrentPlatform => WindowHost.Ambient?.Platform ?? App.RunningPlatform ?? UIDispatcher.Current?.Platform;

    /// <summary>Starts following the system the first time, and again on another platform than the last.</summary>
    private void EnsureStarted()
    {
        IPlatform? platform = CurrentPlatform;
        if (!_started || !ReferenceEquals(platform, _platform))
            Start(platform);
    }

    /// <summary>Starts following the system on <paramref name="platform"/>: the first read, or a read on another platform.</summary>
    private void Start(IPlatform? platform)
    {
        if (_started && _request is { } open)
        {
            // A question asked on another platform (a test that ended unanswered) is not answered here.
            _request = null;
            open.TrySetCanceled();
        }

        _platform = platform;
        if (!_started)
        {
            _started = true;
            (s_started ??= []).Add(new WeakReference<SystemPermission>(this));
            LifecycleMonitor.BecameActive ??= RefreshAll;
        }

        if (platform is not null)
            LifecycleMonitor.For(platform).Follow(); // So that becoming active is noticed.
        (platform as IPlatformPermissions)?.Watch(this);
        Follow(platform is null ? null : _kind?.Invoke(platform));
        _status = (byte)Query(); // Nothing has read it on this platform yet, so nothing is told.
    }

    private PermissionStatus Query()
    {
        if (_platform is IPlatformPermissions channel && channel.TryQuery(this, out PermissionStatus status))
            return status;
        return Source?.Query() ?? _system?.Query() ?? PermissionStatus.Granted;
    }

    /// <summary>Takes the platform's own source for the kind, and reads the status again when it or the component's source says it changed.</summary>
    private void Follow(PermissionSource? system)
    {
        if (_sourceChanged is null)
        {
            _sourceChanged = Refresh;
            if (Source is { } own)
                own.Changed += _sourceChanged;
        }

        if (ReferenceEquals(_system, system))
            return;
        if (_system is { } before)
            before.Changed -= _sourceChanged;
        _system = system;
        if (system is not null)
            system.Changed += _sourceChanged;
    }

    private void Complete(Task<PermissionStatus> asked, TaskCompletionSource<PermissionStatus> answer)
    {
        if (_request != answer)
            return; // Forgotten: asked on a platform that has gone.
        _request = null;
        if (asked.IsCompletedSuccessfully)
        {
            Set(ref _status, (byte)asked.Result);
            answer.SetResult(asked.Result);
            return;
        }

        Refresh();
        if (asked.Exception is { } failure)
            answer.SetException(failure.InnerExceptions);
        else
            answer.SetCanceled();
    }

    /// <summary>The application became active: every permission that has been read reads the system again.</summary>
    private static void RefreshAll()
    {
        List<WeakReference<SystemPermission>>? started = s_started;
        if (started is null)
            return;
        for (int i = started.Count - 1; i >= 0; i--)
        {
            if (started[i].TryGetTarget(out SystemPermission? permission))
                permission.Refresh();
            else
                started.RemoveAt(i);
        }
    }
}
