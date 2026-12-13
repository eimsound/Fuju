using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Win32;

namespace Fuju.Windows;

// A SystemPermission's Windows capability, read from the privacy settings, and the settings' page of its kind.
public sealed unsafe partial class WindowsPlatform : IPlatformPermissions, IPlatformPermissionSources
{
    private PermissionSource? _locationPermission;
    private PermissionSource? _notificationPermission;

    /// <inheritdoc/>
    /// <remarks>
    /// The one capability Windows asks a desktop application about: the application's own access
    /// (<c>AppCapability</c>), asked for with <c>Geolocator.RequestAccessAsync</c>; see <see cref="Win32LocationAccess"/>.
    /// The camera and the microphone are answered from the privacy settings by their capabilities' names, since Windows
    /// asks a desktop application nothing for them.
    /// </remarks>
    PermissionSource? IPlatformPermissionSources.Location => _locationPermission ??= new LocationPermission(this);

    /// <inheritdoc/>
    /// <remarks>
    /// Whether the notification centre shows the application's toasts (<c>ToastNotifier.Setting</c>). Windows asks
    /// nothing: notifications are on until the user turns them off in the settings.
    /// </remarks>
    PermissionSource? IPlatformPermissionSources.Notifications => _notificationPermission ??= new NotificationPermission(this);

    private sealed class LocationPermission(WindowsPlatform platform) : PermissionSource
    {
        public override Uri? SettingsUri { get; } = new("ms-settings:privacy-location");

        public override PermissionStatus Query()
        {
            PermissionStatus settings = QueryConsent("location");
            return settings == PermissionStatus.Granted && Win32LocationAccess.Check() is { } own ? own : settings;
        }

        public override Task<PermissionStatus> RequestAsync()
        {
            platform.RequireUiThread();
            return Query() == PermissionStatus.NotDetermined && Win32LocationAccess.Request(platform, Query) is { } asked
                ? asked
                : Task.FromResult(Query());
        }
    }

    private sealed class NotificationPermission(WindowsPlatform platform) : PermissionSource
    {
        public override Uri? SettingsUri { get; } = new("ms-settings:notifications");

        public override PermissionStatus Query() => platform.RequireNotifications().Status();
    }

    private const string ConsentStore = "Software\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\";
    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;

    private static string? s_consentKey; // The application's own key under a capability's: "NonPackaged", or its package's family name.

    /// <inheritdoc/>
    /// <remarks>
    /// For a permission with <see cref="SystemPermission.WindowsCapability"/>, from the privacy settings Windows keeps
    /// for the capability: restricted when the switch for the whole computer, which only an administrator changes, is
    /// off; denied when the user's switch for all applications, or theirs for desktop applications (for a packaged
    /// application, for it), is off; granted otherwise, and where Windows keeps no setting for the capability.
    /// </remarks>
    bool IPlatformPermissions.TryQuery(SystemPermission permission, out PermissionStatus status)
    {
        status = PermissionStatus.NotDetermined;
        if (permission.WindowsCapability is not { Length: > 0 } capability)
            return false;
        status = QueryConsent(capability);
        return true;
    }

    /// <summary>The status of the capability in the privacy settings of the computer and the user.</summary>
    internal static PermissionStatus QueryConsent(string capability)
    {
        string key = ConsentStore + capability;
        if (IsDenied(Advapi32.HKEY_LOCAL_MACHINE, key))
            return PermissionStatus.Restricted;
        if (IsDenied(Advapi32.HKEY_CURRENT_USER, key) || IsDenied(Advapi32.HKEY_CURRENT_USER, key + "\\" + ConsentKey))
            return PermissionStatus.Denied;
        return PermissionStatus.Granted;
    }

    private static bool IsDenied(nint root, string key)
    {
        Span<char> buffer = stackalloc char[16];
        return Advapi32.TryReadString(root, key, "Value", buffer).SequenceEqual("Deny");
    }

    private static string ConsentKey
    {
        get
        {
            if (s_consentKey is { } known)
                return known;
            uint length = 0;
            int status = Kernel32.GetCurrentPackageFamilyName(&length, null);
            if (status == APPMODEL_ERROR_NO_PACKAGE || length == 0)
                return s_consentKey = "NonPackaged";
            char[] name = new char[length];
            fixed (char* chars = name)
                status = Kernel32.GetCurrentPackageFamilyName(&length, chars);
            return s_consentKey = status == Advapi32.ERROR_SUCCESS && length > 0 ? new string(name, 0, (int)length - 1) : "NonPackaged";
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Windows asks a desktop application nothing: the user turns a capability on and off in the privacy settings. A
    /// component's <see cref="SystemPermission.Source"/>, where it has one, may ask through the system's API instead.
    /// </remarks>
    Task<PermissionStatus>? IPlatformPermissions.RequestAsync(SystemPermission permission, IPlatformWindow? window) => null;

    /// <inheritdoc/>
    /// <remarks>The privacy settings' page of the capability (<c>ms-settings:privacy-webcam</c>).</remarks>
    bool IPlatformPermissions.CanOpenSettings(SystemPermission permission) => permission.WindowsCapability is { Length: > 0 };

    /// <inheritdoc/>
    Task<bool> IPlatformPermissions.OpenSettingsAsync(SystemPermission permission)
    {
        RequireUiThread();
        if (permission.WindowsCapability is not { Length: > 0 } capability)
            return Task.FromResult(false);
        return Win32UriLauncher.Open(new Uri("ms-settings:privacy-" + SettingsPage(capability)), 0);
    }

    /// <summary>The name of the capability's page in the privacy settings, where it differs from the capability's.</summary>
    internal static string SettingsPage(string capability) => capability switch
    {
        "appointments" => "calendar",
        "phoneCall" => "phonecalls",
        "phoneCallHistory" => "callhistory",
        "chat" => "messaging",
        "userNotificationListener" => "notifications",
        "documentsLibrary" => "documents",
        "picturesLibrary" => "pictures",
        "videosLibrary" => "videos",
        "userAccountInformation" => "accountinfo",
        _ => capability.ToLowerInvariant(),
    };
}
