namespace Fuju;

/// <summary>
/// Where a line of a node's text, its first or its last, is, as distances down from the node's top edge, in logical
/// pixels: what a container aligns by (<see cref="Align.Baseline"/>, <see cref="Align.LastBaseline"/>) and what an inline object sits on. <see cref="None"/> for a node
/// without text.
/// </summary>
public readonly struct TextLine : IEquatable<TextLine>
{
    /// <summary>Creates a line.</summary>
    /// <param name="Baseline">The baseline's distance from the node's top edge.</param>
    /// <param name="Middle">The distance from the node's top edge to the middle of the line's letters.</param>
    public TextLine(float Baseline, float Middle)
    {
        this.Baseline = Baseline;
        this.Middle = Middle;
    }

    /// <summary>The baseline's distance from the node's top edge; <see cref="float.NaN"/> for <see cref="None"/>.</summary>
    public float Baseline { get; init; }

    /// <summary>
    /// The distance from the node's top edge to the middle of the line's letters: halfway between half the capital
    /// height and half the x-height above the baseline, where a line of mixed-case text looks centred and where an icon
    /// beside it is centred. <see cref="float.NaN"/> for <see cref="None"/>.
    /// </summary>
    public float Middle { get; init; }

    /// <summary>No line: the node holds no text.</summary>
    public static TextLine None => new(float.NaN, float.NaN);

    /// <summary>Whether there is no line.</summary>
    public bool IsNone => float.IsNaN(Baseline);

    /// <summary>The height of the line's letters' middle above its baseline.</summary>
    public float LetterMiddle => Baseline - Middle;

    /// <summary>The same line seen from a box whose top is <paramref name="y"/> above this one's; <see cref="None"/> stays none.</summary>
    /// <param name="y">How far down the node this line belongs to sits in the other box.</param>
    public TextLine Offset(float y) => new(Baseline + y, Middle + y);

    /// <inheritdoc/>
    public bool Equals(TextLine other) => Baseline.Equals(other.Baseline) && Middle.Equals(other.Middle);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextLine other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Baseline, Middle);

    /// <summary>Whether two lines are equal.</summary>
    public static bool operator ==(TextLine left, TextLine right) => left.Equals(right);

    /// <summary>Whether two lines differ.</summary>
    public static bool operator !=(TextLine left, TextLine right) => !left.Equals(right);
}
