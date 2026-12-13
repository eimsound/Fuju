using Fuju.Linux.DBus;
using Fuju.Platform;

// A Flatpak sandbox reaches logind on the system bus only by name.
[assembly: FlatpakPermission("--system-talk-name=org.freedesktop.login1")]

namespace Fuju.Linux;

// The computer's sleep, from logind on the system bus, and the desktop's memory warnings, from the portal's memory
// monitor on the session bus; for IPlatform.ObserveSuspension and IPlatform.ObserveMemoryPressure.
public sealed partial class LinuxPlatform
{
    private const string LogindName = "org.freedesktop.login1";
    private const string LogindPath = "/org/freedesktop/login1";
    private const string LogindManager = "org.freedesktop.login1.Manager";
    private const string SleepRule = "type='signal',sender='" + LogindName + "',interface='" + LogindManager
        + "',member='PrepareForSleep',path='" + LogindPath + "'";

    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string MemoryMonitor = "org.freedesktop.portal.MemoryMonitor";
    private const string MemoryRule = "type='signal',interface='" + MemoryMonitor + "',member='LowMemoryWarning',path='" + PortalPath + "'";

    /// <summary>GLib's <c>G_MEMORY_MONITOR_WARNING_LEVEL_CRITICAL</c>: the system ends processes, ours among them.</summary>
    private const byte CriticalMemoryLevel = 255;

    private DBusConnection? _systemBus;
    private Action<bool>? _sleep;
    private Action<bool>? _memoryWarned;
    private bool _memoryHandlerAdded;

    /// <summary>The bus to use instead of the system bus, for tests; set before suspension is observed.</summary>
    internal string? SystemBusAddress { get; set; }

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Suspended from logind's <c>PrepareForSleep(true)</c> to <c>PrepareForSleep(false)</c>, on a connection to the
    /// system bus opened while this is observed. Without a delay inhibitor, logind does not wait for the application:
    /// the notice is handled before the computer sleeps when the application gets to run in between, and otherwise as
    /// it wakes, just before the notice that it woke.
    /// </para>
    /// <para>
    /// Where there is no system bus to reach (a Flatpak sandbox without <c>--system-talk-name=org.freedesktop.login1</c>
    /// in its finish arguments, which this assembly declares so that Fuju's Flatpak manifest has it; a system without
    /// logind), sleep is not reported.
    /// </para>
    /// </remarks>
    public void ObserveSuspension(Action<bool>? changed)
    {
        RequireUiThread();
        _sleep = changed;
        if (changed is not null && _systemBus is null)
        {
            string? address = SystemBusAddress ?? Environment.GetEnvironmentVariable("DBUS_SYSTEM_BUS_ADDRESS");
            if (string.IsNullOrEmpty(address))
                address = "unix:path=/var/run/dbus/system_bus_socket"; // The specification's default.
            DBusConnection? bus = DBusConnection.Open(address, out _, timeoutMilliseconds: 1000);
            if (bus is null)
                return;
            _systemBus = bus;
            _loop.Add(bus);
            bus.OnSignal(OnSystemSignal);
            try
            {
                bus.AddMatch(SleepRule);
            }
            catch (IOException)
            {
                CloseSystemBus();
            }
        }
        else if (changed is null)
        {
            CloseSystemBus();
        }
    }

    private void OnSystemSignal(DBusMessage signal)
    {
        if (signal.Member != "PrepareForSleep" || signal.Interface != LogindManager || signal.Signature != "b")
            return;
        bool start = signal.Reader().Boolean();
        _sleep?.Invoke(start);
    }

    private void CloseSystemBus()
    {
        if (_systemBus is null)
            return;
        _loop.Remove(_systemBus);
        _systemBus.Dispose();
        _systemBus = null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The XDG desktop portal's memory monitor (<c>LowMemoryWarning</c>, which the portal passes on from the system's
    /// low-memory monitor): the critical level (255) is critical, the lower ones (50, 100) are warnings. Nothing is
    /// reported where no portal implements it.
    /// </remarks>
    public void ObserveMemoryPressure(Action<bool>? warned)
    {
        RequireUiThread();
        bool was = _memoryWarned is not null;
        _memoryWarned = warned;
        if (was == (warned is not null) || SessionBus is not { } bus)
            return;
        try
        {
            if (warned is null)
            {
                bus.RemoveMatch(MemoryRule);
                return;
            }

            if (!_memoryHandlerAdded)
            {
                _memoryHandlerAdded = true;
                bus.OnSignal(OnMemorySignal);
            }

            bus.AddMatch(MemoryRule);
        }
        catch (IOException)
        {
            // The session bus went away: nothing will be reported.
        }
    }

    private void OnMemorySignal(DBusMessage signal)
    {
        if (signal.Member != "LowMemoryWarning" || signal.Interface != MemoryMonitor || signal.Signature != "y")
            return;
        byte level = signal.Reader().Byte();
        _memoryWarned?.Invoke(level >= CriticalMemoryLevel);
    }
}
