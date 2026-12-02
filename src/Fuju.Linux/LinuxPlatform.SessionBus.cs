using Fuju.Linux.DBus;

namespace Fuju.Linux;

// The platform's one connection to the session bus, shared by the desktop appearance and the accessibility status.
public sealed partial class LinuxPlatform
{
    private DBusConnection? _sessionBus;
    private bool _sessionBusOpened;

    /// <summary>The bus to use instead of the session bus, for tests; set before the first use of the bus.</summary>
    internal string? SessionBusAddress { get; set; }

    /// <summary>Why <see cref="SessionBus"/> is null, once it has been asked for; for diagnostics.</summary>
    internal string? SessionBusProblem { get; private set; }

    /// <summary>
    /// The connection to the session bus, opened (and watched by the event loop) on first use, or null where there is
    /// none (no session bus, or it could not be reached; then <see cref="SessionBusProblem"/> says why). Opened once:
    /// a connection that fails or closes later is not reopened. UI thread.
    /// </summary>
    internal DBusConnection? SessionBus
    {
        get
        {
            if (_sessionBusOpened)
                return _sessionBus is { IsOpen: true } open ? open : null;
            _sessionBusOpened = true;
            string? address = SessionBusAddress ?? DBusConnection.SessionBusAddress();
            if (address is null)
            {
                SessionBusProblem = "no session bus (DBUS_SESSION_BUS_ADDRESS and XDG_RUNTIME_DIR are unset)";
                return null;
            }
            _sessionBus = DBusConnection.Open(address, out string? error);
            if (_sessionBus is null)
            {
                SessionBusProblem = "the session bus could not be reached: " + error;
                return null;
            }
            _loop.Add(_sessionBus);
            return _sessionBus;
        }
    }

    /// <summary>
    /// Opens another connection to the session bus, watched by the event loop, for something that needs a unique name
    /// of its own (a tray icon); null where there is none. Close it with <see cref="CloseSessionBusConnection"/>.
    /// </summary>
    internal DBusConnection? OpenSessionBusConnection()
    {
        string? address = SessionBusAddress ?? DBusConnection.SessionBusAddress();
        if (address is null)
            return null;
        DBusConnection? connection = DBusConnection.Open(address, out _);
        if (connection is not null)
            _loop.Add(connection);
        return connection;
    }

    /// <summary>Closes a connection opened with <see cref="OpenSessionBusConnection"/>.</summary>
    internal void CloseSessionBusConnection(DBusConnection connection)
    {
        _loop.Remove(connection);
        connection.Dispose();
    }

    private void DisposeSessionBus()
    {
        if (_sessionBus is null)
            return;
        _loop.Remove(_sessionBus);
        _sessionBus.Dispose();
        _sessionBus = null;
    }
}
