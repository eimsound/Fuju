namespace Fuju.Linux.InputMethods;

/// <summary>
/// Where an IBus client finds the input method's bus, as libibus's <c>ibus_get_address</c> and
/// <c>ibus_get_socket_path</c> (<c>src/ibusshare.c</c>) find it.
/// </summary>
/// <remarks>
/// <para>
/// <c>IBUS_ADDRESS</c> wins. Otherwise the address is read from a file that <c>ibus-daemon</c> (or Fcitx 5's IBus
/// frontend, which writes the session bus's address there) keeps: <c>IBUS_ADDRESS_FILE</c>, or
/// <c>$XDG_CONFIG_HOME/ibus/bus/&lt;machine-id&gt;-&lt;host&gt;-&lt;display&gt;</c> (<c>~/.config</c> without
/// <c>XDG_CONFIG_HOME</c>). The machine id comes from <c>/var/lib/dbus/machine-id</c> or <c>/etc/machine-id</c>
/// (<c>machine-id</c> if neither exists). The display part is <c>WAYLAND_DISPLAY</c> as it is when that is set (host
/// <c>unix</c>); otherwise it comes from the X display name, <c>host:number.screen</c>, with an empty host read as
/// <c>unix</c> and the screen dropped. The file's address counts only if its <c>IBUS_DAEMON_PID</c> names a live
/// process (libibus asks <c>kill(pid, 0)</c>; this asks <c>/proc</c>, and takes 0, which Fcitx writes inside a
/// sandbox, as live).
/// </para>
/// <para>
/// Unlike libibus, which names the file from <c>DISPLAY</c>, the X11 backend names it from the display it actually
/// connected to, and also tries the X display's file when a <c>WAYLAND_DISPLAY</c> one is absent (an X11 client in an
/// Xwayland session finds a daemon started either way).
/// </para>
/// </remarks>
internal static class IBusAddress
{
    /// <summary>The bus address an X11 client of <paramref name="xDisplay"/> should use, or null when no input method runs.</summary>
    /// <param name="xDisplay">The X display name connected to (<c>:0</c>), or null for <c>DISPLAY</c>.</param>
    /// <param name="source">Where the address came from, or why there is none; for diagnostics.</param>
    public static string? Resolve(string? xDisplay, out string source)
    {
        string? address = Environment.GetEnvironmentVariable("IBUS_ADDRESS");
        if (!string.IsNullOrEmpty(address))
        {
            source = "IBUS_ADDRESS";
            return address;
        }
        string? file = Environment.GetEnvironmentVariable("IBUS_ADDRESS_FILE");
        if (!string.IsNullOrEmpty(file))
            return FromFile(file, out source);

        string? config = ConfigHome();
        if (config is null)
        {
            source = "no configuration directory (XDG_CONFIG_HOME and HOME are unset)";
            return null;
        }
        string machineId = MachineId();
        source = "no address file";
        string? wayland = Environment.GetEnvironmentVariable("WAYLAND_DISPLAY");
        if (!string.IsNullOrEmpty(wayland))
        {
            address = FromFile(SocketPath(config, machineId, wayland, isWayland: true), out source);
            if (address is not null)
                return address;
        }
        string? x = string.IsNullOrEmpty(xDisplay) ? Environment.GetEnvironmentVariable("DISPLAY") : xDisplay;
        return FromFile(SocketPath(config, machineId, x, isWayland: false), out source);
    }

    /// <summary>The address file's path for a display, as <c>ibus_get_socket_path</c> builds it.</summary>
    /// <param name="configHome">The user's configuration directory.</param>
    /// <param name="machineId">The machine id.</param>
    /// <param name="display">A Wayland display name, or an X display name (null for none: <c>unix-0</c>).</param>
    /// <param name="isWayland">Whether <paramref name="display"/> is a Wayland display name.</param>
    public static string SocketPath(string configHome, string machineId, string? display, bool isWayland)
    {
        string host = "unix";
        string number = "0";
        if (isWayland)
        {
            number = display ?? "wayland-0";
        }
        else if (display is not null)
        {
            int colon = display.IndexOf(':');
            if (colon < 0)
            {
                host = display;
            }
            else
            {
                host = display.Substring(0, colon);
                string rest = display.Substring(colon + 1);
                int dot = rest.IndexOf('.');
                number = dot < 0 ? rest : rest.Substring(0, dot);
            }
            if (host.Length == 0)
                host = "unix";
        }
        return System.IO.Path.Combine(configHome, "ibus", "bus", machineId + "-" + host + "-" + number);
    }

    /// <summary>Reads an address file: its <c>IBUS_ADDRESS</c>, if its <c>IBUS_DAEMON_PID</c> is alive.</summary>
    public static string? FromFile(string path, out string source)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            source = "no address file at " + path;
            return null;
        }
        string? address = null;
        int pid = -1;
        foreach (string line in lines)
        {
            if (line.StartsWith('#'))
                continue;
            if (line.StartsWith("IBUS_ADDRESS=", StringComparison.Ordinal))
                address = line.Substring("IBUS_ADDRESS=".Length);
            else if (line.StartsWith("IBUS_DAEMON_PID=", StringComparison.Ordinal) &&
                !int.TryParse(line.AsSpan("IBUS_DAEMON_PID=".Length), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out pid))
                pid = -1;
        }
        if (string.IsNullOrEmpty(address))
        {
            source = path + " holds no address";
            return null;
        }
        if (pid < 0 || (pid > 0 && !Directory.Exists("/proc/" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture))))
        {
            source = path + " names a daemon that is not running";
            return null;
        }
        source = path;
        return address;
    }

    /// <summary>The machine id, as libibus reads it.</summary>
    public static string MachineId()
    {
        foreach (string path in (ReadOnlySpan<string>)["/var/lib/dbus/machine-id", "/etc/machine-id"])
        {
            try
            {
                string id = File.ReadAllText(path).Trim();
                if (id.Length > 0)
                    return id;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        return "machine-id";
    }

    /// <summary>Whether to reach IBus through its portal on the session bus, as libibus decides: inside Flatpak, or with <c>IBUS_USE_PORTAL</c> set.</summary>
    public static bool ShouldUsePortal() =>
        File.Exists("/.flatpak-info") || Environment.GetEnvironmentVariable("IBUS_USE_PORTAL") is not null;

    private static string? ConfigHome()
    {
        string? config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (!string.IsNullOrEmpty(config))
            return config;
        string? home = Environment.GetEnvironmentVariable("HOME");
        return string.IsNullOrEmpty(home) ? null : System.IO.Path.Combine(home, ".config");
    }
}
