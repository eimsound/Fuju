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

        long allocated = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 16; i++)
            {
                t.Value = (i & 1) == 0 ? 2 : 6 + i;
                ui.Settle();
            }

            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0L, allocated);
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
}
