using System.Collections.Concurrent;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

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
