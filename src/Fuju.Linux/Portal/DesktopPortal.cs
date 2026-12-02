using Fuju.Linux.DBus;

namespace Fuju.Linux.Portal;

/// <summary>
/// The connection to the XDG desktop portal (<c>org.freedesktop.portal.Desktop</c> on the session bus) that file
/// dialogs use: one per platform, opened by the first dialog, with the portal requests in flight on it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Requests.</b> A portal call returns at once with the path of an <c>org.freedesktop.portal.Request</c> object,
/// whose <c>Response</c> signal later carries the result. Since xdg-desktop-portal 0.9 the path is predictable from
/// the caller's unique name and the <c>handle_token</c> option
/// (<c>/org/freedesktop/portal/desktop/request/SENDER/TOKEN</c>), so a request is registered here and subscribed to
/// (a match rule) before the call is sent, and a <c>Response</c> that arrives before the call's reply still reaches
/// it. One signal handler serves every request, by path.
/// </para>
/// <para>
/// <b>Availability.</b> The first dialog reads the FileChooser interface's <c>version</c> property, waiting at most
/// <see cref="ProbeTimeout"/> milliseconds (the bus may be starting the portal). An error answer (no portal, or a
/// portal without a FileChooser) makes every dialog on this connection throw <see cref="NotSupportedException"/>; no
/// answer in time lets the dialog go ahead and fail later, through its task, if the portal never answers.
/// </para>
/// <para>
/// <b>Disconnection.</b> When the bus connection closes by itself, every request in flight fails with an
/// <see cref="IOException"/>, and the next dialog opens a new connection.
/// </para>
/// </remarks>
internal sealed class DesktopPortal : IDisposable
{
    /// <summary>How long the first dialog waits for the portal to say whether it has a FileChooser.</summary>
    internal const int ProbeTimeout = 3000; // Ours: a protocol wait, long enough for a portal started on demand.

    internal const string PortalName = "org.freedesktop.portal.Desktop";
    internal const string PortalPath = "/org/freedesktop/portal/desktop";
    internal const string FileChooserInterface = "org.freedesktop.portal.FileChooser";
    internal const string RequestInterface = "org.freedesktop.portal.Request";

    private readonly LinuxPlatform _platform;
    private readonly DBusConnection _bus;
    private readonly Dictionary<string, PortalFileDialog> _requests = new(StringComparer.Ordinal);
    private readonly string _requestPrefix;
    private uint _tokens;
    private bool _probed;
    private uint _version;
    private string? _unavailable;

    private DesktopPortal(LinuxPlatform platform, DBusConnection bus)
    {
        _platform = platform;
        _bus = bus;
        // The sender part of a request path: the unique name without ':' and with '.' replaced by '_'.
        _requestPrefix = "/org/freedesktop/portal/desktop/request/" + bus.UniqueName.TrimStart(':').Replace('.', '_') + "/";
        bus.OnSignal(OnSignal);
        bus.Disconnected = OnDisconnected;
        platform.Loop.Add(bus);
    }

    /// <summary>Whether the connection is still open.</summary>
    public bool IsOpen => _bus.IsOpen;

    /// <summary>The bus connection.</summary>
    internal DBusConnection Bus => _bus;

    /// <summary>The FileChooser version the portal reported; 0 until it has answered.</summary>
    internal uint FileChooserVersion => _version;

    /// <summary>The requests in flight, for tests.</summary>
    internal int PendingRequests => _requests.Count;

    /// <summary>Whether the Response of the request at <paramref name="path"/> is routed to a dialog, for tests.</summary>
    internal bool IsSubscribed(string path) => _requests.ContainsKey(path);

    /// <summary>Opens the connection to the bus at <paramref name="address"/> (the session bus when null).</summary>
    /// <exception cref="NotSupportedException">There is no session bus, or it cannot be reached.</exception>
    public static DesktopPortal Open(LinuxPlatform platform, string? address)
    {
        address ??= DBusConnection.SessionBusAddress()
            ?? throw new NotSupportedException("File dialogs need the XDG desktop portal, but there is no session bus (DBUS_SESSION_BUS_ADDRESS and XDG_RUNTIME_DIR are unset).");
        DBusConnection bus = DBusConnection.Open(address, out string? error)
            ?? throw new NotSupportedException("File dialogs need the XDG desktop portal, but the session bus could not be reached: " + error);
        return new DesktopPortal(platform, bus);
    }

    /// <summary>
    /// Throws <see cref="NotSupportedException"/> unless the portal has a FileChooser able to show a dialog that
    /// chooses folders (<paramref name="folders"/>; version 3) or files. Asks the portal the first time.
    /// </summary>
    public void RequireFileChooser(bool folders)
    {
        if (!_probed)
            Probe();
        if (_unavailable is not null)
            throw new NotSupportedException("File dialogs need the XDG desktop portal's FileChooser: " + _unavailable);
        if (folders && _version is > 0 and < 3)
            throw new NotSupportedException("The XDG desktop portal's FileChooser is version " + _version.ToString(System.Globalization.CultureInfo.InvariantCulture) + "; choosing folders needs version 3.");
    }

    private void Probe()
    {
        DBusWriter body = _bus.Body();
        body.String(FileChooserInterface);
        body.String("version");
        DBusMessage? reply;
        try
        {
            reply = _bus.CallAndWait(PortalName, PortalPath, "org.freedesktop.DBus.Properties", "Get", "ss", ProbeTimeout);
        }
        catch (IOException e)
        {
            throw new NotSupportedException("File dialogs need the XDG desktop portal, but the session bus failed: " + e.Message, e);
        }
        if (reply is null)
            return; // Not settled: the next dialog asks again.
        _probed = true;
        if (reply.Type == DBusMessageType.Error)
        {
            _unavailable = reply.ErrorText();
            return;
        }
        DBusReader reader = reply.Reader();
        _version = reply.Signature == "v" && reader.Signature() == "u" ? reader.UInt32() : 1;
    }

    /// <summary>A new <c>handle_token</c> (letters, digits and '_' only) and the request path it predicts.</summary>
    internal (string Token, string Path) NextRequest()
    {
        string token = "fuju" + (++_tokens).ToString(System.Globalization.CultureInfo.InvariantCulture) + "_"
            + ((uint)Random.Shared.Next()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return (token, _requestPrefix + token);
    }

    /// <summary>Routes the <c>Response</c> of the request at <paramref name="path"/> to <paramref name="dialog"/>, from now on.</summary>
    internal void Subscribe(string path, PortalFileDialog dialog)
    {
        _requests[path] = dialog;
        _bus.AddMatch(MatchRule(path));
    }

    /// <summary>Stops routing the request at <paramref name="path"/>.</summary>
    internal void Unsubscribe(string path)
    {
        if (_requests.Remove(path) && _bus.IsOpen)
            _bus.RemoveMatch(MatchRule(path));
    }

    /// <summary>Asks the portal to close the request at <paramref name="path"/> and end its dialog; no Response follows.</summary>
    internal void Close(string path)
    {
        if (!_bus.IsOpen)
            return;
        _bus.Body();
        _bus.Call(PortalName, path, RequestInterface, "Close", "", null);
    }

    private static string MatchRule(string path) =>
        "type='signal',sender='" + PortalName + "',interface='" + RequestInterface + "',member='Response',path='" + path + "'";

    private void OnSignal(DBusMessage signal)
    {
        if (signal.Member != "Response" || signal.Interface != RequestInterface || signal.Path is not { } path || signal.Signature != "ua{sv}")
            return;
        if (_requests.TryGetValue(path, out PortalFileDialog? dialog))
            _platform.Guard(_ => dialog.OnResponse(signal));
    }

    private void OnDisconnected()
    {
        _platform.Loop.Remove(_bus);
        if (_requests.Count == 0)
            return;
        var pending = new PortalFileDialog[_requests.Count];
        _requests.Values.CopyTo(pending, 0);
        _requests.Clear();
        foreach (PortalFileDialog dialog in pending)
            dialog.Fail(new IOException("The connection to the session bus closed while a file dialog was up."));
    }

    public void Dispose()
    {
        _platform.Loop.Remove(_bus);
        _bus.Disconnected = null;
        _bus.Dispose();
        _requests.Clear();
    }
}
