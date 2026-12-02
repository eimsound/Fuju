namespace Fuju.Animation;

/// <summary>
/// Maps the elapsed fraction of an animation (0 to 1) to the fraction of the way from its start to its target:
/// linear, or a CSS-style cubic Bézier curve through (0, 0), (X1, Y1), (X2, Y2) and (1, 1).
/// </summary>
/// <remarks>The Fluent curves are listed as static properties; see <c>Theming/FluentTokens.md</c>.</remarks>
public readonly struct Easing : IEquatable<Easing>
{
    private readonly float _x1;
    private readonly float _y1;
    private readonly float _x2;
    private readonly float _y2;
    private readonly bool _curve;

    private Easing(float x1, float y1, float x2, float y2)
    {
        _x1 = x1;
        _y1 = y1;
        _x2 = x2;
        _y2 = y2;
        _curve = true;
    }

    /// <summary>Constant speed. Also <c>default(Easing)</c>.</summary>
    public static Easing Linear => default;

    /// <summary>Fluent's "fast out, slow in", <c>cubic-bezier(0, 0, 0, 1)</c>: entrances and direct exits.</summary>
    public static Easing FastOutSlowIn => new(0, 0, 0, 1);

    /// <summary>Fluent's "slow out, fast in", <c>cubic-bezier(1, 0, 1, 1)</c>: gentle exits.</summary>
    public static Easing SlowOutFastIn => new(1, 0, 1, 1);

    /// <summary>Fluent's point-to-point curve for elements that move, <c>cubic-bezier(0.55, 0.55, 0, 1)</c>.</summary>
    public static Easing PointToPoint => new(0.55f, 0.55f, 0, 1);

    /// <summary>A cubic Bézier curve, as CSS's <c>cubic-bezier(x1, y1, x2, y2)</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">An x coordinate is outside 0 to 1.</exception>
    public static Easing CubicBezier(float x1, float y1, float x2, float y2)
    {
        if (x1 is < 0 or > 1 || float.IsNaN(x1))
            throw new ArgumentOutOfRangeException(nameof(x1));
        if (x2 is < 0 or > 1 || float.IsNaN(x2))
            throw new ArgumentOutOfRangeException(nameof(x2));
        return new Easing(x1, y1, x2, y2);
    }

    /// <summary>Whether this is the linear curve.</summary>
    public bool IsLinear => !_curve;

    /// <summary>Evaluates the curve at an elapsed fraction, which is clamped to 0 to 1.</summary>
    public float Evaluate(float fraction)
    {
        if (!(fraction > 0))
            return 0;
        if (fraction >= 1)
            return 1;
        if (!_curve)
            return fraction;

        // Solve x(t) = fraction for t, by Newton's method from a good start, falling back to bisection
        // where the derivative is too flat (it is zero at t = 0 for x1 = 0, as in all of Fluent's curves).
        float t = fraction;
        for (int i = 0; i < 8; i++)
        {
            float x = Bezier(t, _x1, _x2) - fraction;
            if (MathF.Abs(x) < 1e-6f)
                return Bezier(t, _y1, _y2);
            float dx = Derivative(t, _x1, _x2);
            if (MathF.Abs(dx) < 1e-6f)
                break;
            t -= x / dx;
            if (t is < 0 or > 1)
                break;
        }

        float lo = 0, hi = 1;
        t = fraction;
        for (int i = 0; i < 40; i++)
        {
            float x = Bezier(t, _x1, _x2);
            if (MathF.Abs(x - fraction) < 1e-7f)
                break;
            if (x < fraction)
                lo = t;
            else
                hi = t;
            t = (lo + hi) * 0.5f;
        }

        return Bezier(t, _y1, _y2);
    }

    // B(t) for control values 0, p1, p2, 1: 3(1-t)^2 t p1 + 3(1-t) t^2 p2 + t^3.
    private static float Bezier(float t, float p1, float p2)
    {
        float u = 1 - t;
        return 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t;
    }

    private static float Derivative(float t, float p1, float p2)
    {
        float u = 1 - t;
        return 3 * u * u * p1 + 6 * u * t * (p2 - p1) + 3 * t * t * (1 - p2);
    }

    /// <inheritdoc/>
    public bool Equals(Easing other) =>
        _curve == other._curve && _x1.Equals(other._x1) && _y1.Equals(other._y1) && _x2.Equals(other._x2) && _y2.Equals(other._y2);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Easing other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_curve, _x1, _y1, _x2, _y2);

    /// <summary>Whether two curves are equal.</summary>
    public static bool operator ==(Easing left, Easing right) => left.Equals(right);

    /// <summary>Whether two curves differ.</summary>
    public static bool operator !=(Easing left, Easing right) => !left.Equals(right);
}

/// <summary>A duration with an easing curve: how a tween animates.</summary>
/// <remarks>
/// The duration is stored as ticks rather than as a <see cref="TimeSpan"/> field: Native AOT generates a field
/// helper for structs kept in arrays, and a boxed <see cref="TimeSpan"/> there keeps its culture-aware formatting,
/// and with it the calendar and enum formatting code, about 100 KB of a published application.
/// </remarks>
public readonly struct Motion : IEquatable<Motion>
{
    private readonly long _ticks;

    /// <summary>Creates a motion.</summary>
    /// <param name="Duration">How long the animation takes.</param>
    /// <param name="Easing">The curve it follows.</param>
    public Motion(TimeSpan Duration, Easing Easing)
    {
        _ticks = Duration.Ticks;
        this.Easing = Easing;
    }

    /// <summary>A linear motion of a duration.</summary>
    public Motion(TimeSpan Duration)
        : this(Duration, Easing.Linear)
    {
    }

    /// <summary>How long the animation takes.</summary>
    public TimeSpan Duration
    {
        get => new(_ticks);
        init => _ticks = value.Ticks;
    }

    /// <summary>The curve it follows.</summary>
    public Easing Easing { get; init; }

    /// <summary>A motion of a number of milliseconds.</summary>
    public static Motion Milliseconds(double milliseconds, Easing easing = default) => new(TimeSpan.FromMilliseconds(milliseconds), easing);

    /// <inheritdoc/>
    public bool Equals(Motion other) => _ticks == other._ticks && Easing == other.Easing;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Motion other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_ticks, Easing);

    /// <summary>Whether two motions are equal.</summary>
    public static bool operator ==(Motion left, Motion right) => left.Equals(right);

    /// <summary>Whether two motions differ.</summary>
    public static bool operator !=(Motion left, Motion right) => !left.Equals(right);
}
