using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting what a path builder holds with a brush: a gradient filling it or laid along a stroke, kept from nothing, so that
/// a shape and a gradient that change every frame (an animation's) cost no allocation.
/// </summary>
[TestClass]
public sealed class PathBrushTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly GradientStop[] RedToBlue = [new(0, Red), new(1, Blue)];

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static PathBuilder Blob(PathBuilder b) =>
        b.MoveTo(2, 4).LineTo(30, 1).CubicTo(38, 10, 36, 26, 28, 30).LineTo(4, 28).Close();

    private static byte[] Render(Scene scene, int width, int height)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[width * height * 4];
        software.RenderToPixels(scene, new PixelSize(width, height), Color.Black, pixels);
        return pixels;
    }

    private static (byte R, byte G, byte B) Sample(byte[] pixels, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2]);
    }

    [TestMethod]
    [DataRow(true, 1f)]
    [DataRow(true, 1.5f)]
    [DataRow(false, 1f)]
    [DataRow(false, 1.5f)]
    public void AGradientFillsABuilderAsTheSameGradientFillsTheSameShapeAsAColourPath(bool linear, float scale)
    {
        var origin = new Point(5.25f, 3);
        PathBuilder builder = Blob(new PathBuilder());
        VectorPaint vectorPaint = linear
            ? VectorPaint.LinearGradient(new Point(2, 0), new Point(34, 8), RedToBlue)
            : VectorPaint.RadialGradient(new Point(18, 16), 14, RedToBlue);
        VectorPath colorPath = new ColorPathBuilder().Add(builder.ToPath(), vectorPaint).ToPath();

        using var brushUi = Harness.Open(() => new Canvas(48, 40, c => c.DrawPath(builder, origin, 1.5f,
            linear
                ? PaintBrush.LinearGradient(new Point(2, 0), new Point(34, 8), RedToBlue)
                : PaintBrush.RadialGradient(new Point(18, 16), 14, RedToBlue))), width: 48, height: 40, scale: scale);
        using var pathUi = Harness.Open(() => new Canvas(48, 40, c => c.FillPath(colorPath, origin, 1.5f, Color.White)),
            width: 48, height: 40, scale: scale);

        int w = (int)(48 * scale), h = (int)(40 * scale);
        byte[] expected = Render(pathUi.Scene, w, h), actual = Render(brushUi.Scene, w, h);
        CollectionAssert.AreEqual(expected, actual);
        (byte r, _, byte b) = Sample(actual, w, (int)((5.25f + 6 * 1.5f) * scale), (int)((3 + 16 * 1.5f) * scale));
        Assert.IsTrue(r > 0 || b > 0, "the shape is painted");
    }

    [TestMethod]
    public void AGradientLaidAlongAStrokePaintsTheRingAndNotItsMiddleAndChangesAlongTheLine()
    {
        var square = new PathBuilder().MoveTo(0, 0).LineTo(40, 0).LineTo(40, 40).LineTo(0, 40).Close();
        using var ui = Harness.Open(() => new Canvas(60, 60, c => c.DrawPath(square, new Point(10, 10), 1,
            PaintBrush.LinearGradient(new Point(0, 0), new Point(40, 0), RedToBlue).Stroked(4))), width: 60, height: 60);

        byte[] pixels = Render(ui.Scene, 60, 60);
        (byte r, byte g, byte b) left = Sample(pixels, 60, 10, 30), right = Sample(pixels, 60, 50, 30), middle = Sample(pixels, 60, 30, 30);
        Assert.AreEqual((byte)0, (byte)(middle.r | middle.g | middle.b), "the inside is left alone");
        Assert.IsTrue(left.r > 200 && left.b < 40, $"the left edge is the start's red: {left}");
        Assert.IsTrue(right.b > 200 && right.r < 40, $"the right edge is the end's blue: {right}");
    }

    [TestMethod]
    public void ASolidBrushPaintsAsAColourDoes()
    {
        PathBuilder builder = Blob(new PathBuilder());
        using var brushUi = Harness.Open(() => new Canvas(48, 40, c =>
        {
            c.DrawPath(builder, new Point(4, 4), 1, PaintBrush.Solid(Red));
            c.DrawPath(builder, new Point(4, 4), 1, PaintBrush.Solid(Blue).Stroked(2, StrokeJoin.Round));
        }), width: 48, height: 40);
        using var colorUi = Harness.Open(() => new Canvas(48, 40, c =>
        {
            c.FillPath(builder, new Point(4, 4), 1, Red);
            c.StrokePath(builder, new Point(4, 4), 1, Blue, 2, StrokeJoin.Round);
        }), width: 48, height: 40);

        CollectionAssert.AreEqual(Render(colorUi.Scene, 48, 40), Render(brushUi.Scene, 48, 40));
    }

    [TestMethod]
    public void APaintSinkIsHandedTheBrush()
    {
        PathBuilder builder = Blob(new PathBuilder());
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(48, 40, c =>
            c.DrawPath(builder, new Point(4, 4), 1, PaintBrush.RadialGradient(new Point(18, 16), 14, RedToBlue, opacity: 0.5f).Stroked(3))));

        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "RadialGradient");
        StringAssert.Contains(dump, "stroke=3");
    }

    [TestMethod]
    public void AShapeAndAGradientChangingEveryFrameAllocateNothingOnceWarm()
    {
        var builder = new PathBuilder();
        GradientStop[] stops = [new(0, Red), new(0.5f, Blue), new(1, Red)];
        var t = new Signal<float>(0);
        using var ui = Harness.Open(() => new Canvas(60, 60, c =>
        {
            float k = t.Value;
            builder.Clear();
            builder.MoveTo(0, k).LineTo(40, 0).LineTo(40 - k, 40).LineTo(0, 40).Close();
            stops[1] = new GradientStop(0.25f + k / 40, Blue);
            c.DrawPath(builder, new Point(10, 10), 1, PaintBrush.LinearGradient(new Point(0, 0), new Point(40, k), stops));
            c.DrawPath(builder, new Point(10, 10), 1, PaintBrush.RadialGradient(new Point(20, 20), 10 + k, stops).Stroked(2));
        }), width: 60, height: 60);

        Allocations.AssertNone(16, i =>
        {
            t.Value = (i & 1) == 0 ? 2 : 6 + i;
            ui.Settle();
        });
    }

    [TestMethod]
    public void AGradientNeedsStopsInOrderAndFiniteGeometry()
    {
        Assert.ThrowsExactly<ArgumentException>(() => PaintBrush.LinearGradient(default, new Point(1, 0), []));
        Assert.ThrowsExactly<ArgumentException>(() =>
            PaintBrush.LinearGradient(default, new Point(1, 0), [new(1, Red), new(0, Blue)]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.LinearGradient(new Point(float.NaN, 0), new Point(1, 0), RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.RadialGradient(default, 0, RedToBlue));
    }

    private static readonly GradientStop[] Quarters =
    [
        new(0, Red), new(0.25f, Color.Rgb(0, 255, 0)), new(0.5f, Blue), new(0.75f, Color.Rgb(255, 255, 0)), new(1, Red),
    ];

    private static PathBuilder Square(float size) =>
        new PathBuilder().MoveTo(0, 0).LineTo(size, 0).LineTo(size, size).LineTo(0, size).Close();

    private delegate PaintBrush BrushFactory();

    private static byte[] RenderBrush(BrushFactory brush, float size = 41)
    {
        PathBuilder square = Square(size);
        using var ui = Harness.Open(() => new Canvas(size, size, c => c.DrawPath(square, default, 1, brush())), width: (int)size, height: (int)size);
        return Render(ui.Scene, (int)size, (int)size);
    }

    /// <summary>The offset of the largest circle between the focal one and the unit one that passes through (gx, gy), found by scanning.</summary>
    private static bool ScanFocal(float fx, float fy, float fr, float gx, float gy, out float t)
    {
        t = 0;
        bool found = false;
        for (int i = 0; i <= 84000; i++)
        {
            float k = -2f + i * 0.0005f, r = fr + k * (1 - fr);
            if (r < 0)
                continue;
            float dx = gx - fx * (1 - k), dy = gy - fy * (1 - k);
            float distance = MathF.Sqrt(dx * dx + dy * dy);
            if (MathF.Abs(distance - r) < 0.002f)
            {
                t = k;
                found = true;
            }
        }

        return found;
    }

    [TestMethod]
    public void AFocalGradientWhoseFocusIsTheCentreIsTheRadialGradient()
    {
        byte[] radial = RenderBrush(() => PaintBrush.RadialGradient(new Point(20.5f, 20.5f), 18, RedToBlue));
        byte[] focal = RenderBrush(() => PaintBrush.FocalRadialGradient(new Point(20.5f, 20.5f), 18, new Point(20.5f, 20.5f), 0, RedToBlue));
        CollectionAssert.AreEqual(radial, focal);
    }

    [TestMethod]
    [DataRow(0.5f, 0f, 0f)]
    [DataRow(-0.4f, 0.3f, 0.25f)]
    [DataRow(0.3f, -0.5f, 0.6f)]
    public void AFocalGradientHasTheColourOfTheLargestCirclePassingThroughEachPixel(float fx, float fy, float fr)
    {
        // The circle at offset 1 has radius 18 about (20.5, 20.5); the focus is given in units of that radius.
        byte[] pixels = RenderBrush(() => PaintBrush.FocalRadialGradient(new Point(20.5f, 20.5f), 18,
            new Point(20.5f + fx * 18, 20.5f + fy * 18), fr * 18, RedToBlue));
        int checkedPixels = 0;
        foreach ((int x, int y) in new[] { (28, 20), (12, 22), (20, 30), (22, 11), (30, 28), (15, 15), (24, 25) })
        {
            float gx = (x + 0.5f - 20.5f) / 18, gy = (y + 0.5f - 20.5f) / 18;
            Assert.IsTrue(ScanFocal(fx, fy, fr, gx, gy, out float t), $"a circle reaches ({x}, {y})");
            t = Math.Clamp(t, 0, 1);
            (byte r, _, byte b) = Sample(pixels, 41, x, y);
            Assert.AreEqual(255 * (1 - t), r, 3, $"red at ({x}, {y}), t = {t}");
            Assert.AreEqual(255 * t, b, 3, $"blue at ({x}, {y}), t = {t}");
            checkedPixels++;
        }

        Assert.AreEqual(7, checkedPixels);
    }

    [TestMethod]
    public void AFocalGradientWhoseFocusIsOutsideItsCircleHasItMovedInsideAsSvgDoes()
    {
        // The focus is two radii from the centre; it is moved onto the line to the centre, just inside the circle, so the
        // whole circle is painted and nothing is a cone.
        PaintBrush brush = PaintBrush.FocalRadialGradient(new Point(10.5f, 20.5f), 8, new Point(32.5f, 20.5f), 0, RedToBlue);
        Assert.AreEqual(0.999f, brush.FocalPoint.X, 1e-5f);
        Assert.AreEqual(0f, brush.FocalPoint.Y, 1e-6f);
        byte[] pixels = RenderBrush(() => PaintBrush.FocalRadialGradient(new Point(10.5f, 20.5f), 8, new Point(32.5f, 20.5f), 0, RedToBlue));
        foreach ((int x, int y) in new[] { (14, 20), (4, 20), (10, 15), (10, 26), (17, 20) })
        {
            (byte r, byte g, byte b) = Sample(pixels, 41, x, y);
            Assert.IsTrue(r > 0 || b > 0, $"({x}, {y}) in the circle is painted");
        }

        PaintBrush inside = PaintBrush.FocalRadialGradient(new Point(10.5f, 20.5f), 8, new Point(14.5f, 20.5f), 0, RedToBlue);
        Assert.AreEqual(0.5f, inside.FocalPoint.X, 1e-6f, "a focus inside the circle is kept");
    }

    [TestMethod]
    public void ASweepGradientHasTheStopColoursAtTheQuarterTurns()
    {
        // The centre is the middle of the pixel (20, 20); the angle grows clockwise on the screen, so 90 is straight down.
        byte[] pixels = RenderBrush(() => PaintBrush.SweepGradient(new Point(20.5f, 20.5f), 0, 360, Quarters));
        Assert.AreEqual((255, 0, 0), Sample(pixels, 41, 30, 20), "0 degrees");
        AssertNear((0, 255, 0), Sample(pixels, 41, 20, 30), "90 degrees, straight down");
        AssertNear((0, 0, 255), Sample(pixels, 41, 10, 20), "180 degrees");
        AssertNear((255, 255, 0), Sample(pixels, 41, 20, 10), "270 degrees, straight up");
    }

    [TestMethod]
    public void ASweepGradientPadsOutsideItsAngles()
    {
        // From 90 to 270 degrees: red from there to the right of the centre's downward ray, blue past 270.
        byte[] pixels = RenderBrush(() => PaintBrush.SweepGradient(new Point(20.5f, 20.5f), 90, 270, RedToBlue));
        AssertNear((255, 0, 0), Sample(pixels, 41, 30, 20), "0 degrees is before the start");
        AssertNear((255, 0, 0), Sample(pixels, 41, 20, 30), "the start");
        AssertNear((128, 0, 127), Sample(pixels, 41, 10, 20), "halfway, at 180 degrees");
        AssertNear((0, 0, 255), Sample(pixels, 41, 20, 10), "the end");
        AssertNear((0, 0, 255), Sample(pixels, 41, 30, 12), "after the end");
    }

    private static void AssertNear((int R, int G, int B) expected, (byte R, byte G, byte B) actual, string what)
    {
        Assert.IsTrue(Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2,
            $"{what}: expected {expected}, got {actual}");
    }

    [TestMethod]
    public void ATransformMapsAFocalAndASweepGradientAsItMapsARadialOne()
    {
        // Half as wide as it is high, about the middle of the square.
        var squash = new AffineTransform(9, 0, 0, 18, 20.5f, 20.5f);
        byte[] radial = RenderBrush(() => PaintBrush.RadialGradient(squash, RedToBlue));
        byte[] focal = RenderBrush(() => PaintBrush.FocalRadialGradient(squash, default, 0, RedToBlue));
        CollectionAssert.AreEqual(radial, focal);

        byte[] sweep = RenderBrush(() => PaintBrush.SweepGradient(squash, 0, 360, Quarters));
        (byte r, byte g, byte b) wide = Sample(sweep, 41, 29, 20), tall = Sample(sweep, 41, 20, 38);
        Assert.AreEqual((255, 0, 0), (wide.r, wide.g, wide.b), "0 degrees is at the end of the short axis");
        AssertNear((0, 255, 0), tall, "90 degrees is at the end of the long axis");
    }

    [TestMethod]
    public void APaintSinkIsHandedTheFocalAndSweepBrushes()
    {
        PathBuilder builder = Blob(new PathBuilder());
        string Dump(BrushFactory brush)
        {
            using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(48, 40, c =>
                c.DrawPath(builder, new Point(4, 4), 1, brush())));
            return ui.Window.RecordingSink!.Describe();
        }

        string focal = Dump(() => PaintBrush.FocalRadialGradient(new Point(18, 16), 14, new Point(20, 16), 3, RedToBlue));
        StringAssert.Contains(focal, "FocalRadialGradient focus=");
        StringAssert.Contains(focal, "focusRadius=0.21");
        string moved = Dump(() => PaintBrush.FocalRadialGradient(new Point(18, 16), 14, new Point(20, 16), 4, RedToBlue));
        Assert.AreNotEqual(focal, moved, "the focal radius is described");
        string sweep = Dump(() => PaintBrush.SweepGradient(new Point(18, 16), 30, 200, RedToBlue));
        StringAssert.Contains(sweep, "SweepGradient from=30 to=200");

        PaintBrush brush = PaintBrush.FocalRadialGradient(new Point(18, 16), 14, new Point(20, 16), 3, RedToBlue).Stroked(2);
        Assert.AreEqual(PaintBrushKind.FocalRadialGradient, brush.Kind);
        Assert.AreEqual(3f / 14, brush.FocalRadius, 1e-6f);
        Assert.AreEqual(2f / 14, brush.FocalPoint.X, 1e-6f);
        PaintBrush sweepBrush = PaintBrush.SweepGradient(new Point(18, 16), 30, 200, RedToBlue).Stroked(2).Dashed(null);
        Assert.AreEqual(PaintBrushKind.SweepGradient, sweepBrush.Kind);
        Assert.AreEqual((30f, 200f), (sweepBrush.StartAngle, sweepBrush.EndAngle));
    }

    [TestMethod]
    public void TheFocalAndSweepFieldsOfAPathPaintTakePartInItsEquality()
    {
        var paint = new PathPaint { Kind = PathPaintKind.FocalRadialGradient, G = 0.5f, H = 0.25f, I = 0.1f };
        Assert.AreEqual(paint, paint with { });
        foreach (PathPaint other in new[] { paint with { G = 0.6f }, paint with { H = 0.3f }, paint with { I = 0.2f } })
        {
            Assert.AreNotEqual(paint, other);
            Assert.AreNotEqual(paint.GetHashCode(), other.GetHashCode());
        }
    }

    [TestMethod]
    public void AFocalOrSweepGradientNeedsAValidFocusOrAngles()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.FocalRadialGradient(default, 5, default, -1, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.FocalRadialGradient(default, 0, default, 0, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.FocalRadialGradient(default, 5, new Point(float.NaN, 0), 0, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.SweepGradient(new Point(0, 0), 10, 10, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.SweepGradient(new Point(0, 0), float.NaN, 10, RedToBlue));
        Assert.ThrowsExactly<ArgumentException>(() => PaintBrush.SweepGradient(new Point(0, 0), 0, 10, []));
    }

    [TestMethod]
    public void AnimatedFocalAndSweepGradientsAllocateNothingOnceWarm()
    {
        var builder = Square(40);
        GradientStop[] stops = [new(0, Red), new(0.5f, Blue), new(1, Red)];
        var t = new Signal<float>(0);
        using var ui = Harness.Open(() => new Canvas(60, 60, c =>
        {
            float k = t.Value;
            stops[1] = new GradientStop(0.25f + k / 40, Blue);
            c.DrawPath(builder, new Point(10, 10), 1,
                PaintBrush.FocalRadialGradient(new Point(20, 20), 18, new Point(20 + k, 20 - k), k / 4, stops));
            c.DrawPath(builder, new Point(10, 10), 1, PaintBrush.SweepGradient(new Point(20, 20), k, 200 + k, stops).Stroked(2));
        }), width: 60, height: 60);

        Allocations.AssertNone(16, i =>
        {
            t.Value = (i & 1) == 0 ? 2 : 6 + i;
            ui.Settle();
        });
    }
}
