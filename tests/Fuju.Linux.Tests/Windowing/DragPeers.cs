using System.Diagnostics;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Drives a drag-and-drop peer (Injector/wl_dnd_peer.c on Wayland, Injector/x11_dnd_peer.c on X11): another client
/// that drags into the platform's windows and takes drops from them. Its output is read on a thread of its own, and
/// every wait pumps the platform, because the peer may be waiting on a pipe or a selection that the platform's loop
/// feeds.
/// </summary>
internal sealed class DragPeer : IDisposable
{
    private readonly Process _process;
    private readonly List<string> _lines = [];
    private readonly Thread _reader;
    private volatile LinuxPlatform? _wakePlatform;
    private int _acknowledged;
    private int _sent;

    public DragPeer(DisplayServer server, bool x11)
    {
        string path = x11 ? InjectorBuild.X11DndPeerPath : InjectorBuild.DndPeerPath;
        if (path.Length == 0)
            throw new InvalidOperationException("The drag-and-drop peers were not built (they need cc and the -devel headers).");
        ProcessStartInfo info = new(path)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.Environment["XDG_RUNTIME_DIR"] = server.RuntimeDirectory;
        info.Environment.Remove("WAYLAND_DISPLAY");
        info.Environment.Remove("DISPLAY");
        foreach ((string name, string value) in server.ClientEnvironment())
            info.Environment[name] = value;
        _process = Process.Start(info) ?? throw new InvalidOperationException("Could not start " + path + ".");
        string? first = _process.StandardOutput.ReadLine();
        if (first != "ready")
            throw new InvalidOperationException("The peer did not start: " + first + _process.StandardError.ReadToEnd());
        _reader = new Thread(Read) { IsBackground = true, Name = "drag peer output" };
        _reader.Start();
    }

    /// <summary>The events the peer printed so far, without the "event " prefix.</summary>
    public List<string> Events
    {
        get
        {
            lock (_lines)
                return _lines.FindAll(l => l.StartsWith("event ", StringComparison.Ordinal)).ConvertAll(l => l[6..]);
        }
    }

    private void Read()
    {
        while (_process.StandardOutput.ReadLine() is { } line)
        {
            lock (_lines)
            {
                if (line is "ok" or "error")
                {
                    _acknowledged++;
                    Monitor.PulseAll(_lines);
                }
                _lines.Add(line);
            }
            _wakePlatform?.Loop.Wake();
        }
    }

    /// <summary>Sends a command and pumps the platform (when there is one yet) until the peer has acknowledged it.</summary>
    public void Send(LinuxPlatform? platform, string command)
    {
        _process.StandardInput.WriteLine(command);
        _process.StandardInput.Flush();
        int expected = ++_sent;
        Func<bool> acknowledged = () => { lock (_lines) return _acknowledged >= expected; };
        bool done;
        if (platform is not null)
        {
            LinuxPlatform? previous = _wakePlatform;
            _wakePlatform = platform;
            try
            {
                done = platform.Pump(acknowledged, 10_000);
            }
            finally
            {
                _wakePlatform = previous;
            }
        }
        else
        {
            var watch = Stopwatch.StartNew();
            lock (_lines)
            {
                while (_acknowledged < expected)
                {
                    long remaining = 10_000 - watch.ElapsedMilliseconds;
                    if (remaining <= 0)
                        break;
                    Monitor.Wait(_lines, (int)remaining);
                }
                done = _acknowledged >= expected;
            }
        }
        Assert.IsTrue(done, "the peer did not acknowledge '" + command + "'; output so far:\n" + Output());
        lock (_lines)
            Assert.IsFalse(_lines.FindLast(l => l is "ok" or "error") == "error", "the peer rejected '" + command + "'");
    }

    /// <summary>Pumps the platform until the peer has printed an event that starts with <paramref name="prefix"/>; returns it.</summary>
    public string WaitFor(LinuxPlatform platform, string prefix, int timeoutMilliseconds = 5000)
    {
        string? found = null;
        LinuxPlatform? previous = _wakePlatform;
        _wakePlatform = platform;
        try
        {
            platform.Pump(() => (found = Events.Find(e => e.StartsWith(prefix, StringComparison.Ordinal))) is not null, timeoutMilliseconds);
        }
        finally
        {
            _wakePlatform = previous;
        }
        Assert.IsNotNull(found, "the peer printed no '" + prefix + "'; output so far:\n" + Output());
        return found;
    }

    /// <summary>Pumps the platform until the peer has printed at least <paramref name="count"/> events starting with <paramref name="prefix"/>.</summary>
    public void WaitForCount(LinuxPlatform platform, string prefix, int count, string message, int timeoutMilliseconds = 5000)
    {
        LinuxPlatform? previous = _wakePlatform;
        _wakePlatform = platform;
        try
        {
            Assert.IsTrue(platform.Pump(() => Count(prefix) >= count, timeoutMilliseconds), message);
        }
        finally
        {
            _wakePlatform = previous;
        }
    }

    /// <summary>How many events starting with <paramref name="prefix"/> the peer has printed.</summary>
    public int Count(string prefix) => Events.FindAll(e => e.StartsWith(prefix, StringComparison.Ordinal)).Count;

    public string Output()
    {
        lock (_lines)
            return string.Join("\n", _lines);
    }

    public void Dispose()
    {
        try
        {
            _process.StandardInput.Close();
            if (!_process.WaitForExit(2000))
                _process.Kill();
        }
        catch (InvalidOperationException)
        {
        }
        _reader.Join(2000);
        _process.Dispose();
    }
}

/// <summary>
/// Runs continuations on the platform's loop, as the core's dispatcher does, so that reads started at a drop continue
/// on the UI thread.
/// </summary>
internal sealed class PlatformContext(LinuxPlatform platform) : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) => platform.Post(() => d(state));

    public override SynchronizationContext CreateCopy() => this;

    /// <summary>Installs a context on the calling thread for the lifetime of the returned scope.</summary>
    public static IDisposable Install(LinuxPlatform platform)
    {
        SynchronizationContext? previous = Current;
        SetSynchronizationContext(new PlatformContext(platform));
        return new Restore(previous);
    }

    private sealed class Restore(SynchronizationContext? previous) : IDisposable
    {
        public void Dispose() => SetSynchronizationContext(previous);
    }
}

/// <summary>A window's drop target as the core would be: records the calls and answers with <see cref="Effect"/>.</summary>
internal sealed class RecordingDrop : IDropEvents
{
    /// <summary>What every call answers (the drop too, unless <see cref="DropEffect"/> is set).</summary>
    public DragEffects Effect { get; set; } = DragEffects.Copy;

    /// <summary>What the drop answers, when set.</summary>
    public DragEffects? DropEffect { get; set; }

    /// <summary>Formats read at the drop, each into <see cref="Reads"/>.</summary>
    public DataFormat[] ReadAtDrop { get; set; } = [];

    /// <summary>Whether the data is disposed once the reads are done (as the core does after the drop handler).</summary>
    public bool DisposeAfterReads { get; set; } = true;

    public List<string> Calls { get; } = [];

    public IPlatformDragData? Data { get; private set; }

    public DragEffects LastAllowed { get; private set; }

    public KeyModifiers LastModifiers { get; private set; }

    public Point LastPosition { get; private set; }

    public Dictionary<DataFormat, object?> Reads { get; } = [];

    public Task? ReadsDone { get; private set; }

    public DragEffects DragEnter(IPlatformDragData data, Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Data?.Dispose();
        Data = data;
        Record("enter", position, allowed, modifiers);
        return Effect;
    }

    public DragEffects DragOver(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        if (_measured is { } measured)
        {
            // Nothing that allocates here: the bytes allocated on this thread between two moves are the platform's.
            if (Overs < measured.Length)
                measured[Overs] = GC.GetAllocatedBytesForCurrentThread();
            Overs++;
            return Effect;
        }
        Record("over", position, allowed, modifiers);
        return Effect;
    }

    private long[]? _measured;

    /// <summary>The moves counted since <see cref="Measure"/>.</summary>
    public int Overs { get; private set; }

    /// <summary>From now on, moves only record the bytes this thread had allocated when they arrived, up to <paramref name="count"/>.</summary>
    public long[] Measure(int count)
    {
        Overs = 0;
        return _measured = new long[count];
    }

    public void DragLeave()
    {
        Calls.Add("leave");
        Data?.Dispose();
        Data = null;
    }

    public DragEffects Drop(Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Record("drop", position, allowed, modifiers);
        IPlatformDragData data = Data!;
        ReadsDone = ReadAll(data);
        return DropEffect ?? Effect;
    }

    private async Task ReadAll(IPlatformDragData data)
    {
        foreach (DataFormat format in ReadAtDrop)
        {
            Reads[format] = await data.ReadAsync(format, CancellationToken.None);
            Calls.Add("read " + (Reads[format] is null ? "null" : "value"));
        }
        if (DisposeAfterReads)
            data.Dispose();
    }

    private void Record(string call, Point position, DragEffects allowed, KeyModifiers modifiers)
    {
        Calls.Add(call);
        LastPosition = position;
        LastAllowed = allowed;
        LastModifiers = modifiers;
    }
}

/// <summary>A drag source as the core's would be: fixed data per format, and the end recorded.</summary>
internal sealed class RecordingSource(DragEffects allowed, params (DataFormat Format, object? Value, bool Exportable)[] data) : IPlatformDragSource
{
    public DataFormat[] Formats { get; } = Array.ConvertAll(data, d => d.Format);

    public DragEffects AllowedEffects => allowed;

    public List<DataFormat> Provided { get; } = [];

    public DragEffects? EndedWith { get; private set; }

    public int EndedCalls { get; private set; }

    public object? Provide(DataFormat format)
    {
        Provided.Add(format);
        foreach ((DataFormat f, object? value, _) in data)
        {
            if (f == format)
                return value;
        }
        return null;
    }

    public bool IsExportable(DataFormat format)
    {
        foreach ((DataFormat f, _, bool exportable) in data)
        {
            if (f == format)
                return exportable;
        }
        return false;
    }

    public void Ended(DragEffects effect)
    {
        EndedCalls++;
        EndedWith = effect;
    }
}
