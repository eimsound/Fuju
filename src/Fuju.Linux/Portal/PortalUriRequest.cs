using Fuju.Linux.DBus;
using Fuju.Linux.Platform;

namespace Fuju.Linux.Portal;

/// <summary>
/// Opening a URI through the portal's <c>OpenURI.OpenURI</c>, with no option but <c>handle_token</c>, and the task.
/// </summary>
/// <remarks>
/// Response 0 is true; 1 (the user dismissed the portal's chooser of a program) and 2 (no program, or the portal
/// refused) are false. An error answer that means the portal has no OpenURI (<see cref="DesktopPortal.MeansNoInterface"/>)
/// is remembered on the connection and hands the URI to <c>xdg-open</c> (<see cref="XdgOpen"/>), whose answer is the
/// result; any other error answer, and a bus that goes away before the answer, is false.
/// </remarks>
internal sealed class PortalUriRequest(DesktopPortal portal, LinuxPlatform platform, string uri) : PortalRequest(portal)
{
    private readonly TaskCompletionSource<bool> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Whether the system took the URI; completes on the UI thread.</summary>
    public Task<bool> Task => _result.Task;

    protected override void Call(DBusConnection bus, string parentWindow, string token, Action<DBusMessage> reply)
    {
        DBusWriter body = bus.Body();
        body.String(parentWindow);
        body.String(uri);
        var options = body.BeginArray(8);
        body.BeginStruct();
        body.String("handle_token");
        body.Variant("s");
        body.String(token);
        body.EndArray(options);
        bus.Call(DesktopPortal.PortalName, DesktopPortal.PortalPath, DesktopPortal.OpenUriInterface, "OpenURI", "ssa{sv}", reply);
    }

    protected override void Answered(uint response, ref DBusReader results) => _result.TrySetResult(response == 0);

    protected override void Refused(DBusMessage error)
    {
        if (!DesktopPortal.MeansNoInterface(error.ErrorName))
        {
            _result.TrySetResult(false);
            return;
        }
        Portal.OnNoOpenUri();
        XdgOpen.Open(platform, uri, _result);
    }

    protected override void Failed(Exception error) => _result.TrySetResult(false);
}
