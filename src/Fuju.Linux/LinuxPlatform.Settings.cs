using System.Text;
using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux;

/// <summary>
/// The application's settings (<see cref="AppSettings"/>) in one text file, <c>$XDG_CONFIG_HOME/&lt;id&gt;/settings</c>,
/// in the application's own configuration directory (<see cref="ApplicationDirectories.Config"/>, named by its
/// identifier; <c>$XDG_CONFIG_HOME</c> defaults to <c>~/.config</c>). The remembered placements are state, under
/// <c>$XDG_STATE_HOME/&lt;id&gt;</c>.
/// </summary>
/// <remarks>
/// The file is read the first time a setting is, and written whole after each change, through a temporary file that
/// replaces it, so a crash leaves the old file or the new one. Its first line is <c>fuju-settings 1</c>; each further
/// line is <c>key=value</c>, with <c>\</c>, a line break, a carriage return and (in the key) <c>=</c> written as
/// <c>\\</c>, <c>\n</c>, <c>\r</c> and <c>\=</c>. A file that cannot be read counts as empty; one that cannot be
/// written is skipped.
/// </remarks>
public sealed partial class LinuxPlatform : IPlatformSettingsStore
{
    private const string SettingsMagic = "fuju-settings 1";
    private Dictionary<string, string>? _settings;

    /// <inheritdoc/>
    public string? ReadSetting(string key) => LoadSettings().TryGetValue(key, out string? value) ? value : null;

    /// <inheritdoc/>
    public void WriteSetting(string key, string? value)
    {
        Dictionary<string, string> settings = LoadSettings();
        if (value is null ? !settings.Remove(key) : settings.TryGetValue(key, out string? old) && old == value)
            return;
        if (value is not null)
            settings[key] = value;
        SaveSettings(settings);
    }

    private static string SettingsFile() => System.IO.Path.Combine(ApplicationDirectories.Config, "settings");

    private Dictionary<string, string> LoadSettings()
    {
        if (_settings is { } loaded)
            return loaded;
        _settings = ReadSettingsFile(SettingsFile());
        return _settings;
    }

    /// <summary>Reads a settings file; empty when it cannot be read or is not one.</summary>
    internal static Dictionary<string, string> ReadSettingsFile(string file)
    {
        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            string[] lines = File.ReadAllLines(file);
            if (lines.Length == 0 || lines[0] != SettingsMagic)
                return settings;
            for (int i = 1; i < lines.Length; i++)
            {
                if (Split(lines[i], out string key, out string value))
                    settings[key] = value;
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return settings;
    }

    private void SaveSettings(Dictionary<string, string> settings) => WriteSettingsFile(SettingsFile(), settings);

    /// <summary>Writes a settings file whole, through a temporary file; skipped when it cannot be written.</summary>
    internal static void WriteSettingsFile(string file, Dictionary<string, string> settings)
    {
        var text = new StringBuilder(SettingsMagic).Append('\n');
        foreach (KeyValuePair<string, string> setting in settings)
        {
            Escape(text, setting.Key, key: true);
            text.Append('=');
            Escape(text, setting.Value, key: false);
            text.Append('\n');
        }

        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            string temporary = file + ".tmp";
            File.WriteAllText(temporary, text.ToString());
            File.Move(temporary, file, overwrite: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void Escape(StringBuilder text, string value, bool key)
    {
        foreach (char c in value)
        {
            switch (c)
            {
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '=' when key:
                    text.Append("\\=");
                    break;
                default:
                    text.Append(c);
                    break;
            }
        }
    }

    /// <summary>Splits a line at its first unescaped <c>=</c> and unescapes both sides.</summary>
    internal static bool Split(string line, out string key, out string value)
    {
        var part = new StringBuilder();
        key = "";
        bool inKey = true;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '\\' && i + 1 < line.Length)
            {
                char next = line[++i];
                part.Append(next switch { 'n' => '\n', 'r' => '\r', _ => next });
            }
            else if (c == '=' && inKey)
            {
                key = part.ToString();
                part.Clear();
                inKey = false;
            }
            else
            {
                part.Append(c);
            }
        }

        value = part.ToString();
        return !inKey && key.Length > 0;
    }
}
