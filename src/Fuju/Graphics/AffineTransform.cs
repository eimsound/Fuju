namespace Fuju.Graphics;

/// <summary>
/// An affine map of the plane: a point <c>(x, y)</c> maps to
/// <c>(M11 · x + M21 · y + OffsetX, M12 · x + M22 · y + OffsetY)</c>, the SVG matrix <c>(a, b, c, d, e, f)</c>.
/// </summary>
/// <remarks>
/// Composition reads in the order the maps apply: <c>a.Then(b)</c> maps by <c>a</c> and then by <c>b</c>, as does
/// <c>a * b</c> (the order of <see cref="System.Numerics.Matrix3x2"/>). Angles are in radians, clockwise on the screen
/// (y points down), as a rotation in CSS or SVG turns.
/// </remarks>
public readonly struct AffineTransform : IEquatable<AffineTransform>
{
    /// <summary>Creates a transform from its six coefficients.</summary>
    /// <param name="M11">How much x changes per unit of the source's x.</param>
    /// <param name="M12">How much y changes per unit of the source's x.</param>
    /// <param name="M21">How much x changes per unit of the source's y.</param>
    /// <param name="M22">How much y changes per unit of the source's y.</param>
    /// <param name="OffsetX">The x the source's origin maps to.</param>
    /// <param name="OffsetY">The y the source's origin maps to.</param>
    public AffineTransform(float M11, float M12, float M21, float M22, float OffsetX, float OffsetY)
    {
        this.M11 = M11;
        this.M12 = M12;
        this.M21 = M21;
        this.M22 = M22;
        this.OffsetX = OffsetX;
        this.OffsetY = OffsetY;
    }

    /// <summary>The map that leaves every point where it is.</summary>
    public static AffineTransform Identity => new(1, 0, 0, 1, 0, 0);

    /// <summary>A move by <paramref name="x"/> and <paramref name="y"/>.</summary>
    public static AffineTransform CreateTranslation(float x, float y) => new(1, 0, 0, 1, x, y);

    /// <summary>A scale of each axis about a centre (the origin by default).</summary>
    public static AffineTransform CreateScale(float scaleX, float scaleY, Point centre = default) =>
        new(scaleX, 0, 0, scaleY, centre.X * (1 - scaleX), centre.Y * (1 - scaleY));

    /// <summary>A uniform scale about a centre (the origin by default).</summary>
    public static AffineTransform CreateScale(float scale, Point centre = default) => CreateScale(scale, scale, centre);

    /// <summary>A rotation by <paramref name="radians"/>, clockwise on the screen, about a centre (the origin by default).</summary>
    /// <remarks>Multiples of a quarter turn are exact: their sines and cosines are rounded to 0 and ±1.</remarks>
    public static AffineTransform CreateRotation(float radians, Point centre = default)
    {
        (float sin, float cos) = SinCos(radians);
        return new AffineTransform(cos, sin, -sin, cos,
            centre.X - (cos * centre.X) + (sin * centre.Y),
            centre.Y - (sin * centre.X) - (cos * centre.Y));
    }

    /// <summary>A rotation by <paramref name="degrees"/>, clockwise on the screen, about a centre (the origin by default).</summary>
    public static AffineTransform CreateRotationDegrees(float degrees, Point centre = default) =>
        CreateRotation(degrees * (MathF.PI / 180f), centre);

    /// <summary>
    /// A skew: x moves by <c>tan(<paramref name="radiansX"/>) · y</c> and y by <c>tan(<paramref name="radiansY"/>) · x</c>,
    /// as CSS's <c>skew()</c>, about a centre (the origin by default).
    /// </summary>
    public static AffineTransform CreateSkew(float radiansX, float radiansY, Point centre = default)
    {
        float tx = MathF.Tan(radiansX), ty = MathF.Tan(radiansY);
        return new AffineTransform(1, ty, tx, 1, -tx * centre.Y, -ty * centre.X);
    }

    /// <summary>How much x changes per unit of the source's x (SVG <c>a</c>).</summary>
    public float M11 { get; }

    /// <summary>How much y changes per unit of the source's x (SVG <c>b</c>).</summary>
    public float M12 { get; }

    /// <summary>How much x changes per unit of the source's y (SVG <c>c</c>).</summary>
    public float M21 { get; }

    /// <summary>How much y changes per unit of the source's y (SVG <c>d</c>).</summary>
    public float M22 { get; }

    /// <summary>The x the source's origin maps to (SVG <c>e</c>).</summary>
    public float OffsetX { get; }

    /// <summary>The y the source's origin maps to (SVG <c>f</c>).</summary>
    public float OffsetY { get; }

    /// <summary>Whether the map leaves every point where it is.</summary>
    public bool IsIdentity => M11 == 1 && M12 == 0 && M21 == 0 && M22 == 1 && OffsetX == 0 && OffsetY == 0;

    /// <summary>Whether the map only moves points.</summary>
    public bool IsTranslation => M11 == 1 && M12 == 0 && M21 == 0 && M22 == 1;

    /// <summary>
    /// Whether the map takes every axis-aligned rectangle to an axis-aligned rectangle: scales of the axes (mirrors
    /// included), quarter turns and moves, and nothing that turns by another angle or skews.
    /// </summary>
    public bool IsRectilinear => (M12 == 0 && M21 == 0) || (M11 == 0 && M22 == 0);

    /// <summary>The determinant of the linear part: the factor areas are scaled by, negative for a map that mirrors.</summary>
    public float Determinant => (M11 * M22) - (M12 * M21);

    /// <summary>Whether every element is finite (and small enough that their sum is).</summary>
    internal bool IsFinite => float.IsFinite(M11 + M12 + M21 + M22 + OffsetX + OffsetY);

    /// <summary>Whether the map can be undone: its determinant is neither zero nor too small to divide by, and it is finite.</summary>
    public bool IsInvertible
    {
        get
        {
            float det = Determinant;
            return float.IsFinite(det) && det != 0 && float.IsFinite(1 / det) && float.IsFinite(OffsetX) && float.IsFinite(OffsetY);
        }
    }

    /// <summary>
    /// The largest factor any length is scaled by (the larger singular value of the linear part): the scale at which
    /// something drawn through the map should be rasterised to lose no detail.
    /// </summary>
    public float MaxScale => MaxScaleOf(M11, M12, M21, M22);

    /// <summary>A point mapped.</summary>
    public Point Map(Point p) => new((M11 * p.X) + (M21 * p.Y) + OffsetX, (M12 * p.X) + (M22 * p.Y) + OffsetY);

    /// <summary>A vector mapped: its direction and length, without the offset.</summary>
    public Point MapVector(Point v) => new((M11 * v.X) + (M21 * v.Y), (M12 * v.X) + (M22 * v.Y));

    /// <summary>The smallest axis-aligned rectangle holding the rectangle mapped.</summary>
    public Rect MapBounds(in Rect r) => BoundsOf(M11, M12, M21, M22, OffsetX, OffsetY, r);

    /// <summary>The map that applies this one and then <paramref name="next"/>.</summary>
    public AffineTransform Then(in AffineTransform next) => new(
        (M11 * next.M11) + (M12 * next.M21),
        (M11 * next.M12) + (M12 * next.M22),
        (M21 * next.M11) + (M22 * next.M21),
        (M21 * next.M12) + (M22 * next.M22),
        (OffsetX * next.M11) + (OffsetY * next.M21) + next.OffsetX,
        (OffsetX * next.M12) + (OffsetY * next.M22) + next.OffsetY);

    /// <summary>The map that applies <paramref name="first"/> and then <paramref name="second"/>.</summary>
    public static AffineTransform operator *(in AffineTransform first, in AffineTransform second) => first.Then(second);

    /// <summary>The map that undoes this one, if there is one (<see cref="IsInvertible"/>).</summary>
    public bool TryInvert(out AffineTransform inverse)
    {
        if (!IsInvertible)
        {
            inverse = Identity;
            return false;
        }

        float d = 1 / Determinant;
        float a = M22 * d, b = -M12 * d, c = -M21 * d, e = M11 * d;
        inverse = new AffineTransform(a, b, c, e, -((OffsetX * a) + (OffsetY * c)), -((OffsetX * b) + (OffsetY * e)));
        return true;
    }

    /// <inheritdoc/>
    public bool Equals(AffineTransform other) =>
        M11.Equals(other.M11) && M12.Equals(other.M12) && M21.Equals(other.M21) && M22.Equals(other.M22) &&
        OffsetX.Equals(other.OffsetX) && OffsetY.Equals(other.OffsetY);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is AffineTransform other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(M11, M12, M21, M22, OffsetX, OffsetY);

    /// <summary>Whether two transforms are equal.</summary>
    public static bool operator ==(AffineTransform left, AffineTransform right) => left.Equals(right);

    /// <summary>Whether two transforms differ.</summary>
    public static bool operator !=(AffineTransform left, AffineTransform right) => !left.Equals(right);

    /// <summary>The sine and cosine of an angle, with those of quarter turns exact.</summary>
    internal static (float Sin, float Cos) SinCos(float radians)
    {
        float quarters = radians / (MathF.PI / 2);
        float nearest = MathF.Round(quarters);
        if (MathF.Abs(quarters - nearest) < 1e-6f)
        {
            switch (((int)nearest % 4 + 4) % 4)
            {
                case 0: return (0, 1);
                case 1: return (1, 0);
                case 2: return (0, -1);
                default: return (-1, 0);
            }
        }

        return (MathF.Sin(radians), MathF.Cos(radians));
    }

    internal static float MaxScaleOf(float m11, float m12, float m21, float m22)
    {
        // The larger singular value of [[m11, m21], [m12, m22]]: sqrt((s + sqrt(s² − 4 det²)) / 2), s the sum of squares.
        float s = (m11 * m11) + (m12 * m12) + (m21 * m21) + (m22 * m22);
        float det = (m11 * m22) - (m12 * m21);
        float root = MathF.Sqrt(MathF.Max(0, (s * s) - (4 * det * det)));
        return MathF.Sqrt((s + root) * 0.5f);
    }

    internal static Rect BoundsOf(float m11, float m12, float m21, float m22, float ox, float oy, in Rect r)
    {
        float cx = r.X + (r.Width * 0.5f), cy = r.Y + (r.Height * 0.5f);
        float hx = r.Width * 0.5f, hy = r.Height * 0.5f;
        float x = (m11 * cx) + (m21 * cy) + ox, y = (m12 * cx) + (m22 * cy) + oy;
        float ex = (MathF.Abs(m11) * hx) + (MathF.Abs(m21) * hy), ey = (MathF.Abs(m12) * hx) + (MathF.Abs(m22) * hy);
        return new Rect(x - ex, y - ey, 2 * ex, 2 * ey);
    }
}
