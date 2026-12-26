using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Testing;

namespace Fuju.Tests.Graphics;

/// <summary>A solid brush blurred (<see cref="PaintBrush.Blurred"/>), a text halo's blur: which brushes blur, what a sink receives, and a steady frame that allocates nothing.</summary>
[TestClass]
public sealed class BlurredBrushTests
{
    private const int Width = 41;

    private static PathBuilder Line() => new PathBuilder().MoveTo(0, 20.5f).LineTo(Width, 20.5f);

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
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(Width, Width, c =>
            c.DrawPath(line, default, 1, PaintBrush.Solid(Color.White).Blurred(2.5f).Stroked(3))));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(), "blur=2.5");
    }

    [TestMethod]
    public void ASteadyFrameOfBlurredPathsAllocatesNothing()
    {
        PathBuilder line = Line();
        TestCanvas.AssertRepaintsAllocateNothing(Width, Width, (c, i) =>
        {
            float sigma = 2 + (i & 3);
            c.DrawPath(line, default, 1, PaintBrush.Solid(Color.White).Stroked(2).Blurred(sigma));
            c.FillRect(new Rect(5, 25, 20, 10), default, PaintBrush.Solid(Color.White).Blurred(sigma));
        });
    }
}
