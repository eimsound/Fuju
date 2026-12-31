using System.Collections.Concurrent;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// A stand-in for the document portal's <c>org.freedesktop.portal.FileTransfer</c>, served by the platform's own D-Bus
/// client on a thread of its own: it owns <c>org.freedesktop.portal.Documents</c>, hands out keys, records what is added
/// under them, and gives the paths a test set for a key.
/// </summary>
internal sealed class DocumentsStandIn : IDisposable
{
    private readonly Thread _thread;
    private volatile bool _stop;
    private int _keys;

    public DocumentsStandIn(string address)
    {
        using ManualResetEventSlim ready = new();
        string? failure = null;
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure, descriptors: true);
            if (bus is null || !bus.CanSendDescriptors || !bus.RequestName("org.freedesktop.portal.Documents"))
            {
                failure ??= "could not own org.freedesktop.portal.Documents with descriptors";
                ready.Set();
                return;
            }
            bus.MethodCallHandler = call => Serve(bus, call);
            ready.Set();
            Run(bus);
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
            throw new InvalidOperationException("The stand-in document portal could not start: " + failure);
    }

    /// <summary>The paths given for a key; another key gets an error.</summary>
    public ConcurrentDictionary<string, string[]> Files { get; } = new();

    /// <summary>The calls that came, each its member and what tells it apart.</summary>
    public ConcurrentQueue<string> Calls { get; } = new();

    /// <summary>Whether <c>AddFiles</c> is refused for a transfer of writable files, as for files the caller cannot write.</summary>
    public volatile bool ReadOnlyFiles;

    private unsafe void Run(DBusConnection bus)
    {
        while (!_stop && bus.IsOpen)
        {
            PollFd poll = new() { Fd = bus.Fd, Events = Libc.POLLIN };
            if (Libc.poll(&poll, 1, 10) > 0)
                bus.OnReady(poll.Revents);
        }
    }

    private bool _writable;

    private void Serve(DBusConnection bus, DBusMessage call)
    {
        DBusReader reader = call.Reader();
        switch (call.Member)
        {
            case "Get" when call.Path == "/org/freedesktop/portal/documents":
            {
                DBusWriter body = bus.Body();
                body.Variant("u");
                body.UInt32(1);
                bus.Reply(call, "v");
                return;
            }
            case "StartTransfer":
            {
                int end = reader.BeginArray(8);
                string options = "";
                while (reader.Position < end)
                {
                    reader.BeginStruct();
                    string name = reader.String();
                    reader.Signature();
                    bool value = reader.Boolean();
                    if (name == "writable")
                        _writable = value;
                    options += " " + name + "=" + (value ? "1" : "0");
                }
                Calls.Enqueue("StartTransfer" + options);
                bus.Body().String("key-" + ++_keys);
                bus.Reply(call, "s");
                return;
            }
            case "AddFiles" when call.Signature == "saha{sv}":
            {
                string key = reader.String();
                int count = (reader.BeginArray(4) - reader.Position) / 4;
                Calls.Enqueue("AddFiles " + key + " " + count);
                if (ReadOnlyFiles && _writable)
                {
                    bus.ReplyError(call, "org.freedesktop.portal.Error.NotAllowed", "Not writable");
                    return;
                }
                bus.Body();
                bus.Reply(call, "");
                return;
            }
            case "RetrieveFiles":
            {
                string key = reader.String();
                Calls.Enqueue("RetrieveFiles " + key);
                if (!Files.TryGetValue(key, out string[]? paths))
                {
                    bus.ReplyError(call, "org.freedesktop.DBus.Error.AccessDenied", "Invalid transfer");
                    return;
                }
                DBusWriter body = bus.Body();
                var array = body.BeginArray(4);
                foreach (string path in paths)
                    body.String(path);
                body.EndArray(array);
                bus.Reply(call, "as");
                return;
            }
            case "StopTransfer":
                Calls.Enqueue("StopTransfer " + reader.String());
                bus.Body();
                bus.Reply(call, "");
                return;
            default:
                bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownMethod", "No such method " + call.Member);
                return;
        }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}
