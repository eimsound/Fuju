using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Platform;

/// <summary>Something the event loop watches: a file descriptor and what to do when it is ready.</summary>
internal interface IEventSource
{
    /// <summary>The descriptor, or -1 while there is nothing to watch.</summary>
    int Fd { get; }

    /// <summary><c>POLLIN</c>, <c>POLLOUT</c> or both.</summary>
    short Events { get; }

    /// <summary>The descriptor is ready (or reported an error or hang-up, in <paramref name="revents"/>).</summary>
    void OnReady(short revents);
}

/// <summary>
/// The UI thread's loop: one <c>poll</c> over the display connection, an eventfd that <see cref="LinuxPlatform.Post"/>
/// signals, and whatever else the backend registers (key-repeat timers, clipboard pipes, the input method's bus).
/// </summary>
/// <remarks>
/// <para>
/// Each pass lets the backend prepare (Wayland: dispatch what is queued, <c>wl_display_prepare_read</c>, flush; X11:
/// drain queued events, flush), blocks in <c>poll</c> until a descriptor is ready or a frame is due, lets the backend
/// read its connection, runs the other sources that are ready, the posted actions, and the frames queued for delivery.
/// With nothing to do, the thread sleeps in <c>poll</c> with no timeout: an idle application wakes up only for input.
/// </para>
/// <para>The loop is single-threaded; only <see cref="Wake"/> may be called from another thread.</para>
/// </remarks>
internal sealed unsafe class EventLoop : IDisposable
{
    private readonly int _wakeFd;
    private readonly List<IEventSource> _sources = [];
    private PollFd* _fds;
    private int _fdCapacity;
    private IEventSource?[] _polled = new IEventSource?[8];
    private int _polledCount;

    public EventLoop()
    {
        _wakeFd = Libc.eventfd(0, Libc.EFD_CLOEXEC | Libc.EFD_NONBLOCK);
        if (_wakeFd < 0)
            throw new InvalidOperationException("eventfd failed with error " + Marshal.GetLastPInvokeError().ToString() + ".");
        _fdCapacity = 8;
        _fds = (PollFd*)NativeMemory.Alloc((nuint)_fdCapacity, (nuint)sizeof(PollFd));
    }

    /// <summary>How many times <c>poll</c> returned, for tests of idle behaviour.</summary>
    public long Wakeups { get; private set; }

    /// <summary>Watches a source until <see cref="Remove"/>. Its descriptor is read again before every poll.</summary>
    public void Add(IEventSource source) => _sources.Add(source);

    /// <summary>Stops watching a source.</summary>
    public void Remove(IEventSource source) => _sources.Remove(source);

    /// <summary>Wakes the loop from any thread.</summary>
    public void Wake()
    {
        ulong one = 1;
        Libc.write(_wakeFd, &one, sizeof(ulong));
    }

    /// <summary>
    /// Waits until the connection, the wake-up descriptor or another source is ready, or <paramref name="timeout"/>
    /// milliseconds have passed (-1: no limit, 0: do not wait). Returns the connection's <c>revents</c> and whether the
    /// loop was woken. The other sources that are ready run in <see cref="DispatchSources"/>.
    /// </summary>
    public short Poll(int connectionFd, short connectionEvents, int timeout, out bool woken)
    {
        int count = 2 + _sources.Count;
        if (count > _fdCapacity)
        {
            _fdCapacity = Math.Max(count, _fdCapacity * 2);
            NativeMemory.Free(_fds);
            _fds = (PollFd*)NativeMemory.Alloc((nuint)_fdCapacity, (nuint)sizeof(PollFd));
        }
        if (_polled.Length < count)
            Array.Resize(ref _polled, Math.Max(count, _polled.Length * 2));

        _fds[0] = new PollFd { Fd = connectionFd, Events = connectionEvents };
        _fds[1] = new PollFd { Fd = _wakeFd, Events = Libc.POLLIN };
        int n = 2;
        for (int i = 0; i < _sources.Count; i++)
        {
            IEventSource source = _sources[i];
            if (source.Fd < 0)
                continue;
            _fds[n] = new PollFd { Fd = source.Fd, Events = source.Events };
            _polled[n] = source;
            n++;
        }

        int ready;
        do
        {
            ready = Libc.poll(_fds, (nuint)n, timeout);
        }
        while (ready < 0 && Marshal.GetLastPInvokeError() == Libc.EINTR);
        Wakeups++;
        if (ready < 0)
            throw new InvalidOperationException("poll failed with error " + Marshal.GetLastPInvokeError().ToString() + ".");

        woken = _fds[1].Revents != 0;
        if (woken)
        {
            ulong value;
            Libc.read(_wakeFd, &value, sizeof(ulong));
        }
        _polledCount = n;
        return _fds[0].Revents;
    }

    /// <summary>
    /// Runs the sources that the last <see cref="Poll"/> found ready, in registration order. Called after the backend
    /// has read its connection: a source may reach code that reads it again (a Wayland round trip), which must not
    /// happen while the backend's own read is prepared.
    /// </summary>
    public void DispatchSources()
    {
        int n = _polledCount;
        _polledCount = 0;
        // A source may remove itself (or another) while running.
        for (int i = 2; i < n; i++)
        {
            IEventSource? source = _polled[i];
            _polled[i] = null;
            short revents = _fds[i].Revents;
            if (source is not null && revents != 0 && _sources.Contains(source))
                source.OnReady(revents);
        }
    }

    public void Dispose()
    {
        if (_fds != null)
        {
            NativeMemory.Free(_fds);
            _fds = null;
        }
        Libc.close(_wakeFd);
    }
}
