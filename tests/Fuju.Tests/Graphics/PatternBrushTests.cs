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

    [TestMethod]
    public void TheCellIsFoundInTheImageAtlasAndRepeatedAlone()
    {
        using Bitmap bitmap = Cell();
        PathBuilder circle = new PathBuilder().AddCircle(new Point(20.5f, 20.5f), 16);
        using var ui = Harness.Open(() => new Canvas(41, 41, c =>
            c.DrawPath(circle, default, 1, PaintBrush.Pattern(bitmap, new Rect(4, 0, 4, 8), AffineTransform.Identity))), width: 41, height: 41);
        Assert.AreEqual(1, ui.Scene.PathPaints.Length);
        PathPaint paint = ui.Scene.PathPaints[0];
        Assert.AreEqual(PathPaintKind.Image, paint.Kind);
        Assert.AreNotEqual(0u, paint.Texture.Value, "the bitmap is in the atlas");
        Assert.AreEqual(new Size(4, 8), paint.Source.Size, "only the cell repeats");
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
