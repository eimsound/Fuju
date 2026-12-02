using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>Where an outline goes, contour by contour, in device pixels: the stroker writes its polygons into one.</summary>
internal interface IOutlineSink
{
    /// <summary>Starts a contour at a point, closing the current one.</summary>
    void MoveTo(float x, float y);

    /// <summary>Adds a straight line from the current point.</summary>
    void LineTo(float x, float y);

    /// <summary>Closes the current contour.</summary>
    void Close();
}

/// <summary>
/// Turns a path into the triangles of a <see cref="PathFill"/>: its curves flattened in device pixels and each contour
/// made a fan of triangles from its first point, piece by piece (see <see cref="PathPiece"/>).
/// </summary>
/// <remarks>
/// A fan covers every point of the plane as many times, with signs, as the contour winds around it, so filling the fans
/// of every contour by the non-zero or even-odd rule fills the path by that rule. Points are made relative to the top
/// left of what they cover by <see cref="Finish"/>.
/// </remarks>
internal sealed class PathTriangulator : IOutlineSink
{
    /// <summary>How far a flattened curve may stray from the curve, in device pixels: well inside a sample's spacing.</summary>
    private const float Tolerance = 1f / 16;

    private Point[] _points = new Point[256];
    private int _count;
    private PathPiece[] _pieces = new PathPiece[4];
    private int[] _tags = new int[4];
    private int _pieceCount;
    private int _pieceStart;
    private float _startX, _startY;   // the current contour's first point, the centre of its fan
    private float _lastX, _lastY;     // the current point
    private int _contourPoints;       // points of the current contour so far; zero when none is open
    private float _minX, _minY, _maxX, _maxY;

    /// <summary>The triangles' points, three to a triangle, after <see cref="Finish"/> relative to <see cref="Bounds"/>.</summary>
    public ReadOnlySpan<Point> Points => _points.AsSpan(0, _count);

    /// <summary>The pieces the points belong to, in order.</summary>
    public ReadOnlySpan<PathPiece> Pieces => _pieces.AsSpan(0, _pieceCount);

    /// <summary>What each piece was ended with as its tag, in the same order.</summary>
    public ReadOnlySpan<int> Tags => _tags.AsSpan(0, _pieceCount);

    /// <summary>What the triangles cover, in the coordinates they were made in; empty if there are none.</summary>
    public Rect Bounds { get; private set; }

    /// <summary>Starts a new set of pieces.</summary>
    public void Reset()
    {
        _count = 0;
        _pieceCount = 0;
        _pieceStart = 0;
        _contourPoints = 0;
        _lastX = _lastY = _startX = _startY = 0;
        _minX = _minY = float.PositiveInfinity;
        _maxX = _maxY = float.NegativeInfinity;
        Bounds = default;
    }

    /// <summary>Ends the piece made since the last one, at an alpha; a piece without a triangle is left out.</summary>
    public void EndPiece(bool evenOdd, float alpha) => EndPiece(new PathPiece(0, evenOdd, alpha), 0);

    /// <summary>
    /// Ends the piece made since the last one, as <paramref name="piece"/> with its number of points, and a tag that says
    /// which it is; a piece without a triangle is left out.
    /// </summary>
    public void EndPiece(PathPiece piece, int tag)
    {
        _contourPoints = 0;
        int count = _count - _pieceStart;
        if (count == 0)
            return;
        if (_pieceCount == _pieces.Length)
        {
            Array.Resize(ref _pieces, _pieces.Length * 2);
            Array.Resize(ref _tags, _pieces.Length);
        }

        piece.VertexCount = (uint)count;
        _tags[_pieceCount] = tag;
        _pieces[_pieceCount++] = piece;
        _pieceStart = _count;
    }

    /// <summary>
    /// Adds the contours of commands and coordinates (see <see cref="VectorPath.Commands"/>), each point mapped to
    /// <c>(sx · x + ox, s · y + oy)</c>.
    /// </summary>
    public void Append(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> p, float sx, float s, float ox, float oy)
    {
        int c = 0;
        foreach (byte verb in verbs)
        {
            switch ((OutlineVerb)verb)
            {
                case OutlineVerb.MoveTo:
                    MoveTo(sx * p[c] + ox, s * p[c + 1] + oy);
                    c += 2;
                    break;
                case OutlineVerb.LineTo:
                    LineTo(sx * p[c] + ox, s * p[c + 1] + oy);
                    c += 2;
                    break;
                case OutlineVerb.QuadTo:
                    QuadTo(sx * p[c] + ox, s * p[c + 1] + oy, sx * p[c + 2] + ox, s * p[c + 3] + oy);
                    c += 4;
                    break;
                case OutlineVerb.CubicTo:
                    CubicTo(sx * p[c] + ox, s * p[c + 1] + oy, sx * p[c + 2] + ox, s * p[c + 3] + oy, sx * p[c + 4] + ox, s * p[c + 5] + oy);
                    c += 6;
                    break;
                default:
                    Close();
                    break;
            }
        }

        Close();
    }

    public void MoveTo(float x, float y)
    {
        _startX = _lastX = x;
        _startY = _lastY = y;
        _contourPoints = 1;
        Include(x, y);
    }

    public void LineTo(float x, float y)
    {
        if (_contourPoints == 0)
            MoveTo(_lastX, _lastY); // A line after a close starts where the closed contour did.
        if (_contourPoints >= 2)
            Triangle(_startX, _startY, _lastX, _lastY, x, y);
        _lastX = x;
        _lastY = y;
        _contourPoints++;
        Include(x, y);
    }

    public void Close()
    {
        if (_contourPoints > 0)
        {
            _lastX = _startX;
            _lastY = _startY;
        }

        _contourPoints = 0;
    }

    private void QuadTo(float x1, float y1, float x2, float y2)
    {
        float x0 = _lastX, y0 = _lastY;
        // A chord over a parameter step h strays from the curve by at most |B''| h² / 8, with B'' = 2(P0 − 2P1 + P2).
        float ddx = x0 - 2 * x1 + x2, ddy = y0 - 2 * y1 + y2;
        int n = Segments(MathF.Sqrt(ddx * ddx + ddy * ddy) / (4 * Tolerance));
        for (int i = 1; i < n; i++)
        {
            float t = (float)i / n, mt = 1 - t;
            LineTo(mt * mt * x0 + 2 * mt * t * x1 + t * t * x2, mt * mt * y0 + 2 * mt * t * y1 + t * t * y2);
        }

        LineTo(x2, y2);
    }

    private void CubicTo(float x1, float y1, float x2, float y2, float x3, float y3)
    {
        float x0 = _lastX, y0 = _lastY;
        // B'' = 6((1 − t)(P0 − 2P1 + P2) + t(P1 − 2P2 + P3)) is largest at an end.
        float ax = x0 - 2 * x1 + x2, ay = y0 - 2 * y1 + y2;
        float bx = x1 - 2 * x2 + x3, by = y1 - 2 * y2 + y3;
        float m = 6 * MathF.Sqrt(MathF.Max(ax * ax + ay * ay, bx * bx + by * by));
        int n = Segments(m / (8 * Tolerance));
        for (int i = 1; i < n; i++)
        {
            float t = (float)i / n, mt = 1 - t;
            float a = mt * mt * mt, b = 3 * mt * mt * t, c = 3 * mt * t * t, d = t * t * t;
            LineTo(a * x0 + b * x1 + c * x2 + d * x3, a * y0 + b * y1 + c * y2 + d * y3);
        }

        LineTo(x3, y3);
    }

    /// <summary>The number of chords for a curve whose deviation per squared step is <paramref name="squared"/>.</summary>
    private static int Segments(float squared)
    {
        float n = MathF.Ceiling(MathF.Sqrt(squared));
        return n >= 1 ? n <= 1024 ? (int)n : 1024 : 1;
    }

    private void Triangle(float ax, float ay, float bx, float by, float cx, float cy)
    {
        float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (area == 0 || !float.IsFinite(area))
            return; // Covers no sample, or is not a triangle at all.
        if (_points.Length - _count < 3)
            Array.Resize(ref _points, _points.Length * 2);
        _points[_count++] = new Point(ax, ay);
        _points[_count++] = new Point(bx, by);
        _points[_count++] = new Point(cx, cy);
    }

    private void Include(float x, float y)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y))
            return;
        _minX = MathF.Min(_minX, x);
        _minY = MathF.Min(_minY, y);
        _maxX = MathF.Max(_maxX, x);
        _maxY = MathF.Max(_maxY, y);
    }

    /// <summary>
    /// Ends the last piece if it is open and makes every point relative to the top-left of <see cref="Bounds"/>, which it
    /// sets to what the triangles cover grown by <paramref name="margin"/> on every side, grown to hold
    /// <paramref name="extent"/> if that is not empty.
    /// </summary>
    public void Finish(Rect extent = default, float margin = 0)
    {
        if (_count == 0)
        {
            Bounds = default;
            return;
        }

        float minX = _minX - margin, minY = _minY - margin, maxX = _maxX + margin, maxY = _maxY + margin;
        if (!extent.IsEmpty)
        {
            minX = MathF.Min(minX, extent.X);
            minY = MathF.Min(minY, extent.Y);
            maxX = MathF.Max(maxX, extent.Right);
            maxY = MathF.Max(maxY, extent.Bottom);
        }

        Span<Point> points = _points.AsSpan(0, _count);
        for (int i = 0; i < points.Length; i++)
            points[i] = new Point(points[i].X - minX, points[i].Y - minY);
        Bounds = new Rect(minX, minY, maxX - minX, maxY - minY);
    }
}

/// <summary>
/// A path's triangles at one device scale, relative to its point (0, 0): what <see cref="PathFill"/> needs, kept with the
/// path (<see cref="VectorPath.Mesh"/>) for its next paint at that scale. Painted at another scale, the path's mesh is
/// made again in the same arrays, so a scale that changes every frame allocates nothing once they have grown.
/// </summary>
internal sealed class PathMesh
{
    private int[] _tags = [];
    private PathPiece[] _pieces = [];
    private Point[] _points = [];
    private int _pieceCount;
    private int _pointCount;

    /// <summary>The device pixels per path unit.</summary>
    public float Scale { get; private set; }

    /// <summary>Whether x was negated.</summary>
    public bool Mirrored { get; private set; }

    /// <summary>The stroke, or a zero width for a fill.</summary>
    public StrokeStyle Stroke { get; private set; }

    /// <summary>What the triangles cover, in device pixels from the path's point (0, 0).</summary>
    public Rect Bounds { get; private set; }

    /// <summary>The pieces.</summary>
    public ReadOnlySpan<PathPiece> Pieces => _pieces.AsSpan(0, _pieceCount);

    /// <summary>The triangles' points, relative to the top-left corner of <see cref="Bounds"/>.</summary>
    public ReadOnlySpan<Point> Points => _points.AsSpan(0, _pointCount);

    /// <summary>The pieces' tags (see <see cref="PathTriangulator.Tags"/>).</summary>
    public ReadOnlySpan<int> Tags => _tags.AsSpan(0, _pieceCount);

    /// <summary>Whether the mesh was made for a scale, mirroring and stroke.</summary>
    public bool Matches(float scale, bool mirrored, in StrokeStyle stroke) =>
        Scale == scale && Mirrored == mirrored && Stroke.Equals(stroke);

    /// <summary>Keeps what a triangulator made for a scale, mirroring and stroke.</summary>
    public void Set(float scale, bool mirrored, in StrokeStyle stroke, PathTriangulator triangles)
    {
        Scale = scale;
        Mirrored = mirrored;
        Stroke = stroke;
        Bounds = triangles.Bounds;
        ReadOnlySpan<PathPiece> pieces = triangles.Pieces;
        ReadOnlySpan<Point> points = triangles.Points;
        if (_pieces.Length < pieces.Length)
        {
            _pieces = new PathPiece[pieces.Length];
            _tags = new int[pieces.Length];
        }

        triangles.Tags.CopyTo(_tags);
        if (_points.Length < points.Length)
            _points = new Point[points.Length];
        pieces.CopyTo(_pieces);
        points.CopyTo(_points);
        _pieceCount = pieces.Length;
        _pointCount = points.Length;
    }
}
