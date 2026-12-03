namespace Fuju;

/// <summary>
/// The device pixel grid of a window in logical pixels: the multiples of <c>1 / </c><see cref="Scale"/>. Layout results
/// lie on it: every node's size and its position relative to its parent are whole numbers of device pixels.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Node.Measure"/> and <see cref="Node.SetPosition"/> round to it, so a container (<see cref="Layout"/>) or a
/// node that measures itself (<see cref="Node.MeasureContent"/>) produces results on the grid without rounding anything
/// itself: constraints and fixed sizes are rounded to the nearest grid value, content sizes up, positions to the nearest.
/// What a container needs the grid for is keeping things that share an edge together: dividing space between children so
/// that the parts still add up to the whole (<see cref="Share"/>), and spacing that is itself on the grid.
/// </para>
/// <para>
/// Grid values are inexact in floating point at a fractional scale (<c>27 / 1.25</c> is not 21.6 exactly), so every
/// rounding here allows for the error of a few operations on a value that is already on the grid: it stays where it is,
/// and a value exactly halfway between two grid values goes to the larger.
/// </para>
/// </remarks>
public readonly struct PixelGrid : IEquatable<PixelGrid>
{
    private readonly float _scale;

    /// <summary>Creates the grid of a scale.</summary>
    /// <param name="scale">Device pixels per logical pixel; anything not positive and finite counts as 1.</param>
    public PixelGrid(float scale)
    {
        _scale = scale > 0 && float.IsFinite(scale) ? scale : 1;
    }

    /// <summary>Device pixels per logical pixel.</summary>
    public float Scale => _scale > 0 ? _scale : 1;

    /// <summary>The nearest grid value; halfway goes to the larger. Infinities and <see cref="float.NaN"/> are kept.</summary>
    public float Round(float value)
    {
        if (!float.IsFinite(value))
            return value;
        float s = Scale;
        float units = value * s;
        return MathF.Floor(units + 0.5f + Tolerance(units)) / s;
    }

    /// <summary>The smallest grid value not less than <paramref name="value"/> (allowing for float error).</summary>
    public float RoundUp(float value)
    {
        if (!float.IsFinite(value))
            return value;
        float s = Scale;
        float units = value * s;
        return MathF.Ceiling(units - Tolerance(units)) / s;
    }

    /// <summary>The largest grid value not greater than <paramref name="value"/> (allowing for float error).</summary>
    public float RoundDown(float value)
    {
        if (!float.IsFinite(value))
            return value;
        float s = Scale;
        float units = value * s;
        return MathF.Floor(units + Tolerance(units)) / s;
    }

    /// <summary>The nearest point on the grid, each coordinate rounded as <see cref="Round(float)"/> does.</summary>
    public Point Round(Point point) => new(Round(point.X), Round(point.Y));

    /// <summary>The smallest size on the grid that holds <paramref name="size"/>.</summary>
    public Size RoundUp(Size size) => new(RoundUp(size.Width), RoundUp(size.Height));

    /// <summary>Each edge rounded to the nearest grid value.</summary>
    public Edges Round(in Edges edges) =>
        new(Round(edges.Left), Round(edges.Top), Round(edges.Right), Round(edges.Bottom));

    /// <summary>Each bound rounded to the nearest grid value, which keeps tight constraints tight and unbounded ones unbounded.</summary>
    public Constraints Round(in Constraints constraints) =>
        new(Round(constraints.MinWidth), Round(constraints.MaxWidth), Round(constraints.MinHeight), Round(constraints.MaxHeight));

    /// <summary>Whether a value is on the grid, allowing for float error.</summary>
    public bool Contains(float value)
    {
        if (!float.IsFinite(value))
            return false;
        float units = value * Scale;
        return MathF.Abs(units - MathF.Round(units)) <= Tolerance(units);
    }

    /// <summary>
    /// Divides <paramref name="space"/> (rounded to the grid) into parts on the grid in proportion to the weights, so that
    /// the parts add up to it exactly: each part ends where the running total of the exact parts, rounded, ends.
    /// </summary>
    /// <param name="space">The space to divide; finite and not negative.</param>
    /// <param name="weights">Each part's weight; not negative, at least one positive.</param>
    /// <param name="parts">Receives each part, as long as <paramref name="weights"/>.</param>
    public void Share(float space, ReadOnlySpan<float> weights, Span<float> parts)
    {
        double total = 0;
        for (int i = 0; i < weights.Length; i++)
            total += Math.Max(0, weights[i]);
        double units = MathF.Round(Round(space) * Scale);
        double running = 0;
        double edge = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            running += Math.Max(0, weights[i]);
            double next = total > 0 ? Math.Floor((units * running / total) + 0.5) : 0;
            if (i == weights.Length - 1 && total > 0)
                next = units;
            parts[i] = (float)((next - edge) / Scale);
            edge = next;
        }
    }

    /// <summary>
    /// Rounds exact parts that add up to a grid value to parts on the grid that add up to the same value: each part ends
    /// where the running total of the exact parts, rounded, ends. Parts on the grid already stay as they are.
    /// </summary>
    internal void SnapParts(Span<float> parts)
    {
        float s = Scale;
        double running = 0;
        double edge = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            running += parts[i];
            double units = running * s;
            double next = Math.Floor(units + 0.5 + Tolerance((float)units));
            parts[i] = (float)((next - edge) / s);
            edge = next;
        }
    }

    /// <summary>How far, in logical pixels, a value may be from a grid value and still count as on it (see <see cref="Tolerance"/>).</summary>
    internal float Slack(float value) => float.IsFinite(value) ? Tolerance(value * Scale) / Scale : 0;

    /// <summary>
    /// How far, in device pixels, a value may be from a grid value and still count as on it: more than the error of a few
    /// float operations on numbers of that size, far less than anything that shows.
    /// </summary>
    internal static float Tolerance(float units) => (1f / 1024) + (MathF.Abs(units) * (1f / (1 << 20)));

    /// <inheritdoc/>
    public bool Equals(PixelGrid other) => Scale.Equals(other.Scale);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PixelGrid other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Scale.GetHashCode();

    /// <summary>Whether two grids are equal.</summary>
    public static bool operator ==(PixelGrid left, PixelGrid right) => left.Equals(right);

    /// <summary>Whether two grids differ.</summary>
    public static bool operator !=(PixelGrid left, PixelGrid right) => !left.Equals(right);
}
