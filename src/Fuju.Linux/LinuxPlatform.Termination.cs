using Fuju.Lifecycle;
using Fuju.Linux.DBus;
using Fuju.Linux.Portal;

namespace Fuju.Linux;

// The system ending the application: a termination signal, and the end of the user's session as the desktop portal
// announces it; for IPlatform.ObserveTermination.
public sealed partial class LinuxPlatform
{
    private const string InhibitInterface = "org.freedesktop.portal.Inhibit";
    private const string SessionInterface = "org.freedesktop.portal.Session";
    private const string SessionStateRule = "type='signal',interface='" + InhibitInterface + "',member='StateChanged',path='" + PortalPath + "'";

    // The portal's session states (org.freedesktop.portal.Inhibit, StateChanged's session-state).
    private const uint SessionQueryEnd = 2;
    private const uint SessionEnding = 3;

    private Action? _termination;
    private TerminationSignals? _terminationSignals;
    private DBusConnection? _sessionMonitorBus;
    private string? _sessionMonitorToken;
    private string? _sessionMonitor; // The monitor session's object, once the portal has named it in a signal.

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// The notice is a termination signal (<c>SIGTERM</c>, which the system, a service manager and a session that ends
    /// send; <c>SIGINT</c> from Ctrl+C in a terminal; <c>SIGHUP</c> when the terminal goes), taken on the UI thread: the
    /// application ends in order and <see cref="Run"/> returns. A second signal ends the process at once.
    /// </para>
    /// <para>
    /// Where the desktop portal watches the session (<c>org.freedesktop.portal.Inhibit</c>'s monitor: GNOME and KDE
    /// Plasma), the end of the session is the notice as well: the application ends when the portal says the session is
    /// ending, and the portal's question before that is answered at once, since the application does not hold the
    /// session back. On other desktops the session's end arrives as the signal, or as the loss of the display, which
    /// gives no notice. <c>SIGKILL</c> gives none anywhere.
    /// </para>
    /// </remarks>
    public void ObserveTermination(Action? terminating)
    {
        RequireUiThread();
        _termination = terminating;
        _terminationSignals?.Dispose();
        _terminationSignals = terminating is null ? null : new TerminationSignals(Post, OnTerminated);
        if (terminating is null)
            StopSessionMonitor();
        else if (_sessionMonitorToken is null)
            StartSessionMonitor();
    }

    /// <summary>The system ends the application, on the UI thread: the application ends, then the loop.</summary>
    private void OnTerminated()
    {
        _termination?.Invoke();
        RequestStop();
    }

    private void StartSessionMonitor()
    {
        if (SessionBus is not { } bus)
            return;
        // Ours: the tokens name this connection's request and session; the portal builds their paths from them.
        string token = "fuju_monitor_" + ((uint)Random.Shared.Next()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        try
        {
            bus.AddMatch(SessionStateRule);
            DBusWriter body = bus.Body();
            body.String(""); // No parent window.
            var options = body.BeginArray(8);
            body.BeginStruct();
            body.String("handle_token");
            body.Variant("s");
            body.String(token);
            body.BeginStruct();
            body.String("session_handle_token");
            body.Variant("s");
            body.String(token);
            body.EndArray(options);
            // A portal without the monitor answers with an error, and then the session's end is not reported.
            bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, InhibitInterface, "CreateMonitor", "sa{sv}", null);
        }
        catch (IOException)
        {
            return;
        }

        if (!ReferenceEquals(_sessionMonitorBus, bus))
            bus.OnSignal(OnSessionSignal);
        _sessionMonitorBus = bus;
        _sessionMonitorToken = token;
    }

    private void StopSessionMonitor()
    {
        if (_sessionMonitorToken is null)
            return;
        _sessionMonitorToken = null;
        if (_sessionMonitorBus is not { IsOpen: true } bus)
            return;
        try
        {
            bus.RemoveMatch(SessionStateRule);
            if (_sessionMonitor is { } session)
            {
                bus.Body();
                bus.Call(DesktopPortal.PortalName, session, SessionInterface, "Close", "", null);
            }
        }
        catch (IOException)
        {
            // The session bus went away, and the monitor with it.
        }

        _sessionMonitor = null;
    }

    // StateChanged(o session_handle, a{sv} state), sent to this connection for its own monitor.
    private void OnSessionSignal(DBusMessage signal)
    {
        if (signal.Member != "StateChanged" || signal.Interface != InhibitInterface || signal.Signature != "oa{sv}"
            || _sessionMonitorToken is not { } token || _sessionMonitorBus is not { } bus)
            return;
        DBusReader reader = signal.Reader();
        string session = reader.String();
        if (!session.EndsWith("/" + token, StringComparison.Ordinal))
            return;
        _sessionMonitor = session;
        uint state = 0;
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            string key = reader.String();
            string type = reader.Signature();
            if (key == "session-state" && type == "u")
                state = reader.UInt32();
            else
                reader.Skip(type);
        }

        if (state is not (SessionQueryEnd or SessionEnding))
            return;
        try
        {
            // The portal waits for this before the session goes on ending.
            DBusWriter body = bus.Body();
            body.String(session);
            bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, InhibitInterface, "QueryEndResponse", "o", null);
        }
        catch (IOException)
        {
        }

        if (state == SessionEnding)
            Guard(_ => OnTerminated());
    }
}
