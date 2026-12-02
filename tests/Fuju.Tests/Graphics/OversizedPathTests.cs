using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// A path too large to rasterise whole (wider or taller than 4,096 device pixels, or than the renderer's largest
/// texture) draws its visible part: what the clip and the surface leave of it, rasterised alone.
/// </summary>
[TestClass]
public sealed class OversizedPathTests
{
    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    /// <summary>Fills the huge path at a horizontal offset that can change.</summary>
    private sealed class Mover : Fuju.Layout
    {
        private float _x = -2900;

        public float X
        {
            get => _x;
            set
            {
                _x = value;
                InvalidatePaint();
            }
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(200, 150);

        protected override void PaintContent(PaintContext context) => context.FillPath(s_huge, new Point(_x, -2925), 1, Ink);
    }

    private static readonly Color Ink = Color.Rgb(20, 40, 160);

    /// <summary>A 6,000 px square with a 100 px square hole at (2,950, 2,950), and a 6,000 px diagonal band.</summary>
    private static readonly VectorPath s_huge = VectorPath.Parse(
        "M0 0H6000V6000H0Z M2950 2950V3050H3050V2950Z", FillRule.EvenOdd);

    private static Image Draw(Point origin, float scale = 1, int maxTextureSize = 8192, Func<VectorPath>? path = null, float width = 0)
    {
        VectorPath p = path?.Invoke() ?? s_huge;
        using Harness ui = Harness.Open(() => Stack(new Canvas(200, 150, c =>
        {
            if (width > 0)
                c.StrokePath(p, origin, 1, Ink, width);
            else
                c.FillPath(p, origin, 1, Ink);
        })).Clip(), 200, 150, scale, maxTextureSize);
        Assert.IsTrue(ui.Scene.MonoSprites.Length > 0, "something is drawn");
        Assert.IsTrue(ui.Scene.MonoSprites[0].Bounds.Width <= 4096 && ui.Scene.MonoSprites[0].Bounds.Height <= 4096, "a mask no larger than the limit");
        return ui.Renderer.Capture();
    }

    private static bool IsInk(Pixel p) => p.B > 150 && p.R < 40;

    private static bool IsClear(Pixel p) => p.R > 150; // The window's background, not ink.

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TheVisiblePartOfAHugeFillIsDrawnHoleIncluded(float scale)
    {
        // The hole's centre (3,000, 3,000) at the window's (100, 75).
        Image image = Draw(new Point(-2900, -2925), scale);
        int s = (int)scale;
        Assert.IsTrue(IsClear(image[100 * s, 75 * s]), "the hole");
        Assert.IsTrue(IsInk(image[10 * s, 10 * s]), "the fill around it");
        Assert.IsTrue(IsInk(image[190 * s, 140 * s]), "to the far corner");
        Assert.IsTrue(IsInk(image[(100 + 55) * s, 75 * s]) && IsClear(image[(100 + 45) * s, 75 * s]), "the hole's edge where it is");
    }

    [TestMethod]
    public void ALimitBelowTheRasterisersAppliesToo()
    {
        // A 3,000 px path is within the rasteriser's 4,096 but not within a renderer whose largest texture is 2,048.
        Image image = Draw(new Point(-1400, -1400), maxTextureSize: 2048,
            path: () => VectorPath.Parse("M0 0H3000V3000H0Z M1450 1450V1550H1550V1450Z", FillRule.EvenOdd));
        Assert.IsTrue(IsInk(image[10, 10]));
        Assert.IsTrue(IsClear(image[100, 100]), "the hole");
    }

    [TestMethod]
    public void AHugeStrokeDrawsItsVisiblePart()
    {
        // A 6,000 px horizontal line 20 px wide across the window's middle.
        Image image = Draw(new Point(-3000, 75), width: 20, path: () => VectorPath.Parse("M0 0H6000"));
        Assert.IsTrue(IsInk(image[100, 75]));
        Assert.IsTrue(IsInk(image[5, 70]) && IsInk(image[195, 80]));
        Assert.IsTrue(IsClear(image[100, 40]), "above the stroke");
    }

    [TestMethod]
    public void AHugePathScrolledIntoViewWithoutRepaintingIsDrawnAsAFullRepaintDrawsIt()
    {
        // Out of view at first (below the viewport): nothing of it is drawn, and its range must not replay empty when it
        // scrolls in by whole pixels, nor be left out on a small neighbour's bounds.
        var content = new Canvas(200, 7000, c =>
        {
            c.FillRect(new Rect(0, 0, 10, 10), Ink);
            c.FillPath(s_huge, new Point(-2900, 400), 1, Ink);
        });
        var scroll = new RetainedPaintTests.ScrollBox();
        using Harness ui = Harness.Open(() =>
        {
            scroll.Add(content);
            return Stack(scroll).Clip().Width(200).Height(150);
        }, 200, 150);
        foreach (float offset in (ReadOnlySpan<float>)[0, 300, 2950, 3300])
        {
            scroll.Offset = offset;
            ui.Settle();
            byte[] retained = ui.Renderer.Capture().Bytes;
            ui.Host.InvalidatePaint();
            ui.Window.FrameAtSameTime();
            CollectionAssert.AreEqual(ui.Renderer.Capture().Bytes, retained, "scrolled to " + offset);
        }

        Image image = ui.Renderer.Capture();
        Assert.IsTrue(IsInk(image[10, 140]), "the path, scrolled in");
    }

    [TestMethod]
    public void ScrollingAHugePathRepaintsItsVisiblePartAndEqualsAFullRepaint()
    {
        var mover = new Mover();
        using Harness ui = Harness.Open(() => Stack(mover).Clip(), 200, 150);
        foreach (float x in (ReadOnlySpan<float>)[-2950, -2980, -2920])
        {
            mover.X = x;
            ui.Settle();
            byte[] retained = ui.Renderer.Capture().Bytes;
            Assert.IsTrue(IsClear(ui.Renderer.Capture()[(int)(3000 + x), 75]), "the hole moved to " + (3000 + x));
            ui.Host.InvalidatePaint();
            ui.Window.FrameAtSameTime();
            CollectionAssert.AreEqual(ui.Renderer.Capture().Bytes, retained, "a full repaint at " + x);
        }
    }
}
