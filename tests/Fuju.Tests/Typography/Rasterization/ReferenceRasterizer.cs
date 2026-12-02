using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Typography.Rasterization;

/// <summary>An outline recorded as commands, in outline coordinates, that tests can rasterise and measure.</summary>
internal sealed class TestPath
{
    public List<OutlineVerb> Verbs { get; } = [];

    public List<float> Coordinates { get; } = [];

    public TestPath MoveTo(double x, double y) => Add(OutlineVerb.MoveTo, x, y);

    public TestPath LineTo(double x, double y) => Add(OutlineVerb.LineTo, x, y);

    public TestPath QuadTo(double cx, double cy, double x, double y) => Add(OutlineVerb.QuadTo, cx, cy, x, y);

    public TestPath CubicTo(double ax, double ay, double bx, double by, double x, double y) => Add(OutlineVerb.CubicTo, ax, ay, bx, by, x, y);

    public TestPath Close() => Add(OutlineVerb.Close);

    public TestPath Polygon(params (double X, double Y)[] points)
    {
        MoveTo(points[0].X, points[0].Y);
        for (int i = 1; i < points.Length; i++)
        {
            LineTo(points[i].X, points[i].Y);
        }

        return Close();
    }

    /// <summary>A rectangle, clockwise on screen (y down) unless <paramref name="reverse"/>.</summary>
    public TestPath Rectangle(double x0, double y0, double x1, double y1, bool reverse = false) =>
        reverse
            ? Polygon((x0, y0), (x0, y1), (x1, y1), (x1, y0))
            : Polygon((x0, y0), (x1, y0), (x1, y1), (x0, y1));

    /// <summary>A circle from cubic arcs (<paramref name="arcs"/> of them).</summary>
    public TestPath CubicCircle(double cx, double cy, double r, int arcs = 8, bool reverse = false)
    {
        double sweep = 2 * Math.PI / arcs * (reverse ? -1 : 1);
        double k = 4.0 / 3.0 * Math.Tan(sweep / 4);
        MoveTo(cx + r, cy);
        for (int i = 0; i < arcs; i++)
        {
            double a0 = i * sweep, a1 = (i + 1) * sweep;
            double x0 = Math.Cos(a0), y0 = Math.Sin(a0), x1 = Math.Cos(a1), y1 = Math.Sin(a1);
            CubicTo(
                cx + (r * (x0 - (k * y0))), cy + (r * (y0 + (k * x0))),
                cx + (r * (x1 + (k * y1))), cy + (r * (y1 - (k * x1))),
                cx + (r * x1), cy + (r * y1));
        }

        return Close();
    }

    /// <summary>A circle from quadratic arcs (<paramref name="arcs"/> of them), each control point on the tangents.</summary>
    public TestPath QuadCircle(double cx, double cy, double r, int arcs = 16)
    {
        double sweep = 2 * Math.PI / arcs;
        double control = r / Math.Cos(sweep / 2);
        MoveTo(cx + r, cy);
        for (int i = 0; i < arcs; i++)
        {
            double mid = (i + 0.5) * sweep, end = (i + 1) * sweep;
            QuadTo(cx + (control * Math.Cos(mid)), cy + (control * Math.Sin(mid)), cx + (r * Math.Cos(end)), cy + (r * Math.Sin(end)));
        }

        return Close();
    }

    public GlyphBitmap Rasterize(OutlineRasterizer rasterizer, in OutlineTransform transform)
    {
        rasterizer.Begin(transform);
        rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Verbs)), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Coordinates));
        return rasterizer.Finish();
    }

    public GlyphBitmap Rasterize(OutlineRasterizer rasterizer) => Rasterize(rasterizer, Identity);

    public static OutlineTransform Identity => new(1, 0, 0, 1, 0, 0);

    /// <summary>The outline in device space as polygons, with curves flattened far more finely than the rasteriser does.</summary>
    public List<List<(double X, double Y)>> Flatten(in OutlineTransform t, double tolerance = 1e-4)
    {
        var contours = new List<List<(double X, double Y)>>();
        List<(double X, double Y)>? current = null;
        (double X, double Y) start = Map(t, 0, 0), point = start;
        int c = 0;
        foreach (OutlineVerb verb in Verbs)
        {
            switch (verb)
            {
                case OutlineVerb.MoveTo:
                    point = start = Map(t, Coordinates[c], Coordinates[c + 1]);
                    current = [point];
                    contours.Add(current);
                    c += 2;
                    break;
                case OutlineVerb.LineTo:
                    current ??= Open(contours, point);
                    point = Map(t, Coordinates[c], Coordinates[c + 1]);
                    current.Add(point);
                    c += 2;
                    break;
                case OutlineVerb.QuadTo:
                {
                    current ??= Open(contours, point);
                    var p1 = Map(t, Coordinates[c], Coordinates[c + 1]);
                    var p2 = Map(t, Coordinates[c + 2], Coordinates[c + 3]);
                    double dd = Math.Sqrt(Math.Pow(point.X - (2 * p1.X) + p2.X, 2) + Math.Pow(point.Y - (2 * p1.Y) + p2.Y, 2));
                    int n = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dd / (4 * tolerance))));
                    var p0 = point;
                    for (int i = 1; i <= n; i++)
                    {
                        double s = (double)i / n, m = 1 - s;
                        current.Add(((m * m * p0.X) + (2 * m * s * p1.X) + (s * s * p2.X), (m * m * p0.Y) + (2 * m * s * p1.Y) + (s * s * p2.Y)));
                    }

                    point = p2;
                    c += 4;
                    break;
                }

                case OutlineVerb.CubicTo:
                {
                    current ??= Open(contours, point);
                    var p1 = Map(t, Coordinates[c], Coordinates[c + 1]);
                    var p2 = Map(t, Coordinates[c + 2], Coordinates[c + 3]);
                    var p3 = Map(t, Coordinates[c + 4], Coordinates[c + 5]);
                    var p0 = point;
                    double m1 = Math.Sqrt(Math.Pow(p0.X - (2 * p1.X) + p2.X, 2) + Math.Pow(p0.Y - (2 * p1.Y) + p2.Y, 2));
                    double m2 = Math.Sqrt(Math.Pow(p1.X - (2 * p2.X) + p3.X, 2) + Math.Pow(p1.Y - (2 * p2.Y) + p3.Y, 2));
                    int n = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(6 * Math.Max(m1, m2) / (8 * tolerance))));
                    for (int i = 1; i <= n; i++)
                    {
                        double s = (double)i / n, m = 1 - s;
                        double a = m * m * m, b = 3 * m * m * s, cc = 3 * m * s * s, d = s * s * s;
                        current.Add(((a * p0.X) + (b * p1.X) + (cc * p2.X) + (d * p3.X), (a * p0.Y) + (b * p1.Y) + (cc * p2.Y) + (d * p3.Y)));
                    }

                    point = p3;
                    c += 6;
                    break;
                }

                default:
                    current = null;
                    point = start;
                    break;
            }
        }

        return contours;

        List<(double X, double Y)> Open(List<List<(double X, double Y)>> all, (double X, double Y) at)
        {
            start = at;
            var contour = new List<(double X, double Y)> { at };
            all.Add(contour);
            return contour;
        }
    }

    private static (double X, double Y) Map(in OutlineTransform t, double x, double y) =>
        ((t.M11 * x) + (t.M21 * y) + t.OffsetX, (t.M12 * x) + (t.M22 * y) + t.OffsetY);

    private TestPath Add(OutlineVerb verb, params double[] values)
    {
        Verbs.Add(verb);
        foreach (double v in values)
        {
            Coordinates.Add((float)v);
        }

        return this;
    }
}

/// <summary>
/// A slow, independent coverage reference: for every pixel row it takes <see cref="SubRows"/> horizontal
/// sample lines, finds the exact intervals where the non-zero winding rule holds on each, and adds their
/// exact horizontal overlap with every pixel. Exact non-zero, unlike the accumulation rasteriser; its own
/// error is from sampling y only, a small fraction of a level for the shapes in these tests.
/// </summary>
internal static class ReferenceRasterizer
{
    public const int SubRows = 256;

    /// <summary>Coverage in [0, 1] of every pixel of a box of device space.</summary>
    public static double[] Coverage(List<List<(double X, double Y)>> contours, int left, int top, int width, int height)
    {
        var coverage = new double[width * height];
        var crossings = new List<(double X, int Winding)>();
        for (int row = 0; row < height; row++)
        {
            for (int s = 0; s < SubRows; s++)
            {
                double y = top + row + ((s + 0.5) / SubRows);
                crossings.Clear();
                foreach (var contour in contours)
                {
                    for (int i = 0; i < contour.Count; i++)
                    {
                        var a = contour[i];
                        var b = contour[(i + 1) % contour.Count];
                        if ((a.Y <= y && b.Y > y) || (b.Y <= y && a.Y > y))
                        {
                            double x = a.X + ((y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
                            crossings.Add((x, b.Y > a.Y ? 1 : -1));
                        }
                    }
                }

                crossings.Sort((p, q) => p.X.CompareTo(q.X));
                int winding = 0;
                for (int i = 0; i < crossings.Count; i++)
                {
                    int before = winding;
                    winding += crossings[i].Winding;
                    if (before != 0 && i > 0)
                    {
                        AddSpan(coverage, row * width, width, crossings[i - 1].X - left, crossings[i].X - left, 1.0 / SubRows);
                    }
                }
            }
        }

        return coverage;
    }

    private static void AddSpan(double[] coverage, int rowStart, int width, double x0, double x1, double weight)
    {
        x0 = Math.Max(x0, 0);
        x1 = Math.Min(x1, width);
        for (int px = (int)Math.Floor(x0); px < x1 && px < width; px++)
        {
            double overlap = Math.Min(x1, px + 1) - Math.Max(x0, px);
            if (overlap > 0)
            {
                coverage[rowStart + px] += overlap * weight;
            }
        }
    }

    /// <summary>
    /// The largest difference, in levels of 255, between a mask and reference coverage over a box that
    /// holds both; also fails if the mask has ink where the reference has none at all.
    /// </summary>
    public static double MaxError(GlyphBitmap mask, List<List<(double X, double Y)>> contours, out int pixelsCompared)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var contour in contours)
        {
            foreach (var (x, y) in contour)
            {
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);
            }
        }

        int left = (int)Math.Floor(minX) - 1, top = (int)Math.Floor(minY) - 1;
        int width = (int)Math.Ceiling(maxX) + 1 - left, height = (int)Math.Ceiling(maxY) + 1 - top;
        double[] reference = Coverage(contours, left, top, width, height);
        double worst = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double expected = 255 * Math.Min(1, reference[(y * width) + x]);
                double actual = Sample(mask, left + x, top + y);
                worst = Math.Max(worst, Math.Abs(expected - actual));
            }
        }

        // Ink outside the reference box counts too.
        if (mask.Width > 0 && (mask.Left < left || mask.Top < top || mask.Left + mask.Width > left + width || mask.Top + mask.Height > top + height))
        {
            worst = 255;
        }

        pixelsCompared = width * height;
        return worst;
    }

    /// <summary>The mask's value at a device pixel, zero outside it.</summary>
    public static int Sample(GlyphBitmap mask, int x, int y)
    {
        int mx = x - mask.Left, my = y - mask.Top;
        return mx < 0 || my < 0 || mx >= mask.Width || my >= mask.Height ? 0 : mask.Coverage[(my * mask.Width) + mx];
    }

    /// <summary>Exact area of a polygon (any winding, no self-intersection) inside the unit pixel at (px, py).</summary>
    public static double PolygonPixelArea(IReadOnlyList<(double X, double Y)> polygon, int px, int py)
    {
        var poly = new List<(double X, double Y)>(polygon);
        poly = Clip(poly, p => p.X - px, (a, b) => Lerp(a, b, (px - a.X) / (b.X - a.X)));
        poly = Clip(poly, p => px + 1 - p.X, (a, b) => Lerp(a, b, (px + 1 - a.X) / (b.X - a.X)));
        poly = Clip(poly, p => p.Y - py, (a, b) => Lerp(a, b, (py - a.Y) / (b.Y - a.Y)));
        poly = Clip(poly, p => py + 1 - p.Y, (a, b) => Lerp(a, b, (py + 1 - a.Y) / (b.Y - a.Y)));
        double area = 0;
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            area += (a.X * b.Y) - (b.X * a.Y);
        }

        return Math.Abs(area) / 2;
    }

    private static (double X, double Y) Lerp((double X, double Y) a, (double X, double Y) b, double t) =>
        (a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));

    private static List<(double X, double Y)> Clip(List<(double X, double Y)> poly, Func<(double X, double Y), double> inside, Func<(double X, double Y), (double X, double Y), (double X, double Y)> intersect)
    {
        var result = new List<(double X, double Y)>();
        for (int i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            bool ina = inside(a) >= 0, inb = inside(b) >= 0;
            if (ina)
            {
                result.Add(a);
            }

            if (ina != inb)
            {
                result.Add(intersect(a, b));
            }
        }

        return result;
    }

    /// <summary>Exact area of a disc inside the unit pixel at (px, py), by fine numerical integration across x.</summary>
    public static double DiscPixelArea(double cx, double cy, double r, int px, int py)
    {
        const int Steps = 4000;
        double sum = 0;
        for (int i = 0; i < Steps; i++)
        {
            double x = px + ((i + 0.5) / Steps);
            double dx = x - cx;
            if (Math.Abs(dx) >= r)
            {
                continue;
            }

            double h = Math.Sqrt((r * r) - (dx * dx));
            double overlap = Math.Min(cy + h, py + 1) - Math.Max(cy - h, py);
            if (overlap > 0)
            {
                sum += overlap;
            }
        }

        return sum / Steps;
    }
}
