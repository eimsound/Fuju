namespace Fuju.Input;

/// <summary>
/// How fast a pointer has been moving, from its last few positions: what a touch fling starts at, and a drag's
/// <see cref="DragEventArgs.Velocity"/>, so that every flick is measured alike.
/// </summary>
internal sealed class PointerVelocity
{
    // Ours: a 150 ms window bounds the estimate to the motion just before it is asked for.
    internal const long WindowTicks = 150 * TimeSpan.TicksPerMillisecond;

    // Source: AOSP ViewConfiguration, config_viewMaxFlingVelocity (8000 dp/s).
    internal const float MaxSpeed = 8000f;

    private const int Capacity = 6;

    private readonly (long Ticks, Point Position)[] _samples = new (long, Point)[Capacity];
    private int _count;
    private int _head;

    /// <summary>Forgets every position: a new press.</summary>
    public void Clear()
    {
        _count = 0;
        _head = 0;
    }

    /// <summary>The pointer was at <paramref name="position"/> at <paramref name="ticks"/> (the time of its event, on the frame clock: <see cref="WindowHost.InputNow"/>).</summary>
    public void Add(long ticks, Point position)
    {
        if (_count > 0 && _samples[(_head + Capacity - 1) % Capacity] == (ticks, position))
            return;
        _samples[_head] = (ticks, position);
        _head = (_head + 1) % Capacity;
        if (_count < Capacity)
            _count++;
    }

    /// <summary>
    /// The pointer's velocity at <paramref name="nowTicks"/>, in logical pixels a second along each axis (positive to the
    /// right and down), at most <see cref="MaxSpeed"/> on each: from the oldest position within the window to the newest.
    /// Zero without two positions in it, as after the pointer has been held still.
    /// </summary>
    public Point Velocity(long nowTicks)
    {
        if (_count < 2)
            return default;
        (long Ticks, Point Position) newest = _samples[(_head + Capacity - 1) % Capacity];
        int oldestIndex = (_head - _count + Capacity) % Capacity;
        for (int i = 0; i < _count; i++)
        {
            (long Ticks, Point Position) sample = _samples[(oldestIndex + i) % Capacity];
            if (nowTicks - sample.Ticks > WindowTicks)
                continue;
            long dtTicks = newest.Ticks - sample.Ticks;
            if (dtTicks <= 0)
                return default;
            float dt = dtTicks / (float)TimeSpan.TicksPerSecond;
            return new Point(
                Math.Clamp((newest.Position.X - sample.Position.X) / dt, -MaxSpeed, MaxSpeed),
                Math.Clamp((newest.Position.Y - sample.Position.Y) / dt, -MaxSpeed, MaxSpeed));
        }

        return default;
    }
}
