extern alias ios;

using Fuju.Platform;
using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

// The application's page of the Settings app, where iOS lists each permission the application has asked for. iOS has
// no channel that works by name: each framework asks for its own, which a component's PermissionSource does. The
// permission to show notifications is the platform's own, since notifications are.
public sealed partial class iOSPlatform : IPlatformPermissions
{
    private PermissionSource? _notificationPermission;

    /// <inheritdoc/>
    /// <remarks>The notification centre's authorisation (alerts and sounds), the one a notification asks for.</remarks>
    PermissionSource? IPlatformNotifications.NotificationPermission => _notificationPermission ??= new iOSNotificationPermission();

    private Action? _termination;

    /// <inheritdoc/>
    /// <remarks>
    /// The notice is <c>applicationWillTerminate:</c>, which iOS sends an application it ends while the application
    /// runs, in front or in the background, and gives a few seconds; the callback runs inside it. An application iOS
    /// has suspended, which is how most leave memory, is ended without it.
    /// </remarks>
    public void ObserveTermination(Action? terminating) => _termination = terminating;

    /// <summary><c>applicationWillTerminate:</c>, from <see cref="FujuAppDelegate"/>.</summary>
    internal static void OnWillTerminate()
    {
        if (s_shared is { _disposed: false } platform)
            platform._termination?.Invoke();
    }

    /// <inheritdoc/>
    /// <remarks>Always <see langword="false"/>: the component's <see cref="SystemPermission.Source"/> answers.</remarks>
    bool IPlatformPermissions.TryQuery(SystemPermission permission, out PermissionStatus status)
    {
        status = PermissionStatus.NotDetermined;
        return false;
    }

    /// <inheritdoc/>
    /// <remarks>Always <see langword="null"/>: the component's <see cref="SystemPermission.Source"/> asks.</remarks>
    Task<PermissionStatus>? IPlatformPermissions.RequestAsync(SystemPermission permission, IPlatformWindow? window) => null;

    /// <inheritdoc/>
    /// <remarks>Always <see langword="true"/>: the application's page of the Settings app (<c>UIApplicationOpenSettingsURLString</c>).</remarks>
    bool IPlatformPermissions.CanOpenSettings(SystemPermission permission) => true;

    /// <inheritdoc/>
    Task<bool> IPlatformPermissions.OpenSettingsAsync(SystemPermission permission)
    {
        if (NSUrl.FromString(UIApplication.OpenSettingsUrlString) is not { } url)
            return Task.FromResult(false);
        var opened = new TaskCompletionSource<bool>();
        UIApplication.SharedApplication.OpenUrl(url, new UIApplicationOpenUrlOptions(), opened.SetResult);
        return opened.Task;
    }
}
