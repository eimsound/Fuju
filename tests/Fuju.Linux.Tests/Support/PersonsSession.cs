using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Linux.Tests.Support;

/// <summary>
/// Cuts the test process off from the session of the person at the machine: their display server, session bus,
/// accessibility bus, input method and home directory. The tests start servers and buses of their own
/// (<see cref="Windowing.DisplayServer"/>, <see cref="Windowing.PrivateBus"/>), which show nothing, and name them to the
/// platform; one that names none finds none and fails, on a desktop as on a machine without one, and never opens a
/// window or registers anything in the person's session. The home directory is an empty one of the run's own, deleted as the
/// process ends: what the platform, its libraries and the servers keep between runs (settings, placements, caches) goes
/// there.
/// </summary>
internal static partial class PersonsSession
{
    private static readonly string[] s_variables =
    [
        "WAYLAND_DISPLAY", "WAYLAND_SOCKET", "DISPLAY", "FUJU_LINUX_BACKEND", "XDG_RUNTIME_DIR", "DBUS_SESSION_BUS_ADDRESS",
        "AT_SPI_BUS_ADDRESS", "IBUS_ADDRESS", "IBUS_ADDRESS_FILE",
        "XDG_CONFIG_HOME", "XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", // Each defaults to a place under HOME.
    ];

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int unsetenv(string name);

    [LibraryImport("libc", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int setenv(string name, string value, int overwrite);

    /// <summary>Runs as the assembly loads, before any test.</summary>
    [ModuleInitializer]
    internal static void Leave()
    {
        if (!OperatingSystem.IsLinux())
            return;
        foreach (string name in s_variables)
        {
            Environment.SetEnvironmentVariable(name, null); // What .NET code reads and child processes inherit.
            unsetenv(name); // What native libraries read, of which .NET keeps a copy.
        }

        // Without an address, AccessKit's D-Bus library looks for the bus at its usual place, where the person's is.
        setenv("DBUS_SESSION_BUS_ADDRESS", "unix:path=/nonexistent/fuju-tests-bus", 1);

        string home = Directory.CreateTempSubdirectory("fuju-tests-home-").FullName;
        Environment.SetEnvironmentVariable("HOME", home);
        setenv("HOME", home, 1);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => DeleteHome(home);
    }

    private static void DeleteHome(string home)
    {
        try
        {
            Directory.Delete(home, recursive: true);
        }
        catch (IOException)
        {
            // A server that is still ending wrote to it meanwhile; it is in the temporary directory.
        }
    }
}
