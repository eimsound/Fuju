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

    /// <summary>Starts a contour at an anchor plus an offset (see <see cref="PathStroker"/>), closing the current one.</summary>
    void MoveTo(float anchorX, float anchorY, float offsetX, float offsetY) => MoveTo(anchorX + offsetX, anchorY + offsetY);

    /// <summary>Adds a straight line from the current point to an anchor plus an offset.</summary>
    void LineTo(float anchorX, float anchorY, float offsetX, float offsetY) => LineTo(anchorX + offsetX, anchorY + offsetY);
}

/// <summary>
/// Turns a path into the triangles of a <see cref="PathFill"/>: its curves flattened in device pixels and each contour
/// made a fan of triangles from its first point, piece by piece (see <see cref="PathPiece"/>).
/// </summary>
/// <remarks>
/// A fan covers every point of the plane as many times, with signs, as the contour winds around it, so filling the fans
/// of every contour by the non-zero or even-odd rule fills the path by that rule. Points are made relative to the top
/// left of what they cover by <see cref="Finish"/>. Started with <c>anchored</c>, it keeps each point's anchor and offset
/// apart as well (<see cref="Anchors"/>, <see cref="Offsets"/>), and keeps the triangles that cover nothing, so that the
/// same triangles placed with the anchors and the offsets scaled are the outline at another scale and width
/// (<see cref="PathMesh.TryRescale"/>).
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
    private Point _startAnchor, _startOffset, _lastAnchor, _lastOffset;
    private bool _anchored;
    private Point[] _anchors = [];
    private Point[] _offsets = [];
    private int _contourPoints;       // points of the current contour so far; zero when none is open
    private float _minX, _minY, _maxX, _maxY;

    /// <summary>The triangles' points, three to a triangle, after <see cref="Finish"/> relative to <see cref="Bounds"/>.</summary>
    public ReadOnlySpan<Point> Points => _points.AsSpan(0, _count);

    /// <summary>When started anchored, each point's anchor, in the coordinates it was made in (not moved by <see cref="Finish"/>).</summary>
    public ReadOnlySpan<Point> Anchors => _anchored ? _anchors.AsSpan(0, _count) : default;

    /// <summary>When started anchored, each point's offset from its anchor.</summary>
    public ReadOnlySpan<Point> Offsets => _anchored ? _offsets.AsSpan(0, _count) : default;

    /// <summary>The pieces the points belong to, in order.</summary>
    public ReadOnlySpan<PathPiece> Pieces => _pieces.AsSpan(0, _pieceCount);

    /// <summary>What each piece was ended with as its tag, in the same order.</summary>
    public ReadOnlySpan<int> Tags => _tags.AsSpan(0, _pieceCount);

    /// <summary>What the triangles cover, in the coordinates they were made in; empty if there are none.</summary>
    public Rect Bounds { get; private set; }

    /// <summary>Starts a new set of pieces; <paramref name="anchored"/> keeps anchors and offsets apart (see the remarks).</summary>
    public void Reset(bool anchored = false)
    {
        _anchored = anchored;
        _startAnchor = _startOffset = _lastAnchor = _lastOffset = default;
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

    public void MoveTo(float x, float y) => MoveTo(x, y, 0, 0);

    public void MoveTo(float anchorX, float anchorY, float offsetX, float offsetY)
    {
        _startAnchor = _lastAnchor = new Point(anchorX, anchorY);
        _startOffset = _lastOffset = new Point(offsetX, offsetY);
        _startX = _lastX = anchorX + offsetX;
        _startY = _lastY = anchorY + offsetY;
        _contourPoints = 1;
        Include(_startX, _startY);
    }

    public void LineTo(float x, float y) => LineTo(x, y, 0, 0);

    public void LineTo(float anchorX, float anchorY, float offsetX, float offsetY)
    {
        if (_contourPoints == 0)
            MoveTo(_lastAnchor.X, _lastAnchor.Y, _lastOffset.X, _lastOffset.Y); // A line after a close starts where the closed contour did.
        float x = anchorX + offsetX, y = anchorY + offsetY;
        if (_contourPoints >= 2 && Triangle(_startX, _startY, _lastX, _lastY, x, y) && _anchored)
        {
            _anchors[_count - 3] = _startAnchor;
            _offsets[_count - 3] = _startOffset;
            _anchors[_count - 2] = _lastAnchor;
            _offsets[_count - 2] = _lastOffset;
            _anchors[_count - 1] = new Point(anchorX, anchorY);
            _offsets[_count - 1] = new Point(offsetX, offsetY);
        }

        _lastX = x;
        _lastY = y;
        _lastAnchor = new Point(anchorX, anchorY);
        _lastOffset = new Point(offsetX, offsetY);
        _contourPoints++;
        Include(x, y);
    }

    public void Close()
    {
        if (_contourPoints > 0)
        {
            _lastX = _startX;
            _lastY = _startY;
            _lastAnchor = _startAnchor;
            _lastOffset = _startOffset;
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

    private bool Triangle(float ax, float ay, float bx, float by, float cx, float cy)
    {
        float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        // Covers no sample, or is not a triangle at all. An anchored one that covers nothing here may at another scale.
        if (!float.IsFinite(area) || area == 0 && !_anchored)
            return false;
        if (_points.Length - _count < 3)
            Array.Resize(ref _points, _points.Length * 2);
        if (_anchored && _anchors.Length < _points.Length)
        {
            Array.Resize(ref _anchors, _points.Length);
            Array.Resize(ref _offsets, _points.Length);
        }

        _points[_count++] = new Point(ax, ay);
        _points[_count++] = new Point(bx, by);
        _points[_count++] = new Point(cx, cy);
        return true;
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
    private Point[] _anchors = [];
    private Point[] _offsets = [];
    private float _anchorScale, _anchorHalfWidth, _minRatio, _maxRatio;

    /// <summary>The device pixels per path unit.</summary>
    public float Scale { get; private set; }

    /// <summary>How many times the mesh was made (<see cref="Set"/>), not counting the times it was moved (<see cref="TryRescale"/>).</summary>
    public int Made { get; private set; }

    /// <summary>Half the stroke's width in device pixels; zero for a fill.</summary>
    public float HalfWidth { get; private set; }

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

    /// <summary>Whether the mesh was made for a scale, mirroring and stroke of a half width in device pixels.</summary>
    public bool Matches(float scale, bool mirrored, in StrokeStyle stroke, float halfWidth) =>
        Scale == scale && Mirrored == mirrored && HalfWidth == halfWidth &&
        (stroke.Width > 0 ? Stroke.Equals(stroke) : !(Stroke.Width > 0)); // Fills are alike whatever else their strokes say.

    /// <summary>
    /// Places the triangles of a stroke kept with its anchors (<see cref="Set"/>) at another scale and half width in device
    /// pixels: each point is its anchor scaled by the scale's ratio plus its offset scaled by the half width's, so nothing is
    /// stroked or triangulated again. False, and nothing changed, when the mesh was not kept so, the stroke differs in more
    /// than its width, or the scale and width lie outside what its outline holds for: the scale no higher than its range
    /// allows (see <see cref="PathStroker.Stroke"/>), the scale's ratio over the width's no lower, and the width at most twice
    /// the one it was made for, beyond which its round joins and caps would show their chords.
    /// </summary>
    public bool TryRescale(float scale, bool mirrored, in StrokeStyle stroke, float halfWidth)
    {
        if (_anchorScale <= 0 || Mirrored != mirrored || !Stroke.HasShapeOf(stroke))
            return false;
        float f = scale / _anchorScale, g = halfWidth / _anchorHalfWidth;
        if (!(f <= _maxRatio && f >= _minRatio * g && g > 0 && g <= 2))
            return false;
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity, maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < _pointCount; i++)
        {
            var p = new Point(_anchors[i].X * f + _offsets[i].X * g, _anchors[i].Y * f + _offsets[i].Y * g);
            _points[i] = p;
            minX = MathF.Min(minX, p.X);
            minY = MathF.Min(minY, p.Y);
            maxX = MathF.Max(maxX, p.X);
            maxY = MathF.Max(maxY, p.Y);
        }

        for (int i = 0; i < _pointCount; i++)
            _points[i] = new Point(_points[i].X - minX, _points[i].Y - minY);
        Bounds = _pointCount == 0 ? default : new Rect(minX, minY, maxX - minX, maxY - minY);
        Scale = scale;
        Stroke = stroke;
        HalfWidth = halfWidth;
        return true;
    }

    /// <summary>
    /// Keeps what a triangulator made for a scale, mirroring and stroke; with a <paramref name="range"/> of factors (see
    /// <see cref="PathStroker.Stroke"/>) and an anchored triangulator, its anchors and offsets too, for <see cref="TryRescale"/>.
    /// </summary>
    public void Set(float scale, bool mirrored, in StrokeStyle stroke, float halfWidth, PathTriangulator triangles, (float Min, float Max) range = default)
    {
        Made++;
        Scale = scale;
        Mirrored = mirrored;
        Stroke = stroke;
        HalfWidth = halfWidth;
        _anchorScale = 0;
        if (!triangles.Anchors.IsEmpty && range.Max > range.Min)
        {
            if (_anchors.Length < triangles.Anchors.Length)
            {
                _anchors = new Point[triangles.Anchors.Length];
                _offsets = new Point[triangles.Anchors.Length];
            }

            triangles.Anchors.CopyTo(_anchors);
            triangles.Offsets.CopyTo(_offsets);
            _anchorScale = scale;
            _anchorHalfWidth = halfWidth;
            _minRatio = range.Min;
            _maxRatio = range.Max;
        }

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
