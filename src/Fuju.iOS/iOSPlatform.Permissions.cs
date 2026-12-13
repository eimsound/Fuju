extern alias ios;

using Fuju.Platform;
using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

// The application's page of the Settings app, where iOS lists each permission the application has asked for. iOS has
// no channel that works by name: each framework asks for its own (AVFoundation, CoreLocation), which a component's
// PermissionSource does.
public sealed partial class iOSPlatform : IPlatformPermissions
{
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
