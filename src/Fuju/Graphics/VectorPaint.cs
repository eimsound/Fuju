using Fuju.Graphics;
using Fuju.Typography.Rasterization;

namespace Fuju;

/// <summary>A colour at a position along a gradient, as an SVG <c>&lt;stop&gt;</c> element.</summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
public readonly struct GradientStop : IEquatable<GradientStop>
{
    /// <summary>Creates a gradient stop.</summary>
    /// <param name="offset">The position along the gradient, clamped to [0, 1].</param>
    /// <param name="color">The colour at <paramref name="offset"/> (straight alpha).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="offset"/> is not finite.</exception>
    public GradientStop(float offset, Color color)
    {
        if (!float.IsFinite(offset))
            throw new ArgumentOutOfRangeException(nameof(offset), "Gradient stop offset must be finite.");
        Offset = Math.Clamp(offset, 0f, 1f);
        Color = color;
    }

    /// <summary>The position along the gradient, from 0 to 1.</summary>
    public float Offset { get; }

    /// <summary>The stop colour.</summary>
    public Color Color { get; }

    /// <inheritdoc/>
    public bool Equals(GradientStop other) => Offset.Equals(other.Offset) && Color == other.Color;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is GradientStop other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Offset, Color);

    /// <summary>Whether two stops are equal.</summary>
    public static bool operator ==(GradientStop left, GradientStop right) => left.Equals(right);

    /// <summary>Whether two stops differ.</summary>
    public static bool operator !=(GradientStop left, GradientStop right) => !left.Equals(right);
}

/// <summary>
/// How a shape in a colour vector path is filled: a solid colour, a linear gradient, or a radial gradient,
/// each with an optional opacity multiplier.
/// </summary>
public sealed class VectorPaint : IEquatable<VectorPaint>
{
    internal const byte KindSolid = 0;
    internal const byte KindLinearGradient = 1;
    internal const byte KindRadialGradient = 2;

    internal readonly byte Kind;
    internal readonly Color SolidColor;
    internal readonly float Opacity;
    internal readonly float P0, P1, P2, P3, P4, P5;
    internal readonly GradientStop[]? Stops;
    internal readonly ulong Hash;

    private VectorPaint(byte kind, Color solidColor, float opacity, float p0, float p1, float p2, float p3, float p4, float p5, GradientStop[]? stops)
    {
        Kind = kind;
        SolidColor = solidColor;
        Opacity = opacity;
        P0 = p0;
        P1 = p1;
        P2 = p2;
        P3 = p3;
        P4 = p4;
        P5 = p5;
        Stops = stops;
        Hash = ComputeHash();
    }

    /// <summary>A solid colour fill.</summary>
    public static VectorPaint Solid(Color color) =>
        new(KindSolid, color, 1f, 0, 0, 0, 0, 0, 0, null);

    /// <summary>A linear gradient in path units (<c>gradientUnits="userSpaceOnUse"</c>, pad spread).</summary>
    /// <param name="start">The start point, at offset 0.</param>
    /// <param name="end">The end point, at offset 1.</param>
    /// <param name="stops">The colour stops along the line.</param>
    public static VectorPaint LinearGradient(Point start, Point end, params GradientStop[] stops)
    {
        CheckFinite(start.X, nameof(start));
        CheckFinite(start.Y, nameof(start));
        CheckFinite(end.X, nameof(end));
        CheckFinite(end.Y, nameof(end));
        GradientStop[] sorted = CloneAndSort(stops);
        return new(KindLinearGradient, default, 1f, start.X, start.Y, end.X, end.Y, 0, 0, sorted);
    }

    /// <summary>A circular radial gradient in path units (<c>gradientUnits="userSpaceOnUse"</c>, pad spread).</summary>
    /// <param name="center">The centre point, at offset 0.</param>
    /// <param name="radius">The radius at offset 1; positive.</param>
    /// <param name="stops">The colour stops from centre to circumference.</param>
    public static VectorPaint RadialGradient(Point center, float radius, params GradientStop[] stops)
    {
        CheckFinite(center.X, nameof(center));
        CheckFinite(center.Y, nameof(center));
        if (!float.IsFinite(radius) || !(radius > 0))
            throw new ArgumentOutOfRangeException(nameof(radius), "Radial gradient radius must be positive and finite.");
        return RadialGradient(radius, 0, 0, radius, center.X, center.Y, stops);
    }

    /// <summary>
    /// A radial gradient mapped from the unit circle (<c>cx=0, cy=0, r=1</c>) to path units by the affine
    /// transform <c>x = a*u + c*v + e</c>, <c>y = b*u + d*v + f</c> (SVG <c>gradientTransform</c>).
    /// </summary>
    public static VectorPaint RadialGradient(float a, float b, float c, float d, float e, float f, params GradientStop[] stops)
    {
        CheckFinite(a, nameof(a));
        CheckFinite(b, nameof(b));
        CheckFinite(c, nameof(c));
        CheckFinite(d, nameof(d));
        CheckFinite(e, nameof(e));
        CheckFinite(f, nameof(f));
        GradientStop[] sorted = CloneAndSort(stops);
        return new(KindRadialGradient, default, 1f, a, b, c, d, e, f, sorted);
    }

    /// <summary>Returns this paint with its alpha multiplied by <paramref name="opacity"/> (clamped to [0, 1]).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="opacity"/> is not finite.</exception>
    public VectorPaint WithOpacity(float opacity)
    {
        if (!float.IsFinite(opacity))
            throw new ArgumentOutOfRangeException(nameof(opacity), "Opacity must be finite.");
        float clamped = Math.Clamp(opacity, 0f, 1f);
        if (clamped == 1f)
            return this;
        if (Kind == KindSolid)
            return new(KindSolid, SolidColor.WithAlpha(SolidColor.A * clamped), 1f, 0, 0, 0, 0, 0, 0, null);
        return new(Kind, default, Opacity * clamped, P0, P1, P2, P3, P4, P5, Stops);
    }

    /// <summary>The paint at <paramref name="alpha"/> as the brush of a path of its own.</summary>
    internal PaintBrush ToBrush(float alpha) => Kind switch
    {
        KindSolid => PaintBrush.SolidFill(SolidColor, Opacity * alpha),
        KindLinearGradient => new PaintBrush(PaintBrushKind.LinearGradient, default, Opacity * alpha, Stops,
            new Point(P0, P1), new Point(P2, P3), default, isStroke: false, 0, default, default, 0),
        _ => new PaintBrush(PaintBrushKind.RadialGradient, default, Opacity * alpha, Stops,
            default, default, new AffineTransform(P0, P1, P2, P3, P4, P5), isStroke: false, 0, default, default, 0),
    };

    /// <inheritdoc/>
    public bool Equals(VectorPaint? other)
    {
        if (other is null)
            return false;
        if (ReferenceEquals(this, other))
            return true;
        if (Hash != other.Hash || Kind != other.Kind || !Opacity.Equals(other.Opacity))
            return false;
        if (Kind == KindSolid)
            return SolidColor == other.SolidColor;
        if (!P0.Equals(other.P0) || !P1.Equals(other.P1) || !P2.Equals(other.P2) ||
            !P3.Equals(other.P3) || !P4.Equals(other.P4) || !P5.Equals(other.P5))
            return false;
        GradientStop[] a = Stops!;
        GradientStop[] b = other.Stops!;
        if (a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is VectorPaint other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)Hash ^ (int)(Hash >> 32);

    private static void CheckFinite(float value, string name)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(name, "Gradient coordinate must be finite.");
    }

    private static GradientStop[] CloneAndSort(GradientStop[] stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Length == 0)
            throw new ArgumentException("A gradient needs at least one stop.", nameof(stops));
        var copy = new GradientStop[stops.Length];
        // Insertion sort keeps equal-offset stops in caller order for sharp SVG stop transitions.
        for (int i = 0; i < stops.Length; i++)
        {
            GradientStop s = stops[i];
            int j = i;
            while (j > 0 && copy[j - 1].Offset > s.Offset)
            {
                copy[j] = copy[j - 1];
                j--;
            }

            copy[j] = s;
        }

        return copy;
    }

    private ulong ComputeHash()
    {
        const ulong K = 0x9E37_79B9_7F4A_7C15UL;
        ulong h = (ulong)Kind + 1;
        h = Mix(h, Bits(Opacity));
        if (Kind == KindSolid)
        {
            h = Mix(h, ColorBits(SolidColor));
            return h;
        }

        h = Mix(h, ((ulong)Bits(P0) << 32) | Bits(P1));
        h = Mix(h, ((ulong)Bits(P2) << 32) | Bits(P3));
        h = Mix(h, ((ulong)Bits(P4) << 32) | Bits(P5));
        foreach (GradientStop stop in Stops!)
        {
            h = Mix(h, Bits(stop.Offset));
            h = Mix(h, ColorBits(stop.Color));
        }

        return h;

        static ulong ColorBits(Color c) => ((ulong)Bits(c.R) << 32 ^ Bits(c.G)) ^ (((ulong)Bits(c.B) << 32) ^ Bits(c.A));
        static uint Bits(float v) => v == 0 ? 0u : BitConverter.SingleToUInt32Bits(v);
        static ulong Mix(ulong state, ulong value)
        {
            state ^= value * K;
            state = (state ^ (state >> 29)) * 0xBF58_476D_1CE4_E5B9UL;
            return state ^ (state >> 32);
        }
    }
}

/// <summary>
/// Builds a multi-colour or gradient <see cref="VectorPath"/> from layered shapes and <see cref="VectorPaint"/> fills.
/// </summary>
public sealed class ColorPathBuilder
{
    private readonly List<(byte[] Verbs, float[] Points, FillRule FillRule, VectorPaint[] Paints)> _entries = [];
    private Rect _viewBox = VectorPath.DefaultViewBox;

    /// <summary>The <see cref="VectorPath.ViewBox"/> of the paths built; <see cref="VectorPath.DefaultViewBox"/> unless set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The box has no area or is not finite.</exception>
    public Rect ViewBox
    {
        get => _viewBox;
        set
        {
            if (!(value.Width > 0 && value.Height > 0 && float.IsFinite(value.X) && float.IsFinite(value.Y) &&
                  float.IsFinite(value.Width) && float.IsFinite(value.Height)))
                throw new ArgumentOutOfRangeException(nameof(value), "A view box must be finite and have an area.");
            _viewBox = value;
        }
    }

    /// <summary>The <see cref="VectorPath.MirroredWhenRightToLeft"/> of the paths built.</summary>
    public bool MirroredWhenRightToLeft { get; set; }

    /// <summary>Adds a filled shape painted with <paramref name="paint"/>.</summary>
    public ColorPathBuilder Add(VectorPath shape, VectorPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);
        return Add(shape, [paint]);
    }

    /// <summary>Adds a filled shape painted with stacked <paramref name="paints"/> composited over one another with shared coverage.</summary>
    public ColorPathBuilder Add(VectorPath shape, params VectorPaint[] paints)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(paints);
        if (shape.IsColor)
            throw new ArgumentException("Nested colour paths cannot be added to ColorPathBuilder.", nameof(shape));
        VectorPaint[] cloned = ClonePaints(paints);
        if (shape.IsEmpty)
            return this;
        _entries.Add((shape.Commands.ToArray(), shape.Coordinates.ToArray(), shape.FillRule, cloned));
        return this;
    }

    /// <summary>Adds the shape currently held in <paramref name="shape"/> painted with <paramref name="paint"/>.</summary>
    public ColorPathBuilder Add(PathBuilder shape, VectorPaint paint)
    {
        ArgumentNullException.ThrowIfNull(paint);
        return Add(shape, [paint]);
    }

    /// <summary>Adds the shape currently held in <paramref name="shape"/> painted with stacked <paramref name="paints"/>.</summary>
    public ColorPathBuilder Add(PathBuilder shape, params VectorPaint[] paints)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(paints);
        VectorPaint[] cloned = ClonePaints(paints);
        if (shape.Commands.IsEmpty)
            return this;
        _entries.Add((shape.Commands.ToArray(), shape.Coordinates.ToArray(), shape.FillRule, cloned));
        return this;
    }

    /// <summary>Removes every shape added so far so the builder can be reused.</summary>
    public ColorPathBuilder Clear()
    {
        _entries.Clear();
        return this;
    }

    /// <summary>Produces an immutable multi-colour <see cref="VectorPath"/> (<see cref="VectorPath.IsColor"/> is <see langword="true"/>).</summary>
    public VectorPath ToPath()
    {
        if (_entries.Count == 0)
            return new VectorPath([], [], FillRule.NonZero, _viewBox, MirroredWhenRightToLeft, color: ColorPath.Empty);

        int totalVerbs = 0, totalPoints = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            totalVerbs += _entries[i].Verbs.Length;
            totalPoints += _entries[i].Points.Length;
        }

        var verbs = new byte[totalVerbs];
        var points = new float[totalPoints];
        var shapes = new ColorPath.ColorShape[_entries.Count];
        int verbPos = 0, pointPos = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            entry.Verbs.CopyTo(verbs.AsSpan(verbPos));
            entry.Points.CopyTo(points.AsSpan(pointPos));
            verbPos += entry.Verbs.Length;
            pointPos += entry.Points.Length;
            shapes[i] = new ColorPath.ColorShape(verbPos, pointPos, entry.FillRule, entry.Paints, false, 0, 0, 0, default);
        }

        return new VectorPath(verbs, points, FillRule.NonZero, _viewBox, MirroredWhenRightToLeft, color: new ColorPath(shapes));
    }

    private static VectorPaint[] ClonePaints(VectorPaint[] paints)
    {
        if (paints.Length == 0)
            throw new ArgumentException("At least one paint is required.", nameof(paints));
        var copy = new VectorPaint[paints.Length];
        for (int i = 0; i < paints.Length; i++)
            copy[i] = paints[i] ?? throw new ArgumentNullException(nameof(paints), "Paint entry cannot be null.");
        return copy;
    }
}
