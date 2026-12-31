using Fuju.Graphics;

namespace Fuju.Styling;

/// <summary>
/// How a node's border is drawn along its sides: whole, dashed, dotted, or by a <see cref="DashPattern"/> of its own.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Dashed"/> and <see cref="Dotted"/> are CSS's <c>border-style</c> keywords: their dashes are as long as the
/// border's width makes them, stretched a little on each side so that a dash or a dot lies on every corner between two
/// sides and at the end of a side without a neighbour. A pattern is drawn as it is, in logical pixels, as SwiftUI's
/// <c>strokeBorder</c> with a <c>StrokeStyle</c> does: clockwise from the start of the top side, round the corners, and
/// again from the start of each run of sides where some have no width.
/// </para>
/// <para>
/// The dashes are pieces of the border a solid style draws, so they follow its corner radii, a width per side and the
/// narrowing towards a side without a width. The gaps show the node's background, or what is behind the node with
/// <see cref="Style.BackgroundInsideBorder"/>.
/// </para>
/// </remarks>
public sealed class BorderStyle : IEquatable<BorderStyle>
{
    /// <summary>A whole border; the default.</summary>
    public static BorderStyle Solid { get; } = new(BorderDashes.None, null, StrokeCap.Butt);

    /// <summary>Dashes of two or three times the border's width (CSS <c>dashed</c>).</summary>
    public static BorderStyle Dashed { get; } = new(BorderDashes.Dashed, null, StrokeCap.Butt);

    /// <summary>
    /// Dots as wide as the border, their own width apart (CSS <c>dotted</c>): round ones, or square ones where the border is
    /// under three device pixels wide.
    /// </summary>
    public static BorderStyle Dotted { get; } = new(BorderDashes.Dotted, null, StrokeCap.Butt);

    private BorderStyle(BorderDashes dashes, DashPattern? pattern, StrokeCap cap)
    {
        Dashes = dashes;
        Pattern = pattern;
        Cap = cap;
    }

    /// <summary>A border drawn by a pattern. A pattern that <see cref="DashPattern.IsSolid"/> draws it whole.</summary>
    /// <param name="pattern">The lengths of the dashes and gaps, in logical pixels.</param>
    /// <param name="cap">The shape of the ends of each dash; a round or square one reaches half the border's width into the gap.</param>
    public BorderStyle(DashPattern pattern, StrokeCap cap = StrokeCap.Butt)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (pattern.IsSolid)
            return;
        Dashes = BorderDashes.Pattern;
        Pattern = pattern;
        Cap = cap;
    }

    /// <summary>The pattern of a border made with one, or <see langword="null"/>.</summary>
    public DashPattern? Pattern { get; }

    /// <summary>The shape of the ends of a pattern's dashes.</summary>
    public StrokeCap Cap { get; }

    /// <summary>Whether the border is drawn whole.</summary>
    public bool IsSolid => Dashes == BorderDashes.None;

    internal BorderDashes Dashes { get; }

    /// <inheritdoc/>
    public bool Equals(BorderStyle? other) =>
        other is not null && Dashes == other.Dashes && Cap == other.Cap && Equals(Pattern, other.Pattern);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BorderStyle other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Dashes, (int)Cap, Pattern);
}

/// <summary>What cuts a border into dashes.</summary>
internal enum BorderDashes : byte
{
    None,
    Dashed,
    Dotted,
    Pattern,
}
