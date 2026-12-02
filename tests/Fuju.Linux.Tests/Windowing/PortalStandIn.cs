using System.Collections.Concurrent;
using System.Diagnostics;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>A session bus of its own (a private dbus-daemon), in a runtime directory of its own.</summary>
internal sealed class PortalBus : DisplayServer
{
    private readonly Process _daemon;

    public PortalBus()
    {
        Address = "unix:path=" + System.IO.Path.Combine(RuntimeDirectory, "bus");
        _daemon = Start("dbus-daemon", "--session --nofork --nopidfile --address=" + Address);
        WaitUntil(() => File.Exists(System.IO.Path.Combine(RuntimeDirectory, "bus")), _daemon, "dbus-daemon");
    }

    public string Address { get; }

    public override string ConnectionName => Address;

    public override (string Name, string Value)[] ClientEnvironment() => [("DBUS_SESSION_BUS_ADDRESS", Address)];

    /// <summary>Ends the daemon, which closes every connection to it.</summary>
    public void Kill()
    {
        _daemon.Kill();
        _daemon.WaitForExit();
    }
}

/// <summary>How the stand-in answers a FileChooser or OpenURI call.</summary>
internal enum ChooserAnswer
{
    /// <summary>Emits the Response first, then replies with the handle: only a subscription made before the call sees it.</summary>
    RespondBeforeReply,

    /// <summary>Replies with the handle and waits for <see cref="PortalStandIn.Respond"/> (or Close).</summary>
    ReplyOnly,

    /// <summary>Replies with a handle other than the predicted one (as portals before 0.9 did) and waits.</summary>
    ReplyWithOtherHandle,

    /// <summary>Replies with an error.</summary>
    Error,
}

/// <summary>One FileChooser call the stand-in received.</summary>
internal sealed record ChooserCall(string Member, string ParentWindow, string Title, Dictionary<string, object> Options, string Handle);

/// <summary>One OpenURI call the stand-in received.</summary>
internal sealed record UriCall(string ParentWindow, string Uri, Dictionary<string, object> Options, string Handle);

/// <summary>
/// A stand-in for the XDG desktop portal's FileChooser and OpenURI and their Request objects, served by the platform's
/// own D-Bus client on a thread of its own: it owns <c>org.freedesktop.portal.Desktop</c>, answers the interfaces'
/// <c>version</c> property, records every <c>OpenFile</c>, <c>SaveFile</c> and <c>OpenURI</c> with its options and
/// every <c>Request.Close</c>, and emits <c>Response</c> as a broadcast signal, which reaches the platform only through
/// a match rule.
/// </summary>
internal sealed unsafe class PortalStandIn : IDisposable
{
    private readonly Thread _thread;
    private readonly ConcurrentQueue<(string Path, uint Response, string[] Uris)> _responses = new();
    private volatile bool _stop;

    /// <param name="address">The bus.</param>
    /// <param name="version">The FileChooser version it reports; 0 for a portal without a FileChooser.</param>
    /// <param name="openUri">Whether it has OpenURI.</param>
    public PortalStandIn(string address, uint version = 4, bool openUri = true)
    {
        Version = version;
        HasOpenUri = openUri;
        using ManualResetEventSlim ready = new();
        string? failure = null;
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure);
            if (bus is null || !bus.RequestName("org.freedesktop.portal.Desktop"))
            {
                failure ??= "could not own org.freedesktop.portal.Desktop";
                ready.Set();
                return;
            }
            bus.MethodCallHandler = call => Serve(bus, call);
            ready.Set();
            while (!_stop && bus.IsOpen)
            {
                PollFd poll = new() { Fd = bus.Fd, Events = Libc.POLLIN };
                if (Libc.poll(&poll, 1, 10) > 0)
                    bus.OnReady(poll.Revents);
                while (_responses.TryDequeue(out var response))
                    EmitResponse(bus, response.Path, response.Response, response.Uris);
            }
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
            throw new InvalidOperationException("The stand-in portal could not start: " + failure);
    }

    public uint Version { get; }

    public bool HasOpenUri { get; }

    /// <summary>How the next calls are answered.</summary>
    public volatile ChooserAnswer Answer = ChooserAnswer.RespondBeforeReply;

    /// <summary>The response code and URIs of <see cref="ChooserAnswer.RespondBeforeReply"/>.</summary>
    public volatile uint Response;

    /// <summary>The URIs of <see cref="ChooserAnswer.RespondBeforeReply"/>.</summary>
    public volatile string[] Uris = [];

    /// <summary>The FileChooser calls received.</summary>
    public ConcurrentQueue<ChooserCall> Calls { get; } = new();

    /// <summary>The OpenURI calls received.</summary>
    public ConcurrentQueue<UriCall> UriCalls { get; } = new();

    /// <summary>The request paths closed with <c>Request.Close</c>.</summary>
    public ConcurrentQueue<string> Closed { get; } = new();

    /// <summary>How often the version was asked for.</summary>
    public int VersionReads;

    /// <summary>Emits a Response on <paramref name="path"/>, from the stand-in's thread.</summary>
    public void Respond(string path, uint response, params string[] uris) => _responses.Enqueue((path, response, uris));

    /// <summary>The handle a portal predicts for a caller and a token.</summary>
    public static string Predicted(string sender, string token) =>
        "/org/freedesktop/portal/desktop/request/" + sender.TrimStart(':').Replace('.', '_') + "/" + token;

    private void Serve(DBusConnection bus, DBusMessage call)
    {
        switch (call.Interface, call.Member)
        {
            case ("org.freedesktop.DBus.Properties", "Get"):
            {
                DBusReader reader = call.Reader();
                string iface = reader.String();
                string property = reader.String();
                uint version = (iface, property) switch
                {
                    ("org.freedesktop.portal.FileChooser", "version") => Version,
                    ("org.freedesktop.portal.OpenURI", "version") when HasOpenUri => 4,
                    _ => 0,
                };
                if (version == 0)
                {
                    bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownInterface", "No such interface " + iface);
                    return;
                }
                if (iface == "org.freedesktop.portal.FileChooser")
                    Interlocked.Increment(ref VersionReads);
                DBusWriter body = bus.Body();
                body.Variant("u");
                body.UInt32(version);
                bus.Reply(call, "v");
                return;
            }
            case ("org.freedesktop.portal.FileChooser", "OpenFile" or "SaveFile") when Version > 0:
                Choose(bus, call);
                return;
            case ("org.freedesktop.portal.OpenURI", "OpenURI") when HasOpenUri:
                OpenUri(bus, call);
                return;
            case ("org.freedesktop.portal.Request", "Close"):
                Closed.Enqueue(call.Path!);
                bus.Body();
                bus.Reply(call, "");
                return;
            default:
                bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "No such method " + call.Member);
                return;
        }
    }

    private void Choose(DBusConnection bus, DBusMessage call)
    {
        DBusReader reader = call.Reader();
        string parent = reader.String();
        string title = reader.String();
        Dictionary<string, object> options = Options(ref reader);
        string token = options.TryGetValue("handle_token", out object? t) ? (string)t : "t" + Calls.Count;
        string handle = Predicted(call.Sender!, token);
        ChooserAnswer answer = Answer;
        if (answer == ChooserAnswer.ReplyWithOtherHandle)
            handle = "/org/freedesktop/portal/desktop/request/other/" + token;
        Calls.Enqueue(new ChooserCall(call.Member!, parent, title, options, handle));
        switch (answer)
        {
            case ChooserAnswer.Error:
                bus.ReplyError(call, "org.freedesktop.portal.Error.InvalidArgument", "Invalid options");
                return;
            case ChooserAnswer.RespondBeforeReply:
                EmitResponse(bus, handle, Response, Uris);
                break;
        }
        DBusWriter body = bus.Body();
        body.String(handle);
        bus.Reply(call, "o");
    }

    private void OpenUri(DBusConnection bus, DBusMessage call)
    {
        DBusReader reader = call.Reader();
        string parent = reader.String();
        string uri = reader.String();
        Dictionary<string, object> options = Options(ref reader);
        string handle = Predicted(call.Sender!, options.TryGetValue("handle_token", out object? t) ? (string)t : "u" + UriCalls.Count);
        UriCalls.Enqueue(new UriCall(parent, uri, options, handle));
        if (Answer == ChooserAnswer.Error)
        {
            bus.ReplyError(call, "org.freedesktop.portal.Error.NotAllowed", "Not allowed");
            return;
        }
        EmitResponse(bus, handle, Response, []);
        DBusWriter body = bus.Body();
        body.String(handle);
        bus.Reply(call, "o");
    }

    private static Dictionary<string, object> Options(ref DBusReader reader)
    {
        Dictionary<string, object> options = [];
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            string key = reader.String();
            string type = reader.Signature();
            options[key] = Value(ref reader, type);
        }
        return options;
    }

    private static void EmitResponse(DBusConnection bus, string path, uint response, string[] uris)
    {
        DBusWriter body = bus.Body();
        body.UInt32(response);
        var results = body.BeginArray(8);
        body.BeginStruct();
        body.String("uris");
        body.Variant("as");
        var list = body.BeginArray(4);
        foreach (string uri in uris)
            body.String(uri);
        body.EndArray(list);
        body.BeginStruct();
        body.String("choices");
        body.Variant("a(ss)");
        body.EndArray(body.BeginArray(8));
        body.EndArray(results);
        bus.Emit(path, "org.freedesktop.portal.Request", "Response", "ua{sv}");
    }

    /// <summary>
    /// A value of a single complete type: strings, booleans, uint32s, byte arrays (as <see cref="byte"/>[]), other
    /// arrays (as lists) and structs (as object arrays).
    /// </summary>
    private static object Value(ref DBusReader reader, string type)
    {
        switch (type[0])
        {
            case 's' or 'o':
                return reader.String();
            case 'b':
                return reader.Boolean();
            case 'u':
                return reader.UInt32();
            case 'a':
            {
                string element = type.Substring(1, DBusReader.CompleteTypeLength(type.AsSpan(1)));
                int end = reader.BeginArray(DBusReader.AlignmentOf(element[0]));
                if (element == "y")
                {
                    List<byte> bytes = [];
                    while (reader.Position < end)
                        bytes.Add(reader.Byte());
                    return bytes.ToArray();
                }
                List<object> items = [];
                while (reader.Position < end)
                    items.Add(Value(ref reader, element));
                return items;
            }
            case '(':
            {
                reader.BeginStruct();
                List<object> fields = [];
                string inner = type.Substring(1, type.Length - 2);
                while (inner.Length > 0)
                {
                    int length = DBusReader.CompleteTypeLength(inner);
                    fields.Add(Value(ref reader, inner.Substring(0, length)));
                    inner = inner.Substring(length);
                }
                return fields.ToArray();
            }
            default:
                reader.Skip(type);
                return type;
        }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}

/// <summary>
/// A monitor of a bus (<c>org.freedesktop.DBus.Monitoring.BecomeMonitor</c>), on a thread of its own: it records every
/// method call the bus routes, with its sender, in the order the bus handles them (which for one sender is the order it
/// sent them in), and every signal.
/// </summary>
internal sealed unsafe class BusMonitor : IDisposable
{
    private readonly Thread _thread;
    private volatile bool _stop;

    public BusMonitor(string address)
    {
        using ManualResetEventSlim ready = new();
        string? failure = null;
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure);
            if (bus is null)
            {
                ready.Set();
                return;
            }
            // A monitor must send nothing: every call it sees is recorded, none answered.
            bus.MethodCallHandler = call =>
            {
                string? argument = null;
                if (call.Signature.StartsWith('s'))
                {
                    DBusReader reader = call.Reader();
                    argument = reader.String();
                }
                Calls.Enqueue((call.Sender ?? "", call.Member ?? "", argument));
            };
            bus.OnSignal(signal =>
            {
                uint? code = null;
                if (signal.Signature.StartsWith('u'))
                {
                    DBusReader reader = signal.Reader();
                    code = reader.UInt32();
                }
                Signals.Enqueue((signal.Path ?? "", signal.Member ?? "", code));
            });
            DBusWriter body = bus.Body();
            body.EndArray(body.BeginArray(4));
            body.UInt32(0);
            DBusMessage? reply = bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus.Monitoring", "BecomeMonitor", "asu", 5000);
            if (reply is null || reply.Type != DBusMessageType.MethodReturn)
            {
                failure = reply?.ErrorText() ?? "no answer to BecomeMonitor";
                ready.Set();
                bus.Dispose();
                return;
            }
            ready.Set();
            while (!_stop && bus.IsOpen)
            {
                PollFd poll = new() { Fd = bus.Fd, Events = Libc.POLLIN };
                if (Libc.poll(&poll, 1, 10) > 0)
                    bus.OnReady(poll.Revents);
            }
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
            throw new InvalidOperationException("The bus monitor could not start: " + failure);
    }

    /// <summary>The method calls seen: sender, member, and the first argument if it is a string.</summary>
    public ConcurrentQueue<(string Sender, string Member, string? Argument)> Calls { get; } = new();

    /// <summary>The signals seen: path, member, and the first argument if it is a uint32 (a Response's code).</summary>
    public ConcurrentQueue<(string Path, string Member, uint? Code)> Signals { get; } = new();

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}
