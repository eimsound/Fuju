using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

/// <summary>
/// What the permissions of macOS share: whether the application declares a use, and the pages of System Settings.
/// </summary>
/// <remarks>
/// <para>
/// <b>The usage description.</b> macOS ends a process that asks for the camera or the microphone when the program
/// responsible for it has no usage description for it in its <c>Info.plist</c>: for an application bundle that is
/// its own, for a program started outside one it is whatever started it (a terminal, an IDE), which this process
/// cannot read. So nothing is asked unless the main bundle declares the use, and a permission the user has not been
/// asked for then reads as denied. A status the system already has (the user allowed the terminal) is reported as it
/// is.
/// </para>
/// <para>
/// <b>The frameworks</b> (AVFoundation, CoreLocation, UserNotifications) are opened when a permission of theirs is
/// first read; nothing imports from them, so an application is not linked to them.
/// </para>
/// </remarks>
internal static unsafe class MacPermissions
{
    internal const string AVFoundation = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";
    internal const string CoreLocation = "/System/Library/Frameworks/CoreLocation.framework/CoreLocation";

    private static readonly nint s_mainBundle = ObjC.Sel("mainBundle"u8);
    private static readonly nint s_objectForInfoDictionaryKey = ObjC.Sel("objectForInfoDictionaryKey:"u8);

    /// <summary>Whether the main bundle's <c>Info.plist</c> has a text for the usage description <paramref name="key"/>.</summary>
    internal static bool Declares(string key)
    {
        nint bundle = Msg.Id(ObjC.Class("NSBundle"u8), s_mainBundle);
        if (bundle == 0)
            return false;
        nint name = Foundation.NewString(key);
        nint value = Msg.Id(bundle, s_objectForInfoDictionaryKey, name);
        ObjC.Release(name);
        return value != 0;
    }

    /// <summary>The page of System Settings, Privacy and Security, for <paramref name="anchor"/> (<c>Privacy_Camera</c>).</summary>
    internal static Uri PrivacyPage(string anchor) => new("x-apple.systempreferences:com.apple.preference.security?" + anchor);
}

/// <summary>
/// The camera's or the microphone's permission: AVFoundation's authorisation for a media type
/// (<c>+[AVCaptureDevice authorizationStatusForMediaType:]</c>, <c>requestAccessForMediaType:completionHandler:</c>).
/// </summary>
internal sealed unsafe class MacCapturePermission : PermissionSource
{
    private static readonly nint s_authorizationStatus = ObjC.Sel("authorizationStatusForMediaType:"u8);
    private static readonly nint s_requestAccess = ObjC.Sel("requestAccessForMediaType:completionHandler:"u8);

    private readonly nint _mediaType; // AVMediaTypeVideo or AVMediaTypeAudio: the strings "vide" and "soun".
    private readonly string _usageKey;
    private bool? _declared;

    internal MacCapturePermission(bool audio)
    {
        LibSystem.LoadFramework(MacPermissions.AVFoundation);
        _mediaType = Foundation.NewString(audio ? "soun" : "vide");
        _usageKey = audio ? "NSMicrophoneUsageDescription" : "NSCameraUsageDescription";
        SettingsUri = MacPermissions.PrivacyPage(audio ? "Privacy_Microphone" : "Privacy_Camera");
    }

    /// <inheritdoc/>
    public override Uri? SettingsUri { get; }

    private bool Declared => _declared ??= MacPermissions.Declares(_usageKey);

    /// <inheritdoc/>
    public override PermissionStatus Query() => Read(Msg.Int(ObjC.Class("AVCaptureDevice"u8), s_authorizationStatus, _mediaType), Declared);

    /// <summary>The status for an <c>AVAuthorizationStatus</c>; not determined is denied where asking would end the process.</summary>
    internal static PermissionStatus Read(long status, bool declared) => status switch
    {
        0 => declared ? PermissionStatus.NotDetermined : PermissionStatus.Denied,
        1 => PermissionStatus.Restricted,
        3 => PermissionStatus.Granted,
        _ => PermissionStatus.Denied,
    };

    /// <inheritdoc/>
    public override Task<PermissionStatus> RequestAsync()
    {
        PermissionStatus status = Query();
        if (status != PermissionStatus.NotDetermined)
            return Task.FromResult(status); // The system asks once; and asking without a usage description ends the process.
        var answer = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        // The handler is void (^)(BOOL): a block that also takes an object reads one argument the caller did not pass, and ignores it.
        void* block = Blocks.WithBoolean(answer, &OnAnswer);
        try
        {
            Msg.Void(ObjC.Class("AVCaptureDevice"u8), s_requestAccess, _mediaType, (nint)block);
        }
        finally
        {
            Blocks.Release(block);
        }

        return answer.Task;
    }

    /// <summary>The user's answer, on a queue of the framework's.</summary>
    private static void OnAnswer(object state, bool granted, nint unused) =>
        ((TaskCompletionSource<PermissionStatus>)state).TrySetResult(granted ? PermissionStatus.Granted : PermissionStatus.Denied);
}

/// <summary>
/// The location's permission: CoreLocation's authorisation, read from a <c>CLLocationManager</c> made on the main
/// thread, whose delegate hears every change (<c>locationManagerDidChangeAuthorization:</c>), the user's answer among
/// them.
/// </summary>
internal sealed unsafe class MacLocationPermission : PermissionSource
{
    private static readonly nint s_authorizationStatus = ObjC.Sel("authorizationStatus"u8);
    private static readonly nint s_requestWhenInUse = ObjC.Sel("requestWhenInUseAuthorization"u8);
    private static readonly nint s_setDelegate = ObjC.Sel("setDelegate:"u8);
    private static readonly nint s_didChangeAuthorization = ObjC.Sel("locationManagerDidChangeAuthorization:"u8);

    private static MacLocationPermission? s_current; // The delegate's target: one manager per process.
    private static nint s_delegateClass;

    private readonly nint _manager;
    private readonly bool _declared;
    private PermissionStatus _status;
    private TaskCompletionSource<PermissionStatus>? _request;

    internal MacLocationPermission()
    {
        LibSystem.LoadFramework(MacPermissions.CoreLocation);
        // macOS shows NSLocationUsageDescription; the key iOS reads is accepted too, as Xcode's templates write it.
        _declared = MacPermissions.Declares("NSLocationUsageDescription") || MacPermissions.Declares("NSLocationWhenInUseUsageDescription");
        if (s_delegateClass == 0)
        {
            ObjC.ClassBuilder builder = ObjC.DefineClass(ObjC.Class("NSObject"u8), "FujuLocationAuthorizationDelegate"u8);
            builder.AddMethod(s_didChangeAuthorization, (delegate* unmanaged<nint, nint, nint, void>)&DidChangeAuthorization, "v@:@"u8);
            s_delegateClass = builder.Register();
        }

        s_current = this;
        _manager = Msg.Id(Msg.Id(ObjC.Class("CLLocationManager"u8), Foundation.Sel.Alloc), Foundation.Sel.Init);
        _status = ReadManager();
        nint handler = Msg.Id(Msg.Id(s_delegateClass, Foundation.Sel.Alloc), Foundation.Sel.Init);
        Msg.Void(_manager, s_setDelegate, handler); // Not retained by the manager; both live as long as the process.
    }

    /// <inheritdoc/>
    public override Uri? SettingsUri { get; } = MacPermissions.PrivacyPage("Privacy_LocationServices");

    /// <inheritdoc/>
    public override PermissionStatus Query() => _status = ReadManager();

    private PermissionStatus ReadManager() => Read((int)Msg.Int(_manager, s_authorizationStatus), _declared);

    /// <summary>The status for a <c>CLAuthorizationStatus</c>; not determined is denied where the system would not ask.</summary>
    internal static PermissionStatus Read(int status, bool declared) => status switch
    {
        0 => declared ? PermissionStatus.NotDetermined : PermissionStatus.Denied,
        1 => PermissionStatus.Restricted,
        3 or 4 => PermissionStatus.Granted,
        _ => PermissionStatus.Denied,
    };

    /// <inheritdoc/>
    public override Task<PermissionStatus> RequestAsync()
    {
        PermissionStatus status = Query();
        if (status != PermissionStatus.NotDetermined)
            return Task.FromResult(status);
        if (_request is { } open)
            return open.Task;
        _request = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        Msg.Void(_manager, s_requestWhenInUse);
        return _request.Task;
    }

    /// <summary>The manager's status changed, or the manager has just been made; on the main thread.</summary>
    private void OnChanged()
    {
        PermissionStatus before = _status;
        PermissionStatus status = ReadManager();
        _status = status;
        if (status != PermissionStatus.NotDetermined && _request is { } request)
        {
            _request = null;
            request.TrySetResult(status);
        }

        if (status != before)
            NotifyChanged();
    }

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static void DidChangeAuthorization(nint self, nint cmd, nint manager)
    {
        try
        {
            s_current?.OnChanged();
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}

/// <summary>
/// The permission to show notifications: the notification centre's authorisation
/// (<c>getNotificationSettingsWithCompletionHandler:</c>, <c>requestAuthorizationWithOptions:completionHandler:</c>),
/// which answers later, so the status is the last answer and each read asks for the next.
/// </summary>
internal sealed unsafe class MacNotificationPermission : PermissionSource
{
    private static readonly nint s_getSettings = ObjC.Sel("getNotificationSettingsWithCompletionHandler:"u8);
    private static readonly nint s_authorizationStatus = ObjC.Sel("authorizationStatus"u8);

    private PermissionStatus _status;
    private bool _reading;
    private bool _telling;
    private bool _refused; // The centre refused a request while its settings say the user was never asked.

    /// <inheritdoc/>
    public override Uri? SettingsUri { get; } = new("x-apple.systempreferences:com.apple.Notifications-Settings.extension");

    /// <inheritdoc/>
    /// <remarks>Denied outside an application bundle, which the notification centre does not serve.</remarks>
    public override PermissionStatus Query()
    {
        if (!MacNotifications.IsAvailable)
            return PermissionStatus.Denied;
        if (!_reading && !_telling)
        {
            _reading = true;
            void* block = Blocks.WithInteger(this, &OnSettings); // void (^)(UNNotificationSettings *)
            try
            {
                Msg.Void(MacNotifications.Center, s_getSettings, (nint)block);
            }
            finally
            {
                Blocks.Release(block);
            }
        }

        return _status;
    }

    /// <summary>The status for a <c>UNAuthorizationStatus</c>: authorised and provisional show notifications.</summary>
    internal static PermissionStatus Read(long status) => status switch
    {
        0 => PermissionStatus.NotDetermined,
        1 => PermissionStatus.Denied,
        _ => PermissionStatus.Granted,
    };

    /// <summary>The settings, on a queue of the framework's: read here, while the framework keeps them alive.</summary>
    private static void OnSettings(object state, nint settings)
    {
        var source = (MacNotificationPermission)state;
        PermissionStatus status = settings == 0 ? PermissionStatus.NotDetermined : Read(Msg.Int(settings, s_authorizationStatus));
        MainThreadQueue.Post(() => source.Take(status));
    }

    private void Take(PermissionStatus status)
    {
        _reading = false;
        if (status == PermissionStatus.NotDetermined && _refused)
            status = PermissionStatus.Denied;
        if (status == _status)
            return;
        _status = status;
        _telling = true; // The permissions read the status again: not a reason to ask the centre once more.
        try
        {
            NotifyChanged();
        }
        finally
        {
            _telling = false;
        }
    }

    /// <inheritdoc/>
    public override Task<PermissionStatus> RequestAsync()
    {
        if (!MacNotifications.IsAvailable)
            return Task.FromResult(PermissionStatus.Denied);
        var answer = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        void* block = Blocks.WithBoolean(new Request(this, answer), &OnAnswer);
        try
        {
            Msg.Void(MacNotifications.Center, MacNotifications.Sel.RequestAuthorization, MacNotifications.AuthorizationOptions, (nint)block);
        }
        finally
        {
            Blocks.Release(block);
        }

        return answer.Task;
    }

    /// <summary>The user's answer, or the one they gave before, on a queue of the framework's.</summary>
    private static void OnAnswer(object state, bool granted, nint error)
    {
        var request = (Request)state;
        PermissionStatus status = granted ? PermissionStatus.Granted : PermissionStatus.Denied;
        MainThreadQueue.Post(() =>
        {
            // A refusal without a question (an application the system does not take notifications from: one run from a
            // temporary directory, say) leaves the settings saying the user was never asked; it is a refusal all the same.
            request.Source._refused = !granted;
            request.Source._status = status;
            request.Answer.TrySetResult(status);
        });
    }

    private sealed class Request(MacNotificationPermission source, TaskCompletionSource<PermissionStatus> answer)
    {
        public MacNotificationPermission Source { get; } = source;

        public TaskCompletionSource<PermissionStatus> Answer { get; } = answer;
    }
}
