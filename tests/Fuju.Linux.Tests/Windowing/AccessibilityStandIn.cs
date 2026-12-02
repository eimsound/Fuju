using System.Collections.Concurrent;
using System.Diagnostics;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>A session bus of its own (the standard session configuration), in a runtime directory of its own.</summary>
internal sealed class SessionBus : DisplayServer
{
    public SessionBus()
    {
        Address = "unix:path=" + Path.Combine(RuntimeDirectory, "bus");
        Process daemon = Start("dbus-daemon", "--session --nofork --nopidfile --address=" + Address);
        WaitUntil(() => File.Exists(Path.Combine(RuntimeDirectory, "bus")), daemon, "dbus-daemon");
    }

    public string Address { get; }

    public override string ConnectionName => Address;

    public override (string Name, string Value)[] ClientEnvironment() => [("DBUS_SESSION_BUS_ADDRESS", Address)];

    /// <summary>Calls a method of the bus itself with one string argument and waits for the reply.</summary>
    public static DBusMessage Ask(DBusConnection bus, string member, string argument)
    {
        bus.Body().String(argument);
        DBusMessage reply = bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", member, "s", 5000)
            ?? throw new TimeoutException("the bus did not answer " + member);
        return reply;
    }

    /// <summary>Whether <paramref name="name"/> has an owner on the bus.</summary>
    public bool HasOwner(string name)
    {
        using DBusConnection bus = DBusConnection.Open(Address, out string? error) ?? throw new InvalidOperationException(error);
        DBusMessage reply = Ask(bus, "NameHasOwner", name);
        DBusReader reader = reply.Reader();
        return reply.Type == DBusMessageType.MethodReturn && reader.Boolean();
    }

    /// <summary>The unique names on the bus whose connection belongs to the process <paramref name="pid"/>.</summary>
    public int ConnectionsOf(int pid)
    {
        using DBusConnection bus = DBusConnection.Open(Address, out string? error) ?? throw new InvalidOperationException(error);
        DBusMessage? names = bus.CallAndWait("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "ListNames", "", 5000)
            ?? throw new TimeoutException("ListNames");
        List<string> unique = [];
        DBusReader reader = names.Reader();
        int end = reader.BeginArray(4);
        while (reader.Position < end)
        {
            string name = reader.String();
            if (name.StartsWith(':') && name != bus.UniqueName)
                unique.Add(name);
        }
        int count = 0;
        foreach (string name in unique)
        {
            DBusMessage reply = Ask(bus, "GetConnectionUnixProcessID", name);
            if (reply.Type != DBusMessageType.MethodReturn)
                continue;
            DBusReader r = reply.Reader();
            if (r.UInt32() == (uint)pid)
                count++;
        }
        return count;
    }
}

/// <summary>
/// A stand-in for AT-SPI's bus launcher: owns <c>org.a11y.Bus</c> and serves <c>org.a11y.Status.IsEnabled</c> at
/// <c>/org/a11y/bus</c> through <c>org.freedesktop.DBus.Properties</c>, announcing changes with
/// <c>PropertiesChanged</c> as the launcher does, on a thread of its own.
/// </summary>
internal sealed unsafe class AccessibilityStatusStandIn : IDisposable
{
    private readonly Thread _thread;
    private readonly ConcurrentQueue<(bool Value, bool Invalidate)> _changes = new();
    private volatile bool _enabled;
    private volatile bool _stop;
    private int _reads;

    public AccessibilityStatusStandIn(string address, bool enabled)
    {
        _enabled = enabled;
        using ManualResetEventSlim ready = new();
        string? failure = null;
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure);
            if (bus is null || !bus.RequestName("org.a11y.Bus"))
            {
                failure ??= "could not own org.a11y.Bus";
                ready.Set();
                bus?.Dispose();
                return;
            }
            bus.MethodCallHandler = call => Serve(bus, call);
            ready.Set();
            while (!_stop && bus.IsOpen)
            {
                PollFd poll = new() { Fd = bus.Fd, Events = Libc.POLLIN };
                if (Libc.poll(&poll, 1, 5) > 0)
                    bus.OnReady(poll.Revents);
                while (_changes.TryDequeue(out var change))
                {
                    DBusWriter body = bus.Body();
                    body.String("org.a11y.Status");
                    var changed = body.BeginArray(8);
                    if (!change.Invalidate)
                    {
                        body.BeginStruct();
                        body.String("IsEnabled");
                        body.Variant("b");
                        body.Boolean(change.Value);
                    }
                    body.EndArray(changed);
                    var invalidated = body.BeginArray(4);
                    if (change.Invalidate)
                        body.String("IsEnabled");
                    body.EndArray(invalidated);
                    bus.Emit("/org/a11y/bus", "org.freedesktop.DBus.Properties", "PropertiesChanged", "sa{sv}as");
                }
            }
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
        {
            _thread.Join();
            throw new InvalidOperationException("The stand-in launcher could not start: " + failure);
        }
    }

    /// <summary>How many times the property was read.</summary>
    public int Reads => Volatile.Read(ref _reads);

    /// <summary>Changes the property and announces it with its new value.</summary>
    public void Set(bool enabled)
    {
        _enabled = enabled;
        _changes.Enqueue((enabled, false));
    }

    /// <summary>Changes the property and announces only that it changed (in the invalidated list).</summary>
    public void SetInvalidating(bool enabled)
    {
        _enabled = enabled;
        _changes.Enqueue((enabled, true));
    }

    private void Serve(DBusConnection bus, DBusMessage call)
    {
        if (call.Interface != "org.freedesktop.DBus.Properties" || call.Member != "Get" || call.Signature != "ss" || call.Path != "/org/a11y/bus")
        {
            bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "only Properties.Get");
            return;
        }
        DBusReader reader = call.Reader();
        string iface = reader.String();
        string name = reader.String();
        if (iface != "org.a11y.Status" || name != "IsEnabled")
        {
            bus.ReplyError(call, "org.freedesktop.DBus.Error.InvalidArgs", "no such property");
            return;
        }
        Interlocked.Increment(ref _reads);
        DBusWriter body = bus.Body();
        body.Variant("b");
        body.Boolean(_enabled);
        bus.Reply(call, "v");
    }

    /// <summary>Stops serving: the connection closes, and the name loses its owner.</summary>
    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}
