namespace Fuju.Input;

/// <summary>
/// Puts a display server's event times on the clock of frame timestamps. X11 and Wayland give an event's time as 32 bits
/// of milliseconds from a moment they do not name (Source: wayland.xml, "with an undefined base"; the X server counts
/// from its own start or the system's), which wraps every 49.7 days.
/// </summary>
/// <remarks>
/// <para>
/// The first event is taken to have happened now, and every later one as long after it as its time says: so the time
/// between two events is the server's, whenever they were delivered. An event that would then have happened later than
/// now shows the first was delivered late: the clock starts again from it. Firefox places X11's times the same way
/// (Source: widget/SystemTimeConverter.h, which counts from a reference time and starts again from an event found to
/// be ahead of now).
/// </para>
/// <para>
/// An event placed more than <see cref="LongestDelay"/> before now is not believed (the server's clock stood still while
/// ours ran, or it is another clock): it happened now, and the clock starts again.
/// </para>
/// <para>Shared source: each platform that needs it compiles its own copy (src/Shared/Input).</para>
/// </remarks>
internal struct EventClock
{
    // Source: Chromium ui/events/base_event_utils.cc, ValidateEventTimeClock: an event's time further than 60 seconds
    // from now is replaced by now.
    internal static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(60);

    private bool _started;
    private uint _referenceMilliseconds;
    private long _referenceTicks;

    /// <summary>When the event the server timed at <paramref name="milliseconds"/> happened, given the time now; never later than now.</summary>
    public TimeSpan At(uint milliseconds, TimeSpan now)
    {
        if (_started)
        {
            // The difference of two 32-bit times is right across a wrap, taken as signed.
            long ticks = _referenceTicks + ((int)(milliseconds - _referenceMilliseconds) * TimeSpan.TicksPerMillisecond);
            long delay = now.Ticks - ticks;
            if (delay >= 0 && delay <= LongestDelay.Ticks)
                return new TimeSpan(ticks);
        }

        _started = true;
        _referenceMilliseconds = milliseconds;
        _referenceTicks = now.Ticks;
        return now;
    }
}
