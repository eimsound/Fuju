using Fuju.Animation;
using Fuju.Platform;

namespace Fuju;

/// <summary>What <see cref="WindowHost"/> calls on its delays extension; implemented by <see cref="WindowDelays"/>.</summary>
internal abstract class WindowDelaysHook
{
    public abstract void Wake(TimeSpan now);

    public abstract void Clear();
}

/// <summary>
/// One window's waits: animators that have nothing to animate until a moment later (a scroll bar hiding two seconds
/// after scrolling stopped, a repeat button's next repeat) sleep here instead of keeping frames coming, and go back on
/// the window's clock in the first frame at or after their moment.
/// </summary>
/// <remarks>
/// Moments are on the clock of frame timestamps (<see cref="AnimationClock.Now"/>). The window asks its platform for a
/// frame after the earliest wait with <see cref="IPlatformWindow.RequestFrameAfter(TimeSpan)"/>; a platform without timers
/// delivers it at the next refresh, and the wait is then checked again each frame. Created on first use, so a window
/// that never waits has none. Nothing here allocates once the lists have grown.
/// </remarks>
internal sealed class WindowDelays : WindowDelaysHook
{
    private readonly AnimationClock _clock;
    private readonly WindowHost _host; // Not an Action<TimeSpan>: a delegate over TimeSpan keeps its formatting (about 100 KB).
    private readonly List<IAnimator> _sleepers = [];
    private readonly List<long> _due = [];
    private long _requested = long.MaxValue;

    public WindowDelays(AnimationClock clock, WindowHost host)
    {
        _clock = clock;
        _host = host;
    }

    /// <summary>Now, on the clock of frame timestamps, in ticks: not the last frame's, which may be long past (<see cref="WindowHost.FrameClockNow"/>).</summary>
    public long Now => _host.FrameClockNow().Ticks;

    /// <summary>The moment a delay from now.</summary>
    public long After(TimeSpan delay) => Now + delay.Ticks;

    /// <summary>The number of sleeping animators, for tests.</summary>
    internal int SleeperCount => _sleepers.Count;

    /// <summary>Puts an animator to sleep until a moment, replacing any earlier wait of the same animator.</summary>
    public void WakeAt(IAnimator animator, long due)
    {
        int index = _sleepers.IndexOf(animator);
        if (index >= 0)
        {
            _due[index] = due;
        }
        else
        {
            _sleepers.Add(animator);
            _due.Add(due);
        }

        Request();
    }

    /// <summary>Forgets an animator's wait.</summary>
    public void Cancel(IAnimator animator)
    {
        int index = _sleepers.IndexOf(animator);
        if (index < 0)
            return;
        _sleepers.RemoveAt(index);
        _due.RemoveAt(index);
    }

    /// <summary>At the start of a frame, before the clock advances: every animator whose moment has come goes back on it.</summary>
    public override void Wake(TimeSpan now)
    {
        long ticks = now.Ticks;
        _requested = long.MaxValue; // Whatever was asked for is this frame, or is asked for again below.
        for (int i = _sleepers.Count - 1; i >= 0; i--)
        {
            if (_due[i] > ticks)
                continue;
            IAnimator animator = _sleepers[i];
            _sleepers.RemoveAt(i);
            _due.RemoveAt(i);
            _clock.Add(animator);
        }

        if (_sleepers.Count > 0)
            Request(ticks);
    }

    public override void Clear()
    {
        _sleepers.Clear();
        _due.Clear();
        _requested = long.MaxValue;
    }

    private void Request() => Request(Now);

    private void Request(long now)
    {
        long earliest = long.MaxValue;
        for (int i = 0; i < _due.Count; i++)
            earliest = Math.Min(earliest, _due[i]);
        if (earliest == long.MaxValue || earliest >= _requested)
            return;
        _requested = earliest;
        _host.RequestDelayedFrame(Math.Max(0, earliest - now));
    }
}
