using Fuju.Typography.Rasterization;

namespace Fuju;

/// <summary>
/// Builds a <see cref="VectorPath"/> command by command. Coordinates are absolute, in path units, x to the right and y down.
/// </summary>
/// <remarks>
/// <para>
/// Commands follow SVG: <see cref="MoveTo"/> starts a contour; a line, curve or arc with no contour open starts
/// one at the current point (after <see cref="Close"/>, the start of the contour just closed). A contour that is
/// not closed is open: a fill closes it with a straight line, a stroke gives its ends caps. A move that no line or
/// curve follows is dropped.
/// </para>
/// <para>
/// A builder can be reused: <see cref="ToPath"/> leaves it as it is, <see cref="Clear"/> empties it. The methods
/// return the builder so that calls chain. A shape that changes every frame (a progress ring's arc) can be painted
/// straight from a builder with <see cref="Graphics.PaintContext.FillPath(PathBuilder, Point, float, Color)"/> and
/// <see cref="Graphics.PaintContext.StrokePath(PathBuilder, Point, float, Color, float, Graphics.StrokeJoin, Graphics.StrokeCap, float)"/>,
/// rebuilt with <see cref="Clear"/> each time, which creates no <see cref="VectorPath"/> and allocates nothing.
/// </para>
/// </remarks>
public sealed class PathBuilder
{
    private byte[] _verbs = new byte[16];
    private float[] _points = new float[32];
    private int _verbCount;
    private int _pointCount;
    private bool _open;          // a contour is open: lines and curves extend it
    private bool _pendingMove;   // the last command is a move no line or curve has followed yet
    private float _x, _y;        // the current point
    private float _startX, _startY;
    private Rect _viewBox = VectorPath.DefaultViewBox;

    /// <summary>The fill rule of the paths built. <see cref="FillRule.NonZero"/> unless set.</summary>
    public FillRule FillRule { get; set; }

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

    /// <summary>The current point: where the next line or curve starts.</summary>
    public Point CurrentPoint => new(_x, _y);

    /// <summary>Starts a new contour at a point.</summary>
    /// <exception cref="ArgumentException">A coordinate is not finite.</exception>
    public PathBuilder MoveTo(float x, float y)
    {
        Check(x, y);
        if (_pendingMove)
        {
            // A move that nothing followed: only its point changes.
            _points[_pointCount - 2] = x;
            _points[_pointCount - 1] = y;
        }
        else
        {
            AddVerb(OutlineVerb.MoveTo);
            AddPoint(x, y);
            _pendingMove = true;
        }

        _open = true;
        _x = _startX = x;
        _y = _startY = y;
        return this;
    }

    /// <summary>Adds a straight line from the current point.</summary>
    /// <exception cref="ArgumentException">A coordinate is not finite.</exception>
    public PathBuilder LineTo(float x, float y)
    {
        Check(x, y);
        Begin();
        AddVerb(OutlineVerb.LineTo);
        AddPoint(x, y);
        _x = x;
        _y = y;
        return this;
    }

    /// <summary>Adds a quadratic Bézier curve from the current point.</summary>
    /// <param name="cx">The control point's x.</param>
    /// <param name="cy">The control point's y.</param>
    /// <param name="x">The end point's x.</param>
    /// <param name="y">The end point's y.</param>
    /// <exception cref="ArgumentException">A coordinate is not finite.</exception>
    public PathBuilder QuadTo(float cx, float cy, float x, float y)
    {
        Check(cx, cy);
        Check(x, y);
        Begin();
        AddVerb(OutlineVerb.QuadTo);
        AddPoint(cx, cy);
        AddPoint(x, y);
        _x = x;
        _y = y;
        return this;
    }

    /// <summary>Adds a cubic Bézier curve from the current point.</summary>
    /// <param name="c1x">The first control point's x.</param>
    /// <param name="c1y">The first control point's y.</param>
    /// <param name="c2x">The second control point's x.</param>
    /// <param name="c2y">The second control point's y.</param>
    /// <param name="x">The end point's x.</param>
    /// <param name="y">The end point's y.</param>
    /// <exception cref="ArgumentException">A coordinate is not finite.</exception>
    public PathBuilder CubicTo(float c1x, float c1y, float c2x, float c2y, float x, float y)
    {
        Check(c1x, c1y);
        Check(c2x, c2y);
        Check(x, y);
        Begin();
        AddVerb(OutlineVerb.CubicTo);
        AddPoint(c1x, c1y);
        AddPoint(c2x, c2y);
        AddPoint(x, y);
        _x = x;
        _y = y;
        return this;
    }

    /// <summary>
    /// Adds an elliptical arc from the current point to <paramref name="x"/>, <paramref name="y"/>, as SVG's
    /// <c>A</c> command: radii that are too small to reach the end are scaled up as SVG requires, a zero radius
    /// makes a straight line, and an end equal to the current point adds nothing.
    /// </summary>
    /// <param name="radiusX">The ellipse's radius along its own x axis.</param>
    /// <param name="radiusY">The ellipse's radius along its own y axis.</param>
    /// <param name="rotation">The rotation of the ellipse's x axis, in degrees, clockwise.</param>
    /// <param name="largeArc">Whether to take the longer of the two possible arcs.</param>
    /// <param name="sweep">Whether the arc turns clockwise (with y down: increasing angles).</param>
    /// <param name="x">The end point's x.</param>
    /// <param name="y">The end point's y.</param>
    /// <exception cref="ArgumentException">A value is not finite.</exception>
    public PathBuilder ArcTo(float radiusX, float radiusY, float rotation, bool largeArc, bool sweep, float x, float y)
    {
        Check(radiusX, radiusY);
        Check(rotation, 0);
        Check(x, y);
        float x0 = _x, y0 = _y;
        if (x0 == x && y0 == y)
            return this; // SVG omits an arc to its own start.
        Begin();
        double rx = Math.Abs((double)radiusX), ry = Math.Abs((double)radiusY);
        if (rx == 0 || ry == 0)
            return LineTo(x, y);

        // SVG 2, implementation notes B.2.4 and B.2.5: from end points to centre.
        double phi = rotation * (Math.PI / 180);
        double cos = Math.Cos(phi), sin = Math.Sin(phi);
        double dx = (x0 - (double)x) / 2, dy = (y0 - (double)y) / 2;
        double x1p = cos * dx + sin * dy, y1p = -sin * dx + cos * dy;
        double lambda = x1p * x1p / (rx * rx) + y1p * y1p / (ry * ry);
        if (lambda > 1)
        {
            double k = Math.Sqrt(lambda);
            rx *= k;
            ry *= k;
        }

        double num = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p;
        double den = rx * rx * y1p * y1p + ry * ry * x1p * x1p;
        double coef = den == 0 ? 0 : Math.Sqrt(Math.Max(0, num / den));
        if (largeArc == sweep)
            coef = -coef;
        double cxp = coef * rx * y1p / ry, cyp = -coef * ry * x1p / rx;
        double cx = cos * cxp - sin * cyp + (x0 + (double)x) / 2;
        double cy = sin * cxp + cos * cyp + (y0 + (double)y) / 2;
        double theta = Angle(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry);
        double delta = Angle((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry);
        if (!sweep && delta > 0)
            delta -= 2 * Math.PI;
        else if (sweep && delta < 0)
            delta += 2 * Math.PI;

        AddArcCubics(cx, cy, rx, ry, cos, sin, theta, delta, x, y);
        return this;
    }

    /// <summary>
    /// Adds an arc of a circle. If a contour is open, a straight line first joins the current point to the arc's
    /// start; otherwise the arc starts a new contour there.
    /// </summary>
    /// <param name="center">The circle's centre.</param>
    /// <param name="radius">The circle's radius.</param>
    /// <param name="startAngle">Where the arc starts, in degrees clockwise from the positive x axis (with y down, 90 is straight down).</param>
    /// <param name="sweepAngle">How far the arc turns, in degrees: positive clockwise, negative anticlockwise; at most a full turn either way.</param>
    /// <exception cref="ArgumentException">A value is not finite or the radius is negative.</exception>
    public PathBuilder AddArc(Point center, float radius, float startAngle, float sweepAngle)
    {
        Check(center.X, center.Y);
        Check(radius, startAngle);
        Check(sweepAngle, 0);
        if (radius < 0)
            throw new ArgumentException("A radius cannot be negative.", nameof(radius));
        double start = startAngle * (Math.PI / 180);
        double sweep = Math.Clamp(sweepAngle, -360f, 360f) * (Math.PI / 180);
        float sx = (float)(center.X + radius * Math.Cos(start)), sy = (float)(center.Y + radius * Math.Sin(start));
        if (!_open)
            MoveTo(sx, sy);
        else if (sx != _x || sy != _y)
            LineTo(sx, sy);
        if (sweep == 0 || radius == 0)
            return this;
        _pendingMove = false;
        double end = start + sweep;
        AddArcCubics(center.X, center.Y, radius, radius, 1, 0, start, sweep,
            (float)(center.X + radius * Math.Cos(end)), (float)(center.Y + radius * Math.Sin(end)));
        return this;
    }

    /// <summary>Adds a whole circle as a closed contour of its own, drawn clockwise from its rightmost point.</summary>
    /// <exception cref="ArgumentException">A value is not finite or the radius is negative.</exception>
    public PathBuilder AddCircle(Point center, float radius)
    {
        _open = false;
        AddArc(center, radius, 0, 360);
        return Close();
    }

    /// <summary>Closes the current contour with a straight line back to its start, which becomes the current point.</summary>
    public PathBuilder Close()
    {
        if (_pendingMove)
        {
            // "M x y Z": a contour of no length, which a stroke with round or square caps still draws.
            AddVerb(OutlineVerb.Close);
            _pendingMove = false;
        }
        else if (_open)
        {
            AddVerb(OutlineVerb.Close);
        }

        _open = false;
        _x = _startX;
        _y = _startY;
        return this;
    }

    /// <summary>Removes every command; the current point returns to the origin. The fill rule, view box and mirroring stay.</summary>
    public PathBuilder Clear()
    {
        _verbCount = 0;
        _pointCount = 0;
        _open = false;
        _pendingMove = false;
        _x = _y = _startX = _startY = 0;
        return this;
    }

    /// <summary>Creates a path from the commands so far. The builder keeps them.</summary>
    public VectorPath ToPath()
    {
        int verbs = _verbCount, points = _pointCount;
        if (_pendingMove)
        {
            verbs--;
            points -= 2;
        }

        return new VectorPath(_verbs.AsSpan(0, verbs).ToArray(), _points.AsSpan(0, points).ToArray(), FillRule, _viewBox, MirroredWhenRightToLeft);
    }

    /// <summary>The commands as <see cref="ToPath"/> would take them (without a trailing move nothing followed).</summary>
    internal ReadOnlySpan<byte> Commands => _verbs.AsSpan(0, _pendingMove ? _verbCount - 1 : _verbCount);

    /// <summary>The coordinates as <see cref="ToPath"/> would take them.</summary>
    internal ReadOnlySpan<float> Coordinates => _points.AsSpan(0, _pendingMove ? _pointCount - 2 : _pointCount);

    /// <summary>
    /// The masks this builder was last painted into, kept and redrawn in place when it is painted again (see
    /// <see cref="Graphics.PaintContext.FillPath(PathBuilder, Point, float, Color)"/>); created by the first such paint.
    /// </summary>
    internal Graphics.BuilderMasks? Masks { get; set; }

    /// <summary>Starts a contour at the current point if none is open.</summary>
    private void Begin()
    {
        if (!_open)
            MoveTo(_x, _y);
        _pendingMove = false;
    }

    /// <summary>Appends the cubic curves of an elliptical arc, each at most a quarter turn, ending exactly at the end point.</summary>
    private void AddArcCubics(double cx, double cy, double rx, double ry, double cos, double sin, double theta, double delta, float endX, float endY)
    {
        int segments = (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9);
        if (segments < 1)
            segments = 1;
        double step = delta / segments;
        double k = 4.0 / 3.0 * Math.Tan(step / 4);
        double a = theta;
        for (int i = 0; i < segments; i++)
        {
            double b = a + step;
            double ca = Math.Cos(a), sa = Math.Sin(a), cb = Math.Cos(b), sb = Math.Sin(b);
            // Control points on the unit circle, then scaled, rotated and moved onto the ellipse.
            Map(ca - k * sa, sa + k * ca, out float c1x, out float c1y);
            Map(cb + k * sb, sb - k * cb, out float c2x, out float c2y);
            float ex, ey;
            if (i == segments - 1)
            {
                ex = endX;
                ey = endY;
            }
            else
            {
                Map(cb, sb, out ex, out ey);
            }

            AddVerb(OutlineVerb.CubicTo);
            AddPoint(c1x, c1y);
            AddPoint(c2x, c2y);
            AddPoint(ex, ey);
            a = b;
        }

        _x = endX;
        _y = endY;

        void Map(double ux, double uy, out float px, out float py)
        {
            double ex = ux * rx, ey = uy * ry;
            px = (float)(cos * ex - sin * ey + cx);
            py = (float)(sin * ex + cos * ey + cy);
        }
    }

    private static double Angle(double ux, double uy, double vx, double vy)
    {
        double angle = Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
        return angle;
    }

    private static void Check(float x, float y)
    {
        if (!float.IsFinite(x) || !float.IsFinite(y))
            throw new ArgumentException("Path coordinates must be finite.");
    }

    private void AddVerb(OutlineVerb verb)
    {
        if (_verbCount == _verbs.Length)
            Array.Resize(ref _verbs, _verbs.Length * 2);
        _verbs[_verbCount++] = (byte)verb;
    }

    private void AddPoint(float x, float y)
    {
        if (_pointCount + 2 > _points.Length)
            Array.Resize(ref _points, _points.Length * 2);
        _points[_pointCount++] = x;
        _points[_pointCount++] = y;
    }
}
