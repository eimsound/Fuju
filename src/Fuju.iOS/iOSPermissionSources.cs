extern alias ios;

using Fuju.Apple.Interop;
using ios::AVFoundation;
using ios::CoreLocation;
using ios::Foundation;
using ios::UserNotifications;

namespace Fuju.iOS;

/// <summary>
/// The camera's or the microphone's permission: AVFoundation's authorisation for the media type. iOS ends a process
/// that asks without the usage description in its Info.plist, so without it the permission is denied and nothing is
/// asked.
/// </summary>
internal sealed class iOSCapturePermission(bool audio) : PermissionSource
{
    private readonly bool _declared =
        NSBundle.MainBundle.ObjectForInfoDictionary(audio ? "NSMicrophoneUsageDescription" : "NSCameraUsageDescription") is not null;

    private AVAuthorizationMediaType Media => audio ? AVAuthorizationMediaType.Audio : AVAuthorizationMediaType.Video;

    /// <inheritdoc/>
    public override PermissionStatus Query() => AVCaptureDevice.GetAuthorizationStatus(Media) switch
    {
        AVAuthorizationStatus.NotDetermined => _declared ? PermissionStatus.NotDetermined : PermissionStatus.Denied,
        AVAuthorizationStatus.Restricted => PermissionStatus.Restricted,
        AVAuthorizationStatus.Authorized => PermissionStatus.Granted,
        _ => PermissionStatus.Denied,
    };

    /// <inheritdoc/>
    public override Task<PermissionStatus> RequestAsync()
    {
        PermissionStatus status = Query();
        if (status != PermissionStatus.NotDetermined)
            return Task.FromResult(status); // The system asks once.
        var answer = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        AVCaptureDevice.RequestAccessForMediaType(Media, granted => answer.TrySetResult(granted ? PermissionStatus.Granted : PermissionStatus.Denied));
        return answer.Task;
    }
}

/// <summary>
/// The location's permission while the application is in use: CoreLocation's authorisation, read from a
/// <c>CLLocationManager</c> made on the main thread, whose delegate hears every change, the user's answer among them.
/// Without <c>NSLocationWhenInUseUsageDescription</c> the system does not ask, and the permission is denied.
/// </summary>
internal sealed class iOSLocationPermission : PermissionSource
{
    private readonly CLLocationManager _manager = new();
    private readonly Handler _handler; // The manager keeps a weak reference.
    private readonly bool _declared = NSBundle.MainBundle.ObjectForInfoDictionary("NSLocationWhenInUseUsageDescription") is not null;
    private PermissionStatus _status;
    private TaskCompletionSource<PermissionStatus>? _request;

    internal iOSLocationPermission()
    {
        _status = Read();
        _handler = new Handler(this);
        _manager.Delegate = _handler;
    }

    /// <inheritdoc/>
    public override PermissionStatus Query() => _status = Read();

    private PermissionStatus Read() => _manager.AuthorizationStatus switch
    {
        CLAuthorizationStatus.NotDetermined => _declared ? PermissionStatus.NotDetermined : PermissionStatus.Denied,
        CLAuthorizationStatus.Restricted => PermissionStatus.Restricted,
        CLAuthorizationStatus.AuthorizedAlways or CLAuthorizationStatus.AuthorizedWhenInUse => PermissionStatus.Granted,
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
        _manager.RequestWhenInUseAuthorization();
        return _request.Task;
    }

    /// <summary>The manager's status changed, or the manager has just been made; on the main thread.</summary>
    private void OnChanged()
    {
        PermissionStatus before = _status;
        PermissionStatus status = Read();
        _status = status;
        if (status != PermissionStatus.NotDetermined && _request is { } request)
        {
            _request = null;
            request.TrySetResult(status);
        }

        if (status != before)
            NotifyChanged();
    }

    private sealed class Handler(iOSLocationPermission owner) : CLLocationManagerDelegate
    {
        public override void DidChangeAuthorization(CLLocationManager manager) => owner.OnChanged();
    }
}

/// <summary>
/// The permission to show notifications: the notification centre's authorisation, which answers later, so the status
/// is the last answer and each read asks for the next. The request is the one a notification makes
/// (<see cref="iOSNotifications"/>): alerts and sounds.
/// </summary>
internal sealed class iOSNotificationPermission : PermissionSource
{
    private PermissionStatus _status;
    private bool _reading;
    private bool _telling;

    /// <inheritdoc/>
    public override PermissionStatus Query()
    {
        if (!_reading && !_telling)
        {
            _reading = true;
            UNUserNotificationCenter.Current.GetNotificationSettings(settings =>
            {
                PermissionStatus status = Read(settings.AuthorizationStatus);
                MainThreadQueue.Post(() => Take(status));
            });
        }

        return _status;
    }

    private static PermissionStatus Read(UNAuthorizationStatus status) => status switch
    {
        UNAuthorizationStatus.NotDetermined => PermissionStatus.NotDetermined,
        UNAuthorizationStatus.Denied => PermissionStatus.Denied,
        _ => PermissionStatus.Granted, // Authorised, provisional and ephemeral show notifications.
    };

    private void Take(PermissionStatus status)
    {
        _reading = false;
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
        var answer = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        UNUserNotificationCenter.Current.RequestAuthorization(UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound, (granted, _) =>
        {
            PermissionStatus status = granted ? PermissionStatus.Granted : PermissionStatus.Denied;
            MainThreadQueue.Post(() =>
            {
                _status = status;
                answer.TrySetResult(status);
            });
        });
        return answer.Task;
    }
}
