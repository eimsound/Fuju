using System.Text;

namespace Fuju.Windows.Win32;

/// <summary>
/// The application's identifier on Windows and the places named after it: its key in the registry and its folder of
/// local application data, where the framework keeps what it remembers for the application.
/// </summary>
/// <remarks>
/// <para>
/// The identifier is the one the application declares for the other systems, <c>FujuApplicationId</c> (Linux) or else
/// <c>FujuBundleIdentifier</c> (macOS), which the build passes as the runtime configuration option
/// <see cref="ConfigurationName"/> (Native AOT compiles it into the executable). Without one it is the program's name:
/// the file name of the first command-line argument, which is the executable under Native AOT and the entry assembly
/// under the JIT, also when <c>dotnet</c> runs the assembly (a test host), so that such a program is not taken for
/// <c>dotnet</c>.
/// </para>
/// <para>
/// One identifier names everything, as Windows' conventions for a per-user desktop application place it:
/// <list type="bullet">
/// <item><c>HKCU\Software\&lt;id&gt;\Settings</c>: the settings (<see cref="Win32AppSettings"/>);</item>
/// <item><c>HKCU\Software\&lt;id&gt;\Placements</c>: the windows' remembered placements;</item>
/// <item><c>HKCU\Software\Classes\AppUserModelId\&lt;id&gt;</c>: the notifications' registration, the system's own
/// place (<see cref="Win32Notifications"/>);</item>
/// <item><c>%LOCALAPPDATA%\&lt;id&gt;</c>: the notifications' icon and the web views' default data folder.</item>
/// </list>
/// </para>
/// </remarks>
internal static class ApplicationIdentity
{
    /// <summary>
    /// The runtime configuration option (RuntimeHostConfigurationOption) that carries the application's identifier;
    /// Fuju.Windows.targets sets it from <c>FujuApplicationId</c> or <c>FujuBundleIdentifier</c>.
    /// </summary>
    internal const string ConfigurationName = "Fuju.Windows.ApplicationId";

    private static string? s_value;

    /// <summary>The identifier, worked out on first use.</summary>
    internal static string Value => s_value ??= For(AppContext.GetData(ConfigurationName) as string, ProgramPath);

    /// <summary>The application's key under <c>HKEY_CURRENT_USER</c>: <c>Software\&lt;id&gt;</c>.</summary>
    internal static string RegistryKey => "Software\\" + Value;

    /// <summary>
    /// The application's folder of local application data, <c>%LOCALAPPDATA%\&lt;id&gt;</c>; null without a local
    /// application data folder.
    /// </summary>
    internal static string? DataFolder
    {
        get
        {
            string? local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            return string.IsNullOrEmpty(local) ? null : Path.Combine(local, Value);
        }
    }

    /// <summary>
    /// The program's path as it names the program: the first command-line argument (the entry assembly under the JIT,
    /// the executable under Native AOT), else the executable's path.
    /// </summary>
    internal static string ProgramPath
    {
        get
        {
            string[] arguments = Environment.GetCommandLineArgs();
            return arguments.Length > 0 && !string.IsNullOrEmpty(arguments[0]) ? arguments[0] : Environment.ProcessPath ?? "";
        }
    }

    /// <summary>
    /// The identifier from what the build configured, else the program's file name, in the characters an application
    /// user model id allows (others become <c>-</c>) and at most 128 of them. Those characters are also valid in a
    /// registry key's and a folder's name.
    /// </summary>
    internal static string For(string? configured, string programPath)
    {
        string name = string.IsNullOrWhiteSpace(configured) ? Path.GetFileNameWithoutExtension(programPath) : configured.Trim();
        if (name.Length == 0)
            name = "Application";
        StringBuilder id = new(name.Length);
        foreach (char c in name)
            id.Append(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-');
        if (id.Length > 128)
            id.Length = 128; // An application user model id has at most 128 characters.
        if (id[0] == '.')
            id[0] = '-'; // "." and ".." are not names of keys or folders.
        return id.ToString();
    }
}
