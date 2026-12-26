using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>A fixed-size node for exercising the paint context directly.</summary>
internal sealed class TestCanvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
{
    public void Repaint() => InvalidatePaint();

    protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

    protected override void PaintContent(PaintContext context) => paint(context);

    public static void AssertRepaintsAllocateNothing(float width, float height, Action<PaintContext, int> draw)
    {
        int step = 0;
        bool painted = false;
        var canvas = new TestCanvas(width, height, context =>
        {
            draw(context, step);
            painted = true;
        });
        using var ui = Harness.Open(() => canvas, width, height);
        Allocations.AssertNone(16, i =>
        {
            step = i;
            painted = false;
            canvas.Repaint();
            ui.Settle();
            if (!painted)
                Assert.Fail("The allocation check missed a repaint.");
        });
    }
}
