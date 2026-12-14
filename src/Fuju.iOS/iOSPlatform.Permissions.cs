extern alias ios;

using Fuju.Apple;
using Fuju.Platform;
using ios::Foundation;
using ios::UIKit;

namespace Fuju.iOS;

// The application's page of the Settings app, where iOS lists each permission the application has asked for. iOS has
// no channel that works by name: each framework asks for its own. The platform's sources answer for the kinds Fuju
// knows (AVFoundation, CoreLocation, UserNotifications); a component's PermissionSource for any other.
public sealed partial class iOSPlatform : IPlatformPermissions, IPlatformPermissionSources
{
    private PermissionSource? _cameraPermission;
    private PermissionSource? _microphonePermission;
    private PermissionSource? _locationPermission;
    private PermissionSource? _notificationPermission;

    /// <inheritdoc/>
    PermissionSource? IPlatformPermissionSources.Camera => _cameraPermission ??= new iOSCapturePermission(audio: false);

    /// <inheritdoc/>
    PermissionSource? IPlatformPermissionSources.Microphone => _microphonePermission ??= new iOSCapturePermission(audio: true);

    /// <inheritdoc/>
    /// <remarks>
    /// CoreLocation's authorisation while the application is in use, through the Objective-C runtime and not the
    /// bindings: a class of the bindings' that the system calls back is kept in every application, and with it the
    /// framework, whether or not the application reads the location (see <see cref="AppleLocationPermission"/>).
    /// Without <c>NSLocationWhenInUseUsageDescription</c> the system does not ask, and the permission is denied.
    /// </remarks>
    PermissionSource? IPlatformPermissionSources.Location => _locationPermission ??= new AppleLocationPermission(
        NSBundle.MainBundle.ObjectForInfoDictionary("NSLocationWhenInUseUsageDescription") is not null, settings: null);

    /// <inheritdoc/>
    PermissionSource? IPlatformPermissionSources.Notifications => _notificationPermission ??= new iOSNotificationPermission();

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
    /// <remarks>Always <see langword="false"/>: a source answers.</remarks>
    bool IPlatformPermissions.TryQuery(SystemPermission permission, out PermissionStatus status)
    {
        status = PermissionStatus.NotDetermined;
        return false;
    }

    /// <inheritdoc/>
    /// <remarks>Always <see langword="null"/>: a source asks.</remarks>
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
