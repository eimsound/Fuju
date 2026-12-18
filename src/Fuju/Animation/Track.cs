using System.Numerics;

namespace Fuju.Animation;

/// <summary>
/// Keyframes: a sequence of values to pass through over a total duration, each reached at a fraction of it along
/// its own curve. The animation starts from wherever the value is when it is played.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class Keyframes<T>
{
    private readonly List<(float At, T Value, Easing Easing)> _frames = [];

    /// <summary>Creates an empty sequence lasting a duration.</summary>
    public Keyframes(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));
        Duration = duration;
    }

    /// <summary>The total duration.</summary>
    public TimeSpan Duration { get; }

    /// <summary>The number of keyframes.</summary>
    public int Count => _frames.Count;

    /// <summary>Adds a keyframe. Keyframes must be added in order of <paramref name="at"/>.</summary>
    /// <param name="at">When the value is reached, as a fraction of the duration from 0 to 1.</param>
    /// <param name="value">The value.</param>
    /// <param name="easing">The curve from the previous keyframe (or the starting value) to this one.</param>
    public Keyframes<T> At(float at, T value, Easing easing = default)
    {
        if (at is < 0 or > 1 || float.IsNaN(at))
            throw new ArgumentOutOfRangeException(nameof(at));
        if (_frames.Count > 0 && at < _frames[^1].At)
            throw new ArgumentException("Keyframes must be added in order.", nameof(at));
        _frames.Add((at, value, easing));
        return this;
    }

    /// <summary>The final value: that of the last keyframe.</summary>
    internal T Last => _frames.Count > 0 ? _frames[^1].Value : throw new InvalidOperationException("The keyframes are empty.");

    internal KeyframeData Convert(AnimationConverter<T> converter)
    {
        int count = _frames.Count;
        var at = new float[count];
        var values = new Vector4[count];
        var easings = new Easing[count];
        for (int i = 0; i < count; i++)
        {
            at[i] = _frames[i].At;
            values[i] = converter.ToVector(_frames[i].Value);
            easings[i] = _frames[i].Easing;
        }

        return new KeyframeData(Duration, at, values, easings);
    }
}

/// <summary>Keyframes as vectors, shared by every value type.</summary>
internal sealed class KeyframeData(TimeSpan duration, float[] at, Vector4[] values, Easing[] easings)
{
    public TimeSpan Duration { get; } = duration;

    public Vector4 Last => values[^1];

    public Vector4 Evaluate(Vector4 start, float fraction)
    {
        Vector4 previous = start;
        float previousAt = 0;
        for (int i = 0; i < at.Length; i++)
        {
            if (fraction <= at[i])
            {
                float span = at[i] - previousAt;
                float local = span > 0 ? (fraction - previousAt) / span : 1;
                return Vector4.Lerp(previous, values[i], easings[i].Evaluate(local));
            }

            previous = values[i];
            previousAt = at[i];
        }

        return values[^1];
    }
}

/// <summary>How a <see cref="Track"/> moves.</summary>
internal enum TrackKind : byte
{
    Tween,
    Spring,
    Keyframes,
}

/// <summary>
/// One running animation of up to four floats: what <see cref="Animated{T}"/> and a node's transitions are made of, and
/// what a node that animates its own drawing keeps, advanced by its frame callback (<see cref="IAnimator"/>) with nothing
/// allocated. A value of another type is animated as up to four floats (<see cref="AnimationConverter{T}"/>).
/// </summary>
public struct Track
{
    private const long Pending = long.MinValue;

    internal Vector4 From;
    internal Vector4 To;

    /// <summary>The current value; set it to jump there while nothing runs.</summary>
    public Vector4 Value;

    internal Vector4 _velocity;
    internal Vector4 StartVelocity;
    internal TrackKind Kind;
    internal Motion Motion;
    internal Spring Spring;
    internal KeyframeData? Keyframes;
    internal bool Repeats;
    internal bool Active;
    private long _start;

    /// <summary>Whether an animation is running.</summary>
    public readonly bool IsActive => Active;

    /// <summary>Where the running animation ends; the last target when nothing runs.</summary>
    public readonly Vector4 Target => To;

    /// <summary>The current velocity in units per second; zero when idle or outside a spring.</summary>
    public readonly Vector4 Velocity => _velocity;

    /// <summary>Starts a tween from <paramref name="from"/> (usually <see cref="Value"/>) to <paramref name="to"/>, at the next <see cref="Advance"/>.</summary>
    public void StartTween(Vector4 from, Vector4 to, Motion motion)
    {
        Begin(from, to);
        Kind = TrackKind.Tween;
        Motion = motion;
    }

    /// <summary>Starts a spring from <paramref name="from"/> to <paramref name="to"/>, keeping the velocity of a spring still running.</summary>
    public void StartSpring(Vector4 from, Vector4 to, Spring spring)
    {
        Vector4 velocity = Active ? _velocity : Vector4.Zero;
        Begin(from, to);
        Kind = TrackKind.Spring;
        Spring = spring;
        StartVelocity = _velocity = velocity;
    }

    /// <summary>
    /// Starts a spring from <paramref name="from"/> to <paramref name="to"/> with <paramref name="velocity"/> (units per
    /// second) in place of any velocity it has: a gesture's velocity when a spring takes over from a drag or a fling. It
    /// runs even when <paramref name="from"/> is <paramref name="to"/>, until the velocity dies down.
    /// </summary>
    public void StartSpring(Vector4 from, Vector4 to, Spring spring, Vector4 velocity)
    {
        Begin(from, to);
        Kind = TrackKind.Spring;
        Spring = spring;
        StartVelocity = _velocity = velocity;
    }

    /// <summary>
    /// Starts keyframes from the current value. Repeated, they play again and again, each cycle after the first from the
    /// last keyframe's value, until stopped; under reduced motion they end on the last keyframe like a single play.
    /// </summary>
    internal void StartKeyframes(Vector4 from, KeyframeData keyframes, bool repeats = false)
    {
        Begin(from, keyframes.Last);
        Kind = TrackKind.Keyframes;
        Keyframes = keyframes;
        Repeats = repeats;
    }

    /// <summary>
    /// Makes the animation start at a time rather than at the next frame: for animations started while a frame
    /// paints, which already shows the starting value.
    /// </summary>
    public void StartAt(TimeSpan now) => _start = now.Ticks;

    /// <summary>Stops any animation and jumps to a value, which becomes the target too.</summary>
    public void SnapTo(Vector4 value)
    {
        Stop();
        Value = value;
        To = value;
    }

    /// <summary>Stops where it is.</summary>
    public void Stop()
    {
        Active = false;
        _velocity = Vector4.Zero;
        Keyframes = null;
    }

    /// <summary>Advances to a time. Returns whether it is still running; when it stops, <see cref="Value"/> is exactly the target.</summary>
    public bool Advance(TimeSpan now, bool reduceMotion)
    {
        if (!Active)
            return false;
        long ticks = now.Ticks;
        if (_start == Pending)
            _start = ticks;
        double elapsed = (ticks - _start) / (double)TimeSpan.TicksPerSecond;

        bool done;
        switch (Kind)
        {
            case TrackKind.Spring:
                if (elapsed < 0 && !reduceMotion)
                {
                    Value = From; // Before a delayed start (StartAt in the future) it holds its starting value.
                    done = false;
                    break;
                }

                done = reduceMotion || AdvanceSpring((float)elapsed);
                break;
            case TrackKind.Keyframes when Repeats && !reduceMotion:
            {
                // Cycles are counted from the start, so a late frame never shifts the ones after it.
                double duration = Keyframes!.Duration.TotalSeconds;
                done = false;
                Value = elapsed < duration
                    ? Keyframes.Evaluate(From, (float)(elapsed / duration))
                    : Keyframes.Evaluate(Keyframes.Last, (float)(elapsed % duration / duration));
                break;
            }

            case TrackKind.Keyframes:
            {
                double duration = Keyframes!.Duration.TotalSeconds;
                done = reduceMotion || elapsed >= duration;
                if (!done)
                    Value = Keyframes.Evaluate(From, (float)(elapsed / duration));
                break;
            }

            default:
            {
                double duration = Motion.Duration.TotalSeconds;
                done = reduceMotion || elapsed >= duration;
                if (!done) // Before a delayed start (StartAt in the future) it holds its starting value.
                    Value = elapsed <= 0 ? From : Vector4.Lerp(From, To, Motion.Easing.Evaluate((float)(elapsed / duration)));
                break;
            }
        }

        if (done)
        {
            Value = To;
            Stop();
        }

        return !done;
    }

    private void Begin(Vector4 from, Vector4 to)
    {
        From = from;
        To = to;
        Value = from;
        _velocity = Vector4.Zero;
        Keyframes = null;
        Repeats = false;
        Active = true;
        _start = Pending;
    }

    private bool AdvanceSpring(float t)
    {
        Spring spring = Spring;
        Vector4 x0 = From - To;
        spring.Evaluate(x0.X, StartVelocity.X, t, out float x, out float vx);
        spring.Evaluate(x0.Y, StartVelocity.Y, t, out float y, out float vy);
        spring.Evaluate(x0.Z, StartVelocity.Z, t, out float z, out float vz);
        spring.Evaluate(x0.W, StartVelocity.W, t, out float w, out float vw);
        var displacement = new Vector4(x, y, z, w);
        _velocity = new Vector4(vx, vy, vz, vw);
        Value = To + displacement;
        float threshold = spring.Threshold;
        Vector4 absD = Vector4.Abs(displacement), absV = Vector4.Abs(_velocity);
        return MathF.Max(MathF.Max(absD.X, absD.Y), MathF.Max(absD.Z, absD.W)) < threshold &&
               MathF.Max(MathF.Max(absV.X, absV.Y), MathF.Max(absV.Z, absV.W)) < threshold * 10;
    }
}
