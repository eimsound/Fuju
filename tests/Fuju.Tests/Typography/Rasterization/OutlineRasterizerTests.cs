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
