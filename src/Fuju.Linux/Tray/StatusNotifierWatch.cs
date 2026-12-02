using Fuju.Linux.DBus;
using Fuju.Platform;

namespace Fuju.Linux.Tray;

/// <summary>
/// Whether the session shows tray icons, from the StatusNotifierWatcher on the session bus, and the application's
/// icons (<see cref="StatusNotifierItem"/>), which it registers with the watcher whenever one appears.
/// </summary>
/// <remarks>
/// <para>
/// <b>Watcher and host.</b> A panel that shows tray icons is a StatusNotifierHost; it finds the icons through the
/// watcher (<c>org.kde.StatusNotifierWatcher</c>), where each item registers. A watcher without a host shows nothing,
/// so the session shows tray icons while the watcher says a host is registered
/// (<c>IsStatusNotifierHostRegistered</c>). Both can come, go and restart while the application runs: the watch
/// follows the watcher's name (<c>NameOwnerChanged</c>) and its <c>StatusNotifierHostRegistered</c> and
/// <c>StatusNotifierHostUnregistered</c> signals, after which it asks again, since another host may remain. When a
/// watcher appears or restarts, every icon with an image registers with it.
/// </para>
/// <para>
/// <b>When.</b> Started by the first <see cref="ShowsIcons"/> or <see cref="Create"/>: it subscribes to the signals,
/// then asks the bus for the watcher's owner and the watcher for its host, waiting for each answer at most
/// <see cref="ProbeTimeout"/> milliseconds so that the first answer is the session's; an answer that comes later is
/// still applied. The watcher is asked by its unique name, so the bus never starts one. Without a session bus no icon
/// is shown and nothing fails.
/// </para>
/// </remarks>
internal sealed class StatusNotifierWatch
{
    internal const string WatcherName = "org.kde.StatusNotifierWatcher";
    internal const string WatcherPath = "/StatusNotifierWatcher";
    internal const string WatcherInterface = "org.kde.StatusNotifierWatcher";
    private const string BusName = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";

    /// <summary>How long the first question to the bus and to the watcher may take.</summary>
    internal const int ProbeTimeout = 1000; // Ours: a protocol wait; both answer from a running process, in well under that.

    private readonly LinuxPlatform _platform;
    private readonly List<StatusNotifierItem> _items = [];
    private readonly Action<DBusMessage> _onOwner;
    private readonly Action<DBusMessage> _onHost;
    private DBusConnection? _bus;
    private bool _started;
    private int _created;

    public StatusNotifierWatch(LinuxPlatform platform)
    {
        _platform = platform;
        _onOwner = OnOwner;
        _onHost = OnHost;
    }

    /// <summary>The watcher's unique name, or null while there is none.</summary>
    public string? Owner { get; private set; }

    /// <summary>Whether the watcher said that a host is registered.</summary>
    public bool HostRegistered { get; private set; }

    /// <summary>Why the session's tray cannot be watched, if it cannot; for diagnostics.</summary>
    public string? Problem { get; private set; }

    /// <summary>The platform, for its icons.</summary>
    public LinuxPlatform Platform => _platform;

    /// <summary>Whether the watch could reach the session bus: icons open connections of their own only then.</summary>
    public bool HasBus => _bus is { IsOpen: true };

    /// <summary>Whether the session shows tray icons now: a watcher with a host.</summary>
    public bool ShowsIcons
    {
        get
        {
            Start();
            return Owner is not null && HostRegistered;
        }
    }

    /// <summary>The icons not yet disposed, for tests.</summary>
    internal int Count => _items.Count;

    /// <summary>Creates an icon; the n-th of the process is told apart from the others by its <c>Id</c>.</summary>
    public StatusNotifierItem Create(ITrayIconEvents events)
    {
        Start();
        var item = new StatusNotifierItem(this, events, ++_created);
        _items.Add(item);
        return item;
    }

    /// <summary>A disposed icon.</summary>
    public void Remove(StatusNotifierItem item) => _items.Remove(item);

    /// <summary>The application ends: every icon is removed from the session.</summary>
    public void Dispose()
    {
        for (int i = _items.Count - 1; i >= 0; i--)
            _items[i].Dispose();
    }

    private void Start()
    {
        if (_started)
            return;
        _started = true;
        _bus = _platform.SessionBus;
        if (_bus is null)
        {
            Problem = _platform.SessionBusProblem;
            return;
        }
        _bus.OnSignal(OnSignal);
        try
        {
            // Subscribed before asking, so that no change between the answers and the subscriptions is missed.
            _bus.AddMatch("type='signal',sender='" + BusName + "',interface='" + BusName + "',member='NameOwnerChanged',arg0='" + WatcherName + "'");
            _bus.AddMatch("type='signal',sender='" + WatcherName + "',interface='" + WatcherInterface + "',path='" + WatcherPath + "'");
            _bus.Body().String(WatcherName);
            if (_bus.CallAndWait(BusName, BusPath, BusName, "GetNameOwner", "s", _onOwner, ProbeTimeout) is { } owner)
                OnOwner(owner, wait: true);
        }
        catch (IOException e)
        {
            Problem = e.Message;
        }
    }

    private void OnOwner(DBusMessage reply) => OnOwner(reply, wait: false);

    private void OnOwner(DBusMessage reply, bool wait)
    {
        if (reply.Type != DBusMessageType.MethodReturn || reply.Signature != "s")
        {
            SetOwner(null, wait); // NameHasNoOwner: no watcher until NameOwnerChanged says otherwise.
            return;
        }
        DBusReader reader = reply.Reader();
        SetOwner(reader.String(), wait);
    }

    private void SetOwner(string? owner, bool wait)
    {
        if (owner is { Length: 0 })
            owner = null;
        if (owner == Owner)
            return;
        Owner = owner;
        HostRegistered = false;
        if (owner is not null)
            AskForHost(wait);
        // Every icon registers with the new watcher (or forgets the old one), and shows or not accordingly.
        StatusNotifierItem[] items = [.. _items];
        foreach (StatusNotifierItem item in items)
            item.OnWatcherChanged();
    }

    private void AskForHost(bool wait)
    {
        if (_bus is not { IsOpen: true } bus || Owner is not { } owner)
            return;
        DBusWriter body = bus.Body();
        body.String(WatcherInterface);
        body.String("IsStatusNotifierHostRegistered");
        try
        {
            if (!wait)
                bus.Call(owner, WatcherPath, DBusObject.PropertiesInterface, "Get", "ss", _onHost);
            else if (bus.CallAndWait(owner, WatcherPath, DBusObject.PropertiesInterface, "Get", "ss", _onHost, ProbeTimeout) is { } reply)
                OnHost(reply);
        }
        catch (IOException e)
        {
            Problem = e.Message;
        }
    }

    private void OnHost(DBusMessage reply)
    {
        // An answer from a watcher that has since gone says nothing about the current one.
        if (reply.Sender != Owner)
            return;
        bool registered = false;
        if (reply.Type == DBusMessageType.MethodReturn && reply.Signature == "v")
        {
            DBusReader reader = reply.Reader();
            registered = reader.Signature() == "b" && reader.Boolean();
        }
        SetHost(registered);
    }

    private void SetHost(bool registered)
    {
        if (registered == HostRegistered)
            return;
        HostRegistered = registered;
        StatusNotifierItem[] items = [.. _items];
        foreach (StatusNotifierItem item in items)
            item.Update();
    }

    private void OnSignal(DBusMessage signal)
    {
        if (signal.Member == "NameOwnerChanged" && signal.Interface == BusName && signal.Signature == "sss")
        {
            DBusReader reader = signal.Reader();
            if (reader.String() != WatcherName)
                return;
            reader.String();
            SetOwner(reader.String(), wait: false);
            return;
        }
        if (signal.Interface != WatcherInterface || signal.Sender is null || signal.Sender != Owner)
            return;
        if (signal.Member == "StatusNotifierHostRegistered")
            SetHost(true);
        else if (signal.Member == "StatusNotifierHostUnregistered")
            AskForHost(wait: false); // Another host may remain: the watcher knows.
    }
}
