using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Graphics;

/// <summary>
/// <see cref="VectorPath"/>, <see cref="PathBuilder"/> and SVG path data: commands, normalisation, bounds and identity;
/// the even-odd rule of the rasteriser against an exact reference; and the stroker's outlines.
/// </summary>
[TestClass]
public sealed class PathTests
{
    /// <summary>The commands of a path as text, for comparisons: verb letters and coordinates rounded to 1/1000.</summary>
    private static string Describe(VectorPath path)
    {
        var text = new System.Text.StringBuilder();
        ReadOnlySpan<float> p = path.Coordinates;
        int c = 0;
        foreach (byte verb in path.Commands)
        {
            int n = (OutlineVerb)verb switch { OutlineVerb.MoveTo or OutlineVerb.LineTo => 2, OutlineVerb.QuadTo => 4, OutlineVerb.CubicTo => 6, _ => 0 };
            text.Append((OutlineVerb)verb switch { OutlineVerb.MoveTo => 'M', OutlineVerb.LineTo => 'L', OutlineVerb.QuadTo => 'Q', OutlineVerb.CubicTo => 'C', _ => 'Z' });
            for (int i = 0; i < n; i++)
                text.Append(i == 0 ? "" : ",").Append(Math.Round(p[c + i], 3).ToString(System.Globalization.CultureInfo.InvariantCulture));
            c += n;
            text.Append(' ');
        }

        return text.ToString().TrimEnd();
    }

    [TestMethod]
    public void EveryCommandParsesInAbsoluteAndRelativeForm()
    {
        Assert.AreEqual("M10,10 L20,10 L20,30 L5,30 Z", Describe(VectorPath.Parse("M10 10 H20 V30 L5 30 Z")));
        Assert.AreEqual("M10,10 L20,10 L20,30 L5,30 Z", Describe(VectorPath.Parse("m10 10 h10 v20 l-15 0 z")));
        Assert.AreEqual("M0,0 C1,2,3,4,5,6 C7,8,9,10,11,12", Describe(VectorPath.Parse("M0 0 C1 2 3 4 5 6 7 8 9 10 11 12")));
        Assert.AreEqual("M1,1 C2,3,4,5,6,7", Describe(VectorPath.Parse("M1 1 c1 2 3 4 5 6")));
        Assert.AreEqual("M0,0 Q1,1,2,0", Describe(VectorPath.Parse("M0 0 q1 1 2 0")));

        // S reflects the previous cubic's second control point about the current point; after anything else
        // its first control point is the current point. T does the same for quadratics.
        Assert.AreEqual("M0,0 C0,1,2,2,3,0 C4,-2,6,1,7,0", Describe(VectorPath.Parse("M0 0 C0 1 2 2 3 0 S6 1 7 0")));
        Assert.AreEqual("M0,0 L1,0 C1,0,2,2,3,0", Describe(VectorPath.Parse("M0 0 L1 0 S2 2 3 0")));
        Assert.AreEqual("M0,0 Q1,1,2,0 Q3,-1,4,0 Q5,1,6,0", Describe(VectorPath.Parse("M0 0 Q1 1 2 0 T4 0 t2 0")));
        Assert.AreEqual("M0,0 Q0,0,1,1", Describe(VectorPath.Parse("M0 0 T1 1")));
    }

    [TestMethod]
    public void ArcsReachTheirEndPointAndCompactFlagsParse()
    {
        // A half circle of radius 5 from (0, 5) to (10, 5), the upper half (sweep 1 is clockwise with y down).
        VectorPath half = VectorPath.Parse("M0 5 A5 5 0 0 1 10 5");
        Assert.AreEqual(10, half.Coordinates[^2], 1e-5);
        Assert.AreEqual(5, half.Coordinates[^1], 1e-5);
        Assert.AreEqual(0, half.Bounds.Y, 1e-3, "the arc rises to the top of the circle");
        Assert.AreEqual(5, half.Bounds.Height, 1e-3);

        // Flags written together, and radii too small to reach the end scaled up (to 5 here).
        VectorPath compact = VectorPath.Parse("M0 5a1 1 0 0010 0");
        Assert.AreEqual(10, compact.Bounds.Width, 1e-3);
        Assert.AreEqual(5, compact.Bounds.Height, 1e-3);
        Assert.AreEqual(10, compact.Bounds.Bottom, 1e-3, "sweep 0 takes the lower half");

        // A zero radius is a straight line; an arc to its own start adds nothing.
        Assert.AreEqual("M0,0 L3,4", Describe(VectorPath.Parse("M0 0 A0 2 0 0 1 3 4")));
        Assert.AreEqual("", Describe(VectorPath.Parse("M0 0 A2 2 0 0 1 0 0")));

        // A large rotated elliptical arc stays on its ellipse: every point of a full turn of two arcs is within
        // the ellipse's extent about its centre (5, 5).
        // An ellipse with radii 2 and 4 rotated a quarter turn (so 4 along x and 2 along y), from its left to its right
        // point and back: its bounds are 8 wide and 4 tall about (5, 5).
        VectorPath ellipse = VectorPath.Parse("M1 5 A2 4 90 1 1 9 5 A2 4 90 1 1 1 5");
        Assert.AreEqual(1, ellipse.Bounds.X, 1e-3);
        Assert.AreEqual(8, ellipse.Bounds.Width, 1e-3);
        Assert.AreEqual(3, ellipse.Bounds.Y, 1e-3);
        Assert.AreEqual(4, ellipse.Bounds.Height, 1e-3);
    }

    [TestMethod]
    public void BoundsHoldCurvesByTheirExtentNotTheirControlPoints()
    {
        VectorPath circle = new PathBuilder().AddCircle(new Point(8, 8), 4).ToPath();
        Assert.AreEqual(4, circle.Bounds.X, 1e-4);
        Assert.AreEqual(4, circle.Bounds.Y, 1e-4);
        Assert.AreEqual(8, circle.Bounds.Width, 1e-4);
        Assert.AreEqual(8, circle.Bounds.Height, 1e-4);

        // A quadratic whose control point lies far above: its top is halfway there.
        VectorPath quad = VectorPath.Parse("M0 10 Q5 0 10 10");
        Assert.AreEqual(5, quad.Bounds.Y, 1e-5);
        Assert.AreEqual(new Rect(), new PathBuilder().ToPath().Bounds);
    }

    [TestMethod]
    public void EqualGeometryIsEqualAndHashesAlikeWhateverBuiltIt()
    {
        VectorPath parsed = VectorPath.Parse("M4 8 L7 11 L12 5");
        VectorPath built = new PathBuilder().MoveTo(4, 8).LineTo(7, 11).LineTo(12, 5).ToPath();
        Assert.AreEqual(parsed, built);
        Assert.AreEqual(parsed.GetHashCode(), built.GetHashCode());
        Assert.AreEqual(parsed.GeometryHash, built.GeometryHash);
        Assert.IsTrue(parsed.GeometryEquals(built));

        Assert.AreNotEqual(parsed, parsed.WithFillRule(FillRule.EvenOdd));
        Assert.AreNotEqual(parsed.GeometryHash, parsed.WithFillRule(FillRule.EvenOdd).GeometryHash);
        Assert.AreNotEqual(parsed, VectorPath.Parse("M4 8 L7 11 L12 6"));

        // A view box and mirroring change what an icon does with the path, not its geometry.
        VectorPath boxed = parsed.WithViewBox(new Rect(0, 0, 24, 24)).WithMirroredWhenRightToLeft();
        Assert.AreNotEqual(parsed, boxed);
        Assert.IsTrue(parsed.GeometryEquals(boxed));
        Assert.AreEqual(parsed.GeometryHash, boxed.GeometryHash);
        Assert.AreSame(parsed, parsed.WithViewBox(VectorPath.DefaultViewBox));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => parsed.WithViewBox(new Rect(0, 0, 0, 5)));
    }

    // ---- The even-odd rule ----

    /// <summary>Exact coverage of polygons under a winding rule: 256 rows per pixel, exact spans along x.</summary>
    private static double[] Reference(List<(double X, double Y)[]> contours, bool evenOdd, int width, int height)
    {
        const int SubRows = 256;
        var coverage = new double[width * height];
        var crossings = new List<(double X, int Direction)>();
        for (int row = 0; row < height; row++)
        {
            for (int s = 0; s < SubRows; s++)
            {
                double y = row + (s + 0.5) / SubRows;
                crossings.Clear();
                foreach (var contour in contours)
                {
                    for (int i = 0; i < contour.Length; i++)
                    {
                        var a = contour[i];
                        var b = contour[(i + 1) % contour.Length];
                        if ((a.Y <= y && b.Y > y) || (b.Y <= y && a.Y > y))
                            crossings.Add((a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y), b.Y > a.Y ? 1 : -1));
                    }
                }

                crossings.Sort((p, q) => p.X.CompareTo(q.X));
                int winding = 0;
                for (int i = 0; i < crossings.Count; i++)
                {
                    bool inside = evenOdd ? (winding & 1) != 0 : winding != 0;
                    if (inside && i > 0)
                    {
                        double x0 = Math.Max(0, crossings[i - 1].X), x1 = Math.Min(width, crossings[i].X);
                        for (int px = (int)Math.Floor(x0); px < x1; px++)
                            coverage[row * width + px] += Math.Max(0, Math.Min(x1, px + 1) - Math.Max(x0, px)) / SubRows;
                    }

                    winding += crossings[i].Direction;
                }
            }
        }

        return coverage;
    }

    private static double MaxError(GlyphBitmap mask, double[] reference, int width, int height)
    {
        double worst = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int mx = x - mask.Left, my = y - mask.Top;
                int value = mx >= 0 && my >= 0 && mx < mask.Width && my < mask.Height ? mask.Coverage[my * mask.Width + mx] : 0;
                worst = Math.Max(worst, Math.Abs(value - 255 * reference[y * width + x]));
            }
        }

        return worst;
    }

    private static GlyphBitmap Rasterize(List<(double X, double Y)[]> contours, bool evenOdd, bool vectors)
    {
        var rasterizer = new OutlineRasterizer { EvenOdd = evenOdd, UseVectors = vectors };
        rasterizer.Begin(new OutlineTransform(1, 0, 0, 1, 0, 0));
        foreach (var contour in contours)
        {
            rasterizer.MoveTo((float)contour[0].X, (float)contour[0].Y);
            for (int i = 1; i < contour.Length; i++)
                rasterizer.LineTo((float)contour[i].X, (float)contour[i].Y);
            rasterizer.Close();
        }

        return rasterizer.Finish();
    }

    private static int ReferenceRasterizerSample(GlyphBitmap mask, int x, int y)
    {
        int mx = x - mask.Left, my = y - mask.Top;
        return mx >= 0 && my >= 0 && mx < mask.Width && my < mask.Height ? mask.Coverage[my * mask.Width + mx] : 0;
    }

    [TestMethod]
    public void EvenOddCoverageIsExactOnSelfIntersectingPolygonsWithAndWithoutVectors()
    {
        // Random self-intersecting polygons and overlapping contours, where winding numbers up to three and of
        // both signs meet inside pixels: the cases where folded accumulated area alone would be wrong.
        var random = new Random(7);
        double worst = 0;
        for (int shape = 0; shape < 24; shape++)
        {
            var contours = new List<(double X, double Y)[]>();
            int count = 1 + shape % 3;
            for (int c = 0; c < count; c++)
            {
                var points = new (double X, double Y)[3 + random.Next(6)];
                for (int i = 0; i < points.Length; i++)
                    points[i] = (1 + random.NextDouble() * 18, 1 + random.NextDouble() * 18);
                contours.Add(points);
            }

            foreach (bool evenOdd in new[] { true, false })
            {
                double[] reference = Reference(contours, evenOdd, 20, 20);
                GlyphBitmap vector = Rasterize(contours, evenOdd, true);
                GlyphBitmap scalar = Rasterize(contours, evenOdd, false);
                CollectionAssert.AreEqual(scalar.Coverage, vector.Coverage, "shape " + shape + ": the vector pass equals the scalar one");
                double error = MaxError(vector, reference, 20, 20);
                worst = Math.Max(worst, error);
                Assert.IsTrue(error <= 1.5, "shape " + shape + (evenOdd ? " even-odd" : " non-zero") + ": error " + error);
            }
        }
    }

    // ---- Strokes ----

    private static GlyphBitmap Stroke(VectorPath path, float width, StrokeJoin join, StrokeCap cap, float miterLimit = 4, float scale = 1)
    {
        var rasterizer = new OutlineRasterizer();
        rasterizer.Begin(new OutlineTransform(1, 0, 0, 1, 0, 0));
        new PathStroker().Stroke(rasterizer, path.Commands, path.Coordinates, new OutlineTransform(scale, 0, 0, scale, 0, 0), width * scale / 2, join, cap, miterLimit);
        return rasterizer.Finish();
    }

    private static double Area(GlyphBitmap mask)
    {
        double sum = 0;
        foreach (byte b in mask.Coverage)
            sum += b / 255.0;
        return sum;
    }

    [TestMethod]
    public void JoinsAtARightAngleFillTheCornerAsMiterRoundOrBevel()
    {
        // An L from (2, 10) to (10, 10) to (10, 2), 4 wide: two 8 x 4 rectangles overlapping in a 2 x 2 square at the
        // inner side of the corner, plus on the outer side a 2 x 2 square (miter), a quarter disc (round) or a
        // triangle of half that (bevel).
        VectorPath corner = VectorPath.Parse("M2 10 L10 10 L10 2");
        double body = 2 * 8 * 4 - 2 * 2;
        Assert.AreEqual(body + 4, Area(Stroke(corner, 4, StrokeJoin.Miter, StrokeCap.Butt)), 0.05);
        Assert.AreEqual(body + Math.PI, Area(Stroke(corner, 4, StrokeJoin.Round, StrokeCap.Butt)), 0.05);
        Assert.AreEqual(body + 2, Area(Stroke(corner, 4, StrokeJoin.Bevel, StrokeCap.Butt)), 0.05);

        // The miter of a right angle is sqrt(2) times the width: a limit below that bevels it.
        Assert.AreEqual(body + 2, Area(Stroke(corner, 4, StrokeJoin.Miter, StrokeCap.Butt, miterLimit: 1.4f)), 0.05);
        Assert.AreEqual(body + 4, Area(Stroke(corner, 4, StrokeJoin.Miter, StrokeCap.Butt, miterLimit: 1.42f)), 0.05);
    }

    [TestMethod]
    public void SelfOverlappingStrokesAreCoveredOnceNotTwice()
    {
        // A line that doubles back over itself, and a tight zigzag: overlaps must not show as anything but full.
        GlyphBitmap back = Stroke(VectorPath.Parse("M2 5 L14 5 L6 5"), 2, StrokeJoin.Round, StrokeCap.Butt);
        Assert.AreEqual(12 * 2 + Math.PI / 2, Area(back), 0.1, "the 12 x 2 rectangle and a half circle at the turn");

        GlyphBitmap zigzag = Stroke(VectorPath.Parse("M2 2 L6 22 L10 2 L14 22"), 3, StrokeJoin.Miter, StrokeCap.Butt, miterLimit: 10);
        Assert.AreEqual(255, ReferenceRasterizerSample(zigzag, 5, 20), "inside the turn, where the pieces overlap");
        Assert.AreEqual(255, ReferenceRasterizerSample(zigzag, 5, 23), "in the miter below the turn");
        Assert.AreEqual(0, ReferenceRasterizerSample(zigzag, 6, 4), "between the strokes");
    }
}
