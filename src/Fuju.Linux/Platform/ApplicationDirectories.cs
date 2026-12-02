namespace Fuju.Linux.Platform;

/// <summary>
/// The application's own directories under the XDG base directories, named by its identifier
/// (<see cref="DesktopApplicationId.Value"/>), the one its desktop entry, windows and notifications carry:
/// <c>$XDG_CONFIG_HOME/&lt;id&gt;</c> for its configuration (the settings) and <c>$XDG_STATE_HOME/&lt;id&gt;</c> for
/// state kept between runs (the remembered placements).
/// </summary>
/// <remarks>
/// As the XDG base directory specification says, a variable that is unset, empty or not an absolute path counts as
/// unset, and the defaults are <c>~/.config</c> and <c>~/.local/state</c>. In a Flatpak sandbox these variables point
/// into the application's own directory (<c>~/.var/app/&lt;id&gt;</c>). The identifier is used as one path element,
/// with the characters a file name should not hold escaped as <see cref="PlacementStore.FileName"/> does.
/// </remarks>
internal static class ApplicationDirectories
{
    /// <summary><c>$XDG_CONFIG_HOME/&lt;id&gt;</c>.</summary>
    internal static string Config => Path.Combine(BaseDirectory("XDG_CONFIG_HOME", ".config"), Element);

    /// <summary><c>$XDG_STATE_HOME/&lt;id&gt;</c>.</summary>
    internal static string State => Path.Combine(BaseDirectory("XDG_STATE_HOME", Path.Combine(".local", "state")), Element);

    private static string Element => PlacementStore.FileName(DesktopApplicationId.Value);

    /// <summary>The base directory a variable names, else its default under the home directory.</summary>
    private static string BaseDirectory(string variable, string underHome)
    {
        string? directory = Environment.GetEnvironmentVariable(variable);
        if (!string.IsNullOrEmpty(directory) && Path.IsPathRooted(directory))
            return directory;
        string? home = Environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrEmpty(home))
            home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, underHome);
    }
}
