using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fuju;

/// <summary>
/// The direction content flows in horizontally. Layout is written in terms of a <i>start</i> and an
/// <i>end</i> edge; the direction decides which physical edge each one is.
/// </summary>
/// <remarks>
/// A node's direction is inherited from its parent unless the node sets one with
/// <c>.Direction(...)</c>; the root inherits its window's (<see cref="WindowHost.Direction"/>).
/// Vertical layout is the same in both directions.
/// </remarks>
public enum LayoutDirection : byte
{
    /// <summary>Use the parent's direction (for a root, the window's).</summary>
    Inherit,

    /// <summary>Start is the left edge, end is the right edge.</summary>
    LeftToRight,

    /// <summary>Start is the right edge, end is the left edge: the layout is mirrored.</summary>
    RightToLeft,
}

/// <summary>
/// Four per-side amounts in direction-relative terms: start, top, end and bottom. Used for padding and
/// border widths, which are resolved to physical <see cref="Edges"/> from the node's
/// <see cref="LayoutDirection"/> when it is laid out and painted.
/// </summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("start {Start}, top {Top}, end {End}, bottom {Bottom}")]
public readonly struct Insets : IEquatable<Insets>
{
    /// <summary>Creates insets with an amount per side.</summary>
    /// <param name="Start">The amount at the start edge (left in left-to-right layout).</param>
    /// <param name="Top">The amount at the top.</param>
    /// <param name="End">The amount at the end edge (right in left-to-right layout).</param>
    /// <param name="Bottom">The amount at the bottom.</param>
    public Insets(float Start, float Top, float End, float Bottom)
    {
        this.Start = Start;
        this.Top = Top;
        this.End = End;
        this.Bottom = Bottom;
    }

    /// <summary>Creates insets with the same amount on every side.</summary>
    public Insets(float all)
        : this(all, all, all, all)
    {
    }

    /// <summary>Creates insets from a horizontal amount (start and end) and a vertical amount (top and bottom).</summary>
    public Insets(float horizontal, float vertical)
        : this(horizontal, vertical, horizontal, vertical)
    {
    }

    /// <summary>The amount at the start edge (left in left-to-right layout, right in right-to-left layout).</summary>
    public float Start { get; init; }

    /// <summary>The amount at the top.</summary>
    public float Top { get; init; }

    /// <summary>The amount at the end edge (right in left-to-right layout, left in right-to-left layout).</summary>
    public float End { get; init; }

    /// <summary>The amount at the bottom.</summary>
    public float Bottom { get; init; }

    /// <summary>The sum of the start and end amounts.</summary>
    public float Horizontal => Start + End;

    /// <summary>The sum of the top and bottom amounts.</summary>
    public float Vertical => Top + Bottom;

    /// <summary>The physical edges these insets stand for in a direction.</summary>
    /// <param name="direction">The direction; <see cref="LayoutDirection.Inherit"/> counts as left to right.</param>
    public Edges Resolve(LayoutDirection direction) => Resolve(direction == LayoutDirection.RightToLeft);

    internal Edges Resolve(bool rightToLeft) =>
        rightToLeft ? new Edges(End, Top, Start, Bottom) : new Edges(Start, Top, End, Bottom);

    /// <inheritdoc/>
    public bool Equals(Insets other) =>
        Start.Equals(other.Start) && Top.Equals(other.Top) && End.Equals(other.End) && Bottom.Equals(other.Bottom);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Insets other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Start, Top, End, Bottom);

    /// <summary>Whether two sets of insets are equal.</summary>
    public static bool operator ==(Insets left, Insets right) => left.Equals(right);

    /// <summary>Whether two sets of insets differ.</summary>
    public static bool operator !=(Insets left, Insets right) => !left.Equals(right);
}
