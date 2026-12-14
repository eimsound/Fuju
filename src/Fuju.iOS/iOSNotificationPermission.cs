extern alias ios;

using Fuju.Apple.Interop;
using ios::Foundation;
using ios::UserNotifications;

namespace Fuju.iOS;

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
