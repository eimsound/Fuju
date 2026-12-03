using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Typography.Rasterization;

[TestClass]
public sealed class OutlineRasterizerTests
{
    // Errors are in levels of 255. A polygon's coverage is exact up to rounding to a level (0.5), the
    // 1/1024-pixel snapping of y (at most about 0.18 of a level per edge in a pixel) and fixed point.
    private const double PolygonBound = 1.0;

    // Curves add the flattening tolerance of 1/128 pixel: up to 255/128 = 2 levels where a pixel's length
    // of curve sags by the full tolerance, on top of the polygon error.
    private const double CurveBound = 2.75;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AnAxisAlignedRectangleHasExactCoverageAndPlacement()
    {
        var rasterizer = new OutlineRasterizer();
        var path = new TestPath().Rectangle(2.25, 3.5, 10.75, 7.125);
        GlyphBitmap mask = path.Rasterize(rasterizer);

        Assert.AreEqual(2, mask.Left);
        Assert.AreEqual(3, mask.Top);
        Assert.AreEqual(9, mask.Width);
        Assert.AreEqual(5, mask.Height);
        var polygon = new (double X, double Y)[] { (2.25, 3.5), (10.75, 3.5), (10.75, 7.125), (2.25, 7.125) };
        for (int y = 0; y < mask.Height; y++)
        {
            for (int x = 0; x < mask.Width; x++)
            {
                double expected = 255 * ReferenceRasterizer.PolygonPixelArea(polygon, mask.Left + x, mask.Top + y);
                Assert.AreEqual(expected, mask.Coverage[(y * mask.Width) + x], 0.5 + 1e-9, $"pixel {x},{y}");
            }
        }
    }

    [TestMethod]
    public void RotatedRectanglesHaveExactAreaCoverage()
    {
        var rasterizer = new OutlineRasterizer();
        double worst = 0;
        for (int i = 0; i < 48; i++)
        {
            double angle = i * Math.PI / 37;
            double cx = 20 + (i * 0.137), cy = 15 + (i * 0.311);
            var corners = Rotated(cx, cy, 13.3, 4.7, angle);
            GlyphBitmap mask = new TestPath().Polygon(corners).Rasterize(rasterizer);
            worst = Math.Max(worst, MaxPolygonError(mask, corners));
        }

        TestContext.WriteLine($"rotated rectangles: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(PolygonBound, worst);
    }

    [TestMethod]
    public void TrianglesOfEveryShapeHaveExactAreaCoverage()
    {
        var random = new Random(7);
        var rasterizer = new OutlineRasterizer();
        double worst = 0;
        for (int i = 0; i < 200; i++)
        {
            double scale = i < 100 ? 6 : 60;
            var triangle = new (double X, double Y)[3];
            for (int k = 0; k < 3; k++)
            {
                triangle[k] = ((random.NextDouble() - 0.5) * scale, (random.NextDouble() - 0.5) * scale);
            }

            GlyphBitmap mask = new TestPath().Polygon(triangle).Rasterize(rasterizer);
            worst = Math.Max(worst, MaxPolygonError(mask, triangle));
        }

        TestContext.WriteLine($"triangles: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(PolygonBound, worst);
    }

    [TestMethod]
    [DataRow(true, 3.3)]
    [DataRow(true, 9.71)]
    [DataRow(true, 31.4)]
    [DataRow(false, 3.3)]
    [DataRow(false, 9.71)]
    [DataRow(false, 31.4)]
    public void CirclesFromCurvesMatchTheTrueDisc(bool cubic, double radius)
    {
        double cx = 40.37, cy = 40.81;
        var path = cubic ? new TestPath().CubicCircle(cx, cy, radius) : new TestPath().QuadCircle(cx, cy, radius);
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer());

        // Eight cubic arcs stay within 1e-5 * radius of the circle; sixteen quadratic arcs bulge out by up
        // to about (1 / cos(pi / 16) - 1) / 8 * radius, which the bound for them includes.
        double worst = 0, inkExpected = 0, ink = 0;
        int left = (int)Math.Floor(cx - radius) - 1, top = (int)Math.Floor(cy - radius) - 1;
        int size = (int)Math.Ceiling(2 * radius) + 3;
        for (int y = top; y < top + size; y++)
        {
            for (int x = left; x < left + size; x++)
            {
                double expected = 255 * ReferenceRasterizer.DiscPixelArea(cx, cy, radius, x, y);
                int actual = ReferenceRasterizer.Sample(mask, x, y);
                worst = Math.Max(worst, Math.Abs(expected - actual));
                inkExpected += expected;
                ink += actual;
            }
        }

        double quadDeviation = cubic ? 0 : 255 * radius * ((1 / Math.Cos(Math.PI / 16)) - 1) / 8;
        TestContext.WriteLine($"{(cubic ? "cubic" : "quadratic")} circle r={radius}: worst {worst:F3} levels, ink {ink} of {inkExpected:F1}");
        Assert.IsLessThanOrEqualTo(CurveBound + quadDeviation, worst);
        // Chords lie inside the curve, so ink is lost along the whole perimeter: at most two thirds of the
        // tolerance times its length.
        double inkBound = (2 * Math.PI * radius * 255 * OutlineRasterizer.FlatteningTolerance * 2 / 3) + 4;
        Assert.AreEqual(inkExpected, ink, inkBound + (cubic ? 0 : 2 * Math.PI * radius * quadDeviation));
    }

    [TestMethod]
    public void SameDirectionOverlapsAndContainedContoursAreFilled()
    {
        var rasterizer = new OutlineRasterizer();
        var path = new TestPath()
            .Rectangle(1.5, 1.5, 20.5, 12.25)
            .Rectangle(10.25, 4.75, 30.75, 16.5)   // overlaps, same direction
            .Rectangle(4.3, 4.3, 7.7, 9.6);        // inside the first, same direction: still filled
        GlyphBitmap mask = path.Rasterize(rasterizer);
        double error = ReferenceRasterizer.MaxError(mask, path.Flatten(TestPath.Identity), out _);
        TestContext.WriteLine($"same-direction overlaps: worst error {error:F3} levels");
        Assert.IsLessThanOrEqualTo(PolygonBound, error);
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 15, 8));
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 6, 7));
    }

    [TestMethod]
    public void OppositeDirectionContoursCutHoles()
    {
        var path = new TestPath()
            .Rectangle(2.5, 2.5, 30.5, 22.5)
            .Rectangle(8.25, 6.75, 20.6, 15.1, reverse: true)
            .CubicCircle(25, 18, 3.2, reverse: true);
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer());
        double error = ReferenceRasterizer.MaxError(mask, path.Flatten(TestPath.Identity), out _);
        TestContext.WriteLine($"holes: worst error {error:F3} levels");
        Assert.IsLessThanOrEqualTo(CurveBound, error);
        Assert.AreEqual(0, ReferenceRasterizer.Sample(mask, 14, 10));
        Assert.AreEqual(0, ReferenceRasterizer.Sample(mask, 25, 18));
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 5, 20));
    }

    [TestMethod]
    public void ASelfIntersectingStarIsFilledUnderTheNonZeroRule()
    {
        // A pentagram: its centre has winding number 2 and is filled under the non-zero rule.
        var points = new (double X, double Y)[5];
        for (int i = 0; i < 5; i++)
        {
            double a = (-Math.PI / 2) + (i * 4 * Math.PI / 5);
            points[i] = (30.3 + (25 * Math.Cos(a)), 30.6 + (25 * Math.Sin(a)));
        }

        var path = new TestPath().Polygon(points);
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer());
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 30, 30));

        int wrong = CountPixelsAbove(mask, path, PolygonBound, out double worst);
        TestContext.WriteLine($"pentagram: {wrong} pixels beyond {PolygonBound} levels, worst {worst:F1}");
        Assert.AreEqual(0, wrong);
    }

    [TestMethod]
    public void AFigureEightIsFilledOnBothLobes()
    {
        // The two lobes wind in opposite directions (+1 and -1); both are inside under the non-zero rule.
        var path = new TestPath().Polygon((2.2, 2.4), (30.6, 20.3), (30.6, 2.4), (2.2, 20.3));
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer());
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 4, 11));
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 29, 11));
        Assert.AreEqual(0, ReferenceRasterizer.Sample(mask, 16, 4));

        // At the crossing +1 and -1 share a pixel, where accumulated areas would cancel.
        int wrong = CountPixelsAbove(mask, path, PolygonBound, out double worst);
        TestContext.WriteLine($"figure eight: {wrong} pixels beyond {PolygonBound} levels, worst {worst:F1}");
        Assert.AreEqual(0, wrong);
    }

    [TestMethod]
    public void CoincidentEdgesOfOverlappingContoursAreExact()
    {
        // Two same-direction rectangles share the left edge x = 2.5. The pixel column it crosses is half
        // covered, but the accumulated area there is 2 * 0.5, which would clamp to fully covered; the
        // pixels that edges of two contours pass through are computed exactly instead.
        var path = new TestPath().Rectangle(2.5, 0, 8, 10).Rectangle(2.5, 3, 12, 6).Rectangle(7.5, 2.5, 9.25, 8.75);
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer());
        Assert.AreEqual(128, ReferenceRasterizer.Sample(mask, 2, 1));
        Assert.AreEqual(128, ReferenceRasterizer.Sample(mask, 2, 4));
        double error = ReferenceRasterizer.MaxError(mask, path.Flatten(TestPath.Identity), out _);
        Assert.IsLessThanOrEqualTo(PolygonBound, error);
    }

    [TestMethod]
    public void WithoutOverlapResolutionCoincidentEdgesComeOutTooDark()
    {
        // The accumulated-area approximation FreeType also makes: half covered, but 2 * 0.5 clamps to 1.
        var path = new TestPath().Rectangle(2.5, 0, 8, 10).Rectangle(2.5, 3, 12, 6);
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer { ResolvesOverlaps = false });
        Assert.AreEqual(128, ReferenceRasterizer.Sample(mask, 2, 1));
        Assert.AreEqual(255, ReferenceRasterizer.Sample(mask, 2, 4));

        // Glyphs without overlaps are the same either way.
        var plain = new TestPath().CubicCircle(20, 20, 12).CubicCircle(20, 20, 7, reverse: true).Rectangle(34, 5, 38, 35);
        CollectionAssert.AreEqual(plain.Rasterize(new OutlineRasterizer()).Coverage, plain.Rasterize(new OutlineRasterizer { ResolvesOverlaps = false }).Coverage);
    }

    [TestMethod]
    public void RandomSelfIntersectingOutlinesAreExact()
    {
        // Random polygons and curves that cross themselves and each other everywhere, small enough that
        // many crossings, turns and touching chains fall inside one pixel; both directions of travel.
        var random = new Random(29);
        var rasterizer = new OutlineRasterizer();
        double worst = 0;
        for (int i = 0; i < 12; i++)
        {
            var path = new TestPath();
            double size = i % 3 == 0 ? 3 : i % 3 == 1 ? 8 : 25;
            int contours = random.Next(1, 4);
            for (int c = 0; c < contours; c++)
            {
                path.MoveTo(random.NextDouble() * size, random.NextDouble() * size);
                int n = random.Next(2, 9);
                for (int k = 0; k < n; k++)
                {
                    double x = random.NextDouble() * size, y = random.NextDouble() * size;
                    switch (random.Next(3))
                    {
                        case 0: path.LineTo(x, y); break;
                        case 1: path.QuadTo(random.NextDouble() * size, random.NextDouble() * size, x, y); break;
                        default: path.CubicTo(random.NextDouble() * size, random.NextDouble() * size, random.NextDouble() * size, random.NextDouble() * size, x, y); break;
                    }
                }

                path.Close();
            }

            var transform = new OutlineTransform(1, 0, 0, 1, (float)random.NextDouble(), (float)random.NextDouble());
            GlyphBitmap mask = path.Rasterize(rasterizer, transform);
            worst = Math.Max(worst, ReferenceRasterizer.MaxError(mask, path.Flatten(transform), out _));
        }

        TestContext.WriteLine($"random self-intersecting outlines: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(CurveBound, worst);
    }

    [TestMethod]
    public void AxisAlignedOverlapsOnPixelBoundariesAreExact()
    {
        // Edges, corners and horizontal lines exactly on pixel boundaries and on each other.
        var random = new Random(31);
        var rasterizer = new OutlineRasterizer();
        double worst = 0;
        for (int i = 0; i < 200; i++)
        {
            var path = new TestPath();
            for (int k = 0; k < 4; k++)
            {
                double x0 = random.Next(0, 16) * 0.5, y0 = random.Next(0, 16) * 0.5;
                double x1 = x0 + (random.Next(1, 10) * 0.5), y1 = y0 + (random.Next(1, 10) * 0.5);
                path.Rectangle(x0, y0, x1, y1, reverse: random.Next(4) == 0);
            }

            GlyphBitmap mask = path.Rasterize(rasterizer);
            worst = Math.Max(worst, ReferenceRasterizer.MaxError(mask, path.Flatten(TestPath.Identity), out _));
        }

        TestContext.WriteLine($"axis-aligned overlaps: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(PolygonBound, worst);
    }

    [TestMethod]
    public void ManyOverlappingContoursAreExact()
    {
        // Strokes crossing at every angle, as in an unmerged variable CJK glyph, with crossings inside pixels.
        var random = new Random(17);
        var rasterizer = new OutlineRasterizer();
        double worst = 0;
        for (int i = 0; i < 8; i++)
        {
            var path = new TestPath();
            for (int k = 0; k < 6; k++)
            {
                double angle = random.NextDouble() * Math.PI;
                path.Polygon(Rotated(10 + (random.NextDouble() * 20), 10 + (random.NextDouble() * 20), 4 + (random.NextDouble() * 20), 0.6 + (random.NextDouble() * 3), angle));
            }

            path.CubicCircle(20, 20, 3 + (random.NextDouble() * 9));
            GlyphBitmap mask = path.Rasterize(rasterizer);
            worst = Math.Max(worst, ReferenceRasterizer.MaxError(mask, path.Flatten(TestPath.Identity), out _));
        }

        TestContext.WriteLine($"overlapping strokes: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(CurveBound, worst);
    }

    [TestMethod]
    public void SubpixelOffsetsMoveCoverageWithoutChangingIt()
    {
        var rasterizer = new OutlineRasterizer();
        var path = new TestPath().Rectangle(0, -7, 5.3, 0);
        double area = 5.3 * 7 * 255;
        for (int i = 0; i < 8; i++)
        {
            float s = i / 8f;
            GlyphBitmap mask = path.Rasterize(rasterizer, new OutlineTransform(1, 0, 0, 1, s, 0));
            Assert.AreEqual(0, mask.Left);
            Assert.AreEqual(-7, mask.Top);
            Assert.AreEqual(s + 5.3 > 6 ? 7 : 6, mask.Width);
            Assert.AreEqual(area, Sum(mask), mask.Width * mask.Height * 0.5);

            // The offset is the same as moving the outline.
            GlyphBitmap moved = new TestPath().Rectangle(s, -7, s + 5.3, 0).Rasterize(rasterizer);
            CollectionAssert.AreEqual(moved.Coverage, mask.Coverage);
        }
    }

    [TestMethod]
    public void FontUnitsAreScaledAndFlippedOntoTheBaseline()
    {
        // 1000 units per em at 20 px and scale 2: 0.04 device pixels per unit. A box from the baseline up to
        // 700 units and from 100 to 600 units across becomes 28 pixels above the baseline, x 4 to 24.
        var path = new TestPath().Rectangle(100, 0, 600, 700);
        GlyphBitmap mask = path.Rasterize(new OutlineRasterizer(), OutlineTransform.ForFontUnits(1000, 20, 2, 0.5f));
        Assert.AreEqual(4, mask.Left);
        Assert.AreEqual(-28, mask.Top);
        Assert.AreEqual(21, mask.Width);
        Assert.AreEqual(28, mask.Height);
        Assert.AreEqual(128, mask.Coverage[0]);
        Assert.AreEqual(255, mask.Coverage[1]);
        Assert.AreEqual(128, mask.Coverage[20]);

        GlyphBitmap pixels = path.Rasterize(new OutlineRasterizer(), OutlineTransform.ForPixelsYUp(0));
        Assert.AreEqual(-700, pixels.Top);
        Assert.AreEqual(100, pixels.Left);
    }

    [TestMethod]
    public void MasksAreTight()
    {
        var random = new Random(11);
        var rasterizer = new OutlineRasterizer();
        for (int i = 0; i < 300; i++)
        {
            var path = new TestPath();
            int contours = random.Next(1, 4);
            for (int c = 0; c < contours; c++)
            {
                double x = (random.NextDouble() * 40) - 20, y = (random.NextDouble() * 40) - 20;
                path.MoveTo(x, y);
                for (int k = 0; k < 4; k++)
                {
                    double nx = (random.NextDouble() * 40) - 20, ny = (random.NextDouble() * 40) - 20;
                    if (k % 2 == 0)
                    {
                        path.QuadTo((random.NextDouble() * 60) - 30, (random.NextDouble() * 60) - 30, nx, ny);
                    }
                    else
                    {
                        path.LineTo(nx, ny);
                    }
                }

                path.Close();
            }

            GlyphBitmap mask = path.Rasterize(rasterizer, new OutlineTransform(0.3f + (i * 0.01f), 0, 0, 0.3f + (i * 0.01f), (float)random.NextDouble(), 0));
            if (mask.Width == 0)
            {
                Assert.AreEqual(0, mask.Height);
                Assert.IsEmpty(mask.Coverage);
                continue;
            }

            Assert.HasCount(mask.Width * mask.Height, mask.Coverage);
            Assert.IsTrue(RowHasInk(mask, 0) && RowHasInk(mask, mask.Height - 1), "top or bottom row is empty");
            Assert.IsTrue(ColumnHasInk(mask, 0) && ColumnHasInk(mask, mask.Width - 1), "left or right column is empty");
        }
    }

    [TestMethod]
    public void TinyGlyphsKeepTheirArea()
    {
        var rasterizer = new OutlineRasterizer();
        GlyphBitmap dot = new TestPath().Rectangle(3.2, 4.1, 3.5, 4.4).Rasterize(rasterizer);
        Assert.AreEqual(1, dot.Width);
        Assert.AreEqual(1, dot.Height);
        Assert.AreEqual(3, dot.Left);
        Assert.AreEqual(4, dot.Top);
        Assert.AreEqual(0.09 * 255, dot.Coverage[0], 1.0);

        // A dot across four pixels splits its area between them.
        GlyphBitmap split = new TestPath().CubicCircle(10, 10, 0.4).Rasterize(rasterizer);
        Assert.AreEqual(2, split.Width);
        Assert.AreEqual(2, split.Height);
        Assert.AreEqual(Math.PI * 0.16 * 255, Sum(split), 3.0);

        // Less than half a level of ink is no ink.
        GlyphBitmap nothing = new TestPath().Rectangle(1, 1, 1.03, 1.03).Rasterize(rasterizer);
        Assert.AreEqual(0, nothing.Width);
        Assert.IsEmpty(nothing.Coverage);
    }

    [TestMethod]
    public void LargeGlyphsAreCorrectAndReuseTheBuffers()
    {
        var rasterizer = new OutlineRasterizer();
        double cx = 400.4, cy = 380.7, r = 377.3;
        GlyphBitmap big = new TestPath().CubicCircle(cx, cy, r).Rasterize(rasterizer);
        Assert.AreEqual(755, big.Width, 1);
        Assert.AreEqual(Math.PI * r * r * 255, Sum(big), 2 * Math.PI * r * 255 * OutlineRasterizer.FlatteningTolerance);

        // Sample the edge, where the error is.
        var random = new Random(3);
        double worst = 0;
        for (int i = 0; i < 400; i++)
        {
            double a = random.NextDouble() * 2 * Math.PI;
            int x = (int)Math.Floor(cx + (r * Math.Cos(a))), y = (int)Math.Floor(cy + (r * Math.Sin(a)));
            double expected = 255 * ReferenceRasterizer.DiscPixelArea(cx, cy, r, x, y);
            worst = Math.Max(worst, Math.Abs(expected - ReferenceRasterizer.Sample(big, x, y)));
        }

        TestContext.WriteLine($"r={r} circle edge: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(CurveBound, worst);

        // A small glyph after a large one sees clean buffers.
        GlyphBitmap small = new TestPath().Rectangle(0.5, 0.5, 2.5, 1.5).Rasterize(rasterizer);
        CollectionAssert.AreEqual(new byte[] { 64, 128, 64, 64, 128, 64 }, small.Coverage);
    }

    [TestMethod]
    public void MasksBeyondTheLimitAreEmpty()
    {
        var rasterizer = new OutlineRasterizer();
        int n = OutlineRasterizer.MaxDimension;
        Assert.AreEqual(n, new TestPath().Rectangle(0, 0, n, 1).Rasterize(rasterizer).Width);
        Assert.AreEqual(0, new TestPath().Rectangle(0, 0, n + 1, 1).Rasterize(rasterizer).Width);
        Assert.AreEqual(0, new TestPath().Rectangle(0, 0, 1, n + 0.5).Rasterize(rasterizer).Width);
    }

    [TestMethod]
    public void DegenerateInputGivesAnEmptyMaskOrTheSensibleOne()
    {
        var rasterizer = new OutlineRasterizer();
        Assert.AreEqual(0, new TestPath().Rasterize(rasterizer).Width, "nothing");
        Assert.AreEqual(0, new TestPath().MoveTo(3, 3).Rasterize(rasterizer).Width, "a lone point");
        Assert.AreEqual(0, new TestPath().MoveTo(3, 3).LineTo(9, 9).Close().Rasterize(rasterizer).Width, "a line");
        Assert.AreEqual(0, new TestPath().Polygon((0, 0), (5, 5), (10, 10)).Rasterize(rasterizer).Width, "collinear");
        Assert.AreEqual(0, new TestPath().Polygon((0, 0), (5, double.NaN), (10, 0)).Rasterize(rasterizer).Width, "NaN");
        Assert.AreEqual(0, new TestPath().Polygon((0, 0), (5, double.PositiveInfinity), (10, 0)).Rasterize(rasterizer).Width, "infinity");
        Assert.AreEqual(0, new TestPath().Polygon((0, 0), (5, 1e7), (10, 0)).Rasterize(rasterizer).Width, "far away");
        Assert.AreEqual(0, new TestPath().MoveTo(0, 0).QuadTo(1e5, 1e5, 10, 0).Close().Rasterize(rasterizer).Width, "a wild control point");
        Assert.AreEqual(0, new TestPath().MoveTo(0, 0).CubicTo(float.NaN, 0, 3, 3, 10, 0).Close().Rasterize(rasterizer).Width, "a NaN control point");

        // Bad input leaves the rasteriser usable.
        GlyphBitmap square = new TestPath().Rectangle(0, 0, 2, 2).Rasterize(rasterizer);
        CollectionAssert.AreEqual(new byte[] { 255, 255, 255, 255 }, square.Coverage);

        // Open contours are closed; repeated points and empty contours change nothing.
        GlyphBitmap open = new TestPath().MoveTo(0, 0).LineTo(2, 0).LineTo(2, 2).LineTo(0, 2).Rasterize(rasterizer);
        CollectionAssert.AreEqual(square.Coverage, open.Coverage);
        GlyphBitmap noisy = new TestPath().MoveTo(7, 7).MoveTo(0, 0).LineTo(0, 0).LineTo(2, 0).LineTo(2, 0).LineTo(2, 2).LineTo(0, 2).Close().MoveTo(5, 5).Close().Rasterize(rasterizer);
        CollectionAssert.AreEqual(square.Coverage, noisy.Coverage);

        // A line with no contour starts at the current point: the origin, then the last contour's start.
        GlyphBitmap implicitStart = new TestPath().LineTo(2, 0).LineTo(2, 2).LineTo(0, 2).Close().LineTo(-2, 0).LineTo(-2, 2).LineTo(0, 2).Rasterize(rasterizer);
        Assert.AreEqual(-2, implicitStart.Left);
        Assert.AreEqual(4, implicitStart.Width);
        Assert.IsTrue(Array.TrueForAll(implicitStart.Coverage, v => v == 255));
    }

    [TestMethod]
    public void BeginDiscardsAnUnfinishedOutline()
    {
        var rasterizer = new OutlineRasterizer();
        rasterizer.Begin(TestPath.Identity);
        rasterizer.MoveTo(0, 0);
        rasterizer.LineTo(50, 0);
        rasterizer.LineTo(50, 50);
        GlyphBitmap square = new TestPath().Rectangle(0, 0, 2, 2).Rasterize(rasterizer);
        Assert.AreEqual(2, square.Width);
    }

    [TestMethod]
    public void AppendRejectsMalformedCommandBuffers()
    {
        var rasterizer = new OutlineRasterizer();
        rasterizer.Begin(TestPath.Identity);
        Assert.ThrowsExactly<ArgumentException>(() => rasterizer.Append([(byte)OutlineVerb.MoveTo, (byte)OutlineVerb.QuadTo], [0, 0, 1, 1]));
        Assert.ThrowsExactly<ArgumentException>(() => rasterizer.Append([9], [0, 0]));
    }

    [TestMethod]
    public void ScalarAndVectorPassesAreBitIdentical()
    {
        var vector = new OutlineRasterizer { UseVectors = true };
        var scalar = new OutlineRasterizer { UseVectors = false };
        var random = new Random(5);
        for (int i = 0; i < 200; i++)
        {
            var path = new TestPath();
            for (int c = 0; c < 3; c++)
            {
                path.MoveTo(random.NextDouble() * 70, random.NextDouble() * 70);
                for (int k = 0; k < 5; k++)
                {
                    path.CubicTo(random.NextDouble() * 70, random.NextDouble() * 70, random.NextDouble() * 70, random.NextDouble() * 70, random.NextDouble() * 70, random.NextDouble() * 70);
                }

                path.Close();
            }

            GlyphBitmap a = path.Rasterize(vector), b = path.Rasterize(scalar);
            Assert.AreEqual(a.Left, b.Left);
            Assert.AreEqual(a.Top, b.Top);
            Assert.AreEqual(a.Width, b.Width);
            CollectionAssert.AreEqual(b.Coverage, a.Coverage);
        }
    }

    [TestMethod]
    public void RandomCurvedShapesMatchTheReference()
    {
        var random = new Random(23);
        var rasterizer = new OutlineRasterizer();
        double worst = 0;
        for (int i = 0; i < 12; i++)
        {
            // One contour each, so that no two contours overlap; self-crossings are excluded by keeping the
            // points in angular order around a centre.
            var path = new TestPath();
            int n = random.Next(3, 9);
            double cx = 20, cy = 20;
            for (int k = 0; k <= n; k++)
            {
                double a = 2 * Math.PI * k / n, r = 8 + (random.NextDouble() * 8);
                double x = cx + (r * Math.Cos(a)), y = cy + (r * Math.Sin(a));
                if (k == 0)
                {
                    path.MoveTo(x, y);
                }
                else
                {
                    double am = 2 * Math.PI * (k - 0.5) / n, rm = 9 + (random.NextDouble() * 6);
                    path.QuadTo(cx + (rm * Math.Cos(am)), cy + (rm * Math.Sin(am)), x, y);
                }
            }

            path.Close();
            var transform = new OutlineTransform(1, 0, 0, 1, (float)random.NextDouble(), 0);
            GlyphBitmap mask = path.Rasterize(rasterizer, transform);
            worst = Math.Max(worst, ReferenceRasterizer.MaxError(mask, path.Flatten(transform), out _));
        }

        TestContext.WriteLine($"random curved shapes: worst error {worst:F3} levels");
        Assert.IsLessThanOrEqualTo(CurveBound, worst);
    }

    [TestMethod]
    public void OnlyTheMaskIsAllocatedOnceWarm()
    {
        var rasterizer = new OutlineRasterizer();
        var path = new TestPath().CubicCircle(30, 30, 20).Rectangle(5, 5, 50, 12).QuadCircle(40, 40, 9);
        var verbs = path.Verbs.ToArray();
        var coordinates = path.Coordinates.ToArray();
        for (int i = 0; i < 3; i++)
        {
            rasterizer.Begin(TestPath.Identity);
            rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(verbs.AsSpan()), coordinates);
            rasterizer.Finish();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        rasterizer.Begin(TestPath.Identity);
        rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(verbs.AsSpan()), coordinates);
        GlyphBitmap mask = rasterizer.Finish();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsLessThanOrEqualTo(mask.Coverage.Length + 32L, allocated, $"{allocated} bytes for a {mask.Coverage.Length}-byte mask");
    }

    private static (double X, double Y)[] Rotated(double cx, double cy, double w, double h, double angle)
    {
        double c = Math.Cos(angle), s = Math.Sin(angle);
        var corners = new (double X, double Y)[4];
        (double, double)[] local = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)];
        for (int i = 0; i < 4; i++)
        {
            (double x, double y) = local[i];
            corners[i] = (cx + (x * c) - (y * s), cy + (x * s) + (y * c));
        }

        return corners;
    }

    private static double MaxPolygonError(GlyphBitmap mask, (double X, double Y)[] polygon)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (x, y) in polygon)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        double worst = 0;
        for (int y = (int)Math.Floor(minY) - 1; y <= (int)Math.Ceiling(maxY); y++)
        {
            for (int x = (int)Math.Floor(minX) - 1; x <= (int)Math.Ceiling(maxX); x++)
            {
                double expected = 255 * ReferenceRasterizer.PolygonPixelArea(polygon, x, y);
                worst = Math.Max(worst, Math.Abs(expected - ReferenceRasterizer.Sample(mask, x, y)));
            }
        }

        return worst;
    }

    private static int CountPixelsAbove(GlyphBitmap mask, TestPath path, double bound, out double worst)
    {
        var contours = path.Flatten(TestPath.Identity);
        int left = mask.Left - 1, top = mask.Top - 1, width = mask.Width + 2, height = mask.Height + 2;
        double[] reference = ReferenceRasterizer.Coverage(contours, left, top, width, height);
        int count = 0;
        worst = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double error = Math.Abs((255 * Math.Min(1, reference[(y * width) + x])) - ReferenceRasterizer.Sample(mask, left + x, top + y));
                worst = Math.Max(worst, error);
                if (error > bound)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static long Sum(GlyphBitmap mask)
    {
        long sum = 0;
        foreach (byte b in mask.Coverage)
        {
            sum += b;
        }

        return sum;
    }

    private static bool RowHasInk(GlyphBitmap mask, int row)
    {
        for (int x = 0; x < mask.Width; x++)
        {
            if (mask.Coverage[(row * mask.Width) + x] != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ColumnHasInk(GlyphBitmap mask, int column)
    {
        for (int y = 0; y < mask.Height; y++)
        {
            if (mask.Coverage[(y * mask.Width) + column] != 0)
            {
                return true;
            }
        }

        return false;
    }

    [TestMethod]
    public void FinishIntoWindowClippingAndIncludeHandleReuseClipAccuracyAndExtents()
    {
        var rasterizer = new OutlineRasterizer();
        var rectPath = new TestPath().Rectangle(2.25, 2.5, 10.75, 8.75);
        GlyphBitmap expected = rectPath.Rasterize(rasterizer);

        // Pre-filled dirty buffer is completely overwritten to match Finish().
        byte[] largeBuf = new byte[512];
        Array.Fill(largeBuf, (byte)0xAA);
        rasterizer.Begin(TestPath.Identity);
        rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Verbs)), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Coordinates));
        GlyphBitmap reused = rasterizer.FinishInto(largeBuf);
        Assert.AreSame(largeBuf, reused.Coverage);
        Assert.AreEqual(expected.Width, reused.Width);
        Assert.AreEqual(expected.Height, reused.Height);
        CollectionAssert.AreEqual(expected.Coverage, reused.Coverage.AsSpan(0, expected.Width * expected.Height).ToArray());

        // Zero allocation once buffer is reused.
        for (int i = 0; i < 3; i++)
        {
            rasterizer.Begin(TestPath.Identity);
            rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Verbs)), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Coordinates));
            rasterizer.FinishInto(largeBuf);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        rasterizer.Begin(TestPath.Identity);
        rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Verbs)), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Coordinates));
        GlyphBitmap steady = rasterizer.FinishInto(largeBuf);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreSame(largeBuf, steady.Coverage);

        // Undersized buffer allocates a new exact-sized array.
        byte[] tinyBuf = new byte[2];
        rasterizer.Begin(TestPath.Identity);
        rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Verbs)), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Coordinates));
        GlyphBitmap fallback = rasterizer.FinishInto(tinyBuf);
        Assert.AreNotSame(tinyBuf, fallback.Coverage);
        Assert.HasCount(expected.Width * expected.Height, fallback.Coverage);

        // Empty outline never exposes caller buffer.
        rasterizer.Begin(TestPath.Identity);
        GlyphBitmap empty = rasterizer.FinishInto(largeBuf);
        Assert.AreEqual(0, empty.Width);
        Assert.AreEqual(0, empty.Height);
        Assert.AreNotSame(largeBuf, empty.Coverage);

        // SetWindow clips crossing/overlapping outline accurately vs ReferenceRasterizer inside the window,
        // and ClearWindow restores full bounds.
        var clipPath = new TestPath()
            .Polygon((0, 10), (10, 0), (20, 10), (10, 20))
            .Rectangle(8, 8, 12, 12, reverse: true);
        rasterizer.SetWindow(new Rect(5, 5, 10, 10));
        GlyphBitmap clipped = clipPath.Rasterize(rasterizer);
        Assert.IsGreaterThanOrEqualTo(5, clipped.Left);
        Assert.IsGreaterThanOrEqualTo(5, clipped.Top);
        Assert.IsLessThanOrEqualTo(15, clipped.Left + clipped.Width);
        Assert.IsLessThanOrEqualTo(15, clipped.Top + clipped.Height);
        double[] interiorRef = ReferenceRasterizer.Coverage(clipPath.Flatten(TestPath.Identity), 6, 6, 8, 8);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                double expectedCov = 255 * Math.Min(1, interiorRef[(y * 8) + x]);
                double actualCov = ReferenceRasterizer.Sample(clipped, 6 + x, 6 + y);
                Assert.AreEqual(expectedCov, actualCov, PolygonBound, $"clipped pixel {6 + x},{6 + y}");
            }
        }

        rasterizer.ClearWindow();
        GlyphBitmap unclipped = clipPath.Rasterize(rasterizer);
        Assert.AreEqual(0, unclipped.Left);
        Assert.AreEqual(20, unclipped.Width);

        // Include extends bounds without shifting pixel ink.
        rasterizer.Begin(TestPath.Identity);
        rasterizer.Include(0, 0);
        rasterizer.Include(20, 15);
        rasterizer.Append(System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Verbs)), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rectPath.Coordinates));
        GlyphBitmap withExtent = rasterizer.Finish();
        Assert.AreEqual(0, withExtent.Left);
        Assert.AreEqual(0, withExtent.Top);
        Assert.IsGreaterThanOrEqualTo(20, withExtent.Left + withExtent.Width);
        Assert.IsGreaterThanOrEqualTo(15, withExtent.Top + withExtent.Height);
        Assert.AreEqual(Sum(expected), Sum(withExtent), "Include preserves exact coverage inside outline");
    }
}
