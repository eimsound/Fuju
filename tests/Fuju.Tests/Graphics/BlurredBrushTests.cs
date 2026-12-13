using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Testing;
using Fuju.TestSupport;

namespace Fuju.Tests.Graphics;

/// <summary>A solid brush blurred (<see cref="PaintBrush.Blurred"/>): its silhouette drawn as a Gaussian at zero offset, a text halo's blur.</summary>
[TestClass]
public sealed class BlurredBrushTests
{
    private const int Width = 41;

    private sealed class Canvas(Action<PaintContext> paint) : Fuju.Layout
    {
        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(Width, Width);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static PathBuilder Line() => new PathBuilder().MoveTo(0, 20.5f).LineTo(Width, 20.5f);

    private static byte[] Alpha(Func<PaintBrush> brush)
    {
        PathBuilder line = Line();
        using var ui = Harness.Open(() => new Canvas(c => c.DrawPath(line, default, 1, brush())), Width, Width);
        byte[] pixels = new byte[Width * Width * 4];
        ui.Renderer.RenderToPixels(ui.Scene, new PixelSize(Width, Width), Color.Transparent, pixels);
        return pixels;
    }

    private static int A(byte[] pixels, int x, int y) => pixels[(y * Width + x) * 4 + 3];

    [TestMethod]
    public void ABlurredStrokedLineFallsOffAsAGaussianAboutItsCentre()
    {
        byte[] sharp = Alpha(() => PaintBrush.Solid(Color.White).Stroked(2));
        byte[] blurred = Alpha(() => PaintBrush.Solid(Color.White).Stroked(2).Blurred(3));
        int sharpPeak = A(sharp, 20, 20), peak = A(blurred, 20, 20);
        Assert.AreEqual(255, sharpPeak, "the sharp line is opaque");
        Assert.IsTrue(peak is > 40 and < 140, $"the blurred line's peak ({peak}) is well below the sharp alpha");
        for (int d = 1; d <= 7; d++)
        {
            int above = A(blurred, 20, 20 - d), below = A(blurred, 20, 20 + d);
            Assert.AreEqual(above, below, 14, $"symmetric about the line at distance {d}");
        }

        int previous = peak;
        for (int d = 1; d <= 8; d++)
        {
            int now = A(blurred, 20, 20 + d);
            Assert.IsTrue(now <= previous + 2, $"falls off with distance: {now} after {previous} at {d}");
            previous = now;
        }

        Assert.IsTrue(A(blurred, 20, 20 + 3) > 0.45 * peak && A(blurred, 20, 20 + 3) < 0.9 * peak, "about e^-0.5 of the peak at one sigma");
        Assert.IsTrue(A(blurred, 20, 20 + 9) < 0.1 * peak, "gone beyond three sigma");
    }

    [TestMethod]
    public void ABlurOfZeroIsTheSharpBrush()
    {
        byte[] sharp = Alpha(() => PaintBrush.Solid(Color.White).Stroked(2));
        CollectionAssert.AreEqual(sharp, Alpha(() => PaintBrush.Solid(Color.White).Stroked(2).Blurred(0)));
        Assert.AreEqual(0f, PaintBrush.Solid(Color.White).Blur);
    }

    [TestMethod]
    public void OnlySolidBrushesBlur()
    {
        GradientStop[] stops = [new(0, Color.White), new(1, Color.Black)];
        Assert.ThrowsExactly<ArgumentException>(() => PaintBrush.LinearGradient(new Point(0, 0), new Point(1, 0), stops).Blurred(2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Solid(Color.White).Blurred(-1));
        Assert.AreEqual(0f, PaintBrush.LinearGradient(new Point(0, 0), new Point(1, 0), stops).Blurred(0).Blur);
    }

    [TestMethod]
    public void StrokedAndDashedKeepTheBlurAndASinkIsHandedIt()
    {
        PaintBrush brush = PaintBrush.Solid(Color.White).Blurred(2.5f).Stroked(3).Dashed(null);
        Assert.AreEqual(2.5f, brush.Blur);
        Assert.AreEqual(2.5f, PaintBrush.Solid(Color.White).Stroked(3).Blurred(2.5f).Dashed(null).Blur);

        PathBuilder line = Line();
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(c =>
            c.DrawPath(line, default, 1, PaintBrush.Solid(Color.White).Blurred(2.5f).Stroked(3))));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(), "blur=2.5");
    }

    [TestMethod]
    public void ABlurredRectangleIsSoftEdged()
    {
        using var ui = Harness.Open(() => new Canvas(c => c.FillRect(new Rect(10, 10, 21, 21), default, PaintBrush.Solid(Color.White).Blurred(2))), Width, Width);
        byte[] pixels = new byte[Width * Width * 4];
        ui.Renderer.RenderToPixels(ui.Scene, new PixelSize(Width, Width), Color.Transparent, pixels);
        Assert.IsTrue(A(pixels, 20, 20) > 240, "inside");
        Assert.IsTrue(A(pixels, 10, 20) is > 60 and < 190, $"half way at the edge: {A(pixels, 10, 20)}");
        Assert.IsTrue(A(pixels, 5, 20) > 0, "the blur reaches past the rectangle");
        Assert.IsTrue(A(pixels, 5, 20) < 60);
    }

    [TestMethod]
    public void ASteadyFrameOfBlurredPathsAllocatesNothing()
    {
        PathBuilder line = Line();
        float sigma = 2;
        Canvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new Canvas(c =>
        {
            c.DrawPath(line, default, 1, PaintBrush.Solid(Color.White).Stroked(2).Blurred(sigma));
            c.FillRect(new Rect(5, 25, 20, 10), default, PaintBrush.Solid(Color.White).Blurred(sigma));
        }), Width, Width);
        Allocations.AssertNone(16, i =>
        {
            sigma = 2 + (i & 3);
            canvas.Repaint();
            ui.Window.Frame();
        });
    }
}
