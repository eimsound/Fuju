using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>Delayed frames: <see cref="IPlatformWindow.RequestFrameAfter"/> with a run-loop timer.</summary>
/// <remarks>
/// One <c>CFRunLoopTimer</c> per window, created on the first delayed request and moved with
/// <c>CFRunLoopTimerSetNextFireDate</c> for each later one, so a request allocates nothing. It runs in the main run
/// loop's common modes, so it also fires during a live resize or while a menu is open. When it fires it asks for a
/// frame (<see cref="RequestFrame"/>); the frame's timestamp is the display link's target time, which is never earlier
/// than the moment the timer fired, so the frame comes no earlier than the delay asked for. The moment is also kept on
/// the monotonic clock, and a timer that fires before it there (the fire date is on the wall clock) waits out the rest. Its interval is so long
/// that it never repeats: firing leaves it armed for a date that never comes. The timer goes when the window closes.
/// </remarks>
internal sealed unsafe partial class MacWindow
{
    /// <summary>The timer's interval: longer than any process lives, so that it fires once per arming.</summary>
    private const double NeverAgain = 1e10;

    private nint _delayTimer;

    /// <summary>When the delayed frame is due, in <see cref="System.Diagnostics.Stopwatch"/> ticks.</summary>
    private long _delayDue;

    /// <summary>How many times the delay timer has fired, for tests.</summary>
    internal int DelayTimerFirings { get; private set; }

    [StructLayout(LayoutKind.Sequential)]
    private struct TimerContext
    {
        public nint Version;
        public nint Info;
        public nint Retain;
        public nint Release;
        public nint CopyDescription;
    }

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopTimerCreate(nint allocator, double fireDate, double interval, nuint flags, nint order,
        delegate* unmanaged<nint, nint, void> callout, TimerContext* context);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopTimerSetNextFireDate(nint timer, double fireDate);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopTimerInvalidate(nint timer);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial void CFRunLoopAddTimer(nint runLoop, nint timer, nint mode);

    [LibraryImport(Libraries.CoreFoundation)]
    private static partial nint CFRunLoopGetMain();

    /// <inheritdoc />
    public void RequestFrameAfter(TimeSpan delay)
    {
        if (_closed)
            return;
        double seconds = delay.TotalSeconds;
        if (!(seconds > 0))
        {
            RequestFrame();
            return;
        }

        _delayDue = System.Diagnostics.Stopwatch.GetTimestamp() + (long)Math.Ceiling(seconds * System.Diagnostics.Stopwatch.Frequency);
        double fireDate = CoreFoundation.CFAbsoluteTimeGetCurrent() + seconds;
        if (_delayTimer == 0)
        {
            var context = new TimerContext { Info = GCHandle.ToIntPtr(_self) };
            _delayTimer = CFRunLoopTimerCreate(0, fireDate, NeverAgain, 0, 0, &OnDelayTimer, &context);
            if (_delayTimer == 0)
            {
                RequestFrame(); // No timer: wait frame by frame, as a platform without timers does.
                return;
            }

            CFRunLoopAddTimer(CFRunLoopGetMain(), _delayTimer, Foundation.RunLoopCommonModes);
        }
        else
        {
            CFRunLoopTimerSetNextFireDate(_delayTimer, fireDate);
        }
    }

    /// <summary>Removes the delay timer; called when the window closes.</summary>
    private void StopDelayTimer()
    {
        if (_delayTimer == 0)
            return;
        CFRunLoopTimerInvalidate(_delayTimer);
        CoreFoundation.CFRelease((void*)_delayTimer);
        _delayTimer = 0;
    }

    [UnmanagedCallersOnly]
    private static void OnDelayTimer(nint timer, nint info)
    {
        try
        {
            if (GCHandle.FromIntPtr(info).Target is MacWindow { _closed: false } window)
            {
                // The fire date is on the wall clock, which can be slewed against the monotonic one that frames and
                // tests measure: a timer that fires before the moment on that clock is moved to the rest of the wait.
                long early = window._delayDue - System.Diagnostics.Stopwatch.GetTimestamp();
                if (early > 0)
                {
                    CFRunLoopTimerSetNextFireDate(timer, CoreFoundation.CFAbsoluteTimeGetCurrent() + (double)early / System.Diagnostics.Stopwatch.Frequency);
                    return;
                }

                window.DelayTimerFirings++;
                window.RequestFrame();
            }
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}
