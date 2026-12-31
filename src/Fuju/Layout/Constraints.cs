using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fuju;

/// <summary>
/// The sizes a parent allows a child to take: a minimum and a maximum on each axis, in logical pixels.
/// A maximum may be <see cref="float.PositiveInfinity"/>, meaning the axis is unbounded.
/// </summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("W {MinWidth}..{MaxWidth}, H {MinHeight}..{MaxHeight}")]
public readonly struct Constraints : IEquatable<Constraints>
{
    /// <summary>Creates constraints.</summary>
    /// <param name="MinWidth">The smallest allowed width.</param>
    /// <param name="MaxWidth">The largest allowed width; infinite for an unbounded width.</param>
    /// <param name="MinHeight">The smallest allowed height.</param>
    /// <param name="MaxHeight">The largest allowed height; infinite for an unbounded height.</param>
    public Constraints(float MinWidth, float MaxWidth, float MinHeight, float MaxHeight)
    {
        this.MinWidth = MinWidth;
        this.MaxWidth = MaxWidth;
        this.MinHeight = MinHeight;
        this.MaxHeight = MaxHeight;
    }

    /// <summary>The smallest allowed width.</summary>
    public float MinWidth { get; init; }

    /// <summary>The largest allowed width; infinite for an unbounded width.</summary>
    public float MaxWidth { get; init; }

    /// <summary>The smallest allowed height.</summary>
    public float MinHeight { get; init; }

    /// <summary>The largest allowed height; infinite for an unbounded height.</summary>
    public float MaxHeight { get; init; }

    /// <inheritdoc/>
    public bool Equals(Constraints other) =>
        MinWidth.Equals(other.MinWidth) && MaxWidth.Equals(other.MaxWidth) &&
        MinHeight.Equals(other.MinHeight) && MaxHeight.Equals(other.MaxHeight);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Constraints other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(MinWidth, MaxWidth, MinHeight, MaxHeight);

    /// <summary>Whether two constraints are equal.</summary>
    public static bool operator ==(Constraints left, Constraints right) => left.Equals(right);

    /// <summary>Whether two constraints differ.</summary>
    public static bool operator !=(Constraints left, Constraints right) => !left.Equals(right);

    /// <summary>No limit in either direction.</summary>
    public static Constraints Unbounded => new(0, float.PositiveInfinity, 0, float.PositiveInfinity);

    /// <summary>Exactly one size.</summary>
    public static Constraints Tight(Size size) => new(size.Width, size.Width, size.Height, size.Height);

    /// <summary>Any size from zero up to a maximum.</summary>
    public static Constraints Loose(Size max) => new(0, max.Width, 0, max.Height);

    /// <summary>Whether only one size satisfies the constraints.</summary>
    public bool IsTight => MinWidth == MaxWidth && MinHeight == MaxHeight;

    /// <summary>Whether the width has a finite maximum.</summary>
    public bool HasBoundedWidth => float.IsFinite(MaxWidth);

    /// <summary>Whether the height has a finite maximum.</summary>
    public bool HasBoundedHeight => float.IsFinite(MaxHeight);

    /// <summary>The largest allowed size; infinite on unbounded axes.</summary>
    public Size Max => new(MaxWidth, MaxHeight);

    /// <summary>The smallest allowed size.</summary>
    public Size Min => new(MinWidth, MinHeight);

    /// <summary>The size nearest to a wanted size that satisfies the constraints.</summary>
    public Size Constrain(Size size) => new(
        Clamp(size.Width, MinWidth, MaxWidth),
        Clamp(size.Height, MinHeight, MaxHeight));

    /// <summary>The same constraints with zero minimums.</summary>
    public Constraints Loosen() => new(0, MaxWidth, 0, MaxHeight);

    /// <summary>
    /// The constraints left for content inside the given edges. Neither minimum nor maximum goes below zero.
    /// </summary>
    public Constraints Deflate(in Edges edges)
    {
        float h = edges.Horizontal;
        float v = edges.Vertical;
        return new Constraints(
            MathF.Max(0, MinWidth - h),
            MathF.Max(0, MaxWidth - h),
            MathF.Max(0, MinHeight - v),
            MathF.Max(0, MaxHeight - v));
    }

    /// <summary>Fixes the width to a value, clamped into the current range.</summary>
    public Constraints WithWidth(float width)
    {
        float w = Clamp(width, MinWidth, MaxWidth);
        return this with { MinWidth = w, MaxWidth = w };
    }

    /// <summary>Fixes the height to a value, clamped into the current range.</summary>
    public Constraints WithHeight(float height)
    {
        float h = Clamp(height, MinHeight, MaxHeight);
        return this with { MinHeight = h, MaxHeight = h };
    }

    // Unlike Math.Clamp this never throws; if the range is inverted the maximum wins.
    private static float Clamp(float value, float min, float max) => MathF.Min(MathF.Max(value, min), max);
}

/// <summary>
/// How children are placed across a container's axis, on both axes of a <see cref="StackLayout"/> or
/// within a grid cell. Horizontally, start and end follow the layout direction.
/// </summary>
public enum Align : byte
{
    /// <summary>At the start: the top, or horizontally the start edge (left, or right in mirrored layout).</summary>
    Start,

    /// <summary>Centred.</summary>
    Center,

    /// <summary>At the end: the bottom, or horizontally the end edge (right, or left in mirrored layout).</summary>
    End,

    /// <summary>
    /// Stretched to fill the available space, where it is bounded and known before the child is
    /// measured (each container says when that is).
    /// </summary>
    Stretch,

    /// <summary>
    /// By the first line of text (<see cref="Node.FirstLine"/>), across a row, a line of a horizontal wrap and a row of
    /// a grid: the baselines of the children that show text on one line, and a child without text (an icon, a box)
    /// centred on the middle of that line's letters. The group these children form (<see cref="BaselineGroup"/>) is
    /// centred, as a whole, in a row, line or grid row taller than it. Where a container does not align by baselines
    /// (a column, a stack, horizontally in a grid) it is <see cref="Start"/>.
    /// </summary>
    Baseline,

    /// <summary>
    /// As <see cref="Baseline"/>, but by the child's last line of text (<see cref="Node.LastLine"/>): a button, a total or
    /// a unit beside the end of a text of several lines. It joins the same group, so a child aligned by its last line and
    /// one aligned by its first can share a baseline. Where a container does not align by baselines it is
    /// <see cref="End"/>, as in CSS.
    /// </summary>
    LastBaseline,
}

/// <summary>How a container distributes the space its children leave free along its axis.</summary>
public enum Justify : byte
{
    /// <summary>Children are packed at the start (horizontally the start edge).</summary>
    Start,

    /// <summary>Children are packed in the middle.</summary>
    Center,

    /// <summary>Children are packed at the end (horizontally the end edge).</summary>
    End,

    /// <summary>The free space is divided equally between adjacent children.</summary>
    SpaceBetween,
}
