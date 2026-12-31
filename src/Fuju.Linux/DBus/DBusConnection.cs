using System.Runtime.InteropServices;
using System.Text;
using Fuju.Linux.Interop;
using Fuju.Linux.Platform;

namespace Fuju.Linux.DBus;

/// <summary>
/// A minimal D-Bus client over a Unix socket: the SASL EXTERNAL handshake, <c>Hello</c>, method calls with replies
/// (asynchronous, or waited for with a timeout), signals by match rule, objects served at paths
/// (<see cref="Export"/>), and, for services that tests stand in for, requested names, method calls received and
/// signals emitted. Little-endian messages only. A connection opened for it sends Unix file descriptors with a call;
/// none are received. All members run on the UI thread;
/// registered with an <see cref="EventLoop"/>, the connection reads and dispatches when its socket is readable.
/// </summary>
/// <remarks>
/// Sending never waits for the bus: what the socket does not take at once is kept, in order, and written when the
/// socket is writable again (the loop watches for that while anything is kept, and so do the waits for a reply). A
/// message is limited only by the protocol, so a reply of tens of kilobytes (a tray icon's pixmaps) goes out without
/// holding the UI thread. Descriptors go with the first byte of their message, as the protocol wants, whenever that is
/// written, and are closed here once the socket has taken them.
/// </remarks>
internal sealed unsafe class DBusConnection : IEventSource, IDisposable
{
    private const string BusName = "org.freedesktop.DBus";
    private const string BusPath = "/org/freedesktop/DBus";

    private readonly DBusWriter _body = new();
    private readonly DBusWriter _message = new();
    private readonly Dictionary<uint, Action<DBusMessage>> _pending = [];
    private readonly List<Action<DBusMessage>> _signalHandlers = [];
    // Replies waited for by CallAndWait without a late handler, innermost last: no delegate per call.
    private readonly uint[] _awaited = new uint[4];
    private readonly DBusMessage?[] _awaitedReplies = new DBusMessage?[4];
    private int _awaitedCount;
    private byte[] _input = new byte[4096];
    private int _inputLength;
    private byte[]? _output; // What the socket has not taken yet, from _outputStart; null when everything was written.
    private int _outputStart;
    private int _outputLength;
    private long _sent; // The bytes the socket has taken since messages began.
    private Queue<(long Position, int[] Descriptors)>? _descriptors; // To go with the byte at a position of that count.
    private DBusObjectTable? _objects; // Created by the first Export.
    private int _fd;
    private uint _serial;

    private DBusConnection(int fd) => _fd = fd;

    /// <summary>The unique name the bus gave this connection.</summary>
    public string UniqueName { get; private set; } = "";

    /// <summary>Whether the bus takes file descriptors with messages from this connection.</summary>
    public bool CanSendDescriptors { get; private set; }

    /// <summary>Receives method calls addressed to this connection (for a service); replies with <see cref="Reply"/>.</summary>
    public Action<DBusMessage>? MethodCallHandler { get; set; }

    public int Fd => _fd;

    public short Events => _outputLength > _outputStart ? (short)(Libc.POLLIN | Libc.POLLOUT) : Libc.POLLIN;

    /// <summary>Whether part of what was sent is still waiting for the socket to take it; for tests.</summary>
    internal bool HasPendingOutput => _outputLength > _outputStart;

    /// <summary>Whether the connection is open.</summary>
    public bool IsOpen => _fd >= 0;

    /// <summary>
    /// Called once when the connection closes by itself (the peer hung up, a read or write failed, a malformed message
    /// arrived), not when it is disposed. Replies still awaited at that moment never come.
    /// </summary>
    public Action? Disconnected { get; set; }

    /// <summary>The address of the session bus: <c>DBUS_SESSION_BUS_ADDRESS</c>, else <c>$XDG_RUNTIME_DIR/bus</c>.</summary>
    public static string? SessionBusAddress()
    {
        string? address = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS");
        if (!string.IsNullOrEmpty(address))
            return address;
        string? runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        return string.IsNullOrEmpty(runtime) ? null : "unix:path=" + runtime + "/bus";
    }

    /// <summary>Connects to a bus address (<c>unix:path=…</c> or <c>unix:abstract=…</c>, several separated by ';'), authenticates and says hello.</summary>
    /// <param name="address">The address.</param>
    /// <param name="error">Why no connection could be made.</param>
    /// <param name="timeoutMilliseconds">How long each step of the handshake (authentication, Hello) may take.</param>
    /// <param name="descriptors">Whether to ask the bus to pass file descriptors (<see cref="CanSendDescriptors"/>).</param>
    /// <returns>The connection, or null and the reason.</returns>
    public static DBusConnection? Open(string address, out string? error, int timeoutMilliseconds = 5000, bool descriptors = false)
    {
        error = "no usable transport in '" + address + "'";
        foreach (string entry in address.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = entry.IndexOf(':');
            if (colon < 0 || entry.AsSpan(0, colon) is not "unix")
                continue;
            string? path = null;
            bool isAbstract = false;
            foreach (string pair in entry.Substring(colon + 1).Split(','))
            {
                int equals = pair.IndexOf('=');
                if (equals < 0)
                    continue;
                string key = pair.Substring(0, equals);
                if (key is "path" or "abstract")
                {
                    path = Unescape(pair.Substring(equals + 1));
                    isAbstract = key == "abstract";
                }
            }
            if (path is null)
                continue;
            int fd = ConnectSocket(path, isAbstract);
            if (fd < 0)
            {
                error = "connect to " + path + " failed with error " + Marshal.GetLastPInvokeError().ToString();
                continue;
            }
            DBusConnection connection = new(fd);
            try
            {
                error = connection.Authenticate(timeoutMilliseconds, descriptors);
                if (error is null)
                {
                    DBusMessage reply = connection.CallAndWait(BusName, BusPath, BusName, "Hello", "", timeoutMilliseconds)
                        ?? throw new IOException("the bus did not answer Hello");
                    if (reply.Type == DBusMessageType.Error)
                        throw new IOException(reply.ErrorText());
                    DBusReader reader = reply.Reader();
                    connection.UniqueName = reader.String();
                    return connection;
                }
            }
            catch (Exception e) when (e is IOException or InvalidDataException)
            {
                error = e.Message;
            }
            connection.Dispose();
        }
        return null;
    }

    /// <summary>The body writer for the next message; <c>Call</c>, <c>Emit</c> and <see cref="Reply"/> send what it holds.</summary>
    public DBusWriter Body()
    {
        _body.Clear();
        return _body;
    }

    /// <summary>Sends a method call whose body was written with <see cref="Body"/>; <paramref name="reply"/> gets the return or the error.</summary>
    public uint Call(string destination, string path, string iface, string member, string signature, Action<DBusMessage>? reply) =>
        Call(destination, path, iface, member, signature, reply, autoStart: true);

    /// <summary>
    /// Sends a method call whose body was written with <see cref="Body"/>; <paramref name="reply"/> gets the return or
    /// the error. Without <paramref name="autoStart"/> the bus does not start the destination's service if no one owns
    /// its name (the header flag <c>NO_AUTO_START</c>), and answers <c>ServiceUnknown</c> instead.
    /// </summary>
    public uint Call(string destination, string path, string iface, string member, string signature, Action<DBusMessage>? reply, bool autoStart) =>
        Call(destination, path, iface, member, signature, reply, autoStart, null);

    /// <summary>
    /// Sends a method call with file descriptors, which the body names by their index (type <c>h</c>). They belong to the
    /// connection from here and are closed when they have been sent, or cannot be.
    /// </summary>
    public uint Call(string destination, string path, string iface, string member, string signature, Action<DBusMessage>? reply, bool autoStart, int[]? descriptors)
    {
        byte flags = (byte)((reply is null ? 1 : 0) | (autoStart ? 0 : 2)); // NO_REPLY_EXPECTED, NO_AUTO_START
        uint serial = Send(DBusMessageType.MethodCall, flags, path, iface, member, destination, signature, 0, null, descriptors);
        if (reply is not null)
            _pending[serial] = reply;
        return serial;
    }

    /// <summary>
    /// Sends a method call and dispatches incoming messages until its reply arrives or <paramref name="timeoutMilliseconds"/>
    /// pass; returns the reply, or null on time-out, in which case <paramref name="late"/> (if any) gets it when it comes.
    /// </summary>
    public DBusMessage? CallAndWait(string destination, string path, string iface, string member, string signature, Action<DBusMessage>? late, int timeoutMilliseconds)
    {
        DBusMessage? result = null;
        bool waiting = true;
        uint serial = Call(destination, path, iface, member, signature, message =>
        {
            if (waiting)
                result = message;
            else
                late?.Invoke(message);
        });
        long deadline = Environment.TickCount64 + timeoutMilliseconds;
        while (result is null && IsOpen)
        {
            long left = deadline - Environment.TickCount64;
            if (left <= 0)
                break;
            if (!PollOnce((int)left))
                break;
        }
        waiting = false;
        if (result is null && late is null)
            _pending.Remove(serial);
        return result;
    }

    /// <summary>
    /// Sends a method call and dispatches incoming messages until its reply arrives or <paramref name="timeoutMilliseconds"/>
    /// pass; returns the reply, or null on time-out (a late reply is then dropped). Unlike the overload with a late
    /// handler, this one creates no delegate. Messages that arrive meanwhile are dispatched as usual, so a handler may
    /// itself wait (up to four waits deep without a delegate).
    /// </summary>
    public DBusMessage? CallAndWait(string destination, string path, string iface, string member, string signature, int timeoutMilliseconds)
    {
        if (_awaitedCount == _awaited.Length)
            return CallAndWait(destination, path, iface, member, signature, null, timeoutMilliseconds);
        uint serial = Send(DBusMessageType.MethodCall, 0, path, iface, member, destination, signature, 0, null);
        int slot = _awaitedCount++;
        _awaited[slot] = serial;
        _awaitedReplies[slot] = null;
        try
        {
            long deadline = Environment.TickCount64 + timeoutMilliseconds;
            while (_awaitedReplies[slot] is null && IsOpen)
            {
                long left = deadline - Environment.TickCount64;
                if (left <= 0)
                    break;
                if (!PollOnce((int)left))
                    break;
            }
            return _awaitedReplies[slot];
        }
        finally
        {
            _awaitedReplies[slot] = null;
            _awaited[slot] = 0;
            _awaitedCount = slot;
        }
    }

    /// <summary>Waits up to <paramref name="timeout"/> milliseconds for the socket, then writes what is kept and reads what came; false if polling failed.</summary>
    private bool PollOnce(int timeout)
    {
        PollFd poll = new() { Fd = _fd, Events = Events };
        int ready = Libc.poll(&poll, 1, timeout);
        if (ready < 0)
            return Marshal.GetLastPInvokeError() == Libc.EINTR;
        if (ready > 0)
            OnReady(poll.Revents);
        return true;
    }

    /// <summary>
    /// Serves <paramref name="target"/> at <paramref name="path"/>: method calls to that path go to it, with
    /// <c>org.freedesktop.DBus.Properties</c>, <c>Introspectable</c> and <c>Peer</c> answered for it, and the paths
    /// above it introspect as nodes that list it.
    /// </summary>
    public void Export(string path, DBusObject target) => (_objects ??= new DBusObjectPaths()).Add(path, target);

    /// <summary>Stops serving the object at <paramref name="path"/>; calls to it get <c>UnknownObject</c>.</summary>
    public void Unexport(string path) => _objects?.Remove(path);

    /// <summary>Adds a match rule, so that the bus routes the signals it describes here.</summary>
    public void AddMatch(string rule)
    {
        Body().String(rule);
        Call(BusName, BusPath, BusName, "AddMatch", "s", null);
    }

    /// <summary>Removes a match rule added with <see cref="AddMatch"/> (the same text).</summary>
    public void RemoveMatch(string rule)
    {
        Body().String(rule);
        Call(BusName, BusPath, BusName, "RemoveMatch", "s", null);
    }

    /// <summary>Receives every signal routed to this connection.</summary>
    public void OnSignal(Action<DBusMessage> handler) => _signalHandlers.Add(handler);

    /// <summary>Asks the bus for a well-known name; returns whether this connection is now its primary owner.</summary>
    public bool RequestName(string name)
    {
        DBusWriter body = Body();
        body.String(name);
        body.UInt32(4); // DBUS_NAME_FLAG_DO_NOT_QUEUE
        DBusMessage? reply = CallAndWait(BusName, BusPath, BusName, "RequestName", "su", null, 5000);
        if (reply is null || reply.Type != DBusMessageType.MethodReturn)
            return false;
        DBusReader reader = reply.Reader();
        return reader.UInt32() == 1;
    }

    /// <summary>Emits a signal whose body was written with <see cref="Body"/>.</summary>
    public void Emit(string path, string iface, string member, string signature) =>
        Send(DBusMessageType.Signal, 1, path, iface, member, null, signature, 0, null);

    /// <summary>Emits a signal whose body was written with <see cref="Body"/> to one connection only (a unicast signal, as input method daemons send them).</summary>
    public void Emit(string path, string iface, string member, string signature, string destination) =>
        Send(DBusMessageType.Signal, 1, path, iface, member, destination, signature, 0, null);

    /// <summary>
    /// Replies to a method call with the body written with <see cref="Body"/>; nothing is sent if the caller asked for
    /// no reply (the header flag <c>NO_REPLY_EXPECTED</c>).
    /// </summary>
    public void Reply(DBusMessage call, string signature)
    {
        if ((call.Flags & 1) != 0)
        {
            _body.Clear();
            return;
        }
        Send(DBusMessageType.MethodReturn, 1, null, null, null, call.Sender, signature, call.Serial, null);
    }

    /// <summary>Replies to a method call with an error, unless the caller asked for no reply.</summary>
    public void ReplyError(DBusMessage call, string errorName, string text)
    {
        if ((call.Flags & 1) != 0)
            return;
        Body().String(text);
        Send(DBusMessageType.Error, 1, null, null, null, call.Sender, "s", call.Serial, errorName);
    }

    public void OnReady(short revents)
    {
        if ((revents & (Libc.POLLERR | Libc.POLLHUP | Libc.POLLNVAL)) != 0 && (revents & Libc.POLLIN) == 0)
        {
            Close(disposing: false);
            return;
        }
        if ((revents & Libc.POLLOUT) != 0 && !Flush())
        {
            Close(disposing: false);
            return;
        }
        if ((revents & Libc.POLLIN) == 0)
            return;
        try
        {
            ReadAndDispatch();
        }
        catch (InvalidDataException)
        {
            // A message that does not parse has closed the connection (and told Disconnected); the loop goes on.
        }
    }

    public void Dispose() => Close();

    private void Close() => Close(disposing: true);

    private void Close(bool disposing)
    {
        if (_fd < 0)
            return;
        Libc.close(_fd);
        _fd = -1;
        _pending.Clear();
        _output = null;
        _outputStart = _outputLength = 0;
        while (_descriptors is { Count: > 0 } waiting)
            CloseAll(waiting.Dequeue().Descriptors);
        if (!disposing)
            Disconnected?.Invoke();
    }

    private uint Send(DBusMessageType type, byte flags, string? path, string? iface, string? member, string? destination, string signature, uint replySerial, string? errorName, int[]? descriptors = null)
    {
        if (_fd < 0)
        {
            CloseAll(descriptors);
            throw new IOException("The D-Bus connection is closed.");
        }
        uint serial = ++_serial;
        DBusWriter m = _message;
        m.Clear();
        m.Byte((byte)'l');
        m.Byte((byte)type);
        m.Byte(flags);
        m.Byte(1);
        m.UInt32((uint)_body.Length);
        m.UInt32(serial);
        var fields = m.BeginArray(8);
        if (path is not null)
            Field(m, 1, "o", path);
        if (iface is not null)
            Field(m, 2, "s", iface);
        if (member is not null)
            Field(m, 3, "s", member);
        if (errorName is not null)
            Field(m, 4, "s", errorName);
        if (replySerial != 0)
        {
            m.BeginStruct();
            m.Byte(5);
            m.Variant("u");
            m.UInt32(replySerial);
        }
        if (destination is not null)
            Field(m, 6, "s", destination);
        if (signature.Length > 0)
        {
            m.BeginStruct();
            m.Byte(8);
            m.Variant("g");
            m.Signature(signature);
        }
        if (descriptors is not null)
        {
            m.BeginStruct();
            m.Byte(9);
            m.Variant("u");
            m.UInt32((uint)descriptors.Length);
        }
        m.EndArray(fields);
        m.Align(8);
        m.Raw(_body.Written);
        _body.Clear();

        if (descriptors is not null)
            (_descriptors ??= new()).Enqueue((_sent + _outputLength - _outputStart, descriptors));
        if (!Write(m.Written))
        {
            Close(disposing: false);
            throw new IOException("Writing to the D-Bus connection failed.");
        }
        return serial;
    }

    /// <summary>
    /// Writes what the socket takes now and keeps the rest, after anything kept before; false if the socket failed.
    /// </summary>
    private bool Write(ReadOnlySpan<byte> data)
    {
        if (_outputLength == _outputStart)
        {
            int written = WriteSome(data);
            if (written < 0)
                return false;
            data = data.Slice(written);
            if (data.IsEmpty)
                return true;
            _outputStart = _outputLength = 0;
        }
        if (_output is null || _output.Length - _outputLength < data.Length)
        {
            // Compact what is still to go to the start, and grow if that is not enough room.
            int kept = _outputLength - _outputStart;
            byte[] target = _output is not null && _output.Length >= kept + data.Length ? _output : new byte[Math.Max(kept + data.Length, (_output?.Length ?? 0) * 2)];
            if (kept > 0)
                Array.Copy(_output!, _outputStart, target, 0, kept);
            _output = target;
            _outputStart = 0;
            _outputLength = kept;
        }
        data.CopyTo(_output.AsSpan(_outputLength));
        _outputLength += data.Length;
        return true;
    }

    /// <summary>Writes what was kept, as far as the socket takes it; false if the socket failed.</summary>
    private bool Flush()
    {
        if (_output is null || _outputLength == _outputStart)
            return true;
        int written = WriteSome(_output.AsSpan(_outputStart, _outputLength - _outputStart));
        if (written < 0)
            return false;
        _outputStart += written;
        if (_outputStart == _outputLength)
        {
            _outputStart = _outputLength = 0;
            if (_output.Length > 64 * 1024)
                _output = null; // Ours: a large message's buffer is not kept for the small ones that follow.
        }
        return true;
    }

    /// <summary>Writes as much of <paramref name="data"/> as the socket takes without waiting: the count, or -1 if it failed.</summary>
    private int WriteSome(ReadOnlySpan<byte> data)
    {
        int total = 0;
        fixed (byte* start = data)
        {
            while (total < data.Length)
            {
                int count = data.Length - total;
                int[]? descriptors = null;
                if (_descriptors is { Count: > 0 })
                {
                    // Up to the byte the next descriptors go with, then that byte alone with them.
                    (long position, int[] next) = _descriptors.Peek();
                    count = position == _sent ? 1 : (int)Math.Min(count, position - _sent);
                    descriptors = position == _sent ? next : null;
                }
                nint written = descriptors is null ? Libc.write(_fd, start + total, (nuint)count) : Libc.SendDescriptors(_fd, start + total, descriptors);
                if (written < 0)
                {
                    int error = Marshal.GetLastPInvokeError();
                    if (error == Libc.EINTR)
                        continue;
                    if (error == Libc.EAGAIN)
                        break;
                    return -1;
                }
                if (descriptors is not null && written > 0)
                    CloseAll(_descriptors!.Dequeue().Descriptors);
                _sent += written;
                total += (int)written;
            }
        }
        return total;
    }

    private static void CloseAll(int[]? descriptors)
    {
        foreach (int descriptor in descriptors ?? [])
            Libc.close(descriptor);
    }

    private static void Field(DBusWriter m, byte code, string type, string value)
    {
        m.BeginStruct();
        m.Byte(code);
        m.Variant(type);
        m.String(value);
    }

    private bool WriteAll(byte* data, int length)
    {
        while (length > 0)
        {
            nint written = Libc.write(_fd, data, (nuint)length);
            if (written < 0)
            {
                int error = Marshal.GetLastPInvokeError();
                if (error == Libc.EINTR)
                    continue;
                if (error == Libc.EAGAIN)
                {
                    // Only the handshake writes this way, before any message: a few bytes.
                    PollFd poll = new() { Fd = _fd, Events = Libc.POLLOUT };
                    if (Libc.poll(&poll, 1, 1000) <= 0)
                        return false;
                    continue;
                }
                return false;
            }
            data += written;
            length -= (int)written;
        }
        return true;
    }

    private void ReadAndDispatch()
    {
        while (_fd >= 0)
        {
            if (_input.Length - _inputLength < 1024)
                Array.Resize(ref _input, _input.Length * 2);
            nint read;
            fixed (byte* buffer = &_input[_inputLength])
                read = Libc.read(_fd, buffer, (nuint)(_input.Length - _inputLength));
            if (read < 0)
            {
                int error = Marshal.GetLastPInvokeError();
                if (error == Libc.EINTR)
                    continue;
                if (error == Libc.EAGAIN)
                    break;
                Close(disposing: false);
                return;
            }
            if (read == 0)
            {
                Close(disposing: false);
                return;
            }
            _inputLength += (int)read;
            if (_inputLength < _input.Length)
                break; // Drained what was there.
        }
        // Every complete message is taken out of the buffer before any is dispatched: a handler may wait for a reply,
        // which reads the socket again.
        List<DBusMessage>? messages = null;
        int offset = 0;
        try
        {
            while (true)
            {
                ReadOnlySpan<byte> rest = _input.AsSpan(offset, _inputLength - offset);
                int length = DBusMessage.MessageLength(rest);
                if (length < 0 || length > rest.Length)
                    break;
                (messages ??= []).Add(DBusMessage.Parse(rest.Slice(0, length)));
                offset += length;
            }
        }
        catch (InvalidDataException)
        {
            // The stream cannot be resynchronised after a message that does not parse.
            Close(disposing: false);
            throw;
        }
        if (offset > 0)
        {
            Array.Copy(_input, offset, _input, 0, _inputLength - offset);
            _inputLength -= offset;
        }
        if (messages is not null)
        {
            foreach (DBusMessage message in messages)
            {
                if (_fd < 0)
                    break; // A handler closed the connection.
                Dispatch(message);
            }
        }
    }

    private void Dispatch(DBusMessage message)
    {
        switch (message.Type)
        {
            case DBusMessageType.MethodReturn or DBusMessageType.Error:
                for (int i = 0; i < _awaitedCount; i++)
                {
                    if (_awaited[i] == message.ReplySerial)
                    {
                        _awaitedReplies[i] = message;
                        return;
                    }
                }
                if (_pending.Remove(message.ReplySerial, out Action<DBusMessage>? reply))
                    reply(message);
                break;
            case DBusMessageType.Signal:
                foreach (Action<DBusMessage> handler in _signalHandlers)
                    handler(message);
                break;
            case DBusMessageType.MethodCall:
                if (_objects is not null && _objects.Serve(this, message))
                    break;
                if (MethodCallHandler is { } handlerForCall)
                    handlerForCall(message);
                else if (_objects is not null)
                    ReplyError(message, "org.freedesktop.DBus.Error.UnknownObject", "No object at " + message.Path + ".");
                else
                    ReplyError(message, "org.freedesktop.DBus.Error.UnknownMethod", "No such method.");
                break;
        }
    }

    private string? Authenticate(int timeoutMilliseconds, bool descriptors)
    {
        // A NUL byte (where credentials would be passed), then AUTH EXTERNAL with the uid in hex-encoded decimal.
        string uid = Libc.getuid().ToString(System.Globalization.CultureInfo.InvariantCulture);
        StringBuilder hex = new();
        foreach (char c in uid)
            hex.Append(((int)c).ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        byte[] hello = Encoding.ASCII.GetBytes("\0AUTH EXTERNAL " + hex + "\r\n");
        fixed (byte* data = hello)
        {
            if (!WriteAll(data, hello.Length))
                return "writing the authentication failed";
        }
        string? line = ReadLine(timeoutMilliseconds);
        if (line is null || !line.StartsWith("OK ", StringComparison.Ordinal))
            return "the bus rejected EXTERNAL authentication: " + (line ?? "no answer");
        if (descriptors)
        {
            byte[] negotiate = "NEGOTIATE_UNIX_FD\r\n"u8.ToArray();
            fixed (byte* data = negotiate)
            {
                if (!WriteAll(data, negotiate.Length))
                    return "writing NEGOTIATE_UNIX_FD failed";
            }
            line = ReadLine(timeoutMilliseconds);
            if (line is null)
                return "the bus did not answer NEGOTIATE_UNIX_FD";
            CanSendDescriptors = line.StartsWith("AGREE_UNIX_FD", StringComparison.Ordinal); // Else ERROR: it passes none.
        }
        byte[] begin = "BEGIN\r\n"u8.ToArray();
        fixed (byte* data = begin)
        {
            if (!WriteAll(data, begin.Length))
                return "writing BEGIN failed";
        }
        return null;
    }

    /// <summary>Reads one CRLF-terminated line of the handshake, byte by byte so that nothing after it is consumed.</summary>
    private string? ReadLine(int timeoutMilliseconds)
    {
        StringBuilder line = new();
        byte c;
        while (true)
        {
            PollFd poll = new() { Fd = _fd, Events = Libc.POLLIN };
            if (Libc.poll(&poll, 1, timeoutMilliseconds) <= 0)
                return null;
            nint read = Libc.read(_fd, &c, 1);
            if (read <= 0)
                return null;
            if (c == '\n')
                return line.ToString().TrimEnd('\r');
            line.Append((char)c);
        }
    }

    private static int ConnectSocket(string path, bool isAbstract)
    {
        int fd = Libc.socket(Libc.AF_UNIX, Libc.SOCK_STREAM | Libc.SOCK_CLOEXEC, 0);
        if (fd < 0)
            return -1;
        byte* address = stackalloc byte[110];
        new Span<byte>(address, 110).Clear();
        address[0] = Libc.AF_UNIX; // sa_family_t, little-endian
        int offset = isAbstract ? 3 : 2; // An abstract name starts with a NUL.
        int count = Encoding.UTF8.GetBytes(path, new Span<byte>(address + offset, 110 - offset - 1));
        uint length = (uint)(offset + count + (isAbstract ? 0 : 1));
        if (Libc.connect(fd, address, length) != 0)
        {
            int error = Marshal.GetLastPInvokeError();
            Libc.close(fd);
            Marshal.SetLastPInvokeError(error);
            return -1;
        }
        // Non-blocking from here: the loop reads what is there and comes back.
        Libc.fcntl(fd, Libc.F_SETFL, Libc.fcntl(fd, Libc.F_GETFL, 0) | Libc.O_NONBLOCK);
        return fd;
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('%'))
            return value;
        List<byte> bytes = [];
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == '%' && i + 2 < value.Length)
            {
                bytes.Add(Convert.ToByte(value.Substring(i + 1, 2), 16));
                i += 2;
            }
            else
            {
                bytes.Add((byte)value[i]);
            }
        }
        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
