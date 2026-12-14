using Fuju.Linux.DBus;

namespace Fuju.Linux.Portal;

/// <summary>
/// Asking the portal for the camera (<c>Camera.AccessCamera</c>) or for the location (<c>Location.CreateSession</c>,
/// then <c>Location.Start</c> on the session, which is closed when the request ends), and the task.
/// </summary>
/// <remarks>
/// Response 0 is granted; 1 (the user refused, now or in an answer the portal remembers) is denied; 2 (the request
/// ended otherwise) leaves the permission as it was. An error answer that means the portal has no such interface
/// (<see cref="DesktopPortal.MeansNoInterface"/>) is granted, since nothing asks; any other error answer is denied. A
/// bus that goes away before the answer leaves the permission as it was.
/// </remarks>
internal sealed class PortalAccessRequest(DesktopPortal portal, bool location, Action<byte> answered) : PortalRequest(portal)
{
    internal const string CameraInterface = "org.freedesktop.portal.Camera";
    internal const string LocationInterface = "org.freedesktop.portal.Location";
    private const string SessionInterface = "org.freedesktop.portal.Session";

    private readonly TaskCompletionSource<PermissionStatus> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string? _session;

    /// <summary>The permission after the answer; completes on the UI thread.</summary>
    public Task<PermissionStatus> Task => _result.Task;

    protected override void Call(DBusConnection bus, string parentWindow, string token, Action<DBusMessage> reply)
    {
        if (!location)
        {
            DBusWriter body = bus.Body();
            WriteToken(body, "handle_token", token);
            bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, CameraInterface, "AccessCamera", "a{sv}", reply);
            return;
        }

        DBusWriter create = bus.Body();
        WriteToken(create, "session_handle_token", token);
        bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, LocationInterface, "CreateSession", "a{sv}", created =>
        {
            if (IsDone)
                return;
            if (created.Type != DBusMessageType.MethodReturn || created.Signature != "o")
            {
                reply(created); // An error answer, or something that is no session: the request ends on it.
                return;
            }

            _session = created.Reader().String();
            try
            {
                DBusWriter start = bus.Body();
                start.String(_session);
                start.String(parentWindow);
                WriteToken(start, "handle_token", token);
                bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, LocationInterface, "Start", "osa{sv}", reply);
            }
            catch (IOException e)
            {
                Fail(e);
            }
        });
    }

    private static void WriteToken(DBusWriter body, string name, string token)
    {
        var options = body.BeginArray(8);
        body.BeginStruct();
        body.String(name);
        body.Variant("s");
        body.String(token);
        body.EndArray(options);
    }

    protected override void Answered(uint response, ref DBusReader results)
    {
        if (response == 0)
            Complete(PermissionStatus.Granted);
        else if (response == 1)
            Complete(PermissionStatus.Denied);
        else
            _result.TrySetResult(PermissionStatus.NotDetermined);
    }

    protected override void Refused(DBusMessage error) =>
        Complete(DesktopPortal.MeansNoInterface(error.ErrorName) ? PermissionStatus.Granted : PermissionStatus.Denied);

    protected override void Failed(Exception error) => _result.TrySetResult(PermissionStatus.NotDetermined);

    private void Complete(PermissionStatus status)
    {
        answered((byte)status);
        _result.TrySetResult(status);
    }

    protected override void OnFinished()
    {
        if (_session is not { } session || !Portal.IsOpen)
            return;
        _session = null;
        try
        {
            // The location service runs for an open session; the answer was all this one was for.
            Portal.Bus.Body();
            Portal.Bus.Call(DesktopPortal.PortalName, session, SessionInterface, "Close", "", null);
        }
        catch (IOException)
        {
        }
    }
}
