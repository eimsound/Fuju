using System.Numerics;

namespace Fuju.Animation;

/// <summary>
/// Turns values of a type into up to four floats and back, which is all an animation needs: tweens interpolate
/// the floats linearly, springs move each one on its own.
/// </summary>
/// <remarks>
/// <para>The built-in converters are on <see cref="AnimationConverters"/>.</para>
/// <para>
/// <b>Colours</b> are interpolated in premultiplied sRGB: the components are multiplied by alpha, interpolated,
/// and divided again. Interpolating in the sRGB encoding (rather than in linear light or a perceptual space)
/// matches how the renderer blends, how WinUI's colour animations and brush transitions interpolate and how CSS
/// interpolates sRGB colours, so a fade between two Fluent fills passes through the colours the platform's own
/// controls pass through. Premultiplying makes a fade from or to a transparent colour keep the hue of the opaque
/// end, whatever the transparent colour's own components are (Fluent writes transparent as both <c>#00FFFFFF</c>
/// and <c>#00000000</c>).
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class AnimationConverter<T>
{
    private readonly Func<T, Vector4> _toVector;
    private readonly Func<Vector4, T> _fromVector;

    /// <summary>Creates a converter from two functions, which should be static lambdas.</summary>
    public AnimationConverter(Func<T, Vector4> toVector, Func<Vector4, T> fromVector)
    {
        ArgumentNullException.ThrowIfNull(toVector);
        ArgumentNullException.ThrowIfNull(fromVector);
        _toVector = toVector;
        _fromVector = fromVector;
    }

    /// <summary>The value as floats.</summary>
    public Vector4 ToVector(T value) => _toVector(value);

    /// <summary>The value the floats stand for.</summary>
    public T FromVector(Vector4 vector) => _fromVector(vector);
}

/// <summary>The converters of the framework's value types.</summary>
public static class AnimationConverters
{
    /// <summary>A single float.</summary>
    public static AnimationConverter<float> Float { get; } = new(static v => new Vector4(v, 0, 0, 0), static v => v.X);

    /// <summary>A colour, in premultiplied sRGB (see <see cref="AnimationConverter{T}"/>).</summary>
    public static AnimationConverter<Color> Color { get; } = new(ColorVectors.ToPremultiplied, ColorVectors.FromPremultiplied);

    /// <summary>A point.</summary>
    public static AnimationConverter<Point> Point { get; } = new(static p => new Vector4(p.X, p.Y, 0, 0), static v => new Point(v.X, v.Y));

    /// <summary>A size.</summary>
    public static AnimationConverter<Size> Size { get; } = new(static s => new Vector4(s.Width, s.Height, 0, 0), static v => new Size(v.X, v.Y));

    /// <summary>Direction-relative insets (padding, border widths): start, top, end and bottom.</summary>
    public static AnimationConverter<Insets> Insets { get; } =
        new(static e => new Vector4(e.Start, e.Top, e.End, e.Bottom), static v => new Insets(v.X, v.Y, v.Z, v.W));

    /// <summary>Physical edges: left, top, right and bottom.</summary>
    public static AnimationConverter<Edges> Edges { get; } =
        new(static e => new Vector4(e.Left, e.Top, e.Right, e.Bottom), static v => new Edges(v.X, v.Y, v.Z, v.W));

    /// <summary>Physical corner radii: top-left, top-right, bottom-right and bottom-left.</summary>
    public static AnimationConverter<CornerRadii> CornerRadii { get; } =
        new(static r => new Vector4(r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft), static v => new CornerRadii(v.X, v.Y, v.Z, v.W));

    /// <summary>Direction-relative corner radii: top-start, top-end, bottom-end and bottom-start.</summary>
    public static AnimationConverter<RelativeCornerRadii> RelativeCornerRadii { get; } =
        new(static r => new Vector4(r.TopStart, r.TopEnd, r.BottomEnd, r.BottomStart), static v => new RelativeCornerRadii(v.X, v.Y, v.Z, v.W));
}

/// <summary>Colour to vector conversions shared by animations and transitions.</summary>
internal static class ColorVectors
{
    public static Vector4 ToPremultiplied(Color c) => new(c.R * c.A, c.G * c.A, c.B * c.A, c.A);

    public static Color FromPremultiplied(Vector4 v)
    {
        float a = v.W;
        if (!(a > 0))
            return default;
        float inverse = 1 / a;
        return new Color(Math.Clamp(v.X * inverse, 0, 1), Math.Clamp(v.Y * inverse, 0, 1), Math.Clamp(v.Z * inverse, 0, 1), MathF.Min(a, 1));
    }
}
