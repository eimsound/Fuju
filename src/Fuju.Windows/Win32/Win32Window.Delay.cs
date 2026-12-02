using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>Delayed frames: <see cref="IPlatformWindow.RequestFrameAfter"/> with a window timer.</summary>
/// <remarks>
/// <para>
/// A <c>SetTimer</c> timer of the window's own, set again by each request (which replaces the one pending) and killed
/// when it fires, which asks for a frame (<see cref="RequestFrame"/>). <c>WM_TIMER</c> comes on the message loop that
/// already serves the window, including inside a modal move or resize loop, and costs nothing while waiting.
/// </para>
/// <para>
/// Window timers fire on the system's clock tick (about 15.6 ms), and may fire a little early as measured on the
/// high-resolution clock. The moment due is therefore kept on that clock, and a timer that
/// fires before it is set again for the rest, so that a frame never comes before its delay: it comes up to a tick and a
/// display refresh after it. A delay of at most <see cref="ShortestTimed"/> milliseconds is waited for frame by
/// frame instead, as without a timer: a held repeat button's 33 and 50 ms intervals would otherwise stretch by up to a
/// half. Those waits are short and happen while the user holds a button, when frames are being drawn anyway.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Window
{
    /// <summary>The <c>WM_TIMER</c> identifier of the delayed frame.</summary>
    private const nuint DelayTimer = 2; // Ours: a timer identifier, not a duration.

    /// <summary>The longest delay waited for frame by frame rather than with a timer, in milliseconds.</summary>
    internal const double ShortestTimed = 50;

    private bool _delayPending;

    /// <summary>When the delayed frame is due, in <see cref="System.Diagnostics.Stopwatch"/> ticks.</summary>
    private long _delayDue;

    /// <summary>How many times the delay timer has fired, for tests.</summary>
    internal int DelayTimerFirings { get; private set; }

    /// <inheritdoc />
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed)
            return;
        double milliseconds = delay.TotalMilliseconds;
        if (!(milliseconds > ShortestTimed) || _window == 0)
        {
            RequestFrame();
            return;
        }

        _delayDue = System.Diagnostics.Stopwatch.GetTimestamp() + (long)Math.Ceiling(milliseconds * System.Diagnostics.Stopwatch.Frequency / 1000);
        _delayPending = User32.SetTimer(_window, DelayTimer, (uint)Math.Min(Math.Ceiling(milliseconds), int.MaxValue), null) != 0;
        if (!_delayPending)
            RequestFrame(); // No timer: wait frame by frame.
    }

    /// <summary>The delay timer fired: the frame the core waits for.</summary>
    private void OnDelayTimer()
    {
        long early = _delayDue - System.Diagnostics.Stopwatch.GetTimestamp();
        if (early > 0)
        {
            // Fired before the moment: wait out the rest (SetTimer replaces the pending timer).
            uint rest = (uint)Math.Max(1, Math.Ceiling(early * 1000.0 / System.Diagnostics.Stopwatch.Frequency));
            if (User32.SetTimer(_window, DelayTimer, rest, null) != 0)
                return;
        }

        User32.KillTimer(_window, DelayTimer);
        _delayPending = false;
        DelayTimerFirings++;
        RequestFrame();
    }
}
