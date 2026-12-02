using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fuju;

/// <summary>
/// Four per-corner radii in direction-relative terms: top-start, top-end, bottom-end and bottom-start, clockwise in
/// left-to-right layout. They are to <see cref="CornerRadii"/> what <see cref="Insets"/> are to <see cref="Edges"/>:
/// a node resolves them to physical corners when it paints, from its <see cref="LayoutDirection"/>, so a shape rounded
/// on its start side (the first segment of a split button, the first tab) is rounded on the right in right-to-left
/// layout.
/// </summary>
/// <remarks>
/// <para>
/// Set them with <c>.CornerRadius(RelativeCornerRadii.Start(4))</c> on a node or a <see cref="Styling.Style"/>.
/// Everything drawn from a node's corner radii follows them: the background and border, the clip of its content, the
/// layer of a backdrop blur, its elevation shadow and its focus visual. A change of direction repaints the node with
/// the mirrored corners at once; a transition of the radii (<c>StyleProperties.CornerRadii</c>) runs in start and end
/// terms, so a direction change during one mirrors it rather than restarting it.
/// </para>
/// <para>
/// <see cref="CornerRadii"/> stay physical: use them for shapes that do not mirror. <c>.Translate(...)</c> is physical
/// too: a positive x moves right in either direction.
/// </para>
/// <para>A plain struct rather than a record struct; see the note in Geometry.cs.</para>
/// </remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("top-start {TopStart}, top-end {TopEnd}, bottom-end {BottomEnd}, bottom-start {BottomStart}")]
public readonly struct RelativeCornerRadii : IEquatable<RelativeCornerRadii>
{
    /// <summary>Creates radii with a value per corner.</summary>
    /// <param name="TopStart">The radius of the top corner on the start side (top-left in left-to-right layout).</param>
    /// <param name="TopEnd">The radius of the top corner on the end side (top-right in left-to-right layout).</param>
    /// <param name="BottomEnd">The radius of the bottom corner on the end side (bottom-right in left-to-right layout).</param>
    /// <param name="BottomStart">The radius of the bottom corner on the start side (bottom-left in left-to-right layout).</param>
    public RelativeCornerRadii(float TopStart, float TopEnd, float BottomEnd, float BottomStart)
    {
        this.TopStart = TopStart;
        this.TopEnd = TopEnd;
        this.BottomEnd = BottomEnd;
        this.BottomStart = BottomStart;
    }

    /// <summary>Creates radii with the same value on every corner.</summary>
    public RelativeCornerRadii(float all)
        : this(all, all, all, all)
    {
    }

    /// <summary>The radius of the top corner on the start side (top-left in left-to-right layout, top-right in right-to-left layout).</summary>
    public float TopStart { get; init; }

    /// <summary>The radius of the top corner on the end side (top-right in left-to-right layout, top-left in right-to-left layout).</summary>
    public float TopEnd { get; init; }

    /// <summary>The radius of the bottom corner on the end side (bottom-right in left-to-right layout).</summary>
    public float BottomEnd { get; init; }

    /// <summary>The radius of the bottom corner on the start side (bottom-left in left-to-right layout).</summary>
    public float BottomStart { get; init; }

    /// <summary>Both start corners rounded, the end corners square: the first part of a segmented shape.</summary>
    public static RelativeCornerRadii Start(float radius) => new(radius, 0, 0, radius);

    /// <summary>Both end corners rounded, the start corners square: the last part of a segmented shape.</summary>
    public static RelativeCornerRadii End(float radius) => new(0, radius, radius, 0);

    /// <summary>The physical corners these radii stand for in a direction.</summary>
    /// <param name="direction">The direction; <see cref="LayoutDirection.Inherit"/> counts as left to right.</param>
    public CornerRadii Resolve(LayoutDirection direction) => Resolve(direction == LayoutDirection.RightToLeft);

    internal CornerRadii Resolve(bool rightToLeft) =>
        rightToLeft ? new CornerRadii(TopEnd, TopStart, BottomStart, BottomEnd) : new CornerRadii(TopStart, TopEnd, BottomEnd, BottomStart);

    /// <summary>Returns these radii with every value multiplied by a factor.</summary>
    public RelativeCornerRadii Scale(float factor) =>
        new(TopStart * factor, TopEnd * factor, BottomEnd * factor, BottomStart * factor);

    /// <inheritdoc/>
    public bool Equals(RelativeCornerRadii other) =>
        TopStart.Equals(other.TopStart) && TopEnd.Equals(other.TopEnd) &&
        BottomEnd.Equals(other.BottomEnd) && BottomStart.Equals(other.BottomStart);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is RelativeCornerRadii other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(TopStart, TopEnd, BottomEnd, BottomStart);

    /// <summary>Whether two sets of radii are equal.</summary>
    public static bool operator ==(RelativeCornerRadii left, RelativeCornerRadii right) => left.Equals(right);

    /// <summary>Whether two sets of radii differ.</summary>
    public static bool operator !=(RelativeCornerRadii left, RelativeCornerRadii right) => !left.Equals(right);
}
