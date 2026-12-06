using Fuju.Typography.Rasterization;

namespace Fuju.Graphics;

/// <summary>Zero-allocation CPU hit testing against vector contours and rounded rectangles.</summary>
internal static class PathHitTest
{
    /// <summary>
    /// Whether a point lies inside the fill of the path commands under <paramref name="rule"/>, matching
    /// half-open top-left inclusive geometry.
    /// </summary>
    internal static bool Contains(ReadOnlySpan<byte> verbs, ReadOnlySpan<float> coords, FillRule rule, float x, float y, float tolerance = 0.25f)
    {
        if (verbs.IsEmpty || !float.IsFinite(x) || !float.IsFinite(y))
            return false;

        float tol = MathF.Max(1e-6f, tolerance);
        int winding = 0;
        float startX = 0, startY = 0, lastX = 0, lastY = 0;
        bool open = false;
        int c = 0;

        foreach (byte verb in verbs)
        {
            switch ((OutlineVerb)verb)
            {
                case OutlineVerb.MoveTo:
                    if (open && (lastX != startX || lastY != startY))
                        Edge(lastX, lastY, startX, startY, x, y, ref winding);
                    startX = lastX = coords[c];
                    startY = lastY = coords[c + 1];
                    c += 2;
                    open = true;
                    break;

                case OutlineVerb.LineTo:
                {
                    if (!open)
                    {
                        startX = lastX;
                        startY = lastY;
                        open = true;
                    }

                    float nx = coords[c];
                    float ny = coords[c + 1];
                    c += 2;
                    Edge(lastX, lastY, nx, ny, x, y, ref winding);
                    lastX = nx;
                    lastY = ny;
                    break;
                }

                case OutlineVerb.QuadTo:
                {
                    if (!open)
                    {
                        startX = lastX;
                        startY = lastY;
                        open = true;
                    }

                    float cx = coords[c];
                    float cy = coords[c + 1];
                    float nx = coords[c + 2];
                    float ny = coords[c + 3];
                    c += 4;
                    QuadEdges(lastX, lastY, cx, cy, nx, ny, x, y, tol, ref winding);
                    lastX = nx;
                    lastY = ny;
                    break;
                }

                case OutlineVerb.CubicTo:
                {
                    if (!open)
                    {
                        startX = lastX;
                        startY = lastY;
                        open = true;
                    }

                    float c1x = coords[c];
                    float c1y = coords[c + 1];
                    float c2x = coords[c + 2];
                    float c2y = coords[c + 3];
                    float nx = coords[c + 4];
                    float ny = coords[c + 5];
                    c += 6;
                    CubicEdges(lastX, lastY, c1x, c1y, c2x, c2y, nx, ny, x, y, tol, ref winding);
                    lastX = nx;
                    lastY = ny;
                    break;
                }

                default:
                    if (open && (lastX != startX || lastY != startY))
                        Edge(lastX, lastY, startX, startY, x, y, ref winding);
                    lastX = startX;
                    lastY = startY;
                    open = false;
                    break;
            }
        }

        if (open && (lastX != startX || lastY != startY))
            Edge(lastX, lastY, startX, startY, x, y, ref winding);

        return rule == FillRule.EvenOdd ? (winding & 1) != 0 : winding != 0;
    }

    /// <summary>Whether a point lies inside a rounded rectangle (using CSS proportional radius clamping).</summary>
    internal static bool ContainsRoundedRect(Rect bounds, CornerRadii radii, float x, float y)
    {
        if (bounds.IsEmpty || x < bounds.X || x >= bounds.Right || y < bounds.Y || y >= bounds.Bottom)
            return false;

        CornerRadii c = radii.Clamp(bounds.Width, bounds.Height);
        if (c.TopLeft <= 0 && c.TopRight <= 0 && c.BottomRight <= 0 && c.BottomLeft <= 0)
            return true;

        if (c.TopLeft > 0)
        {
            float cx = bounds.X + c.TopLeft, cy = bounds.Y + c.TopLeft;
            if (x < cx && y < cy)
                return ((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) <= c.TopLeft * c.TopLeft;
        }

        if (c.TopRight > 0)
        {
            float cx = bounds.Right - c.TopRight, cy = bounds.Y + c.TopRight;
            if (x > cx && y < cy)
                return ((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) <= c.TopRight * c.TopRight;
        }

        if (c.BottomRight > 0)
        {
            float cx = bounds.Right - c.BottomRight, cy = bounds.Bottom - c.BottomRight;
            if (x > cx && y > cy)
                return ((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) <= c.BottomRight * c.BottomRight;
        }

        if (c.BottomLeft > 0)
        {
            float cx = bounds.X + c.BottomLeft, cy = bounds.Bottom - c.BottomLeft;
            if (x < cx && y > cy)
                return ((x - cx) * (x - cx)) + ((y - cy) * (y - cy)) <= c.BottomLeft * c.BottomLeft;
        }

        return true;
    }

    private static void Edge(float x0, float y0, float x1, float y1, float px, float py, ref int winding)
    {
        if ((y0 > py) == (y1 > py))
            return;
        float t = (py - y0) / (y1 - y0);
        if (x0 + (t * (x1 - x0)) > px)
            winding += y1 > y0 ? 1 : -1;
    }

    private static void QuadEdges(float x0, float y0, float x1, float y1, float x2, float y2, float px, float py, float tolerance, ref int winding)
    {
        float minY = MathF.Min(y0, MathF.Min(y1, y2));
        float maxY = MathF.Max(y0, MathF.Max(y1, y2));
        if (maxY <= py || minY > py || MathF.Max(x0, MathF.Max(x1, x2)) <= px)
            return;

        float ddx = x0 - (2 * x1) + x2;
        float ddy = y0 - (2 * y1) + y2;
        int n = Segments(MathF.Sqrt((ddx * ddx) + (ddy * ddy)) / (4 * tolerance));
        float lx = x0, ly = y0;
        for (int i = 1; i < n; i++)
        {
            float t = (float)i / n, mt = 1 - t;
            float nx = (mt * mt * x0) + (2 * mt * t * x1) + (t * t * x2);
            float ny = (mt * mt * y0) + (2 * mt * t * y1) + (t * t * y2);
            Edge(lx, ly, nx, ny, px, py, ref winding);
            lx = nx;
            ly = ny;
        }

        Edge(lx, ly, x2, y2, px, py, ref winding);
    }

    private static void CubicEdges(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3,
        float px, float py, float tolerance, ref int winding)
    {
        float minY = MathF.Min(MathF.Min(y0, y1), MathF.Min(y2, y3));
        float maxY = MathF.Max(MathF.Max(y0, y1), MathF.Max(y2, y3));
        if (maxY <= py || minY > py || MathF.Max(MathF.Max(x0, x1), MathF.Max(x2, x3)) <= px)
            return;

        float ax = x0 - (2 * x1) + x2, ay = y0 - (2 * y1) + y2;
        float bx = x1 - (2 * x2) + x3, by = y1 - (2 * y2) + y3;
        float m = 6 * MathF.Sqrt(MathF.Max((ax * ax) + (ay * ay), (bx * bx) + (by * by)));
        int n = Segments(m / (8 * tolerance));
        float lx = x0, ly = y0;
        for (int i = 1; i < n; i++)
        {
            float t = (float)i / n, mt = 1 - t;
            float a = mt * mt * mt, b = 3 * mt * mt * t, c = 3 * mt * t * t, d = t * t * t;
            float nx = (a * x0) + (b * x1) + (c * x2) + (d * x3);
            float ny = (a * y0) + (b * y1) + (c * y2) + (d * y3);
            Edge(lx, ly, nx, ny, px, py, ref winding);
            lx = nx;
            ly = ny;
        }

        Edge(lx, ly, x3, y3, px, py, ref winding);
    }

    private static int Segments(float squared)
    {
        float n = MathF.Ceiling(MathF.Sqrt(squared));
        return n >= 1 ? n <= 1024 ? (int)n : 1024 : 1;
    }
}
