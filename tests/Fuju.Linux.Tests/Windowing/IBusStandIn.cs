using System.Collections.Concurrent;
using System.Diagnostics;
using Fuju.Linux.DBus;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>A D-Bus bus of its own (dbus-daemon), in a runtime directory of its own.</summary>
internal sealed class PrivateBus : DisplayServer
{
    public PrivateBus()
    {
        Address = "unix:path=" + System.IO.Path.Combine(RuntimeDirectory, "bus");
        Process daemon = Start("dbus-daemon", "--session --nofork --nopidfile --address=" + Address);
        WaitUntil(() => File.Exists(System.IO.Path.Combine(RuntimeDirectory, "bus")), daemon, "dbus-daemon");
    }

    public string Address { get; }

    public override string ConnectionName => Address;

    public override (string Name, string Value)[] ClientEnvironment() => [("DBUS_SESSION_BUS_ADDRESS", Address)];
}

/// <summary>
/// A stand-in for IBus on a private bus, served by the platform's own D-Bus client on a thread of its own: it owns
/// <c>org.freedesktop.IBus</c> (or the portal's name), creates one input context, records every call made to it, and
/// answers <c>ProcessKeyEvent</c> through <see cref="Engine"/>, which may send signals before the answer, as real
/// engines do (the sequences replayed are those recorded from ibus-daemon 1.5.35 and Fcitx 5.1.23 with dbus-monitor).
/// Signals go to the client alone, as both daemons send them.
/// </summary>
internal sealed unsafe class IBusStandIn : IDisposable
{
    public const string ContextPath = "/org/freedesktop/IBus/InputContext_7";
    public const uint ReleaseMask = 1u << 30;

    private readonly Thread _thread;
    private readonly ConcurrentQueue<string> _log = new();
    private readonly ConcurrentQueue<Action> _work = new();
    private readonly bool _portal;
    private DBusConnection? _bus;
    private string? _client;
    private volatile bool _stop;

    /// <param name="address">The bus.</param>
    /// <param name="portal">Whether to stand in for the IBus portal (<c>org.freedesktop.portal.IBus</c>) instead.</param>
    public IBusStandIn(string address, bool portal = false)
    {
        _portal = portal;
        using ManualResetEventSlim ready = new();
        string? failure = null;
        _thread = new Thread(() =>
        {
            DBusConnection? bus = DBusConnection.Open(address, out failure);
            if (bus is null || !bus.RequestName(portal ? "org.freedesktop.portal.IBus" : "org.freedesktop.IBus"))
            {
                failure ??= "could not own the IBus name";
                ready.Set();
                return;
            }
            _bus = bus;
            bus.MethodCallHandler = Serve;
            ready.Set();
            while (!_stop && bus.IsOpen)
            {
                PollFd poll = new() { Fd = bus.Fd, Events = Libc.POLLIN };
                if (Libc.poll(&poll, 1, 10) > 0)
                    bus.OnReady(poll.Revents);
                while (_work.TryDequeue(out Action? work))
                    work();
            }
            bus.Dispose();
        });
        _thread.Start();
        ready.Wait();
        if (failure is not null)
            throw new InvalidOperationException("The stand-in IBus could not start: " + failure);
    }

    /// <summary>Answers a key (keyval, keycode, state) on the service's thread; may call the signal helpers first. Null declines every key.</summary>
    public Func<IBusStandIn, uint, uint, uint, bool>? Engine { get; set; }

    /// <summary>How long to wait before answering a key press, in milliseconds.</summary>
    public int AnswerDelay { get; set; }

    /// <summary>Commits this text when the context is focused out, as Fcitx does with a preedit even with ClientCommitPreedit.</summary>
    public string? CommitOnFocusOut { get; set; }

    /// <summary>The preedit the engine shows now (for engines written as state machines).</summary>
    public string Preedit { get; set; } = "";

    /// <summary>Every call so far, in order: "Member" or "Member:arguments".</summary>
    public string[] Log => _log.ToArray();

    public bool Has(string entry) => Array.IndexOf(Log, entry) >= 0;

    /// <summary>Runs an action on the service's thread (to send signals outside a key).</summary>
    public void Post(Action action) => _work.Enqueue(action);

    // ---- Signals, on the service's thread ----

    public void Commit(string text)
    {
        DBusWriter body = _bus!.Body();
        WriteText(body, text, -1, -1);
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "CommitText", "v", _client!);
    }

    /// <summary>UpdatePreeditTextWithMode, as both daemons send it once ClientCommitPreedit is set.</summary>
    public void UpdatePreedit(string text, uint cursor, bool visible, int highlightStart = -1, int highlightEnd = -1)
    {
        Preedit = visible ? text : "";
        DBusWriter body = _bus!.Body();
        WriteText(body, text, highlightStart, highlightEnd);
        body.UInt32(cursor);
        body.Boolean(visible);
        body.UInt32(0);
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "UpdatePreeditTextWithMode", "vubu", _client!);
    }

    /// <summary>UpdatePreeditTextWithMode with the attributes given (type, value, start, end; in characters), as engines mark segments.</summary>
    public void UpdatePreedit(string text, uint cursor, params (uint Type, uint Value, uint Start, uint End)[] attributes)
    {
        Preedit = text;
        DBusWriter body = _bus!.Body();
        WriteText(body, text, attributes);
        body.UInt32(cursor);
        body.Boolean(true);
        body.UInt32(0);
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "UpdatePreeditTextWithMode", "vubu", _client!);
    }

    /// <summary>Writes an IBusText variant with the attributes given.</summary>
    public static void WriteText(DBusWriter body, string text, (uint Type, uint Value, uint Start, uint End)[] attributes)
    {
        body.Variant("(sa{sv}sv)");
        body.BeginStruct();
        body.String("IBusText");
        body.EndArray(body.BeginArray(8));
        body.String(text);
        body.Variant("(sa{sv}av)");
        body.BeginStruct();
        body.String("IBusAttrList");
        body.EndArray(body.BeginArray(8));
        var array = body.BeginArray(1);
        foreach ((uint type, uint value, uint start, uint end) in attributes)
        {
            body.Variant("(sa{sv}uuuu)");
            body.BeginStruct();
            body.String("IBusAttribute");
            body.EndArray(body.BeginArray(8));
            body.UInt32(type);
            body.UInt32(value);
            body.UInt32(start);
            body.UInt32(end);
        }
        body.EndArray(array);
    }

    /// <summary>UpdatePreeditText (without a mode), as daemons send it to clients that did not set ClientCommitPreedit.</summary>
    public void UpdatePreeditPlain(string text, uint cursor, bool visible)
    {
        Preedit = visible ? text : "";
        DBusWriter body = _bus!.Body();
        WriteText(body, text, -1, -1);
        body.UInt32(cursor);
        body.Boolean(visible);
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "UpdatePreeditText", "vub", _client!);
    }

    public void ShowPreedit()
    {
        _bus!.Body();
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "ShowPreeditText", "", _client!);
    }

    public void HidePreedit()
    {
        Preedit = "";
        _bus!.Body();
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "HidePreeditText", "", _client!);
    }

    public void Forward(uint keyval, uint keycode, uint state)
    {
        DBusWriter body = _bus!.Body();
        body.UInt32(keyval);
        body.UInt32(keycode);
        body.UInt32(state);
        _bus.Emit(ContextPath, "org.freedesktop.IBus.InputContext", "ForwardKeyEvent", "uuu", _client!);
    }

    /// <summary>Writes an IBusText variant, with one background attribute over [start, end) characters if start is not negative.</summary>
    public static void WriteText(DBusWriter body, string text, int highlightStart, int highlightEnd)
    {
        body.Variant("(sa{sv}sv)");
        body.BeginStruct();
        body.String("IBusText");
        body.EndArray(body.BeginArray(8));
        body.String(text);
        body.Variant("(sa{sv}av)");
        body.BeginStruct();
        body.String("IBusAttrList");
        body.EndArray(body.BeginArray(8));
        var attributes = body.BeginArray(1);
        // An underline over everything first, as engines send it; it does not set the selection.
        body.Variant("(sa{sv}uuuu)");
        body.BeginStruct();
        body.String("IBusAttribute");
        body.EndArray(body.BeginArray(8));
        body.UInt32(1);
        body.UInt32(1);
        body.UInt32(0);
        body.UInt32((uint)Runes(text));
        if (highlightStart >= 0)
        {
            body.Variant("(sa{sv}uuuu)");
            body.BeginStruct();
            body.String("IBusAttribute");
            body.EndArray(body.BeginArray(8));
            body.UInt32(3);
            body.UInt32(0);
            body.UInt32((uint)highlightStart);
            body.UInt32((uint)highlightEnd);
        }
        body.EndArray(attributes);
    }

    private static int Runes(string text)
    {
        int count = 0;
        foreach (System.Text.Rune _ in text.EnumerateRunes())
            count++;
        return count;
    }

    private void Serve(DBusMessage call)
    {
        DBusConnection bus = _bus!;
        bool wantsReply = (call.Flags & 1) == 0;
        DBusReader reader = call.Reader();
        if (call.Path == "/org/freedesktop/IBus" && call.Member == "CreateInputContext")
        {
            _client = call.Sender;
            _log.Enqueue("CreateInputContext:" + reader.String() + (_portal ? ":portal" : "") + ":" + call.Interface);
            bus.Body().String(ContextPath);
            bus.Reply(call, "o");
            return;
        }
        if (call.Path != ContextPath)
        {
            bus.ReplyError(call, "org.freedesktop.DBus.Error.UnknownObject", "no such object");
            return;
        }
        string entry = call.Member!;
        bool answer = false;
        switch (call.Member)
        {
            case "SetCapabilities":
                entry += ":" + reader.UInt32();
                break;
            case "SetCursorLocation":
                entry += ":" + reader.Int32() + "," + reader.Int32() + "," + reader.Int32() + "," + reader.Int32();
                break;
            case "Set" when call.Interface == "org.freedesktop.DBus.Properties":
            {
                reader.String();
                string property = reader.String();
                string type = reader.Signature();
                reader.BeginStruct();
                entry += ":" + property + ":" + (type == "(b)" ? reader.Boolean().ToString() : reader.UInt32() + "," + reader.UInt32());
                break;
            }
            case "ProcessKeyEvent":
            {
                uint keyval = reader.UInt32(), keycode = reader.UInt32(), state = reader.UInt32();
                entry += ":" + keyval + "," + keycode + "," + state;
                _log.Enqueue(entry);
                answer = Engine?.Invoke(this, keyval, keycode, state) ?? false;
                if (wantsReply)
                {
                    if (AnswerDelay > 0)
                        Thread.Sleep(AnswerDelay);
                    bus.Body().Boolean(answer);
                    bus.Reply(call, "b");
                }
                return;
            }
            case "FocusOut":
                if (CommitOnFocusOut is { } text)
                {
                    Commit(text);
                    UpdatePreedit("", 0, false);
                }
                break;
        }
        _log.Enqueue(entry);
        if (wantsReply)
        {
            bus.Body();
            bus.Reply(call, "");
        }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }
}
