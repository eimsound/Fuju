using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Platform;

/// <summary>
/// A timerfd watched by the event loop: fires once after a delay, then (optionally) at an interval, until stopped.
/// Used for key repeat and delayed frames; an idle timer costs nothing, the descriptor is simply never ready.
/// </summary>
internal sealed unsafe class TimerSource : IEventSource, IDisposable
{
    private readonly EventLoop _loop;
    private readonly Action<int> _elapsed;
    private int _fd;
    private bool _oneShot;

    /// <param name="loop">The loop that watches the timer.</param>
    /// <param name="elapsed">Called on the UI thread with the number of expirations since the last call.</param>
    public TimerSource(EventLoop loop, Action<int> elapsed)
    {
        _loop = loop;
        _elapsed = elapsed;
        _fd = Libc.timerfd_create(Libc.CLOCK_MONOTONIC, Libc.TFD_CLOEXEC | Libc.TFD_NONBLOCK);
        if (_fd < 0)
            throw new InvalidOperationException("timerfd_create failed with error " + Marshal.GetLastPInvokeError().ToString() + ".");
        loop.Add(this);
    }

    public int Fd => _fd;

    public short Events => Libc.POLLIN;

    /// <summary>Whether the timer is armed.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Arms the timer: first after <paramref name="delayMilliseconds"/>, then every <paramref name="intervalMilliseconds"/> (0: once).</summary>
    public void Start(int delayMilliseconds, int intervalMilliseconds)
    {
        Itimerspec spec = new()
        {
            Value = Span(Math.Max(1, delayMilliseconds)),
            Interval = Span(intervalMilliseconds),
        };
        Libc.timerfd_settime(_fd, 0, &spec, null);
        IsRunning = true;
        _oneShot = intervalMilliseconds == 0;
    }

    /// <summary>
    /// Arms the timer to fire once at <paramref name="monotonicNanoseconds"/> on <c>CLOCK_MONOTONIC</c> (see
    /// <see cref="Libc.MonotonicNanoseconds"/>), replacing whatever it was armed for. A time that has passed fires at once.
    /// </summary>
    public void StartAt(long monotonicNanoseconds)
    {
        // Zero would disarm the timer; one nanosecond after the clock's start has passed long ago.
        long at = Math.Max(1, monotonicNanoseconds);
        Itimerspec spec = new()
        {
            Value = new Timespec { Seconds = at / 1_000_000_000L, Nanoseconds = at % 1_000_000_000L },
        };
        Libc.timerfd_settime(_fd, Libc.TFD_TIMER_ABSTIME, &spec, null);
        IsRunning = true;
        _oneShot = true;
    }

    /// <summary>Disarms the timer.</summary>
    public void Stop()
    {
        if (!IsRunning)
            return;
        Itimerspec spec = default;
        Libc.timerfd_settime(_fd, 0, &spec, null);
        IsRunning = false;
    }

    public void OnReady(short revents)
    {
        ulong expirations = 0;
        if (Libc.read(_fd, &expirations, sizeof(ulong)) != sizeof(ulong) || expirations == 0)
            return;
        if (_oneShot)
            IsRunning = false;
        _elapsed((int)Math.Min(expirations, int.MaxValue));
    }

    public void Dispose()
    {
        if (_fd < 0)
            return;
        _loop.Remove(this);
        Libc.close(_fd);
        _fd = -1;
    }

    private static Timespec Span(int milliseconds) => new()
    {
        Seconds = milliseconds / 1000,
        Nanoseconds = milliseconds % 1000 * 1_000_000L,
    };
}
