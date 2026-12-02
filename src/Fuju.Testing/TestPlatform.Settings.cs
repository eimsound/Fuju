using Fuju.Platform;

namespace Fuju.Testing;

public sealed partial class TestPlatform : IPlatformSettingsStore
{
    /// <summary>
    /// The application's settings (<see cref="AppSettings"/>) as the platform keeps them: in memory, for this platform's
    /// life. Fill it before the application reads a setting to start a test with stored values.
    /// </summary>
    public Dictionary<string, string> Settings => field ??= _options.Settings is { } initial ? new(initial) : [];

    /// <inheritdoc/>
    public string? ReadSetting(string key) => Settings.TryGetValue(key, out string? value) ? value : null;

    /// <inheritdoc/>
    public void WriteSetting(string key, string? value)
    {
        if (value is null)
            Settings.Remove(key);
        else
            Settings[key] = value;
    }
}
