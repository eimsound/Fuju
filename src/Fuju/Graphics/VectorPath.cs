using System.Runtime.InteropServices;
using Fuju.Typography.Rasterization;

namespace Fuju;

/// <summary>How the inside of a path that crosses itself, or has contours inside one another, is decided.</summary>
public enum FillRule : byte
{
    /// <summary>A point is inside if the contours wind around it a non-zero number of times (SVG <c>nonzero</c>, the default).</summary>
    NonZero,

    /// <summary>A point is inside if a ray from it crosses the contours an odd number of times (SVG <c>evenodd</c>).</summary>
    EvenOdd,
}

/// <summary>
/// An immutable vector shape: contours of straight lines and quadratic and cubic Bézier curves, filled with
/// <see cref="Graphics.PaintContext.FillPath(VectorPath, Point, float, Color)"/> or stroked with <see cref="Graphics.PaintContext.StrokePath(VectorPath, Point, float, Color, float, Graphics.StrokeJoin, Graphics.StrokeCap, float, Graphics.DashPattern, bool)"/> and drawn by
/// <c>UI.Icon</c>. Built with a <see cref="PathBuilder"/> or parsed from SVG path data with <see cref="Parse"/>.
/// </summary>
/// <remarks>
/// <para>
/// Coordinates are in path units, with x to the right and y down, as in SVG. Painting maps them to logical
/// pixels with a scale; an icon fits the <see cref="ViewBox"/> into its node.
/// </para>
/// <para>
/// <b>Identity.</b> A path's geometry (its commands, coordinates and fill rule) is its identity: two paths with the
/// same geometry are equal whether or not they are the same object. The hash of the geometry is computed once, when
/// the path is created. <see cref="ViewBox"/> and <see cref="MirroredWhenRightToLeft"/> describe how an icon places
/// the path and are not part of its geometry. A path keeps the triangles it was last drawn with, so drawing the same
/// object again at the same size makes nothing new.
/// </para>
/// <para>
/// Arcs are stored as cubic Bézier curves (at most a quarter turn each), so a path holds only moves, lines,
/// quadratic and cubic curves and closes. Every contour starts with a move.
/// </para>
/// </remarks>
public sealed partial class VectorPath : IEquatable<VectorPath>
{
    /// <summary>The box a path is designed in unless it says otherwise: 16 by 16 units at the origin, the size of Fluent's small icons.</summary>
    public static readonly Rect DefaultViewBox = new(0, 0, 16, 16);

    internal interface IColorPath
    {
        ulong PaintHash { get; }
        bool PaintEquals(IColorPath other);
        void Draw(Graphics.PaintContext context, VectorPath path, Point origin, float scale, Color color, float mirrorAxis, bool snap);
    }

    // Commands are OutlineVerb values held as bytes: an array of an enumeration type would keep the base
    // library's enumeration formatting in a Native AOT binary.
    private readonly byte[] _verbs;
    private readonly float[] _points;

    // The layers (see FromEncoded), or null for a path of one layer.
    private readonly Layer[]? _layers;

    // Multi-colour/gradient paint data (see FromEncodedColor / ColorPathBuilder), or null for monochrome paths.
    private readonly IColorPath? _color;

    /// <summary>The triangles the path was last painted with, kept for its next paint at the same scale (PaintContext).</summary>
    internal Graphics.PathMesh? Mesh;

    internal VectorPath(byte[] verbs, float[] points, FillRule fillRule, Rect viewBox, bool mirrored, Layer[]? layers = null, IColorPath? color = null)
    {
        _verbs = verbs;
        _points = points;
        _layers = layers;
        _color = color;
        FillRule = fillRule;
        ViewBox = viewBox;
        MirroredWhenRightToLeft = mirrored;
        Bounds = ComputeBounds(verbs, points);
        GeometryHash = ComputeHash(verbs, points, fillRule, layers, color);
    }

    private VectorPath(VectorPath geometry, Rect viewBox, bool mirrored)
    {
        _verbs = geometry._verbs;
        _points = geometry._points;
        _layers = geometry._layers;
        _color = geometry._color;
        FillRule = geometry.FillRule;
        Bounds = geometry.Bounds;
        GeometryHash = geometry.GeometryHash;
        ViewBox = viewBox;
        MirroredWhenRightToLeft = mirrored;
    }

    /// <summary>The fill rule <see cref="Graphics.PaintContext.FillPath(VectorPath, Point, float, Color)"/> uses. Strokes are always filled with <see cref="FillRule.NonZero"/>.</summary>
    public FillRule FillRule { get; }

    /// <summary>
    /// The smallest rectangle that holds every line and curve of the path, in path units (curves by their extent,
    /// not their control points). Empty for a path that draws nothing. A stroke reaches half its width beyond it.
    /// </summary>
    public Rect Bounds { get; }

    /// <summary>
    /// The box the path was designed in, in path units, which an icon scales to fit its node: <see cref="DefaultViewBox"/>
    /// (16 by 16) unless set with <see cref="WithViewBox"/>. As SVG's <c>viewBox</c>.
    /// </summary>
    public Rect ViewBox { get; }

    /// <summary>
    /// Whether an icon showing the path mirrors it horizontally, about the middle of its <see cref="ViewBox"/>,
    /// in a right-to-left layout: true for shapes that point along the reading direction, such as
    /// <see cref="Glyphs.ChevronEnd"/>. As WinUI's <c>MirroredWhenRightToLeft</c>.
    /// </summary>
    public bool MirroredWhenRightToLeft { get; }

    /// <summary>Whether this path holds embedded multi-colour fills or gradients rather than a single tintable shape.</summary>
    public bool IsColor => _color is not null;

    /// <summary>Multi-colour and gradient data when <see cref="IsColor"/> is true; else null.</summary>
    internal IColorPath? ColorData => _color;

    /// <summary>Whether the path has no lines or curves.</summary>
    public bool IsEmpty => _verbs.Length == 0;

    /// <summary>The number of commands, counting each move, line, curve and close.</summary>
    public int CommandCount => _verbs.Length;

    /// <summary>
    /// The commands, one <see cref="OutlineVerb"/> value per byte (bytes rather than the enumeration, as
    /// <see cref="OutlineRasterizer.Append"/> takes them): moves, lines, quadratic and cubic curves and closes.
    /// </summary>
    public ReadOnlySpan<byte> Commands => _verbs;

    /// <summary>The commands' coordinates in order, x before y: two for a move or line, four for a quadratic curve, six for a cubic one.</summary>
    /// <remarks><c>rasterizer.Append(path.Commands, path.Coordinates)</c> feeds a path to an <see cref="OutlineRasterizer"/>.</remarks>
    public ReadOnlySpan<float> Coordinates => _points;

    /// <summary>A hash of the geometry (commands, coordinates and fill rule), computed once.</summary>
    internal ulong GeometryHash { get; }

    /// <summary>Parses SVG path data, such as <c>"M4 8l3 3 5-6"</c>.</summary>
    /// <param name="data">
    /// Path data in the grammar of SVG 2: the commands <c>M</c>, <c>L</c>, <c>H</c>, <c>V</c>, <c>C</c>, <c>S</c>,
    /// <c>Q</c>, <c>T</c>, <c>A</c> and <c>Z</c>, in absolute (upper-case) and relative (lower-case) forms, with
    /// repeated arguments, the implicit line after a move, compact numbers (<c>1.5.5</c>, <c>1e-3</c>) and compact
    /// arc flags (<c>a1 1 0 00 1 1</c>).
    /// </param>
    /// <param name="fillRule">The fill rule.</param>
    /// <exception cref="FormatException">The data is not valid path data; the message gives the position.</exception>
    public static VectorPath Parse(string data, FillRule fillRule = FillRule.NonZero)
    {
        ArgumentNullException.ThrowIfNull(data);
        var builder = new PathBuilder { FillRule = fillRule };
        PathData.Parse(data, builder);
        return builder.ToPath();
    }

    /// <summary>The same geometry with a different <see cref="ViewBox"/>. Shares the geometry and its cached rasterisations.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The box has no area or is not finite.</exception>
    public VectorPath WithViewBox(Rect viewBox)
    {
        if (!(viewBox.Width > 0 && viewBox.Height > 0 && float.IsFinite(viewBox.X) && float.IsFinite(viewBox.Y) &&
              float.IsFinite(viewBox.Width) && float.IsFinite(viewBox.Height)))
            throw new ArgumentOutOfRangeException(nameof(viewBox), "A view box must be finite and have an area.");
        return viewBox == ViewBox ? this : new VectorPath(this, viewBox, MirroredWhenRightToLeft);
    }

    /// <summary>The same geometry with <see cref="MirroredWhenRightToLeft"/> set as given. Shares the geometry and its cached rasterisations.</summary>
    public VectorPath WithMirroredWhenRightToLeft(bool mirrored = true) =>
        mirrored == MirroredWhenRightToLeft ? this : new VectorPath(this, ViewBox, mirrored);

    /// <summary>The same geometry with another fill rule.</summary>
    public VectorPath WithFillRule(FillRule fillRule) =>
        fillRule == FillRule ? this : new VectorPath(_verbs, _points, fillRule, ViewBox, MirroredWhenRightToLeft, _layers, _color);

    /// <summary>Whether a point in path units lies inside the path's fill.</summary>
    public bool Contains(Point point)
    {
        float maxDim = MathF.Max(Bounds.Width, Bounds.Height);
        float tolerance = maxDim > 0 ? Math.Clamp(maxDim * 0.002f, 1e-4f, 0.25f) : 0.25f;
        return Contains(point, tolerance);
    }

    internal bool Contains(Point point, float tolerance)
    {
        if (IsEmpty || !float.IsFinite(point.X) || !float.IsFinite(point.Y))
            return false;
        Rect bounds = Bounds;
        if (point.X < bounds.X || point.X > bounds.Right || point.Y < bounds.Y || point.Y > bounds.Bottom)
            return false;

        if (_color is Graphics.ColorPath colorPath)
        {
            for (int i = 0; i < colorPath.Shapes.Length; i++)
            {
                colorPath.GetShape(this, i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates);
                if (Graphics.PathHitTest.Contains(verbs, coordinates, colorPath.Shapes[i].FillRule, point.X, point.Y, tolerance))
                    return true;
            }

            return false;
        }

        if (_layers is not null)
        {
            for (int i = 0; i < LayerCount; i++)
            {
                GetLayer(i, out ReadOnlySpan<byte> verbs, out ReadOnlySpan<float> coordinates, out byte alpha);
                if (alpha > 0 && Graphics.PathHitTest.Contains(verbs, coordinates, FillRule, point.X, point.Y, tolerance))
                    return true;
            }

            return false;
        }

        return Graphics.PathHitTest.Contains(_verbs, _points, FillRule, point.X, point.Y, tolerance);
    }

    /// <summary>Whether two paths have the same geometry (see the remarks on <see cref="VectorPath"/>), regardless of view box and mirroring.</summary>
    internal bool GeometryEquals(VectorPath other) =>
        ReferenceEquals(_points, other._points) && FillRule == other.FillRule && ColorEquals(_color, other._color) ||
        GeometryHash == other.GeometryHash && FillRule == other.FillRule &&
        _verbs.AsSpan().SequenceEqual(other._verbs) &&
        MemoryMarshal.AsBytes(_points.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(other._points.AsSpan())) &&
        LayersEqual(_layers, other._layers) &&
        ColorEquals(_color, other._color);

    private static bool ColorEquals(IColorPath? a, IColorPath? b) =>
        ReferenceEquals(a, b) || (a is not null && b is not null && a.PaintEquals(b));

    /// <summary>Whether two paths have the same geometry, view box and mirroring.</summary>
    public bool Equals(VectorPath? other) =>
        other is not null && (ReferenceEquals(this, other) ||
            ViewBox == other.ViewBox && MirroredWhenRightToLeft == other.MirroredWhenRightToLeft && GeometryEquals(other));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is VectorPath other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)GeometryHash ^ (int)(GeometryHash >> 32);

    private static ulong ComputeHash(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> points, FillRule fillRule, Layer[]? layers, IColorPath? color)
    {
        // A 64-bit multiply-xorshift mix over the bytes, eight at a time: stable across processes (unlike HashCode).
        const ulong K = 0x9E37_79B9_7F4A_7C15;
        ulong h = (ulong)fillRule + 1;
        h = Mix(h, (ulong)verbs.Length);
        ReadOnlySpan<byte> bytes = verbs;
        for (int pass = 0; pass < 2; pass++)
        {
            int i = 0;
            for (; i + 8 <= bytes.Length; i += 8)
                h = Mix(h, MemoryMarshal.Read<ulong>(bytes.Slice(i)));
            ulong tail = 0;
            for (int shift = 0; i < bytes.Length; i++, shift += 8)
                tail |= (ulong)bytes[i] << shift;
            h = Mix(h, tail ^ ((ulong)bytes.Length << 56));
            bytes = MemoryMarshal.AsBytes(points);
        }

        if (layers is not null)
            foreach (Layer layer in layers)
                h = Mix(h, (ulong)(uint)layer.VerbEnd | (ulong)layer.Alpha << 32 | (ulong)(uint)layer.PointEnd << 40);
        if (color is not null)
            h = Mix(h, color.PaintHash);
        return h;

        static ulong Mix(ulong h, ulong v)
        {
            h ^= v * K;
            h = (h ^ (h >> 29)) * 0xBF58_476D_1CE4_E5B9;
            return h ^ (h >> 32);
        }
    }

    private static Rect ComputeBounds(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> p)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        float x = 0, y = 0, startX = 0, startY = 0;
        int c = 0;
        foreach (byte verb in verbs)
        {
            switch ((OutlineVerb)verb)
            {
                case OutlineVerb.MoveTo:
                    x = startX = p[c];
                    y = startY = p[c + 1];
                    c += 2;
                    break;
                case OutlineVerb.LineTo:
                    Add(x, y);
                    x = p[c];
                    y = p[c + 1];
                    Add(x, y);
                    c += 2;
                    break;
                case OutlineVerb.QuadTo:
                    Add(x, y);
                    QuadExtent(x, p[c], p[c + 2], ref minX, ref maxX);
                    QuadExtent(y, p[c + 1], p[c + 3], ref minY, ref maxY);
                    x = p[c + 2];
                    y = p[c + 3];
                    Add(x, y);
                    c += 4;
                    break;
                case OutlineVerb.CubicTo:
                    Add(x, y);
                    CubicExtent(x, p[c], p[c + 2], p[c + 4], ref minX, ref maxX);
                    CubicExtent(y, p[c + 1], p[c + 3], p[c + 5], ref minY, ref maxY);
                    x = p[c + 4];
                    y = p[c + 5];
                    Add(x, y);
                    c += 6;
                    break;
                default:
                    Add(x, y);
                    x = startX;
                    y = startY;
                    Add(x, y);
                    break;
            }
        }

        return minX > maxX ? default : new Rect(minX, minY, maxX - minX, maxY - minY);

        void Add(float px, float py)
        {
            minX = MathF.Min(minX, px);
            maxX = MathF.Max(maxX, px);
            minY = MathF.Min(minY, py);
            maxY = MathF.Max(maxY, py);
        }
    }

    /// <summary>Widens a range by the interior extremum of one coordinate of a quadratic curve.</summary>
    private static void QuadExtent(float a, float b, float c, ref float min, ref float max)
    {
        float d = a - 2 * b + c;
        if (d == 0)
            return;
        float t = (a - b) / d;
        if (t > 0 && t < 1)
        {
            float mt = 1 - t;
            float v = mt * mt * a + 2 * mt * t * b + t * t * c;
            min = MathF.Min(min, v);
            max = MathF.Max(max, v);
        }
    }

    /// <summary>Widens a range by the interior extrema of one coordinate of a cubic curve.</summary>
    private static void CubicExtent(float a, float b, float c, float d, ref float min, ref float max)
    {
        // The derivative over 3 is qa t² + qb t + qc.
        double qa = -a + 3.0 * b - 3.0 * c + d;
        double qb = 2.0 * (a - 2.0 * b + c);
        double qc = b - (double)a;
        if (Math.Abs(qa) < 1e-12)
        {
            if (Math.Abs(qb) > 1e-12)
                Extremum(-qc / qb, ref min, ref max);
            return;
        }

        double disc = qb * qb - 4 * qa * qc;
        if (disc < 0)
            return;
        double root = Math.Sqrt(disc);
        Extremum((-qb + root) / (2 * qa), ref min, ref max);
        Extremum((-qb - root) / (2 * qa), ref min, ref max);

        void Extremum(double t, ref float lo, ref float hi)
        {
            if (!(t > 0 && t < 1))
                return;
            double mt = 1 - t;
            float v = (float)(mt * mt * mt * a + 3 * mt * mt * t * b + 3 * mt * t * t * c + t * t * t * d);
            lo = MathF.Min(lo, v);
            hi = MathF.Max(hi, v);
        }
    }
}
