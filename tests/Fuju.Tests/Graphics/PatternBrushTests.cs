using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>A path filled with a repeated cell of a <see cref="Bitmap"/> (a sprite-cell pattern), found in the image atlas when it is drawn.</summary>
[TestClass]
public sealed class PatternBrushTests
{
    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    /// <summary>An 8 by 8 cell: its left four columns red, its right four blue, all opaque.</summary>
    private static Bitmap Cell()
    {
        byte[] pixels = new byte[8 * 8 * 4];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                int i = (y * 8 + x) * 4;
                pixels[i] = (byte)(x < 4 ? 255 : 0);
                pixels[i + 2] = (byte)(x < 4 ? 0 : 255);
                pixels[i + 3] = 255;
            }
        }

        return new Bitmap(8, 8, pixels);
    }

    private static byte[] Render(Harness ui)
    {
        byte[] pixels = new byte[41 * 41 * 4];
        ui.Renderer.RenderToPixels(ui.Scene, new PixelSize(41, 41), Color.Black, pixels);
        return pixels;
    }

    private static string At(byte[] pixels, int x, int y)
    {
        int i = (y * 41 + x) * 4;
        return pixels[i] > 200 && pixels[i + 2] < 50 ? "red" : pixels[i + 2] > 200 && pixels[i] < 50 ? "blue" : pixels[i + 3] > 0 && pixels[i] + pixels[i + 2] == 0 ? "black" : "other";
    }

    private static byte[] RenderCircle(Bitmap bitmap, AffineTransform tiling, Rect? source = null)
    {
        PathBuilder circle = new PathBuilder().AddCircle(new Point(20.5f, 20.5f), 16);
        using var ui = Harness.Open(() => new Canvas(41, 41, c =>
            c.DrawPath(circle, default, 1, PaintBrush.Pattern(bitmap, source ?? new Rect(0, 0, 8, 8), tiling))), width: 41, height: 41);
        return Render(ui);
    }

    [TestMethod]
    public void ACircleIsFilledWithTheRepeatedCell()
    {
        using Bitmap bitmap = Cell();
        byte[] pixels = RenderCircle(bitmap, AffineTransform.Identity);
        Assert.AreEqual("red", At(pixels, 17, 20), "x = 17.5 is 1.5 into a cell");
        Assert.AreEqual("blue", At(pixels, 21, 20), "x = 21.5 is 5.5 into a cell");
        Assert.AreEqual("red", At(pixels, 25, 12), "the cell repeats: 25.5 is 1.5 into the next one");
        Assert.AreEqual("blue", At(pixels, 14, 26), "and to the left and below");
        Assert.AreEqual("black", At(pixels, 2, 2), "outside the circle nothing is drawn");
    }

    [TestMethod]
    public void TheTilingTransformScalesAndMovesThePattern()
    {
        using Bitmap bitmap = Cell();
        byte[] moved = RenderCircle(bitmap, new AffineTransform(1, 0, 0, 1, 4, 0));
        Assert.AreEqual("blue", At(moved, 17, 20), "shifted by four, x = 17.5 is 5.5 into a cell");
        Assert.AreEqual("red", At(moved, 21, 20));

        byte[] scaled = RenderCircle(bitmap, new AffineTransform(2, 0, 0, 2, 0, 0));
        Assert.AreEqual("red", At(scaled, 21, 20), "at twice the size 21.5 is 5.5 into a 16-wide cell, still in its red half");
        Assert.AreEqual("blue", At(scaled, 26, 20), "26.5 is 10.5 into it");
    }

    [TestMethod]
    public void ACellInsideALargerBitmapIsRepeatedAlone()
    {
        byte[] pixels = new byte[16 * 8 * 4];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                int i = (y * 16 + x) * 4;
                pixels[i] = (byte)(x < 8 ? 0 : 255); // Left cell green, right cell red.
                pixels[i + 1] = (byte)(x < 8 ? 255 : 0);
                pixels[i + 3] = 255;
            }
        }

        using var bitmap = new Bitmap(16, 8, pixels);
        byte[] result = RenderCircle(bitmap, AffineTransform.Identity, new Rect(8, 0, 8, 8));
        for (int x = 8; x < 34; x += 3)
            Assert.IsTrue(result[(20 * 41 + x) * 4] > 200 && result[(20 * 41 + x) * 4 + 1] < 50, $"x = {x} is red, from the right cell only");
    }

    [TestMethod]
    public void APaintSinkIsHandedTheBitmapAndItsCell()
    {
        using Bitmap bitmap = Cell();
        PathBuilder circle = new PathBuilder().AddCircle(new Point(20.5f, 20.5f), 16);
        PaintBrush brush = PaintBrush.Pattern(bitmap, new Rect(0, 0, 4, 8), new AffineTransform(2, 0, 0, 2, 1, 1), 0.5f);
        Assert.AreSame(bitmap, brush.Bitmap);
        Assert.AreEqual(PaintBrushKind.Image, brush.Kind);
        Assert.AreEqual(new Rect(0, 0, 4, 8), brush.ImageSource);
        Assert.AreEqual(BrushWrap.Repeat, brush.WrapX);
        Assert.AreSame(bitmap, brush.Stroked(2).Dashed(null).Bitmap);

        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(41, 41, c => c.DrawPath(circle, default, 1,
            PaintBrush.Pattern(bitmap, new Rect(0, 0, 4, 8), new AffineTransform(2, 0, 0, 2, 1, 1), 0.5f))));
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "Image bitmap=8x8 source=");
    }

    [TestMethod]
    public void ASteadyFrameOfAMovingPatternAllocatesNothing()
    {
        using Bitmap bitmap = Cell();
        PathBuilder circle = new PathBuilder().AddCircle(new Point(20.5f, 20.5f), 16);
        var t = new Signal<float>(0);
        using var ui = Harness.Open(() => new Canvas(41, 41, c =>
            c.DrawPath(circle, default, 1, PaintBrush.Pattern(bitmap, new Rect(0, 0, 8, 8), new AffineTransform(1, 0, 0, 1, t.Value, 0)))),
            width: 41, height: 41);
        Allocations.AssertNone(16, i =>
        {
            t.Value = (i & 1) == 0 ? 1 : 3 + i;
            ui.Settle();
        });
    }
}
