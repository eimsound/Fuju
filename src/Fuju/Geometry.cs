using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Fuju;

// The value types of the core are plain readonly structs rather than record structs: a record struct's
// generated ToString and PrintMembers are kept in a Native AOT binary for every boxed instance whether or
// not anything calls them. Equality is written by hand and compares floats with float.Equals, as record
// structs did, so NaN equals NaN. Constructor parameters keep the property names, as positional records
// had them, so that named arguments and 'with' expressions keep working.

/// <summary>A point in two-dimensional space.</summary>
/// <remarks>
/// Layout works in logical pixels; the scene works in device pixels. The type is the same for both;
/// which unit applies is stated wherever a value crosses that boundary.
/// </remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("({X}, {Y})")]
public readonly struct Point : IEquatable<Point>
{
    /// <summary>Creates a point.</summary>
    /// <param name="X">The horizontal coordinate.</param>
    /// <param name="Y">The vertical coordinate, increasing downwards.</param>
    public Point(float X, float Y)
    {
        this.X = X;
        this.Y = Y;
    }

    /// <summary>The origin.</summary>
    public static Point Zero => default;

    /// <summary>The horizontal coordinate.</summary>
    public float X { get; init; }

    /// <summary>The vertical coordinate, increasing downwards.</summary>
    public float Y { get; init; }

    /// <summary>Returns this point moved by the given offsets.</summary>
    public Point Offset(float dx, float dy) => new(X + dx, Y + dy);

    /// <inheritdoc/>
    public bool Equals(Point other) => X.Equals(other.X) && Y.Equals(other.Y);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Point other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(X, Y);

    /// <summary>Whether two points are equal.</summary>
    public static bool operator ==(Point left, Point right) => left.Equals(right);

    /// <summary>Whether two points differ.</summary>
    public static bool operator !=(Point left, Point right) => !left.Equals(right);
}

/// <summary>A width and a height.</summary>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("{Width} x {Height}")]
public readonly struct Size : IEquatable<Size>
{
    /// <summary>Creates a size.</summary>
    /// <param name="Width">The width.</param>
    /// <param name="Height">The height.</param>
    public Size(float Width, float Height)
    {
        this.Width = Width;
        this.Height = Height;
    }

    /// <summary>The empty size.</summary>
    public static Size Zero => default;

    /// <summary>The width.</summary>
    public float Width { get; init; }

    /// <summary>The height.</summary>
    public float Height { get; init; }

    /// <inheritdoc/>
    public bool Equals(Size other) => Width.Equals(other.Width) && Height.Equals(other.Height);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Size other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Width, Height);

    /// <summary>Whether two sizes are equal.</summary>
    public static bool operator ==(Size left, Size right) => left.Equals(right);

    /// <summary>Whether two sizes differ.</summary>
    public static bool operator !=(Size left, Size right) => !left.Equals(right);
}

/// <summary>A size in whole device pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("{Width} x {Height} px")]
public readonly struct PixelSize : IEquatable<PixelSize>
{
    /// <summary>Creates a size in device pixels.</summary>
    /// <param name="Width">The width, in device pixels.</param>
    /// <param name="Height">The height, in device pixels.</param>
    public PixelSize(int Width, int Height)
    {
        this.Width = Width;
        this.Height = Height;
    }

    /// <summary>The width, in device pixels.</summary>
    public int Width { get; init; }

    /// <summary>The height, in device pixels.</summary>
    public int Height { get; init; }

    /// <inheritdoc/>
    public bool Equals(PixelSize other) => Width == other.Width && Height == other.Height;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PixelSize other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Width, Height);

    /// <summary>Whether two sizes are equal.</summary>
    public static bool operator ==(PixelSize left, PixelSize right) => left.Equals(right);

    /// <summary>Whether two sizes differ.</summary>
    public static bool operator !=(PixelSize left, PixelSize right) => !left.Equals(right);
}

/// <summary>A rectangle of whole device pixels, given by its top-left corner and its size.</summary>
/// <remarks>Used for the regions of a surface a frame changes (see <see cref="Graphics.IRenderer.Render(Graphics.Scene, Color, Graphics.FrameDamage)"/>).</remarks>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("({X}, {Y}) {Width} x {Height} px")]
public readonly struct PixelRect : IEquatable<PixelRect>
{
    /// <summary>Creates a rectangle of device pixels.</summary>
    /// <param name="X">The left edge, in device pixels.</param>
    /// <param name="Y">The top edge, in device pixels.</param>
    /// <param name="Width">The width, in device pixels.</param>
    /// <param name="Height">The height, in device pixels.</param>
    public PixelRect(int X, int Y, int Width, int Height)
    {
        this.X = X;
        this.Y = Y;
        this.Width = Width;
        this.Height = Height;
    }

    /// <summary>The left edge, in device pixels.</summary>
    public int X { get; init; }

    /// <summary>The top edge, in device pixels.</summary>
    public int Y { get; init; }

    /// <summary>The width, in device pixels.</summary>
    public int Width { get; init; }

    /// <summary>The height, in device pixels.</summary>
    public int Height { get; init; }

    /// <summary>The right edge (exclusive).</summary>
    public int Right => X + Width;

    /// <summary>The bottom edge (exclusive).</summary>
    public int Bottom => Y + Height;

    /// <summary>Whether the rectangle covers no pixel.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>The pixels both rectangles cover; empty if they share none.</summary>
    /// <param name="other">The other rectangle.</param>
    public PixelRect Intersect(PixelRect other)
    {
        int left = Math.Max(X, other.X), top = Math.Max(Y, other.Y);
        int right = Math.Min(Right, other.Right), bottom = Math.Min(Bottom, other.Bottom);
        return right > left && bottom > top ? new PixelRect(left, top, right - left, bottom - top) : default;
    }

    /// <summary>Whether the rectangles share a pixel.</summary>
    /// <param name="other">The other rectangle.</param>
    public bool Intersects(PixelRect other) =>
        !IsEmpty && !other.IsEmpty && X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>The smallest rectangle covering both; an empty one adds nothing.</summary>
    /// <param name="other">The other rectangle.</param>
    public PixelRect Union(PixelRect other)
    {
        if (other.IsEmpty)
            return this;
        if (IsEmpty)
            return other;
        int left = Math.Min(X, other.X), top = Math.Min(Y, other.Y);
        return new PixelRect(left, top, Math.Max(Right, other.Right) - left, Math.Max(Bottom, other.Bottom) - top);
    }

    /// <summary>Whether every pixel of <paramref name="other"/> is in this rectangle; an empty one is in every rectangle.</summary>
    /// <param name="other">The other rectangle.</param>
    public bool Contains(PixelRect other) =>
        other.IsEmpty || (other.X >= X && other.Y >= Y && other.Right <= Right && other.Bottom <= Bottom);

    /// <inheritdoc/>
    public bool Equals(PixelRect other) => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PixelRect other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

    /// <summary>Whether two rectangles are equal.</summary>
    public static bool operator ==(PixelRect left, PixelRect right) => left.Equals(right);

    /// <summary>Whether two rectangles differ.</summary>
    public static bool operator !=(PixelRect left, PixelRect right) => !left.Equals(right);
}

/// <summary>An axis-aligned rectangle given by its top-left corner and its size.</summary>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("({X}, {Y}) {Width} x {Height}")]
public readonly struct Rect : IEquatable<Rect>
{
    /// <summary>Creates a rectangle.</summary>
    /// <param name="X">The x coordinate of the left edge.</param>
    /// <param name="Y">The y coordinate of the top edge.</param>
    /// <param name="Width">The width.</param>
    /// <param name="Height">The height.</param>
    public Rect(float X, float Y, float Width, float Height)
    {
        this.X = X;
        this.Y = Y;
        this.Width = Width;
        this.Height = Height;
    }

    /// <summary>Creates a rectangle from an origin and a size.</summary>
    public Rect(Point origin, Size size)
        : this(origin.X, origin.Y, size.Width, size.Height)
    {
    }

    /// <summary>The x coordinate of the left edge.</summary>
    public float X { get; init; }

    /// <summary>The y coordinate of the top edge.</summary>
    public float Y { get; init; }

    /// <summary>The width.</summary>
    public float Width { get; init; }

    /// <summary>The height.</summary>
    public float Height { get; init; }

    /// <summary>The x coordinate of the left edge.</summary>
    public float Left => X;

    /// <summary>The y coordinate of the top edge.</summary>
    public float Top => Y;

    /// <summary>The x coordinate of the right edge.</summary>
    public float Right => X + Width;

    /// <summary>The y coordinate of the bottom edge.</summary>
    public float Bottom => Y + Height;

    /// <summary>The top-left corner.</summary>
    public Point Origin => new(X, Y);

    /// <summary>The size.</summary>
    public Size Size => new(Width, Height);

    /// <summary>Whether the rectangle covers no area.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Whether the point lies inside the rectangle. The right and bottom edges are exclusive.</summary>
    public bool Contains(Point point) =>
        point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    /// <summary>Whether the two rectangles share any area.</summary>
    public bool Intersects(in Rect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>The area shared with another rectangle, or an empty rectangle if there is none.</summary>
    public Rect Intersect(in Rect other)
    {
        float left = MathF.Max(X, other.X);
        float top = MathF.Max(Y, other.Y);
        float right = MathF.Min(Right, other.Right);
        float bottom = MathF.Min(Bottom, other.Bottom);
        return right > left && bottom > top ? new Rect(left, top, right - left, bottom - top) : default;
    }

    /// <summary>Returns this rectangle moved by the given offsets.</summary>
    public Rect Offset(float dx, float dy) => new(X + dx, Y + dy, Width, Height);

    /// <summary>Returns this rectangle shrunk by the given edges. The size never goes below zero.</summary>
    public Rect Deflate(in Edges edges) => new(
        X + edges.Left,
        Y + edges.Top,
        MathF.Max(0, Width - edges.Horizontal),
        MathF.Max(0, Height - edges.Vertical));

    /// <summary>Returns this rectangle with every coordinate multiplied by a factor.</summary>
    public Rect Scale(float factor) => new(X * factor, Y * factor, Width * factor, Height * factor);

    /// <inheritdoc/>
    public bool Equals(Rect other) =>
        X.Equals(other.X) && Y.Equals(other.Y) && Width.Equals(other.Width) && Height.Equals(other.Height);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Rect other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);

    /// <summary>Whether two rectangles are equal.</summary>
    public static bool operator ==(Rect left, Rect right) => left.Equals(right);

    /// <summary>Whether two rectangles differ.</summary>
    public static bool operator !=(Rect left, Rect right) => !left.Equals(right);
}

/// <summary>
/// Four per-side amounts in physical terms, left and right: what direction-relative <see cref="Insets"/> (padding,
/// border widths) resolve to in a layout direction.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("{Left}, {Top}, {Right}, {Bottom}")]
public readonly struct Edges : IEquatable<Edges>
{
    /// <summary>Creates edges with an amount per side.</summary>
    /// <param name="Left">The amount on the left.</param>
    /// <param name="Top">The amount at the top.</param>
    /// <param name="Right">The amount on the right.</param>
    /// <param name="Bottom">The amount at the bottom.</param>
    public Edges(float Left, float Top, float Right, float Bottom)
    {
        this.Left = Left;
        this.Top = Top;
        this.Right = Right;
        this.Bottom = Bottom;
    }

    /// <summary>Creates edges with the same amount on every side.</summary>
    public Edges(float all)
        : this(all, all, all, all)
    {
    }

    /// <summary>Creates edges from a horizontal and a vertical amount.</summary>
    public Edges(float horizontal, float vertical)
        : this(horizontal, vertical, horizontal, vertical)
    {
    }

    /// <summary>The amount on the left.</summary>
    public float Left { get; init; }

    /// <summary>The amount at the top.</summary>
    public float Top { get; init; }

    /// <summary>The amount on the right.</summary>
    public float Right { get; init; }

    /// <summary>The amount at the bottom.</summary>
    public float Bottom { get; init; }

    /// <summary>The sum of the left and right amounts.</summary>
    public float Horizontal => Left + Right;

    /// <summary>The sum of the top and bottom amounts.</summary>
    public float Vertical => Top + Bottom;

    /// <summary>Returns these edges with every amount multiplied by a factor.</summary>
    public Edges Scale(float factor) => new(Left * factor, Top * factor, Right * factor, Bottom * factor);

    /// <inheritdoc/>
    public bool Equals(Edges other) =>
        Left.Equals(other.Left) && Top.Equals(other.Top) && Right.Equals(other.Right) && Bottom.Equals(other.Bottom);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Edges other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);

    /// <summary>Whether two sets of edges are equal.</summary>
    public static bool operator ==(Edges left, Edges right) => left.Equals(right);

    /// <summary>Whether two sets of edges differ.</summary>
    public static bool operator !=(Edges left, Edges right) => !left.Equals(right);
}

/// <summary>
/// Four per-corner radii, in clockwise order starting at the top-left corner. They are physical and stay where they
/// are in right-to-left layout; <see cref="RelativeCornerRadii"/> are the start/end form, which mirrors.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
[DebuggerDisplay("{TopLeft}, {TopRight}, {BottomRight}, {BottomLeft}")]
public readonly struct CornerRadii : IEquatable<CornerRadii>
{
    /// <summary>Creates radii with a value per corner.</summary>
    /// <param name="TopLeft">The radius of the top-left corner.</param>
    /// <param name="TopRight">The radius of the top-right corner.</param>
    /// <param name="BottomRight">The radius of the bottom-right corner.</param>
    /// <param name="BottomLeft">The radius of the bottom-left corner.</param>
    public CornerRadii(float TopLeft, float TopRight, float BottomRight, float BottomLeft)
    {
        this.TopLeft = TopLeft;
        this.TopRight = TopRight;
        this.BottomRight = BottomRight;
        this.BottomLeft = BottomLeft;
    }

    /// <summary>Creates radii with the same value on every corner.</summary>
    public CornerRadii(float all)
        : this(all, all, all, all)
    {
    }

    /// <summary>The radius of the top-left corner.</summary>
    public float TopLeft { get; init; }

    /// <summary>The radius of the top-right corner.</summary>
    public float TopRight { get; init; }

    /// <summary>The radius of the bottom-right corner.</summary>
    public float BottomRight { get; init; }

    /// <summary>The radius of the bottom-left corner.</summary>
    public float BottomLeft { get; init; }

    /// <summary>Returns these radii with every value multiplied by a factor.</summary>
    public CornerRadii Scale(float factor) =>
        new(TopLeft * factor, TopRight * factor, BottomRight * factor, BottomLeft * factor);

    /// <summary>Clamps radii proportionally to <paramref name="width"/> and <paramref name="height"/> using CSS corner clamping.</summary>
    internal CornerRadii Clamp(float width, float height)
    {
        if (width <= 0 || height <= 0 || (TopLeft <= 0 && TopRight <= 0 && BottomRight <= 0 && BottomLeft <= 0))
            return default;
        float top = MathF.Max(0, TopLeft) + MathF.Max(0, TopRight);
        float bottom = MathF.Max(0, BottomLeft) + MathF.Max(0, BottomRight);
        float left = MathF.Max(0, TopLeft) + MathF.Max(0, BottomLeft);
        float right = MathF.Max(0, TopRight) + MathF.Max(0, BottomRight);
        float f = 1f;
        if (top > 0) f = MathF.Min(f, width / top);
        if (bottom > 0) f = MathF.Min(f, width / bottom);
        if (left > 0) f = MathF.Min(f, height / left);
        if (right > 0) f = MathF.Min(f, height / right);
        if (f >= 1f)
            return TopLeft >= 0 && TopRight >= 0 && BottomRight >= 0 && BottomLeft >= 0
                ? this
                : new CornerRadii(MathF.Max(0, TopLeft), MathF.Max(0, TopRight), MathF.Max(0, BottomRight), MathF.Max(0, BottomLeft));
        return new CornerRadii(
            MathF.Max(0, TopLeft) * f,
            MathF.Max(0, TopRight) * f,
            MathF.Max(0, BottomRight) * f,
            MathF.Max(0, BottomLeft) * f);
    }

    /// <inheritdoc/>
    public bool Equals(CornerRadii other) =>
        TopLeft.Equals(other.TopLeft) && TopRight.Equals(other.TopRight) &&
        BottomRight.Equals(other.BottomRight) && BottomLeft.Equals(other.BottomLeft);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is CornerRadii other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(TopLeft, TopRight, BottomRight, BottomLeft);

    /// <summary>Whether two sets of radii are equal.</summary>
    public static bool operator ==(CornerRadii left, CornerRadii right) => left.Equals(right);

    /// <summary>Whether two sets of radii differ.</summary>
    public static bool operator !=(CornerRadii left, CornerRadii right) => !left.Equals(right);
}
