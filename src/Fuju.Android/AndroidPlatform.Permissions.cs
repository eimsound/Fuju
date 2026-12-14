using Android.Content;
using Fuju.Platform;

namespace Fuju.Android;

// The runtime permissions of a SystemPermission's Android names, and the application's page of the system's settings.
public sealed partial class AndroidPlatform : IPlatformPermissions
{
    /// <inheritdoc/>
    /// <remarks>
    /// For a permission with <see cref="SystemPermission.AndroidPermissions"/>: granted when the system grants any of
    /// them, otherwise not determined until the user has answered a question for one, and denied from then on (see
    /// <see cref="AndroidPermissions"/>).
    /// </remarks>
    bool IPlatformPermissions.TryQuery(SystemPermission permission, out PermissionStatus status)
    {
        status = PermissionStatus.NotDetermined;
        if (permission.AndroidPermissions.Count == 0)
            return false;
        status = NotificationsBeforeTheirPermission(permission.AndroidPermissions) ?? AndroidPermissions.Query(ApplicationContext, permission.AndroidPermissions);
        return true;
    }

    /// <summary>
    /// Before Android 13 there is no permission for notifications, and the system asks nothing: an application shows
    /// them until the user turns them off in the settings. For <c>POST_NOTIFICATIONS</c> alone on those versions,
    /// whether they are on (<c>NotificationManager.areNotificationsEnabled</c>); otherwise <see langword="null"/>.
    /// </summary>
    private PermissionStatus? NotificationsBeforeTheirPermission(IReadOnlyList<string> names)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) || names.Count != 1 || names[0] != "android.permission.POST_NOTIFICATIONS")
            return null;
        return global::Android.App.NotificationManager.FromContext(ApplicationContext) is { } manager && !manager.AreNotificationsEnabled()
            ? PermissionStatus.Denied
            : PermissionStatus.Granted;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Asks through the window's activity, else the activity in front, in the process's one queue of questions; a
    /// permission already granted answers at once. Where the user refused twice, the system answers without asking.
    /// </remarks>
    Task<PermissionStatus>? IPlatformPermissions.RequestAsync(SystemPermission permission, IPlatformWindow? window)
    {
        IReadOnlyList<string> names = permission.AndroidPermissions;
        if (names.Count == 0)
            return null;
        if (NotificationsBeforeTheirPermission(names) is { } notifications)
            return Task.FromResult(notifications);
        if (AndroidPermissions.Query(ApplicationContext, names) == PermissionStatus.Granted)
            return Task.FromResult(PermissionStatus.Granted);
        FujuActivity? activity = (window as AndroidWindow)?.Activity;
        return AskAsync([.. names], activity);
    }

    private async Task<PermissionStatus> AskAsync(string[] names, FujuActivity? activity)
    {
        await AndroidPermissions.Ask(names, () => activity is { IsFinishing: false, IsDestroyed: false } ? activity : LaunchingActivity);
        return AndroidPermissions.Query(ApplicationContext, names);
    }

    /// <inheritdoc/>
    /// <remarks>The application's page of the system's settings (<c>ACTION_APPLICATION_DETAILS_SETTINGS</c>), where each of its permissions is listed.</remarks>
    bool IPlatformPermissions.CanOpenSettings(SystemPermission permission) => true;

    /// <inheritdoc/>
    Task<bool> IPlatformPermissions.OpenSettingsAsync(SystemPermission permission)
    {
        Context context = CurrentContext;
        var intent = new Intent(global::Android.Provider.Settings.ActionApplicationDetailsSettings,
            global::Android.Net.Uri.FromParts("package", context.PackageName, null));
        if (context is not global::Android.App.Activity)
            intent.AddFlags(ActivityFlags.NewTask);
        try
        {
            context.StartActivity(intent);
            return Task.FromResult(true);
        }
        catch (ActivityNotFoundException)
        {
            return Task.FromResult(false);
        }
    }

    private Context ApplicationContext => CurrentContext.ApplicationContext ?? CurrentContext;
}
