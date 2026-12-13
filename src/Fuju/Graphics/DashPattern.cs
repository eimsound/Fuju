namespace Fuju.Graphics;

/// <summary>
/// The lengths of the dashes and gaps along a stroke, as SVG's <c>stroke-dasharray</c> and <c>stroke-dashoffset</c>
/// give them. Lengths are in the path's own units, so the dashes scale and turn with the path.
/// </summary>
/// <remarks>
/// <para>
/// The intervals alternate between a dash and a gap, starting with a dash. An odd number of them is repeated once to
/// make it even, so <c>5</c> is <c>5 5</c> and <c>1 2 3</c> is <c>1 2 3 1 2 3</c>. Every subpath of the path starts
/// the pattern again, <see cref="Offset"/> into it. A dash of length zero draws only its caps, so with
/// <see cref="StrokeCap.Round"/> it is a dot.
/// </para>
/// <para>
/// A pattern with a negative or non-finite interval, or whose intervals add up to zero, is
/// <see cref="IsSolid"/>: it draws the stroke whole, as SVG does. Make a pattern once and use it for every frame;
/// drawing with it allocates nothing.
/// </para>
/// </remarks>
public sealed class DashPattern : IEquatable<DashPattern>
{
    private static readonly float[] None = [];

    private readonly float[] _intervals;

    /// <summary>Makes a pattern, copying <paramref name="intervals"/>.</summary>
    /// <param name="intervals">The lengths of dash, gap, dash, gap and so on, in path units.</param>
    /// <param name="offset">How far into the pattern each subpath starts, in path units; negative values start before it.</param>
    public DashPattern(ReadOnlySpan<float> intervals, float offset = 0)
    {
        bool valid = !intervals.IsEmpty;
        float sum = 0;
        foreach (float interval in intervals)
        {
            if (!float.IsFinite(interval) || interval < 0)
                valid = false;
            else
                sum += interval;
        }

        if (!valid || !(sum > 0) || !float.IsFinite(sum))
        {
            _intervals = None;
            Offset = 0;
            Length = 0;
            return;
        }

        int count = intervals.Length;
        int copies = count % 2 == 0 ? 1 : 2;
        _intervals = new float[count * copies];
        for (int i = 0; i < _intervals.Length; i++)
            _intervals[i] = intervals[i % count];
        Length = sum * copies;
        Offset = float.IsFinite(offset) ? offset : 0;
    }

    /// <summary>The lengths of dash, gap, dash, gap and so on, an even number of them; empty when the pattern <see cref="IsSolid"/>.</summary>
    public ReadOnlySpan<float> Intervals => _intervals;

    /// <summary>How far into the pattern each subpath starts, in path units.</summary>
    public float Offset { get; }

    /// <summary>The length of one repeat of the pattern, in path units; zero when it <see cref="IsSolid"/>.</summary>
    public float Length { get; }

    /// <summary>Whether the pattern draws the stroke whole: it had no intervals, an invalid one, or they were all zero.</summary>
    public bool IsSolid => _intervals.Length == 0;

    /// <inheritdoc/>
    public bool Equals(DashPattern? other) =>
        other is not null && (ReferenceEquals(this, other) || Offset.Equals(other.Offset) && _intervals.AsSpan().SequenceEqual(other._intervals));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is DashPattern other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Offset);
        foreach (float interval in _intervals)
            hash.Add(interval);
        return hash.ToHashCode();
    }
}
