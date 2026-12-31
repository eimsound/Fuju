using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Fuju.Linux.Tests.Support;

/// <summary>
/// Cuts the test process off from the session of the person at the machine: their display server, session bus,
/// accessibility bus and input method. The tests start servers and buses of their own
/// (<see cref="Windowing.DisplayServer"/>, <see cref="Windowing.PrivateBus"/>), which show nothing, and name them to the
/// platform; one that names none finds none and fails, on a desktop as on a machine without one, and never opens a
/// window or registers anything in the person's session.
/// </summary>
internal static partial class PersonsSession
{
    private static readonly string[] s_variables =
    [
        "WAYLAND_DISPLAY", "WAYLAND_SOCKET", "DISPLAY", "FUJU_LINUX_BACKEND", "XDG_RUNTIME_DIR", "DBUS_SESSION_BUS_ADDRESS",
        "AT_SPI_BUS_ADDRESS", "IBUS_ADDRESS", "IBUS_ADDRESS_FILE",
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
    }
}
