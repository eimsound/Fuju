namespace Fuju.Platform;

/// <summary>
/// Where the system keeps an application's settings (<see cref="AppSettings"/>): string values by key, per user and per
/// application, kept across runs. A platform implements it alongside <see cref="IPlatform"/>; the core finds it by a type
/// test the first time a setting is read, so an application without settings keeps none of it.
/// </summary>
/// <remarks>
/// <para>
/// Each system's own place, named by the application's identifier (the one its notifications and desktop entry
/// carry): the user defaults of the application's domain on macOS (<c>NSUserDefaults</c>, the bundle
/// identifier's, or the executable's name outside a bundle); <c>HKCU\Software\&lt;id&gt;\Settings</c> (string
/// values) on Windows, beside the remembered placements in <c>HKCU\Software\&lt;id&gt;\Placements</c>; and
/// <c>$XDG_CONFIG_HOME/&lt;id&gt;/settings</c> on Linux. On Windows and Linux the identifier is the one the application
/// declares (<c>FujuApplicationId</c>, else <c>FujuBundleIdentifier</c>), else the program's name. On iOS, the
/// application's standard user defaults (<c>NSUserDefaults</c>, its bundle identifier's domain, in its container); on
/// Android, the application's default shared preferences (<c>&lt;package&gt;_preferences</c>, in its data directory).
/// On the web, the page's <c>localStorage</c> under keys that start with the declared identifier.
/// </para>
/// <para>
/// Calls come on the UI thread. A value that cannot be read is <see langword="null"/>; a write that fails is dropped
/// (the setting keeps its value for the rest of the run). Keys are short names chosen by the application.
/// </para>
/// </remarks>
public interface IPlatformSettingsStore
{
    /// <summary>The value stored for a key, or <see langword="null"/> if there is none.</summary>
    string? ReadSetting(string key);

    /// <summary>Stores a value for a key, or removes it for <see langword="null"/>.</summary>
    void WriteSetting(string key, string? value);
}
