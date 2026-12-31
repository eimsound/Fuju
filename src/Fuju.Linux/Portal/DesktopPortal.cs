using Fuju.Linux.DBus;

namespace Fuju.Linux.Portal;

/// <summary>
/// The connection to the XDG desktop portal (<c>org.freedesktop.portal.Desktop</c> on the session bus) that file
/// dialogs, opening URIs and file transfers (<see cref="FileTransfer"/>, of the document portal) use: one per platform,
/// opened by the first use, with the portal requests in flight on it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Requests.</b> A portal call returns at once with the path of an <c>org.freedesktop.portal.Request</c> object,
/// whose <c>Response</c> signal later carries the result. Since xdg-desktop-portal 0.9 the path is predictable from
/// the caller's unique name and the <c>handle_token</c> option
/// (<c>/org/freedesktop/portal/desktop/request/SENDER/TOKEN</c>), so a request is registered here and subscribed to
/// (a match rule) before the call is sent, and a <c>Response</c> that arrives before the call's reply still reaches
/// it. One signal handler serves every request (<see cref="PortalRequest"/>), by path.
/// </para>
/// <para>
/// <b>Availability.</b> The first dialog reads the FileChooser interface's <c>version</c> property, waiting at most
/// <see cref="ProbeTimeout"/> milliseconds (the bus may be starting the portal). An error answer (no portal, or a
/// portal without a FileChooser) makes every dialog on this connection throw <see cref="NotSupportedException"/>; no
/// answer in time lets the dialog go ahead and fail later, through its task, if the portal never answers. Whether the
/// portal has OpenURI is asked only by <see cref="HasOpenUri"/>, and learnt from an answer that it has none
/// (<see cref="MeansNoInterface"/>).
/// </para>
/// <para>
/// <b>Disconnection.</b> When the bus connection closes by itself, every request in flight fails with an
/// <see cref="IOException"/>, and the next use opens a new connection.
/// </para>
/// </remarks>
internal sealed class DesktopPortal : IDisposable
{
    /// <summary>How long the first dialog waits for the portal to say whether it has a FileChooser.</summary>
    internal const int ProbeTimeout = 3000; // Ours: a protocol wait, long enough for a portal started on demand.

    internal const string PortalName = "org.freedesktop.portal.Desktop";
    internal const string PortalPath = "/org/freedesktop/portal/desktop";
    internal const string FileChooserInterface = "org.freedesktop.portal.FileChooser";
    internal const string OpenUriInterface = "org.freedesktop.portal.OpenURI";
    internal const string RequestInterface = "org.freedesktop.portal.Request";

    private readonly LinuxPlatform _platform;
    private readonly DBusConnection _bus;
    private readonly Dictionary<string, PortalRequest> _requests = new(StringComparer.Ordinal);
    private readonly string _requestPrefix;
    private uint _tokens;
    private bool _probed;
    private uint _version;
    private string? _unavailable;
    private bool? _openUri;
    private bool? _fileTransfer;
    private readonly HashSet<TaskCompletionSource<DBusMessage?>> _calls = [];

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

    /// <summary>Whether the Response of the request at <paramref name="path"/> is routed to a request, for tests.</summary>
    internal bool IsSubscribed(string path) => _requests.ContainsKey(path);

    /// <summary>
    /// Opens the connection to the bus at <paramref name="address"/> (the session bus when null); null where there is
    /// no session bus or it cannot be reached, with <paramref name="problem"/> saying which.
    /// </summary>
    public static DesktopPortal? Open(LinuxPlatform platform, string? address, out string? problem)
    {
        address ??= DBusConnection.SessionBusAddress();
        if (address is null)
        {
            problem = "there is no session bus (DBUS_SESSION_BUS_ADDRESS and XDG_RUNTIME_DIR are unset)";
            return null;
        }
        DBusConnection? bus = DBusConnection.Open(address, out string? error, descriptors: true);
        if (bus is null)
        {
            problem = "the session bus could not be reached: " + error;
            return null;
        }
        problem = null;
        return new DesktopPortal(platform, bus);
    }

    /// <summary>
    /// Whether the portal has a FileChooser able to show a dialog that chooses folders (<paramref name="folders"/>;
    /// version 3) or files. Asks the portal the first time, waiting at most <see cref="ProbeTimeout"/> milliseconds; a
    /// portal that has not answered in time counts as having one, and is asked again next time.
    /// </summary>
    public bool HasFileChooser(bool folders)
    {
        if (!_probed && !Probe())
            return false;
        if (_unavailable is not null)
            return false;
        return !folders || _version is 0 or >= 3;
    }

    /// <summary>Asks the portal for the FileChooser's version; false when the bus failed.</summary>
    private bool Probe()
    {
        DBusWriter body = _bus.Body();
        body.String(FileChooserInterface);
        body.String("version");
        DBusMessage? reply;
        try
        {
            reply = _bus.CallAndWait(PortalName, PortalPath, "org.freedesktop.DBus.Properties", "Get", "ss", ProbeTimeout);
        }
        catch (IOException)
        {
            return false;
        }
        if (reply is null)
            return true; // Not settled: the next picker asks again.
        _probed = true;
        if (reply.Type == DBusMessageType.Error)
        {
            _unavailable = reply.ErrorText();
            return true;
        }
        DBusReader reader = reply.Reader();
        _version = reply.Signature == "v" && reader.Signature() == "u" ? reader.UInt32() : 1;
        return true;
    }

    /// <summary>
    /// Whether the portal has OpenURI: its <c>version</c> property is asked for the first time, waiting at most
    /// <see cref="ProbeTimeout"/> milliseconds; an error answer means it has none. False when it has not answered in time,
    /// and asked again next time.
    /// </summary>
    public bool HasOpenUri()
    {
        if (_openUri is { } known)
            return known;
        DBusWriter body = _bus.Body();
        body.String(OpenUriInterface);
        body.String("version");
        DBusMessage? reply;
        try
        {
            reply = _bus.CallAndWait(PortalName, PortalPath, "org.freedesktop.DBus.Properties", "Get", "ss", ProbeTimeout);
        }
        catch (IOException)
        {
            return false;
        }
        if (reply is null)
            return false;
        _openUri = reply.Type == DBusMessageType.MethodReturn;
        return _openUri.Value;
    }

    /// <summary>
    /// Whether the portal is known to have no OpenURI: <see cref="HasOpenUri"/> found none, or a call was answered
    /// with an error that <see cref="MeansNoInterface"/>.
    /// </summary>
    internal bool LacksOpenUri => _openUri == false;

    /// <summary>Records that the portal answered OpenURI with an error that <see cref="MeansNoInterface"/>.</summary>
    internal void OnNoOpenUri() => _openUri = false;

    /// <summary>
    /// Whether the document portal is running and transfers files, and the bus passes the descriptors that takes. It is
    /// not started for the answer. Whether it runs is asked each time until it does, of the bus, which answers at once.
    /// </summary>
    public bool HasFileTransfer()
    {
        if (_fileTransfer is { } known)
            return known;
        if (!_bus.CanSendDescriptors)
            return false;
        try
        {
            _bus.Body().String(FileTransfer.BusName);
            DBusMessage? owned = _bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "NameHasOwner", "s", ProbeTimeout);
            if (owned is not { Signature: "b" } || !ReadBoolean(owned))
                return false;
            DBusWriter body = _bus.Body();
            body.String(FileTransfer.Interface);
            body.String("version");
            DBusMessage? reply = _bus.CallAndWait(FileTransfer.BusName, FileTransfer.ObjectPath, "org.freedesktop.DBus.Properties", "Get", "ss", ProbeTimeout);
            _fileTransfer = reply?.Type == DBusMessageType.MethodReturn; // One that does not answer in time is not asked again.
            return _fileTransfer.Value;
        }
        catch (IOException)
        {
            return false;
        }
    }

    private static bool ReadBoolean(DBusMessage message)
    {
        DBusReader reader = message.Reader();
        return reader.Boolean();
    }

    /// <summary>
    /// Sends a method call whose body was written with <see cref="DBusConnection.Body"/>; its reply, an error included, or
    /// null when the connection closed first.
    /// </summary>
    internal Task<DBusMessage?> CallAsync(string destination, string path, string iface, string member, string signature, int[]? descriptors = null)
    {
        var call = new TaskCompletionSource<DBusMessage?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _bus.Call(destination, path, iface, member, signature, reply =>
        {
            _calls.Remove(call);
            call.TrySetResult(reply);
        }, autoStart: true, descriptors);
        _calls.Add(call);
        return call.Task;
    }

    /// <summary>
    /// Whether an error answer means there is no one to take the call (no portal on the bus, or one the bus could not
    /// start) or the portal does not have the interface or method, as opposed to a portal that refused it.
    /// </summary>
    internal static bool MeansNoInterface(string? errorName) => errorName is
        "org.freedesktop.DBus.Error.ServiceUnknown" or "org.freedesktop.DBus.Error.NameHasNoOwner"
        or "org.freedesktop.DBus.Error.UnknownInterface" or "org.freedesktop.DBus.Error.UnknownMethod"
        or "org.freedesktop.DBus.Error.UnknownObject"
        || errorName?.StartsWith("org.freedesktop.DBus.Error.Spawn.", StringComparison.Ordinal) == true;

    /// <summary>A new <c>handle_token</c> (letters, digits and '_' only) and the request path it predicts.</summary>
    internal (string Token, string Path) NextRequest()
    {
        string token = "fuju" + (++_tokens).ToString(System.Globalization.CultureInfo.InvariantCulture) + "_"
            + ((uint)Random.Shared.Next()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return (token, _requestPrefix + token);
    }

    /// <summary>Routes the <c>Response</c> of the request at <paramref name="path"/> to <paramref name="request"/>, from now on.</summary>
    internal void Subscribe(string path, PortalRequest request)
    {
        _requests[path] = request;
        _bus.AddMatch(MatchRule(path));
    }

    /// <summary>Stops routing the request at <paramref name="path"/>.</summary>
    internal void Unsubscribe(string path)
    {
        if (_requests.Remove(path) && _bus.IsOpen)
            _bus.RemoveMatch(MatchRule(path));
    }

    /// <summary>Asks the portal to close the request at <paramref name="path"/> and end its interaction; no Response follows.</summary>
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
        if (_requests.TryGetValue(path, out PortalRequest? request))
            _platform.Guard(_ => request.OnResponse(signal));
    }

    private void OnDisconnected()
    {
        _platform.Loop.Remove(_bus);
        foreach (TaskCompletionSource<DBusMessage?> call in _calls)
            call.TrySetResult(null);
        _calls.Clear();
        if (_requests.Count == 0)
            return;
        var pending = new PortalRequest[_requests.Count];
        _requests.Values.CopyTo(pending, 0);
        _requests.Clear();
        foreach (PortalRequest request in pending)
            request.Fail(new IOException("The connection to the session bus closed before the XDG desktop portal answered."));
    }

    public void Dispose()
    {
        _platform.Loop.Remove(_bus);
        _bus.Disconnected = null;
        _bus.Dispose();
        _requests.Clear();
    }
}
