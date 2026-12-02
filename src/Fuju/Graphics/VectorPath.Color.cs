using Fuju.Graphics;
using Fuju.Typography.Rasterization;

namespace Fuju;

public sealed partial class VectorPath
{
    /// <summary>
    /// Decodes a multi-colour or gradient vector path from the compact encoding written by
    /// <c>tools/icons/fluent-icons.cs</c>, on a square view box of <paramref name="viewBoxSize"/>.
    /// </summary>
    /// <param name="data">The encoded colour path bytes (printable ASCII UTF-8 literal).</param>
    /// <param name="viewBoxSize">The side of the square <see cref="ViewBox"/> at the origin.</param>
    /// <param name="mirroredWhenRightToLeft">The path's <see cref="MirroredWhenRightToLeft"/>.</param>
    /// <exception cref="FormatException">The data is not a valid encoded colour path.</exception>
    public static VectorPath FromEncodedColor(ReadOnlySpan<byte> data, float viewBoxSize, bool mirroredWhenRightToLeft = false) =>
        FromEncodedColor(data, new Rect(0, 0, viewBoxSize, viewBoxSize), mirroredWhenRightToLeft);

    /// <summary>
    /// Decodes a multi-colour or gradient vector path from the compact encoding written by
    /// <c>tools/icons/fluent-icons.cs</c>, on <paramref name="viewBox"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Uses the same printable 5-bit variable-length integer coding as <see cref="FromEncoded(ReadOnlySpan{byte}, Rect, bool)"/>.
    /// The stream stores precision <c>p</c>, shape count, per-shape flags (bit 0 = even-odd, bit 1 = drop shadow),
    /// verb count, paint count, optional drop-shadow filter parameters, each <see cref="VectorPaint"/> descriptor
    /// (solid, linear gradient, or affine radial gradient with straight sRGB stops), followed by all command bytes
    /// and zigzag-delta coordinates across all shapes.
    /// </para>
    /// </remarks>
    /// <param name="data">The encoded colour path bytes.</param>
    /// <param name="viewBox">The <see cref="ViewBox"/>.</param>
    /// <param name="mirroredWhenRightToLeft">The path's <see cref="MirroredWhenRightToLeft"/>.</param>
    /// <exception cref="FormatException">The data is not a valid encoded colour path.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The view box has no area or is not finite.</exception>
    public static VectorPath FromEncodedColor(ReadOnlySpan<byte> data, Rect viewBox, bool mirroredWhenRightToLeft = false)
    {
        if (!(viewBox.Width > 0 && viewBox.Height > 0 && float.IsFinite(viewBox.X) && float.IsFinite(viewBox.Y) &&
              float.IsFinite(viewBox.Width) && float.IsFinite(viewBox.Height)))
            throw new ArgumentOutOfRangeException(nameof(viewBox), "A view box must be finite and have an area.");

        int at = 0;
        uint precision = Read(data, ref at);
        int shapeCount = (int)Read(data, ref at);
        if (precision == 0 || shapeCount <= 0 || shapeCount > data.Length)
            throw Bad();

        float unit = 1f / precision;
        var shapes = new ColorPath.ColorShape[shapeCount];
        Span<int> shapeVerbs = shapeCount <= 16 ? stackalloc int[shapeCount] : new int[shapeCount];
        Span<FillRule> shapeRules = shapeCount <= 16 ? stackalloc FillRule[shapeCount] : new FillRule[shapeCount];
        var shapePaints = new VectorPaint[shapeCount][];
        var shapeShadows = new (bool Has, float Dx, float Dy, float Sigma, Color Color)[shapeCount];

        int verbCount = 0;
        for (int s = 0; s < shapeCount; s++)
        {
            uint flags = Read(data, ref at);
            if (flags > 3)
                throw Bad();
            uint count = Read(data, ref at);
            uint paintCount = Read(data, ref at);
            if (count == 0 || count > (uint)(data.Length - verbCount) || paintCount == 0 || paintCount > (uint)data.Length)
                throw Bad();

            shapeRules[s] = (flags & 1) != 0 ? FillRule.EvenOdd : FillRule.NonZero;
            shapeVerbs[s] = (int)count;
            verbCount += (int)count;

            if ((flags & 2) != 0)
            {
                float dx = UnZigZag(Read(data, ref at)) * unit;
                float dy = UnZigZag(Read(data, ref at)) * unit;
                float sigma = Read(data, ref at) * unit;
                byte sr = ReadByte(data, ref at);
                byte sg = ReadByte(data, ref at);
                byte sb = ReadByte(data, ref at);
                byte sa = ReadByte(data, ref at);
                shapeShadows[s] = (true, dx, dy, sigma, Color.Rgba(sr, sg, sb, sa));
            }

            var paints = new VectorPaint[paintCount];
            for (int p = 0; p < paints.Length; p++)
                paints[p] = ReadPaint(data, ref at, unit);
            shapePaints[s] = paints;
        }

        if (verbCount > data.Length - at)
            throw Bad();
        var verbs = new byte[verbCount];
        int pointCount = 0;
        for (int i = 0; i < verbCount; i++)
        {
            int code = data[at++] - 63;
            OutlineVerb verb = code switch
            {
                0 => OutlineVerb.MoveTo,
                1 => OutlineVerb.LineTo,
                2 => OutlineVerb.QuadTo,
                3 => OutlineVerb.CubicTo,
                4 => OutlineVerb.Close,
                _ => throw Bad(),
            };
            verbs[i] = (byte)verb;
            pointCount += code switch { 0 or 1 => 2, 2 => 4, 3 => 6, _ => 0 };
        }

        var points = new float[pointCount];
        long x = 0, y = 0;
        for (int i = 0; i < pointCount; i += 2)
        {
            x += UnZigZag(Read(data, ref at));
            y += UnZigZag(Read(data, ref at));
            points[i] = x * unit;
            points[i + 1] = y * unit;
        }

        if (at != data.Length)
            throw Bad();

        int verbEnd = 0, pointEnd = 0;
        for (int s = 0; s < shapeCount; s++)
        {
            for (int v = verbEnd; v < verbEnd + shapeVerbs[s]; v++)
                pointEnd += PointsOf(verbs[v]);
            verbEnd += shapeVerbs[s];
            var sh = shapeShadows[s];
            shapes[s] = new ColorPath.ColorShape(verbEnd, pointEnd, shapeRules[s], shapePaints[s], sh.Has, sh.Dx, sh.Dy, sh.Sigma, sh.Color);
        }

        return new VectorPath(verbs, points, FillRule.NonZero, viewBox, mirroredWhenRightToLeft, color: new ColorPath(shapes));
    }

    private static VectorPaint ReadPaint(ReadOnlySpan<byte> data, ref int at, float unit)
    {
        uint kind = Read(data, ref at);
        switch (kind)
        {
            case VectorPaint.KindSolid:
            {
                Color c = Color.Rgba(ReadByte(data, ref at), ReadByte(data, ref at), ReadByte(data, ref at), ReadByte(data, ref at));
                return VectorPaint.Solid(c);
            }

            case VectorPaint.KindLinearGradient:
            {
                float opacity = ReadByte(data, ref at) / 255f;
                float x1 = UnZigZag(Read(data, ref at)) * unit;
                float y1 = UnZigZag(Read(data, ref at)) * unit;
                float x2 = UnZigZag(Read(data, ref at)) * unit;
                float y2 = UnZigZag(Read(data, ref at)) * unit;
                GradientStop[] stops = ReadStops(data, ref at);
                return VectorPaint.LinearGradient(new Point(x1, y1), new Point(x2, y2), stops).WithOpacity(opacity);
            }

            case VectorPaint.KindRadialGradient:
            {
                float opacity = ReadByte(data, ref at) / 255f;
                float a = UnZigZag(Read(data, ref at)) * unit;
                float b = UnZigZag(Read(data, ref at)) * unit;
                float c = UnZigZag(Read(data, ref at)) * unit;
                float d = UnZigZag(Read(data, ref at)) * unit;
                float e = UnZigZag(Read(data, ref at)) * unit;
                float f = UnZigZag(Read(data, ref at)) * unit;
                GradientStop[] stops = ReadStops(data, ref at);
                return VectorPaint.RadialGradient(a, b, c, d, e, f, stops).WithOpacity(opacity);
            }

            default:
                throw Bad();
        }
    }

    private static GradientStop[] ReadStops(ReadOnlySpan<byte> data, ref int at)
    {
        uint stopCount = Read(data, ref at);
        if (stopCount == 0 || stopCount > (uint)data.Length)
            throw Bad();
        var stops = new GradientStop[stopCount];
        for (int i = 0; i < stops.Length; i++)
        {
            uint offsetQ = Read(data, ref at);
            if (offsetQ > 65535)
                throw Bad();
            Color color = Color.Rgba(ReadByte(data, ref at), ReadByte(data, ref at), ReadByte(data, ref at), ReadByte(data, ref at));
            stops[i] = new GradientStop(offsetQ / 65535f, color);
        }

        return stops;
    }

    private static byte ReadByte(ReadOnlySpan<byte> data, ref int at)
    {
        uint v = Read(data, ref at);
        if (v > 255)
            throw Bad();
        return (byte)v;
    }

    private static long UnZigZag(uint v) => (long)(v >> 1) ^ -(long)(v & 1);
}
