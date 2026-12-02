namespace Fuju.Generators;

/// <summary>How a platform's host starts an application, which decides the shape of the generated entry point.</summary>
internal enum EntryKind
{
    /// <summary>
    /// A process <c>Main</c> that creates the platform and calls <c>App.Run</c>, which returns when the event
    /// loop ends (macOS, Windows, Linux). iOS uses the same shape: its platform's <c>Run</c> enters
    /// <c>UIApplicationMain</c> and never returns.
    /// </summary>
    Main,

    /// <summary>
    /// A shared library loaded by a Java shell. The only export is <c>JNI_OnLoad</c>, which must be generated in
    /// the published assembly because Native AOT exports functions from that assembly alone; it hands over at
    /// once to the platform, which registers its native methods with <c>RegisterNatives</c>.
    /// </summary>
    AndroidActivity,

    /// <summary>
    /// The browser runtime's <c>Main</c>, which must return to the browser's event loop: it starts the
    /// application asynchronously.
    /// </summary>
    Browser,
}

/// <summary>A platform the entry-point generator can target.</summary>
/// <param name="Id">The value of the <c>FujuPlatform</c> property that selects it.</param>
/// <param name="DisplayName">The platform's name in messages.</param>
/// <param name="PlatformType">The metadata name of its <c>IPlatform</c> implementation.</param>
/// <param name="Assembly">The assembly that declares it.</param>
/// <param name="Kind">The shape of its entry point.</param>
/// <param name="Incomplete">
/// When the platform type exists but cannot yet run on this target, what is missing (reported as a warning).
/// </param>
internal sealed record PlatformTarget(string Id, string DisplayName, string PlatformType, string Assembly, EntryKind Kind, string? Incomplete)
{
    public static readonly PlatformTarget MacOS = new("macos", "macOS", "Fuju.Apple.ApplePlatform", "Fuju.Apple", EntryKind.Main, null);

    public static readonly PlatformTarget Windows = new("windows", "Windows", "Fuju.Windows.WindowsPlatform", "Fuju.Windows", EntryKind.Main, null);

    public static readonly PlatformTarget Linux = new("linux", "Linux", "Fuju.Linux.LinuxPlatform", "Fuju.Linux", EntryKind.Main, null);

    public static readonly PlatformTarget Ios = new(
        "ios", "iOS", "Fuju.Apple.ApplePlatform", "Fuju.Apple", EntryKind.Main,
        "Fuju.Apple implements only macOS so far: on iOS, ApplePlatform.Run must enter UIApplicationMain and open the main window from its UIScene delegate, and the application bundle needs an Info.plist naming that delegate and a Metal library compiled for the iOS SDK");

    public static readonly PlatformTarget Android = new("android", "Android", "Fuju.Android.AndroidPlatform", "Fuju.Android", EntryKind.AndroidActivity, null);

    public static readonly PlatformTarget Browser = new("browser", "the web", "Fuju.Web.WebPlatform", "Fuju.Web", EntryKind.Browser, null);

    /// <summary>Every target, in the order of the <c>FujuPlatform</c> values listed in messages.</summary>
    public static readonly PlatformTarget[] All = [MacOS, Windows, Linux, Ios, Android, Browser];

    /// <summary>The valid <c>FujuPlatform</c> values, for messages.</summary>
    public static string Ids => string.Join(", ", All.Select(static t => t.Id));

    /// <summary>The target of a <c>FujuPlatform</c> value, or <see langword="null"/>.</summary>
    public static PlatformTarget? FromId(string id)
    {
        foreach (PlatformTarget target in All)
        {
            if (string.Equals(target.Id, id, StringComparison.OrdinalIgnoreCase))
                return target;
        }

        return null;
    }

    /// <summary>
    /// The target of a runtime identifier: <c>osx-arm64</c>, <c>win-x64</c>, <c>linux-x64</c>,
    /// <c>linux-bionic-arm64</c>, <c>android-arm64</c>, <c>ios-arm64</c>, <c>iossimulator-arm64</c>,
    /// <c>browser-wasm</c>. Version suffixes (<c>osx.15-arm64</c>) are ignored.
    /// </summary>
    public static PlatformTarget? FromRuntimeIdentifier(string rid)
    {
        string[] parts = rid.ToLowerInvariant().Split('-');
        string os = parts[0];
        int dot = os.IndexOf('.');
        if (dot >= 0)
            os = os.Substring(0, dot);
        return os switch
        {
            "osx" => MacOS,
            "win" or "win7" or "win8" or "win10" or "win81" => Windows,
            "linux" when parts.Length > 1 && parts[1] == "bionic" => Android,
            "linux" => Linux,
            "android" => Android,
            "ios" or "iossimulator" => Ios,
            "browser" => Browser,
            _ => null,
        };
    }

    /// <summary>The target of a platform-specific target framework's identifier (<c>net11.0-ios</c> gives <c>ios</c>).</summary>
    public static PlatformTarget? FromTargetPlatform(string identifier) => identifier.ToLowerInvariant() switch
    {
        "ios" => Ios,
        "android" => Android,
        "browser" => Browser,
        "macos" => MacOS,
        "windows" => Windows,
        _ => null,
    };
}
