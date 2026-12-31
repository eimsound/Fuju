using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>
/// Turns the stroke of a path into a fill outline for <see cref="OutlineRasterizer"/>, in device pixels.
/// </summary>
/// <remarks>
/// <para>
/// The outline is SVG's stroke shape (SVG 2, "Computing the shape of a stroke") built as a union rather than as one
/// offset contour: the path is flattened in device space, and every line of it contributes the rectangle it sweeps,
/// every vertex between two lines a join piece on the outer side of the turn (a pie slice for a round join, the
/// miter or bevel triangle otherwise), and every open end its cap. Every piece is emitted as its own contour with
/// the same orientation, so their union is exactly what the non-zero rule fills, and the rasteriser's exact pass
/// resolves the pixels where pieces overlap. This sidesteps the hard parts of offsetting (inner loops at sharp
/// turns, curves whose radius is smaller than half the width, cusps) at the cost of more contours.
/// </para>
/// <para>
/// Every vertex of the outline is a point of the flattened path (its anchor) plus an offset whose length is a multiple of
/// the half width, and both reach the sink (<see cref="IOutlineSink.MoveTo(float, float, float, float)"/>). So an outline
/// made at one scale is the outline at another, with the same half width, by scaling the anchors alone, as long as the
/// choices that depend on the path's length in pixels still hold: what <see cref="Stroke"/> returns says how far.
/// </para>
/// <para>
/// Vertices that come from flattening a curve never get the path's join: they belong to a smooth curve, whose stroke
/// has no corners there. Where the curve bends gently the lines on both sides are merged into one strip; where it
/// bends more tightly than half the width, each vertex gets a disc, which makes the stroke there exactly the set of
/// points within half the width of the curve.
/// </para>
/// </remarks>
internal sealed class PathStroker : IPathStroker
{
    /// <summary>How far, in device pixels, a flattened curve may deviate from the curve before it is stroked.</summary>
    private const float Tolerance = 1f / 64;

    private float[] _line = new float[256];   // x, y pairs of the current subpath, flattened, in device space
    private bool[] _smooth = new bool[128];   // per point: it lies inside a curve
    private int _count;
    private bool _hadSegment;                 // the current subpath has a line or curve, perhaps of no length
    private readonly float[] _polygon = new float[4 * 80]; // anchor x, anchor y, offset x, offset y per vertex
    private float[] _dirs = new float[64];     // per line: its unit direction
    private float[] _lengths = new float[32];  // per line: its length
    private bool[] _merges = new bool[32];     // per vertex: the strip runs on through it
    private float[] _scratch = new float[128];
    private float[] _source = new float[256];  // x, y pairs of a subpath being cut into dashes
    private bool[] _sourceSmooth = new bool[128];
    private float[] _head = new float[64];     // x, y pairs of the dash a closed subpath starts with, until the subpath's end is known
    private bool[] _headSmooth = new bool[32];
    private float _directionX = 1, _directionY; // where the path runs at the start of the subpath or dash in _line
    private float _mergeRatio;                 // the largest h · turn / length of a vertex the strips run through

    /// <summary>Feeds the stroke outline of a path, mapped by <paramref name="transform"/>, into <paramref name="sink"/>.</summary>
    /// <param name="sink">A rasteriser between <c>Begin</c> (with the identity transform) and <c>Finish</c>.</param>
    /// <param name="verbs">The path's commands (<see cref="VectorPath.Commands"/>).</param>
    /// <param name="p">The path's coordinates (<see cref="VectorPath.Coordinates"/>).</param>
    /// <param name="transform">The map from path units to device pixels; a uniform scale with an optional horizontal mirror.</param>
    /// <param name="halfWidth">Half the stroke width, in device pixels.</param>
    /// <param name="join">The join.</param>
    /// <param name="cap">The cap.</param>
    /// <param name="miterLimit">The miter limit, as SVG's <c>stroke-miterlimit</c>: the largest ratio of miter length to stroke width.</param>
    /// <param name="dash">The dashes, or <see langword="null"/> for a solid stroke.</param>
    /// <param name="dashScale">The device pixels per unit of the dashes' lengths.</param>
    /// <returns>
    /// The range of factors f by which the anchors may be scaled, with the offsets scaled by g, for the outline to stay the
    /// stroke of the path so scaled at g times the half width: f / g down to where a strip that runs through a gentle turn
    /// would fold, and f no higher than 1 when a curve was flattened (its chords would show). A dashed stroke holds at its
    /// own scale only.
    /// </returns>
    public (float Min, float Max) Stroke(IOutlineSink sink, ReadOnlySpan<byte> verbs, ReadOnlySpan<float> p, in OutlineTransform transform, float halfWidth, StrokeJoin join, StrokeCap cap, float miterLimit, DashPattern? dash, float dashScale)
    {
        if (!(halfWidth > 0))
            return (1, 1);
        if (dash is { IsSolid: true })
            dash = null;
        float scale = dashScale;
        bool curved = false;
        _mergeRatio = 0;
        int c = 0;
        bool closed = false;
        _count = 0;
        _hadSegment = false;
        float x = 0, y = 0;
        foreach (byte verb in verbs)
        {
            switch ((OutlineVerb)verb)
            {
                case OutlineVerb.MoveTo:
                    Flush(sink, closed, halfWidth, join, cap, miterLimit, dash, scale);
                    closed = false;
                    Map(transform, p[c], p[c + 1], out x, out y);
                    Add(x, y, false);
                    c += 2;
                    break;
                case OutlineVerb.LineTo:
                    _hadSegment = true;
                    Map(transform, p[c], p[c + 1], out x, out y);
                    Add(x, y, false);
                    c += 2;
                    break;
                case OutlineVerb.QuadTo:
                {
                    _hadSegment = true;
                    curved = true;
                    Map(transform, p[c], p[c + 1], out float x1, out float y1);
                    Map(transform, p[c + 2], p[c + 3], out float x2, out float y2);
                    float ddx = x - 2 * x1 + x2, ddy = y - 2 * y1 + y2;
                    int n = Segments(MathF.Sqrt(ddx * ddx + ddy * ddy) / (4 * Tolerance));
                    for (int i = 1; i < n; i++)
                    {
                        float t = (float)i / n, mt = 1 - t;
                        Add(mt * mt * x + 2 * mt * t * x1 + t * t * x2, mt * mt * y + 2 * mt * t * y1 + t * t * y2, true);
                    }

                    Add(x2, y2, false);
                    x = x2;
                    y = y2;
                    c += 4;
                    break;
                }

                case OutlineVerb.CubicTo:
                {
                    _hadSegment = true;
                    curved = true;
                    Map(transform, p[c], p[c + 1], out float x1, out float y1);
                    Map(transform, p[c + 2], p[c + 3], out float x2, out float y2);
                    Map(transform, p[c + 4], p[c + 5], out float x3, out float y3);
                    float ax = x - 2 * x1 + x2, ay = y - 2 * y1 + y2;
                    float bx = x1 - 2 * x2 + x3, by = y1 - 2 * y2 + y3;
                    float m = 6 * MathF.Sqrt(MathF.Max(ax * ax + ay * ay, bx * bx + by * by));
                    int n = Segments(m / (8 * Tolerance));
                    for (int i = 1; i < n; i++)
                    {
                        float t = (float)i / n, mt = 1 - t;
                        float a = mt * mt * mt, b = 3 * mt * mt * t, cc = 3 * mt * t * t, d = t * t * t;
                        Add(a * x + b * x1 + cc * x2 + d * x3, a * y + b * y1 + cc * y2 + d * y3, true);
                    }

                    Add(x3, y3, false);
                    x = x3;
                    y = y3;
                    c += 6;
                    break;
                }

                default:
                    closed = true;
                    Flush(sink, closed, halfWidth, join, cap, miterLimit, dash, scale);
                    closed = false;
                    break;
            }
        }

        Flush(sink, closed, halfWidth, join, cap, miterLimit, dash, scale);
        return dash is not null ? (1, 1) : (_mergeRatio, curved ? 1 : float.PositiveInfinity);
    }

    private static void Map(in OutlineTransform t, float x, float y, out float dx, out float dy)
    {
        dx = t.M11 * x + t.M21 * y + t.OffsetX;
        dy = t.M12 * x + t.M22 * y + t.OffsetY;
    }

    private static int Segments(float squared)
    {
        float n = MathF.Ceiling(MathF.Sqrt(squared));
        return !(n <= 1024) ? 1024 : n < 1 ? 1 : (int)n;
    }

    private void Add(float x, float y, bool smooth)
    {
        if (_count > 0 && _line[2 * _count - 2] == x && _line[2 * _count - 1] == y)
        {
            _smooth[_count - 1] &= smooth;
            return;
        }

        if (2 * _count + 2 > _line.Length)
        {
            Array.Resize(ref _line, _line.Length * 2);
            Array.Resize(ref _smooth, _smooth.Length * 2);
        }

        _line[2 * _count] = x;
        _line[2 * _count + 1] = y;
        _smooth[_count] = smooth;
        _count++;
    }

    /// <summary>Strokes the subpath gathered so far, cut into dashes if there is a pattern, and starts the next one where it ended.</summary>
    private void Flush(IOutlineSink sink, bool closed, float h, StrokeJoin join, StrokeCap cap, float miterLimit, DashPattern? dash, float scale)
    {
        if (dash is null || _count == 0)
        {
            FlushLine(sink, closed, h, join, cap, miterLimit);
            return;
        }

        // A move alone, a pattern too fine to see, or a scale that is not one: stroke it whole.
        float period = dash.Length * scale;
        if (_count < 2 && !closed || !(period >= 0.25f) || !float.IsFinite(period))
        {
            FlushLine(sink, closed, h, join, cap, miterLimit);
            return;
        }

        int count = _count;
        if (closed && count > 1)
            count++;
        if (_source.Length < 2 * count)
        {
            Array.Resize(ref _source, Math.Max(2 * count, _source.Length * 2));
            Array.Resize(ref _sourceSmooth, _source.Length / 2);
        }

        Array.Copy(_line, _source, 2 * _count);
        Array.Copy(_smooth, _sourceSmooth, _count);
        if (count > _count)
        {
            _source[2 * _count] = _source[0];
            _source[2 * _count + 1] = _source[1];
            _sourceSmooth[_count] = false;
        }

        if (count < 2)
        {
            FlushLine(sink, closed, h, join, cap, miterLimit);
            return;
        }

        // Where the pattern stands at the start: the offset, taken modulo the period, is how far into it we are.
        ReadOnlySpan<float> intervals = dash.Intervals;
        float phase = dash.Offset * scale % period;
        if (phase < 0)
            phase += period;
        int index = 0;
        while (phase > intervals[index] * scale)
        {
            phase -= intervals[index] * scale;
            if (++index == intervals.Length)
            {
                index = 0; // Rounding left the phase past the last interval.
                phase = 0;
            }
        }

        float remaining = intervals[index] * scale - phase; // What is left of the current interval.
        bool on = (index & 1) == 0;
        _count = 0;
        _hadSegment = false;
        if (on)
        {
            Direct(_source[2] - _source[0], _source[3] - _source[1]);
            Add(_source[0], _source[1], false);
            _hadSegment = true;
        }

        // The dash a closed subpath starts with goes on from the one it ends with, if both are on: it waits until then.
        bool startsOn = closed && on;
        int head = 0;
        float headX = _directionX, headY = _directionY;

        for (int i = 1; i < count; i++)
        {
            float x0 = _source[2 * i - 2], y0 = _source[2 * i - 1], x1 = _source[2 * i], y1 = _source[2 * i + 1];
            float dx = x1 - x0, dy = y1 - y0;
            float length = MathF.Sqrt(dx * dx + dy * dy);
            float along = 0;
            while (length - along > remaining)
            {
                along += remaining;
                float t = along / length;
                float px = x0 + dx * t, py = y0 + dy * t;
                if (on)
                {
                    Add(px, py, false);
                    if (startsOn && head == 0)
                        head = KeepHead();
                    else
                        FlushLine(sink, false, h, join, cap, miterLimit);
                }
                else
                {
                    _count = 0;
                    Direct(dx, dy);
                    Add(px, py, false);
                    _hadSegment = true;
                }

                on = !on;
                index = (index + 1) % intervals.Length;
                remaining = intervals[index] * scale;
            }

            remaining -= length - along;
            if (on)
                Add(x1, y1, _sourceSmooth[i]);
        }

        if (head > 0)
        {
            if (!on)
            {
                _count = 0;
                _directionX = headX;
                _directionY = headY;
            }

            for (int i = 0; i < head; i++)
                Add(_head[2 * i], _head[2 * i + 1], _headSmooth[i]);
            _hadSegment = true;
            on = true;
        }

        // A closed subpath that one dash covers is stroked closed.
        if (on)
            FlushLine(sink, startsOn && head == 0, h, join, cap, miterLimit);
        _count = 0;
        _hadSegment = false;
        _directionX = 1;
        _directionY = 0;
    }

    private void Direct(float dx, float dy)
    {
        float length = MathF.Sqrt(dx * dx + dy * dy);
        (_directionX, _directionY) = length > 0 ? (dx / length, dy / length) : (1, 0);
    }

    /// <summary>Moves the dash gathered so far to <see cref="_head"/> and returns how many points it has.</summary>
    private int KeepHead()
    {
        int count = _count;
        if (_headSmooth.Length < count)
        {
            _headSmooth = new bool[Math.Max(count, _headSmooth.Length * 2)];
            _head = new float[2 * _headSmooth.Length];
        }

        Array.Copy(_line, _head, 2 * count);
        Array.Copy(_smooth, _headSmooth, count);
        _count = 0;
        _hadSegment = false;
        return count;
    }

    /// <summary>Strokes the subpath gathered so far as it is and starts the next one where it ended.</summary>
    private void FlushLine(IOutlineSink sink, bool closed, float h, StrokeJoin join, StrokeCap cap, float miterLimit)
    {
        int n = _count;
        if (n == 0)
            return;
        ReadOnlySpan<float> pts = _line;
        if (closed && n > 1 && pts[0] == pts[2 * n - 2] && pts[1] == pts[2 * n - 1])
            n--; // The closing line has no length.

        if (n == 1)
        {
            // A dash of no length draws its caps, facing along the path. So does a subpath of no length ("M x y Z", or a
            // line to its own start), facing along x as SVG says. A move alone draws nothing.
            float x = pts[0], y = pts[1];
            if (closed || _hadSegment)
            {
                if (cap == StrokeCap.Round)
                    Circle(sink, x, y, h);
                else if (cap == StrokeCap.Square)
                {
                    float ax = _directionX * h, ay = _directionY * h, bx = -ay, by = ax;
                    Polygon(sink, [x, y, -ax - bx, -ay - by, x, y, ax - bx, ay - by, x, y, ax + bx, ay + by, x, y, bx - ax, by - ay]);
                }
            }

            _count = 0;
            _hadSegment = false;
            return;
        }

        // Lines that meet at a vertex where the stroke has no corner (inside a curve, or turning by less than about
        // two degrees) and bends gently enough (its radius there at least the half width) are merged into one strip:
        // their offset lines on both sides, meeting at the miter points, which for such small turns are the offset
        // curve itself. That keeps a stroked curve to a few contours whose neighbouring pieces do not overlap. Every
        // other vertex ends a strip and gets its join piece.
        int segments = closed ? n : n - 1;
        EnsureSegments(segments);
        for (int i = 0; i < segments; i++)
        {
            int j = (i + 1) % n;
            float dx = pts[2 * j] - pts[2 * i], dy = pts[2 * j + 1] - pts[2 * i + 1];
            float length = MathF.Sqrt(dx * dx + dy * dy);
            _dirs[2 * i] = dx / length;
            _dirs[2 * i + 1] = dy / length;
            _lengths[i] = length;
        }

        // Vertex v joins line v - 1 and line v; for an open subpath only vertices 1 to n - 2 are between two lines.
        int firstVertex = closed ? 0 : 1, lastVertex = closed ? n - 1 : n - 2;
        int breaks = 0, firstBreak = -1;
        for (int v = firstVertex; v <= lastVertex; v++)
        {
            _merges[v] = Merges(v, segments, h);
            if (!_merges[v])
            {
                breaks++;
                if (firstBreak < 0)
                    firstBreak = v;
            }
        }

        if (closed && breaks == 0)
        {
            Ring(sink, n, h);
        }
        else
        {
            // Strips run from one break (or the open start) to the next (or the open end).
            int start = closed ? firstBreak : 0;
            int total = closed ? n : segments;
            int done = 0;
            while (done < total)
            {
                int count = 1;
                while (done + count < total)
                {
                    int vertex = (start + count) % n;
                    if (!closed && vertex > lastVertex || !_merges[vertex])
                        break;
                    count++;
                }

                Strip(sink, start, count, n, h);
                done += count;
                start = (start + count) % n;
            }

            for (int v = firstVertex; v <= lastVertex; v++)
            {
                if (_merges[v])
                    continue;
                // Inside a curve that bends more tightly than the half width, a whole disc: there the lines are
                // shorter than the stroke is wide, and the stroke is the set of points within h of the curve.
                if (_smooth[v])
                {
                    Circle(sink, pts[2 * v], pts[2 * v + 1], h);
                    continue;
                }

                int prev = (v - 1 + n) % n, next = (v + 1) % n;
                Join(sink, pts[2 * prev], pts[2 * prev + 1], pts[2 * v], pts[2 * v + 1], pts[2 * next], pts[2 * next + 1], h, join, miterLimit);
            }
        }

        if (!closed)
        {
            Cap(sink, pts[2], pts[3], pts[0], pts[1], h, cap);
            Cap(sink, pts[2 * n - 4], pts[2 * n - 3], pts[2 * n - 2], pts[2 * n - 1], h, cap);
        }

        _count = 0;
        _hadSegment = false;
    }

    /// <summary>Whether the strip may run on through vertex v (see <see cref="Flush"/>).</summary>
    private bool Merges(int v, int segments, float h)
    {
        int a = (v - 1 + segments) % segments, b = v % segments;
        float dot = _dirs[2 * a] * _dirs[2 * b] + _dirs[2 * a + 1] * _dirs[2 * b + 1];
        if (!_smooth[v] && dot < 0.9994f)
            return false;
        // A turn of more than 20 degrees ends the strip whatever the lengths: its miter point would stand out by
        // more than 1.5 % of the half width.
        float turn = MathF.Acos(Math.Clamp(dot, -1, 1));
        if (turn < 1e-4f)
            return true;
        float shorter = MathF.Min(_lengths[a], _lengths[b]);
        if (!(turn < 0.35f && shorter >= h * turn))
            return false;
        _mergeRatio = MathF.Max(_mergeRatio, h * turn / shorter);
        return true;
    }

    /// <summary>
    /// Sets vertex <paramref name="i"/> of <paramref name="poly"/> to the point at distance h from vertex v on one side (+1
    /// along the lines' normals, -1 against them), where the offsets of lines before and after meet: v and the offset.
    /// </summary>
    private void Offset(Span<float> poly, int i, int v, int before, int after, float h, int side)
    {
        float n1x = -_dirs[2 * before + 1], n1y = _dirs[2 * before];
        float n2x = -_dirs[2 * after + 1], n2y = _dirs[2 * after];
        float k = side * h / (1 + n1x * n2x + n1y * n2y);
        poly[4 * i] = _line[2 * v];
        poly[4 * i + 1] = _line[2 * v + 1];
        poly[4 * i + 2] = (n1x + n2x) * k;
        poly[4 * i + 3] = (n1y + n2y) * k;
    }

    /// <summary>One strip over <paramref name="count"/> lines from vertex <paramref name="start"/>.</summary>
    private void Strip(IOutlineSink sink, int start, int count, int n, float h)
    {
        Span<float> poly = Scratch(8 * (count + 1));
        int last = 2 * (count + 1) - 1;
        for (int i = 0; i <= count; i++)
        {
            int v = (start + i) % n;
            int before = i == 0 ? start : (start + i - 1) % n;
            int after = i == count ? (start + count - 1) % n : v;
            Offset(poly, i, v, before, after, h, 1);
            Offset(poly, last - i, v, before, after, h, -1);
        }

        Polygon(sink, poly);
    }

    /// <summary>A closed subpath without corners: its two offset loops, the outer one wound positively and the inner one the other way.</summary>
    private void Ring(IOutlineSink sink, int n, float h)
    {
        Span<float> both = Scratch(8 * n);
        Span<float> left = both.Slice(0, 4 * n), right = both.Slice(4 * n, 4 * n);
        for (int v = 0; v < n; v++)
        {
            int before = (v - 1 + n) % n;
            Offset(left, v, v, before, v, h, 1);
            Offset(right, v, v, before, v, h, -1);
        }

        float leftArea = SignedArea(left), rightArea = SignedArea(right);
        bool leftOuter = MathF.Abs(leftArea) >= MathF.Abs(rightArea);
        Contour(sink, leftOuter ? left : right, 1);
        Contour(sink, leftOuter ? right : left, -1);
    }

    private void EnsureSegments(int count)
    {
        if (_lengths.Length < count + 1)
        {
            int size = Math.Max(count + 1, _lengths.Length * 2);
            _lengths = new float[size];
            _dirs = new float[2 * size];
            _merges = new bool[size];
        }
    }

    private Span<float> Scratch(int floats)
    {
        if (_scratch.Length < floats)
            _scratch = new float[Math.Max(floats, _scratch.Length * 2)];
        return _scratch.AsSpan(0, floats);
    }

    /// <summary>The signed area of a polygon of (anchor, offset) vertices, each at anchor plus offset.</summary>
    private static float SignedArea(ReadOnlySpan<float> v)
    {
        int n = v.Length / 4;
        float area = 0;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xj = v[4 * j] + v[4 * j + 2], yj = v[4 * j + 1] + v[4 * j + 3];
            float xi = v[4 * i] + v[4 * i + 2], yi = v[4 * i + 1] + v[4 * i + 3];
            area += xj * yi - xi * yj;
        }

        return area;
    }

    /// <summary>Emits a closed polygon of (anchor, offset) vertices wound positively (<paramref name="sign"/> 1) or negatively (-1).</summary>
    private static void Contour(IOutlineSink sink, ReadOnlySpan<float> v, int sign)
    {
        int n = v.Length / 4;
        float area = SignedArea(v);
        if (area == 0)
            return;
        if (area * sign > 0)
        {
            sink.MoveTo(v[0], v[1], v[2], v[3]);
            for (int i = 1; i < n; i++)
                sink.LineTo(v[4 * i], v[4 * i + 1], v[4 * i + 2], v[4 * i + 3]);
        }
        else
        {
            sink.MoveTo(v[4 * n - 4], v[4 * n - 3], v[4 * n - 2], v[4 * n - 1]);
            for (int i = n - 2; i >= 0; i--)
                sink.LineTo(v[4 * i], v[4 * i + 1], v[4 * i + 2], v[4 * i + 3]);
        }

        sink.Close();
    }

    /// <summary>The join piece at vertex b between lines a-b and b-c, on the outer side of the turn.</summary>
    private void Join(IOutlineSink sink, float ax, float ay, float bx, float by, float cx, float cy, float h, StrokeJoin join, float miterLimit)
    {
        float ux = bx - ax, uy = by - ay, ul = MathF.Sqrt(ux * ux + uy * uy);
        float vx = cx - bx, vy = cy - by, vl = MathF.Sqrt(vx * vx + vy * vy);
        ux /= ul;
        uy /= ul;
        vx /= vl;
        vy /= vl;
        float cross = ux * vy - uy * vx, dot = ux * vx + uy * vy;
        if (MathF.Abs(cross) < 1e-6f && dot > 0)
            return; // Straight on: the rectangles meet exactly.

        // Normals of the two lines on the outer side.
        float s = cross > 0 ? -h : h;
        float n1x = -uy * s, n1y = ux * s, n2x = -vy * s, n2y = vx * s;
        switch (join)
        {
            case StrokeJoin.Round:
                if (dot < -0.99f)
                {
                    Circle(sink, bx, by, h);
                    return;
                }

                Wedge(sink, bx, by, n1x, n1y, n2x, n2y, h);
                return;
            case StrokeJoin.Miter:
                // The tip is where the two outer edges meet; its distance from b over h is sqrt(2 / (1 + dot)),
                // which is SVG's miter ratio (miter length over stroke width).
                if (1 + dot > 1e-6f && 2 / (1 + dot) <= miterLimit * miterLimit)
                {
                    float k = 1 / (1 + dot);
                    Polygon(sink, [bx, by, 0, 0, bx, by, n1x, n1y, bx, by, (n1x + n2x) * k, (n1y + n2y) * k, bx, by, n2x, n2y]);
                    return;
                }

                goto default;
            default:
                Polygon(sink, [bx, by, 0, 0, bx, by, n1x, n1y, bx, by, n2x, n2y]);
                return;
        }
    }

    /// <summary>The cap at the end b of a line from a.</summary>
    private void Cap(IOutlineSink sink, float ax, float ay, float bx, float by, float h, StrokeCap cap)
    {
        if (cap == StrokeCap.Butt)
            return;
        if (cap == StrokeCap.Round)
        {
            Circle(sink, bx, by, h);
            return;
        }

        float dx = bx - ax, dy = by - ay, l = MathF.Sqrt(dx * dx + dy * dy);
        dx = dx / l * h;
        dy = dy / l * h;
        float nx = -dy, ny = dx;
        Polygon(sink, [bx, by, nx, ny, bx, by, nx + dx, ny + dy, bx, by, dx - nx, dy - ny, bx, by, -nx, -ny]);
    }

    /// <summary>A pie slice of radius h at (x, y) from the offset n1 to the offset n2, the short way round.</summary>
    private void Wedge(IOutlineSink sink, float x, float y, float n1x, float n1y, float n2x, float n2y, float h)
    {
        float a1 = MathF.Atan2(n1y, n1x), a2 = MathF.Atan2(n2y, n2x);
        float sweep = a2 - a1;
        if (sweep > MathF.PI)
            sweep -= 2 * MathF.PI;
        else if (sweep < -MathF.PI)
            sweep += 2 * MathF.PI;
        int steps = ArcSteps(h, MathF.Abs(sweep));
        Span<float> poly = _polygon.AsSpan(0, 4 * (steps + 2));
        poly[0] = x;
        poly[1] = y;
        poly[2] = poly[3] = 0;
        for (int i = 0; i <= steps; i++)
        {
            float a = a1 + sweep * i / steps;
            // The points lie on the arc's chords; pushed out so the polygon's area matches the arc's (see Circle).
            float r = i == 0 || i == steps ? h : h * ChordScale(sweep / steps);
            poly[4 + 4 * i] = x;
            poly[5 + 4 * i] = y;
            poly[6 + 4 * i] = r * MathF.Cos(a);
            poly[7 + 4 * i] = r * MathF.Sin(a);
        }

        Polygon(sink, poly);
    }

    /// <summary>A circle of radius r, as a polygon.</summary>
    private void Circle(IOutlineSink sink, float x, float y, float r)
    {
        int steps = Math.Max(8, ArcSteps(r, 2 * MathF.PI));
        Span<float> poly = _polygon.AsSpan(0, 4 * steps);
        float scale = r * ChordScale(2 * MathF.PI / steps);
        for (int i = 0; i < steps; i++)
        {
            float a = 2 * MathF.PI * i / steps;
            poly[4 * i] = x;
            poly[4 * i + 1] = y;
            poly[4 * i + 2] = scale * MathF.Cos(a);
            poly[4 * i + 3] = scale * MathF.Sin(a);
        }

        Polygon(sink, poly);
    }

    /// <summary>
    /// The number of chords for an arc of radius r turning by angle that keeps each within the tolerance, at
    /// most 78 (the polygon buffer); a chord of angle θ deviates from its arc by r (1 − cos(θ/2)).
    /// </summary>
    private static int ArcSteps(float r, float angle)
    {
        float step = 2 * MathF.Acos(MathF.Max(-1, 1 - Tolerance / MathF.Max(r, Tolerance)));
        int steps = (int)MathF.Ceiling(angle / MathF.Max(step, 1e-3f));
        return Math.Clamp(steps, 1, 78);
    }

    /// <summary>
    /// How far out to put the vertices of a regular polygon so that its edges deviate from the circle evenly
    /// inside and outside (at most half the tolerance each way): the mean of the vertex and edge-midpoint radii is r.
    /// </summary>
    private static float ChordScale(float step) => 2 / (1 + MathF.Cos(step / 2));

    /// <summary>Emits a closed polygon with positive orientation, so that every piece adds to the winding number.</summary>
    private static void Polygon(IOutlineSink sink, ReadOnlySpan<float> xy) => Contour(sink, xy, 1);
}

/// <summary>Turns the stroke of a path into a fill outline; see <see cref="PathStroker"/>.</summary>
internal interface IPathStroker
{
    /// <summary>See <see cref="PathStroker.Stroke"/>.</summary>
    (float Min, float Max) Stroke(IOutlineSink sink, ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coordinates, in OutlineTransform transform, float halfWidth, StrokeJoin join, StrokeCap cap, float miterLimit, DashPattern? dash, float dashScale);
}

/// <summary>The shape of a stroke where two of its lines or curves meet at an angle (SVG <c>stroke-linejoin</c>).</summary>
public enum StrokeJoin : byte
{
    /// <summary>The outer edges are extended until they meet, unless that is farther than the miter limit allows; then as <see cref="Bevel"/>.</summary>
    Miter,

    /// <summary>A circular arc around the corner.</summary>
    Round,

    /// <summary>The corner is cut off by a straight line between the outer edges.</summary>
    Bevel,
}

/// <summary>The shape of the ends of an open stroke (SVG <c>stroke-linecap</c>).</summary>
public enum StrokeCap : byte
{
    /// <summary>The stroke ends square at the end point.</summary>
    Butt,

    /// <summary>A half circle around the end point.</summary>
    Round,

    /// <summary>A half square beyond the end point, as far as half the stroke width.</summary>
    Square,
}

/// <summary>
/// How a path is stroked: its width (zero for a fill), join, cap, miter limit and dashes, and whether the width and the
/// dashes are in the window's logical pixels instead of the path's units (<see cref="NonScaling"/>).
/// </summary>
internal readonly struct StrokeStyle(float width, StrokeJoin join, StrokeCap cap, float miterLimit, DashPattern? dash = null, bool nonScaling = false) : IEquatable<StrokeStyle>
{
    public float Width { get; } = width;

    public bool NonScaling { get; } = nonScaling;

    public StrokeJoin Join { get; } = join;

    public StrokeCap Cap { get; } = cap;

    public float MiterLimit { get; } = miterLimit;

    public DashPattern? Dash { get; } = dash is { IsSolid: true } ? null : dash;

    public bool Equals(StrokeStyle other) =>
        Width.Equals(other.Width) && Join == other.Join && Cap == other.Cap && MiterLimit.Equals(other.MiterLimit) && Equals(Dash, other.Dash) &&
        NonScaling == other.NonScaling;

    public override bool Equals(object? obj) => obj is StrokeStyle other && Equals(other);

    /// <summary>Whether <paramref name="other"/> is this stroke but perhaps for its width.</summary>
    public bool HasShapeOf(in StrokeStyle other) =>
        Join == other.Join && Cap == other.Cap && MiterLimit.Equals(other.MiterLimit) && Equals(Dash, other.Dash) && NonScaling == other.NonScaling;

    public override int GetHashCode() => HashCode.Combine(Width, (int)Join | ((int)Cap << 8) | (NonScaling ? 1 << 16 : 0), MiterLimit, Dash);
}
