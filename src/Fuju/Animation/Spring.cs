namespace Fuju.Animation;

/// <summary>
/// A damped spring: an animation without a fixed duration that keeps its velocity when it is retargeted, for
/// gestures and interruptible motion.
/// </summary>
/// <remarks>
/// The motion is the exact solution of a unit mass on a spring of the given stiffness with the given damping
/// ratio, evaluated at each frame's time, so it does not depend on the frame rate. It ends when it is within
/// <see cref="Threshold"/> of its target and slower than <see cref="Threshold"/> per second times ten. Every value must
/// be positive, whether given to the constructor or to an <c>init</c> accessor (<c>with { DampingRatio = 0.5f }</c>);
/// <c>default(Spring)</c> and <c>new Spring()</c> are <see cref="Default"/>.
/// </remarks>
public readonly struct Spring : IEquatable<Spring>
{
    private const float DefaultStiffness = 380;
    private const float DefaultDampingRatio = 1;
    private const float DefaultThreshold = 0.001f;

    // Zero only in the zero state: the accessors accept positive values only.
    private readonly float _stiffness;
    private readonly float _dampingRatio;
    private readonly float _threshold;

    /// <summary>Creates a spring.</summary>
    /// <param name="Stiffness">The spring constant per unit mass; higher is faster. Must be positive.</param>
    /// <param name="DampingRatio">1 settles without overshoot; less bounces; more creeps. Must be positive.</param>
    /// <param name="Threshold">How close to the target, in the value's own units, counts as there. Must be positive.</param>
    public Spring(float Stiffness = DefaultStiffness, float DampingRatio = DefaultDampingRatio, float Threshold = DefaultThreshold)
    {
        this.Stiffness = Stiffness;
        this.DampingRatio = DampingRatio;
        this.Threshold = Threshold;
    }

    /// <summary>
    /// A critically damped spring (stiffness 380, damping ratio 1): no overshoot, about 99 % of the way to its target
    /// after a third of a second.
    /// </summary>
    public static Spring Default => new(DefaultStiffness, DefaultDampingRatio);

    /// <summary>A spring that overshoots a little before settling.</summary>
    public static Spring Bouncy => new(DefaultStiffness, 0.6f);

    /// <summary>The spring constant per unit mass. Must be positive.</summary>
    public float Stiffness
    {
        get => _stiffness > 0 ? _stiffness : DefaultStiffness;
        init => _stiffness = Positive(value, nameof(Stiffness));
    }

    /// <summary>The damping ratio. Must be positive.</summary>
    public float DampingRatio
    {
        get => _dampingRatio > 0 ? _dampingRatio : DefaultDampingRatio;
        init => _dampingRatio = Positive(value, nameof(DampingRatio));
    }

    /// <summary>How close to the target counts as there. Must be positive.</summary>
    public float Threshold
    {
        get => _threshold > 0 ? _threshold : DefaultThreshold;
        init => _threshold = Positive(value, nameof(Threshold));
    }

    private static float Positive(float value, string name)
    {
        if (!(value > 0) || float.IsPositiveInfinity(value))
            throw new ArgumentOutOfRangeException(name);
        return value;
    }

    /// <inheritdoc/>
    public bool Equals(Spring other) => Stiffness.Equals(other.Stiffness) && DampingRatio.Equals(other.DampingRatio) && Threshold.Equals(other.Threshold);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Spring other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Stiffness, DampingRatio, Threshold);

    /// <summary>Whether two springs are equal.</summary>
    public static bool operator ==(Spring left, Spring right) => left.Equals(right);

    /// <summary>Whether two springs differ.</summary>
    public static bool operator !=(Spring left, Spring right) => !left.Equals(right);

    /// <summary>The displacement from the target and the velocity after a time, from a displacement and velocity.</summary>
    internal void Evaluate(float x0, float v0, float t, out float x, out float v)
    {
        float w0 = MathF.Sqrt(Stiffness);
        float zeta = DampingRatio;
        if (zeta < 1)
        {
            float wd = w0 * MathF.Sqrt(1 - zeta * zeta);
            float decay = MathF.Exp(-zeta * w0 * t);
            float a = x0;
            float b = (v0 + zeta * w0 * x0) / wd;
            float cos = MathF.Cos(wd * t), sin = MathF.Sin(wd * t);
            x = decay * (a * cos + b * sin);
            v = decay * ((b * wd - zeta * w0 * a) * cos - (a * wd + zeta * w0 * b) * sin);
        }
        else if (zeta == 1)
        {
            float decay = MathF.Exp(-w0 * t);
            float b = v0 + w0 * x0;
            x = decay * (x0 + b * t);
            v = decay * (b - w0 * (x0 + b * t));
        }
        else
        {
            float root = MathF.Sqrt(zeta * zeta - 1);
            float r1 = -w0 * (zeta - root);
            float r2 = -w0 * (zeta + root);
            float c1 = (v0 - r2 * x0) / (r1 - r2);
            float c2 = x0 - c1;
            float e1 = MathF.Exp(r1 * t), e2 = MathF.Exp(r2 * t);
            x = c1 * e1 + c2 * e2;
            v = c1 * r1 * e1 + c2 * r2 * e2;
        }
    }
}
