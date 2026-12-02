using System.Collections.Concurrent;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>How the stand-in, as a host, keeps its own copy of each item's properties.</summary>
internal enum HostReads
{
    /// <summary>It keeps none; tests read the items themselves.</summary>
    Nothing,

    /// <summary>All properties when an item appears, and all again on any of the item's <c>New…</c> signals, <c>NewMenu</c> included (as Xfce's panel does).</summary>
    EverythingOnAnySignal,

    /// <summary>
    /// All properties when an item appears; then each signal re-reads only the properties it names, and
    /// <c>NewMenu</c> none (as waybar does: <c>GetAll</c>, applying only <c>Title</c> for <c>NewTitle</c>,
    /// <c>IconName</c> and <c>IconPixmap</c> for <c>NewIcon</c>, <c>ToolTip</c> for <c>NewToolTip</c>, and so on); the
    /// menu is taken once, from the first <c>Menu</c> path read, as waybar builds its menu.
    /// </summary>
    MappedPropertiesOnly,
}

/// <summary>A signal the stand-in received from an item or its menu.</summary>
internal sealed record ItemSignal(string Sender, string Path, string Interface, string Member, DBusMessage Message);

/// <summary>
/// A stand-in for the desktop's tray, on a thread of its own: the StatusNotifierWatcher (<c>org.kde.StatusNotifierWatcher</c>,
/// as KDE's watcher serves it: items register by path, which it takes as under the caller's unique name, and are
/// dropped when that name goes) and, on the same connection, a StatusNotifierHost, which can be registered or not.
/// As the host it calls the items as panels do (<see cref="Call"/>) and records the signals they emit.
/// </summary>
internal sealed unsafe class StatusNotifierStandIn : IDisposable
{
    public const string WatcherName = "org.kde.StatusNotifierWatcher";
    public const string WatcherPath = "/StatusNotifierWatcher";

    private readonly Thread _thread;
    private readonly ConcurrentQueue<Action<DBusConnection>> _work = new();
    private readonly List<string> _items = [];
    private readonly Dictionary<string, Dictionary<string, object>> _views = [];
    private readonly Dictionary<string, string> _menus = []; // The menu path each item's menu was built from, in the waybar-like mode.
    private readonly HostReads _reads;
    private volatile bool _stop;
    private volatile bool _host;

    public StatusNotifierStandIn(string address, bool host, HostReads reads = HostReads.Nothing)
    {
        _host = host;
        _reads = reads;
        using ManualResetEventSlim ready = new();
        string? failure = null;
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure);
            // A watcher that just stopped may still hold the name until the bus has seen its connection close.
            bool owned = false;
            for (int attempt = 0; bus is not null && !owned && attempt < 100; attempt++)
            {
                owned = bus.RequestName(WatcherName);
                if (!owned)
                    Thread.Sleep(20);
            }
            if (bus is null || !owned)
            {
                failure ??= "could not own " + WatcherName;
                bus?.Dispose();
                ready.Set();
                return;
            }
            bus.MethodCallHandler = call => Serve(bus, call);
            bus.OnSignal(signal => OnSignal(bus, signal));
            bus.AddMatch("type='signal',sender='org.freedesktop.DBus',interface='org.freedesktop.DBus',member='NameOwnerChanged'");
            bus.AddMatch("type='signal',interface='org.kde.StatusNotifierItem'");
            bus.AddMatch("type='signal',interface='com.canonical.dbusmenu'");
            UniqueName = bus.UniqueName;
            ready.Set();
            while (!_stop && bus.IsOpen)
            {
                PollFd poll = new() { Fd = bus.Fd, Events = bus.Events };
                if (Libc.poll(&poll, 1, 5) > 0)
                    bus.OnReady(poll.Revents);
                while (_work.TryDequeue(out var work))
                    work(bus);
            }
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
        {
            _thread.Join();
            throw new InvalidOperationException("The stand-in watcher could not start: " + failure);
        }
    }

    /// <summary>The watcher's unique name.</summary>
    public string UniqueName { get; private set; } = "";

    /// <summary>Every <c>RegisterStatusNotifierItem</c>: the caller and the argument.</summary>
    public ConcurrentQueue<(string Sender, string Service)> Registrations { get; } = new();

    /// <summary>The signals of items and menus, in order.</summary>
    public ConcurrentQueue<ItemSignal> Signals { get; } = new();

    /// <summary>The registered items, as the watcher lists them (<c>:1.5/StatusNotifierItem</c>).</summary>
    public string[] Items
    {
        get
        {
            lock (_items)
                return [.. _items];
        }
    }

    /// <summary>The host's copy of an item's properties (<c>:1.5/StatusNotifierItem</c>), once it has read them; with <see cref="HostReads"/> other than <see cref="HostReads.Nothing"/>.</summary>
    public Dictionary<string, object>? View(string item)
    {
        lock (_views)
            return _views.TryGetValue(item, out Dictionary<string, object>? view) ? new Dictionary<string, object>(view) : null;
    }

    /// <summary>
    /// The path of the menu the host holds for an item, or null if it holds none (no path, or <c>/NO_DBUSMENU</c>): in
    /// the waybar-like mode the path read when the item appeared, otherwise the one read last.
    /// </summary>
    public string? HostMenu(string item)
    {
        string? path;
        lock (_views)
        {
            if (_reads == HostReads.MappedPropertiesOnly)
                _menus.TryGetValue(item, out path);
            else
                path = _views.TryGetValue(item, out Dictionary<string, object>? view) ? view["Menu"] as string : null;
        }
        return path is null or "" or "/NO_DBUSMENU" ? null : path;
    }

    /// <summary>Registers or unregisters the host, announcing it as the watcher does.</summary>
    public void SetHost(bool registered) => _work.Enqueue(bus =>
    {
        _host = registered;
        bus.Body();
        bus.Emit(WatcherPath, WatcherName, registered ? "StatusNotifierHostRegistered" : "StatusNotifierHostUnregistered", "");
    });

    /// <summary>Calls a method as a host would, from the stand-in's connection; the task completes with the reply.</summary>
    public Task<DBusMessage> Call(string destination, string path, string iface, string member, string signature, Action<DBusWriter>? write = null)
    {
        TaskCompletionSource<DBusMessage> reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _work.Enqueue(bus =>
        {
            DBusWriter body = bus.Body();
            write?.Invoke(body);
            bus.Call(destination, path, iface, member, signature, reply.SetResult);
        });
        return reply.Task;
    }

    /// <summary>Calls a method with the flag that asks for no reply.</summary>
    public void CallWithoutReply(string destination, string path, string iface, string member, string signature, Action<DBusWriter>? write = null) =>
        _work.Enqueue(bus =>
        {
            DBusWriter body = bus.Body();
            write?.Invoke(body);
            bus.Call(destination, path, iface, member, signature, null);
        });

    private void Serve(DBusConnection bus, DBusMessage call)
    {
        switch (call.Interface, call.Member)
        {
            case (WatcherName, "RegisterStatusNotifierItem") when call.Signature == "s":
            {
                DBusReader reader = call.Reader();
                string service = reader.String();
                Registrations.Enqueue((call.Sender!, service));
                string item = service.StartsWith('/') ? call.Sender + service : service + "/StatusNotifierItem";
                lock (_items)
                {
                    if (!_items.Contains(item))
                        _items.Add(item);
                }
                bus.Body();
                bus.Reply(call, "");
                bus.Body().String(item);
                bus.Emit(WatcherPath, WatcherName, "StatusNotifierItemRegistered", "s");
                if (_reads != HostReads.Nothing)
                    Read(bus, item, null);
                return;
            }
            case (WatcherName, "RegisterStatusNotifierHost"):
                bus.Body();
                bus.Reply(call, "");
                return;
            case ("org.freedesktop.DBus.Properties", "Get") when call.Signature == "ss":
            {
                DBusReader reader = call.Reader();
                reader.String();
                string property = reader.String();
                DBusWriter body = bus.Body();
                switch (property)
                {
                    case "IsStatusNotifierHostRegistered":
                        body.Variant("b");
                        body.Boolean(_host);
                        break;
                    case "ProtocolVersion":
                        body.Variant("i");
                        body.Int32(0);
                        break;
                    case "RegisteredStatusNotifierItems":
                        body.Variant("as");
                        var list = body.BeginArray(4);
                        foreach (string item in Items)
                            body.String(item);
                        body.EndArray(list);
                        break;
                    default:
                        bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownProperty", "No property " + property);
                        return;
                }
                bus.Reply(call, "v");
                return;
            }
            default:
                bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "No such method " + call.Member);
                return;
        }
    }

    private void OnSignal(DBusConnection bus, DBusMessage signal)
    {
        if (signal.Member == "NameOwnerChanged" && signal.Signature == "sss")
        {
            DBusReader reader = signal.Reader();
            string name = reader.String();
            reader.String();
            if (reader.String().Length > 0 || !name.StartsWith(':'))
                return;
            List<string> gone = [];
            lock (_items)
            {
                gone.AddRange(_items.Where(item => item.StartsWith(name + "/", StringComparison.Ordinal)));
                _items.RemoveAll(gone.Contains);
            }
            lock (_views)
            {
                foreach (string item in gone)
                {
                    _views.Remove(item);
                    _menus.Remove(item);
                }
            }
            foreach (string item in gone)
            {
                bus.Body().String(item);
                bus.Emit(WatcherPath, WatcherName, "StatusNotifierItemUnregistered", "s");
            }
            return;
        }
        if (signal.Interface is "org.kde.StatusNotifierItem" or "com.canonical.dbusmenu")
            Signals.Enqueue(new ItemSignal(signal.Sender ?? "", signal.Path ?? "", signal.Interface, signal.Member ?? "", signal));
        if (_reads == HostReads.Nothing || signal.Interface != "org.kde.StatusNotifierItem" || signal.Member is not { } member || !member.StartsWith("New", StringComparison.Ordinal))
            return;
        string key = signal.Sender + signal.Path;
        lock (_views)
        {
            if (!_views.ContainsKey(key))
                return;
        }
        if (_reads == HostReads.EverythingOnAnySignal)
            Read(bus, key, null);
        else if (Mapped(member) is { } properties)
            Read(bus, key, properties);
    }

    /// <summary>The properties a signal makes waybar re-read; null for one it ignores.</summary>
    private static string[]? Mapped(string member) => member switch
    {
        "NewTitle" => ["Title"],
        "NewIcon" => ["IconName", "IconPixmap"],
        "NewAttentionIcon" => ["AttentionIconName", "AttentionIconPixmap", "AttentionMovieName"],
        "NewOverlayIcon" => ["OverlayIconName", "OverlayIconPixmap"],
        "NewIconThemePath" => ["IconThemePath"],
        "NewToolTip" => ["ToolTip"],
        "NewStatus" => ["Status"],
        _ => null,
    };

    /// <summary>Reads an item's properties with <c>GetAll</c> and keeps <paramref name="apply"/> of them, or all.</summary>
    private void Read(DBusConnection bus, string item, string[]? apply)
    {
        int slash = item.IndexOf('/');
        bus.Body().String("org.kde.StatusNotifierItem");
        bus.Call(item.Substring(0, slash), item.Substring(slash), "org.freedesktop.DBus.Properties", "GetAll", "s", reply =>
        {
            if (reply.Type != DBusMessageType.MethodReturn)
                return;
            DBusReader reader = reply.Reader();
            Dictionary<string, object> all = DBusValues.Dictionary(ref reader);
            lock (_views)
            {
                if (apply is null)
                {
                    _views[item] = all;
                    _menus.TryAdd(item, (string)all["Menu"]);
                    return;
                }
                if (!_views.TryGetValue(item, out Dictionary<string, object>? view))
                    return;
                foreach (string name in apply)
                    view[name] = all[name];
            }
        });
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}

/// <summary>Reads D-Bus values into plain objects for the tests' assertions.</summary>
internal static class DBusValues
{
    /// <summary>One pixmap of <c>a(iiay)</c>.</summary>
    public sealed record Pixmap(int Width, int Height, byte[] Data);

    /// <summary>One item of a dbusmenu layout, <c>(ia{sv}av)</c>.</summary>
    public sealed record LayoutItem(int Id, Dictionary<string, object> Properties, List<LayoutItem> Children);

    /// <summary>A value of a single complete type.</summary>
    public static object Read(ref DBusReader reader, string signature)
    {
        switch (signature)
        {
            case "s" or "o":
                return reader.String();
            case "g":
                return reader.Signature();
            case "b":
                return reader.Boolean();
            case "i":
                return reader.Int32();
            case "u":
                return reader.UInt32();
            case "v":
                return Read(ref reader, reader.Signature());
            case "as":
            {
                List<string> list = [];
                int end = reader.BeginArray(4);
                while (reader.Position < end)
                    list.Add(reader.String());
                return list.ToArray();
            }
            case "ai":
            {
                List<int> list = [];
                int end = reader.BeginArray(4);
                while (reader.Position < end)
                    list.Add(reader.Int32());
                return list.ToArray();
            }
            case "a(iiay)":
            {
                List<Pixmap> list = [];
                int end = reader.BeginArray(8);
                while (reader.Position < end)
                {
                    reader.BeginStruct();
                    int width = reader.Int32();
                    int height = reader.Int32();
                    int bytesEnd = reader.BeginArray(1);
                    byte[] data = new byte[bytesEnd - reader.Position];
                    for (int i = 0; i < data.Length; i++)
                        data[i] = reader.Byte();
                    list.Add(new Pixmap(width, height, data));
                }
                return list.ToArray();
            }
            case "(sa(iiay)ss)":
            {
                reader.BeginStruct();
                string icon = reader.String();
                var pixmaps = (Pixmap[])Read(ref reader, "a(iiay)");
                string title = reader.String();
                string description = reader.String();
                return (icon, pixmaps, title, description);
            }
            case "a{sv}":
                return Dictionary(ref reader);
            case "(ia{sv}av)":
                return Layout(ref reader);
            default:
                reader.Skip(signature);
                return "(skipped " + signature + ")";
        }
    }

    public static Dictionary<string, object> Dictionary(ref DBusReader reader)
    {
        Dictionary<string, object> values = [];
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            string name = reader.String();
            values[name] = Read(ref reader, "v");
        }
        return values;
    }

    public static LayoutItem Layout(ref DBusReader reader)
    {
        reader.BeginStruct();
        int id = reader.Int32();
        Dictionary<string, object> properties = Dictionary(ref reader);
        List<LayoutItem> children = [];
        int end = reader.BeginArray(1);
        while (reader.Position < end)
        {
            string type = reader.Signature();
            if (type != "(ia{sv}av)")
                throw new InvalidDataException("A child of type " + type);
            children.Add(Layout(ref reader));
        }
        return new LayoutItem(id, properties, children);
    }
}
