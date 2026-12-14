using Fuju.Apple.Interop;

namespace Fuju.Apple.MacOS;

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
