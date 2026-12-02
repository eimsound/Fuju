using System.Collections.Concurrent;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>One <c>Notify</c> or <c>AddNotification</c> the stand-in received.</summary>
internal sealed record NotificationCall(string ApplicationName, uint ReplacesId, string Icon, string Title, string Body,
    string[] Actions, Dictionary<string, string> Hints, int Timeout, uint Id, string Key);

/// <summary>
/// A stand-in for a desktop notification service (<c>org.freedesktop.Notifications</c>) or, with
/// <c>portal: true</c>, for the desktop portal's notification interface, served by the platform's own D-Bus client on a
/// thread of its own. It records every notification and every withdrawal, and emits the service's signals as
/// broadcasts, which reach the platform only through a match rule.
/// </summary>
internal sealed unsafe class NotificationStandIn : IDisposable
{
    private readonly Thread _thread;
    private readonly bool _portal;
    private readonly ConcurrentQueue<Action<DBusConnection>> _emits = new();
    private volatile bool _stop;
    private uint _nextId = 40;

    public NotificationStandIn(string address, bool portal = false)
    {
        _portal = portal;
        using ManualResetEventSlim ready = new();
        string? failure = null;
        string name = portal ? "org.freedesktop.portal.Desktop" : "org.freedesktop.Notifications";
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure);
            if (bus is null || !bus.RequestName(name))
            {
                failure ??= "could not own " + name;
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
                while (_emits.TryDequeue(out var emit))
                    emit(bus);
            }
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
            throw new InvalidOperationException("The stand-in notification service could not start: " + failure);
    }

    /// <summary>The notifications received.</summary>
    public ConcurrentQueue<NotificationCall> Calls { get; } = new();

    /// <summary>The ids closed with <c>CloseNotification</c>.</summary>
    public ConcurrentQueue<uint> Closed { get; } = new();

    /// <summary>The keys removed with the portal's <c>RemoveNotification</c>.</summary>
    public ConcurrentQueue<string> Removed { get; } = new();

    /// <summary>How often the capabilities (or the portal's version) were asked for.</summary>
    public int Probes;

    /// <summary>When set, <c>Notify</c> and <c>AddNotification</c> answer with this error message (a service that refuses).</summary>
    public volatile string? Refusal;

    /// <summary>Emits <c>ActionInvoked</c> for a notification of the service.</summary>
    public void InvokeAction(uint id, string action) => _emits.Enqueue(bus =>
    {
        DBusWriter body = bus.Body();
        body.UInt32(id);
        body.String(action);
        bus.Emit("/org/freedesktop/Notifications", "org.freedesktop.Notifications", "ActionInvoked", "us");
    });

    /// <summary>Emits <c>ActivationToken</c> for a notification of the service, as a service of version 1.2 does before <c>ActionInvoked</c>.</summary>
    public void EmitActivationToken(uint id, string token) => _emits.Enqueue(bus =>
    {
        DBusWriter body = bus.Body();
        body.UInt32(id);
        body.String(token);
        bus.Emit("/org/freedesktop/Notifications", "org.freedesktop.Notifications", "ActivationToken", "us");
    });

    /// <summary>Emits <c>NotificationClosed</c> for a notification of the service (reason 2: dismissed by the user).</summary>
    public void Close(uint id) => _emits.Enqueue(bus =>
    {
        DBusWriter body = bus.Body();
        body.UInt32(id);
        body.UInt32(2);
        bus.Emit("/org/freedesktop/Notifications", "org.freedesktop.Notifications", "NotificationClosed", "uu");
    });

    /// <summary>Emits the portal's <c>ActionInvoked</c> for a notification of the application.</summary>
    public void InvokePortalAction(string key, string action) => _emits.Enqueue(bus =>
    {
        DBusWriter body = bus.Body();
        body.String(key);
        body.String(action);
        body.EndArray(body.BeginArray(1));
        bus.Emit("/org/freedesktop/portal/desktop", "org.freedesktop.portal.Notification", "ActionInvoked", "ssav");
    });

    private void Serve(DBusConnection bus, DBusMessage call)
    {
        switch (call.Interface, call.Member)
        {
            case ("org.freedesktop.Notifications", "GetCapabilities") when !_portal:
            {
                Interlocked.Increment(ref Probes);
                DBusWriter body = bus.Body();
                var list = body.BeginArray(4);
                body.String("actions");
                body.String("body");
                body.EndArray(list);
                bus.Reply(call, "as");
                return;
            }
            case ("org.freedesktop.Notifications", "Notify") when !_portal:
            {
                DBusReader reader = call.Reader();
                string application = reader.String();
                uint replaces = reader.UInt32();
                string icon = reader.String();
                string title = reader.String();
                string text = reader.String();
                List<string> actions = [];
                int end = reader.BeginArray(4);
                while (reader.Position < end)
                    actions.Add(reader.String());
                Dictionary<string, string> hints = ReadStringEntries(ref reader);
                int timeout = reader.Int32();
                if (Refusal is { } refusal)
                {
                    bus.ReplyError(call, "org.freedesktop.Notifications.Error.Refused", refusal);
                    return;
                }

                uint id = ++_nextId;
                Calls.Enqueue(new NotificationCall(application, replaces, icon, title, text, [.. actions], hints, timeout, id, ""));
                bus.Body().UInt32(id);
                bus.Reply(call, "u");
                return;
            }
            case ("org.freedesktop.Notifications", "CloseNotification") when !_portal:
            {
                DBusReader reader = call.Reader();
                Closed.Enqueue(reader.UInt32());
                bus.Body();
                bus.Reply(call, "");
                return;
            }
            case ("org.freedesktop.DBus.Properties", "Get") when _portal:
            {
                DBusReader reader = call.Reader();
                string iface = reader.String();
                string property = reader.String();
                if (iface != "org.freedesktop.portal.Notification" || property != "version")
                {
                    bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownInterface", "No such interface " + iface);
                    return;
                }
                Interlocked.Increment(ref Probes);
                DBusWriter body = bus.Body();
                body.Variant("u");
                body.UInt32(2);
                bus.Reply(call, "v");
                return;
            }
            case ("org.freedesktop.portal.Notification", "AddNotification") when _portal:
            {
                DBusReader reader = call.Reader();
                string key = reader.String();
                Dictionary<string, string> entries = ReadStringEntries(ref reader);
                if (Refusal is { } refusal)
                {
                    bus.ReplyError(call, "org.freedesktop.portal.Error.NotAllowed", refusal);
                    return;
                }

                Calls.Enqueue(new NotificationCall("", 0, "", entries.GetValueOrDefault("title", ""), entries.GetValueOrDefault("body", ""),
                    [], entries, 0, 0, key));
                bus.Body();
                bus.Reply(call, "");
                return;
            }
            case ("org.freedesktop.portal.Notification", "RemoveNotification") when _portal:
            {
                DBusReader reader = call.Reader();
                Removed.Enqueue(reader.String());
                bus.Body();
                bus.Reply(call, "");
                return;
            }
            default:
                bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "No such method " + call.Member);
                return;
        }
    }

    /// <summary>An <c>a{sv}</c> whose string values are kept and whose other values are skipped.</summary>
    private static Dictionary<string, string> ReadStringEntries(ref DBusReader reader)
    {
        Dictionary<string, string> entries = [];
        int end = reader.BeginArray(8);
        while (reader.Position < end)
        {
            reader.BeginStruct();
            string key = reader.String();
            string type = reader.Signature();
            if (type == "s")
                entries[key] = reader.String();
            else
                reader.Skip(type);
        }
        return entries;
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}
