namespace Fuju.Linux.Platform;

/// <summary>
/// The application's identifier on the desktop: what windows report as Wayland's <c>xdg_toplevel.set_app_id</c> and
/// as both strings of X11's <c>WM_CLASS</c>, so that shells match them to the desktop entry <c>&lt;id&gt;.desktop</c>,
/// its icon and its AppStream metainfo, which packaging names after the same identifier.
/// </summary>
/// <remarks>
/// <para>
/// <b>Where it comes from, in order.</b>
/// <list type="number">
/// <item>The build: <c>FujuApplicationId</c> (Fuju.Linux.targets, which defaults it from <c>FujuBundleIdentifier</c>
/// or the assembly name and checks it against Flatpak's rules) reaches the program as the runtime configuration
/// option <c>Fuju.Linux.ApplicationId</c>, which Native AOT compiles into the executable; reading it is one lookup in
/// the runtime's property table, once per process.</item>
/// <item><c>FLATPAK_ID</c>, which Flatpak sets in the sandbox, for a program built without Fuju's build files. The
/// build's identifier comes first because the same variable is also inherited by programs started inside another
/// application's sandbox (a development environment installed from Flathub running <c>dotnet run</c>), whose windows
/// would otherwise claim that application's identity; Fuju's generated Flatpak manifest uses the build's identifier,
/// so in its sandbox the two agree.</item>
/// <item>The program's name: the file name of the first command-line argument, which is the executable under Native
/// AOT and the entry assembly under the JIT, also when <c>dotnet</c> runs the assembly; <c>application</c> without
/// one.</item>
/// </list>
/// </para>
/// </remarks>
internal static class DesktopApplicationId
{
    /// <summary>The runtime configuration option (RuntimeHostConfigurationOption) the build sets.</summary>
    internal const string ConfigurationName = "Fuju.Linux.ApplicationId";

    private static string? s_value;

    /// <summary>The identifier, worked out on first use.</summary>
    public static string Value => s_value ??= Resolve(AppContext.GetData(ConfigurationName) as string, Environment.GetEnvironmentVariable("FLATPAK_ID"), ProgramPath);

    /// <summary>The runtime configuration option the build sets from <c>FujuAppName</c> (Fuju.Linux.targets).</summary>
    internal const string NameConfigurationName = "Fuju.Linux.AppName";

    private static string? s_name;

    /// <summary>
    /// The application's name as the desktop's services show it (a tray icon's title, the application name of a
    /// notification): the name it declared (<c>FujuAppName</c>), else the program's name, else the identifier.
    /// </summary>
    public static string Name => s_name ??= ResolveName(AppContext.GetData(NameConfigurationName) as string, ProgramPath, Value);

    /// <summary>
    /// The program's path as it names the program: the first command-line argument (the entry assembly under the JIT,
    /// the executable under Native AOT), else the executable's path.
    /// </summary>
    internal static string? ProgramPath
    {
        get
        {
            string[] arguments = Environment.GetCommandLineArgs();
            return arguments.Length > 0 && !string.IsNullOrEmpty(arguments[0]) ? arguments[0] : Environment.ProcessPath;
        }
    }

    /// <summary>The name from what the build configured, the program's path and the identifier.</summary>
    internal static string ResolveName(string? configured, string? processPath, string id)
    {
        if (!string.IsNullOrEmpty(configured))
            return configured;
        string name = ProgramName(processPath);
        return name.Length == 0 ? id : name;
    }

    /// <summary>The identifier from what the build configured, Flatpak's variable and the program's path.</summary>
    internal static string Resolve(string? configured, string? flatpakId, string? processPath)
    {
        if (!string.IsNullOrEmpty(configured))
            return configured;
        if (!string.IsNullOrEmpty(flatpakId))
            return flatpakId;
        string name = ProgramName(processPath);
        return name.Length == 0 ? "application" : name;
    }

    /// <summary>
    /// The program's file name, without the <c>.dll</c> of an entry assembly run by <c>dotnet</c>. A Linux executable
    /// has no extension: everything after a dot in its name (<c>Org.Example.Notes</c>) is part of the name.
    /// </summary>
    private static string ProgramName(string? processPath)
    {
        string name = string.IsNullOrEmpty(processPath) ? "" : Path.GetFileName(processPath);
        return name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
