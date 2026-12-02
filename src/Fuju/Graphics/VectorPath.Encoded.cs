using Fuju.Typography.Rasterization;

namespace Fuju;

public sealed partial class VectorPath
{
    /// <summary>
    /// Decodes a path from the compact form that <c>tools/icons/fluent-icons.cs</c> writes, the form <see cref="Glyphs"/>
    /// and the Fuju.Icons.Fluent package store their icons in, on a square view box of the given size at the origin.
    /// </summary>
    /// <param name="data">The encoded path, normally a UTF-8 literal (<c>"..."u8</c>).</param>
    /// <param name="viewBoxSize">The side of the <see cref="ViewBox"/>, which starts at the origin.</param>
    /// <param name="mirroredWhenRightToLeft">The path's <see cref="MirroredWhenRightToLeft"/>.</param>
    /// <exception cref="FormatException">The data is not a path in that form.</exception>
    public static VectorPath FromEncoded(ReadOnlySpan<byte> data, float viewBoxSize, bool mirroredWhenRightToLeft = false) =>
        FromEncoded(data, new Rect(0, 0, viewBoxSize, viewBoxSize), mirroredWhenRightToLeft);

    /// <summary>
    /// Decodes a path from the compact form that <c>tools/icons/fluent-icons.cs</c> writes, on the given view box.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The form is a sequence of unsigned integers, each written in groups of five bits, the lowest first, as one byte
    /// per group: 63 plus the group, plus 32 if another group follows. Every byte is a printable ASCII character, so
    /// the data can be a UTF-8 string literal, which a Native AOT binary keeps only if the code reading it is kept.
    /// The integers are: the precision <c>p</c> (coordinates are multiples of 1/<c>p</c>); the number of layers; for
    /// each layer its alpha (0 to 255) and its number of commands; then one integer per command (0 move, 1 line,
    /// 2 quadratic curve, 3 cubic curve, 4 close), all layers' commands in order; then every coordinate, x and y in
    /// turn, as the difference from the previous x or the previous y (zigzag-coded: 2n for n ≥ 0, −2n − 1 for n &lt; 0).
    /// </para>
    /// <para>
    /// Layers keep apart what an SVG file draws as separate <c>&lt;path&gt;</c> elements of one colour: each is
    /// filled on its own under the path's fill rule, at its alpha, and drawn over the layers before it, so contours of
    /// different layers that overlap do not cancel each other out as they would under the non-zero rule in one fill.
    /// A path of one layer at full alpha is an ordinary path. A stroke ignores the layers.
    /// </para>
    /// </remarks>
    /// <param name="data">The encoded path.</param>
    /// <param name="viewBox">The <see cref="ViewBox"/>.</param>
    /// <param name="mirroredWhenRightToLeft">The path's <see cref="MirroredWhenRightToLeft"/>.</param>
    /// <exception cref="FormatException">The data is not a path in that form.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The view box has no area or is not finite.</exception>
    public static VectorPath FromEncoded(ReadOnlySpan<byte> data, Rect viewBox, bool mirroredWhenRightToLeft = false)
    {
        if (!(viewBox.Width > 0 && viewBox.Height > 0 && float.IsFinite(viewBox.X) && float.IsFinite(viewBox.Y) &&
              float.IsFinite(viewBox.Width) && float.IsFinite(viewBox.Height)))
            throw new ArgumentOutOfRangeException(nameof(viewBox), "A view box must be finite and have an area.");
        int at = 0;
        uint precision = Read(data, ref at);
        int layerCount = (int)Read(data, ref at);
        if (precision == 0 || layerCount <= 0 || layerCount > data.Length)
            throw Bad();
        Layer[]? layers = layerCount > 1 ? new Layer[layerCount] : null;
        int verbCount = 0;
        byte singleAlpha = 255;
        Span<int> layerVerbs = layerCount <= 16 ? stackalloc int[layerCount] : new int[layerCount];
        Span<byte> layerAlpha = layerCount <= 16 ? stackalloc byte[layerCount] : new byte[layerCount];
        for (int i = 0; i < layerCount; i++)
        {
            uint alpha = Read(data, ref at);
            uint count = Read(data, ref at);
            // Each command takes a byte of the data, so neither one layer's count nor the sum can exceed its length.
            if (alpha > 255 || count > (uint)(data.Length - verbCount))
                throw Bad();
            layerAlpha[i] = (byte)alpha;
            layerVerbs[i] = (int)count;
            verbCount += (int)count;
            singleAlpha = (byte)alpha;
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
        float unit = 1f / precision;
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

        if (layers is not null)
        {
            int verbEnd = 0, pointEnd = 0;
            for (int i = 0; i < layerCount; i++)
            {
                for (int v = verbEnd; v < verbEnd + layerVerbs[i]; v++)
                    pointEnd += PointsOf(verbs[v]);
                verbEnd += layerVerbs[i];
                layers[i] = new Layer(verbEnd, pointEnd, layerAlpha[i]);
            }
        }
        else if (singleAlpha != 255)
        {
            layers = [new Layer(verbCount, pointCount, singleAlpha)];
        }

        return new VectorPath(verbs, points, FillRule.NonZero, viewBox, mirroredWhenRightToLeft, layers);

        static long UnZigZag(uint v) => (long)(v >> 1) ^ -(long)(v & 1);
    }

    private static uint Read(ReadOnlySpan<byte> data, ref int at)
    {
        uint value = 0;
        for (int shift = 0; ; shift += 5)
        {
            if (at >= data.Length || shift > 30)
                throw Bad();
            int group = data[at++] - 63;
            if (group is < 0 or > 63)
                throw Bad();
            value |= (uint)(group & 31) << shift;
            if ((group & 32) == 0)
                return value;
        }
    }

    private static FormatException Bad() => new("The data is not an encoded path.");

    private static int PointsOf(byte verb) => (OutlineVerb)verb switch
    {
        OutlineVerb.MoveTo or OutlineVerb.LineTo => 2,
        OutlineVerb.QuadTo => 4,
        OutlineVerb.CubicTo => 6,
        _ => 0,
    };

    /// <summary>The number of layers: one unless the path was decoded with several (see <see cref="FromEncoded(ReadOnlySpan{byte}, Rect, bool)"/>).</summary>
    internal int LayerCount => _layers?.Length ?? 1;

    /// <summary>Whether the path is filled as layers composited one over another rather than in one pass.</summary>
    internal bool HasLayers => _layers is not null;

    /// <summary>One layer's commands, coordinates and alpha.</summary>
    internal void GetLayer(int index, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha)
    {
        if (_layers is null)
        {
            verbs = _verbs;
            coordinates = _points;
            alpha = 255;
            return;
        }

        Layer layer = _layers[index];
        int verbStart = index == 0 ? 0 : _layers[index - 1].VerbEnd;
        int pointStart = index == 0 ? 0 : _layers[index - 1].PointEnd;
        verbs = _verbs.AsSpan(verbStart, layer.VerbEnd - verbStart);
        coordinates = _points.AsSpan(pointStart, layer.PointEnd - pointStart);
        alpha = layer.Alpha;
    }

    private static bool LayersEqual(Layer[]? a, Layer[]? b)
    {
        if (ReferenceEquals(a, b))
            return true;
        if (a is null || b is null || a.Length != b.Length)
            return false;
        for (int i = 0; i < a.Length; i++)
            if (a[i].VerbEnd != b[i].VerbEnd || a[i].PointEnd != b[i].PointEnd || a[i].Alpha != b[i].Alpha)
                return false;
        return true;
    }

    /// <summary>The end of one layer's commands and coordinates (exclusive) and its alpha.</summary>
    internal readonly struct Layer(int verbEnd, int pointEnd, byte alpha)
    {
        public int VerbEnd { get; } = verbEnd;

        public int PointEnd { get; } = pointEnd;

        public byte Alpha { get; } = alpha;
    }
}
