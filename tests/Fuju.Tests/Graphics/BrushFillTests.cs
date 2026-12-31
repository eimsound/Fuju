using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Rectangles and text filled with a brush: a solid brush as a colour, a gradient across glyphs through their mask, the
/// colour where the renderer composites no operator, what a sink receives, and a steady frame that allocates nothing.
/// </summary>
[TestClass]
public sealed class BrushFillTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly GradientStop[] RedToBlue = [new(0, Red), new(1, Blue)];

    private sealed class NoEffectRenderer : IRenderer
    {
        private readonly SoftwareRenderer _inner = new();

        public int MaxTextureSize => _inner.MaxTextureSize;
        public void Resize(PixelSize size) => _inner.Resize(size);
        public void Render(Scene scene, Color clear) => _inner.Render(scene, clear);
        public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) => _inner.RenderToPixels(scene, size, clear, rgba);
        public TextureId CreateTexture(PixelSize size, TextureFormat format) => _inner.CreateTexture(size, format);
        public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) => _inner.UpdateTexture(texture, x, y, width, height, pixels);
        public void DestroyTexture(TextureId texture) => _inner.DestroyTexture(texture);
        public void Dispose() => _inner.Dispose();
    }

    private static Harness OpenText(Action<PaintContext, ShapedGlyph[]> draw, Func<IRenderer>? renderer = null)
    {
        // "W" at 20 px is a box 10 wide and 16 tall (the test text system), here at x 10 and x 60; baseline at y 30.
        ShapedGlyph[] glyphs = [new() { Font = new FontId(1), Glyph = 'W', X = 0 }, new() { Font = new FontId(1), Glyph = 'W', X = 50 }];
        return Harness.Open(new TestOptions { CreateRenderer = renderer }, () => new TestCanvas(100, 50, c => draw(c, glyphs)));
    }

    [TestMethod]
    public void ASolidBrushFillsAsAColourDoes()
    {
        var rect = new Rect(3.4f, 4.6f, 30, 20);
        var radii = new CornerRadii(5);
        using var brushUi = Harness.Open(() => new TestCanvas(40, 30, c => c.FillRect(rect, radii, PaintBrush.Solid(Color.Rgb(10, 200, 90)))), width: 40, height: 30);
        using var colorUi = Harness.Open(() => new TestCanvas(40, 30, c => c.FillQuad(rect, Color.Rgb(10, 200, 90), default, default, radii)), width: 40, height: 30);
        CollectionAssert.AreEqual(colorUi.Scene.Quads.ToArray(), brushUi.Scene.Quads.ToArray());
        Assert.AreEqual(0, brushUi.Scene.PathFills.Length, "a solid brush needs no path");
    }

    [TestMethod]
    public void AGradientOnGlyphsIsDrawnThroughTheirMaskInALayer()
    {
        using var ui = OpenText((c, glyphs) => c.DrawGlyphs(glyphs, new Point(10, 30), 20,
            PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue)));

        Scene scene = ui.Scene;
        Assert.AreEqual(3, scene.Layers.Length, "the window's layer, the glyphs' and the gradient's inside it");
        Assert.AreEqual(1, scene.LayerEffects.Length, "the gradient is composited by an operator");
        Assert.AreEqual(2, scene.MonoSprites.Length);
        // The glyphs are the mask, each in the gradient's colour about its middle, which its coverage depends on.
        MonoSprite[] mask = scene.MonoSprites.ToArray().OrderBy(s => s.Bounds.X).ToArray();
        AssertNear(new Color(0.9f, 0, 0.1f, 1), mask[0].Color);
        AssertNear(new Color(1 - 56 / 60f, 0, 56 / 60f, 1), mask[1].Color);
        Assert.AreEqual(1, mask[0].Color.A);
    }

    [TestMethod]
    public void AGradientBrushGivesTheColourAtAPoint()
    {
        GradientStop[] stops = [new(0, Red), new(0.5f, Blue), new(1, Color.White)];
        AssertNear(Blue, PaintBrush.RadialGradient(new Point(10, 10), 20, stops).ColorAt(new Point(10, 20)), "half the radius from the centre");
        AssertNear(Blue, PaintBrush.SweepGradient(new Point(10, 10), 0, 360, stops).ColorAt(new Point(0, 10)), "half a turn");
        // On the axis, the circle of offset 0.5 has its centre half way from the focus to the centre and half the radius.
        AssertNear(Blue, PaintBrush.FocalRadialGradient(new Point(0, 0), 20, new Point(10, 0), 0, stops).ColorAt(new Point(15, 0)));
        AssertNear(Color.White, PaintBrush.LinearGradient(new Point(0, 0), new Point(5, 0), stops).ColorAt(new Point(9, 3)), "past the end");
    }

    private static void AssertNear(Color expected, Color actual, string? message = null)
    {
        Assert.AreEqual(expected.R, actual.R, 0.01f, message);
        Assert.AreEqual(expected.G, actual.G, 0.01f, message);
        Assert.AreEqual(expected.B, actual.B, 0.01f, message);
    }

    [TestMethod]
    public void AStrokedGradientOnGlyphsFillsThemAsTheGradientDoes()
    {
        using var stroked = OpenText((c, glyphs) => c.DrawGlyphs(glyphs, new Point(10, 30), 20,
            PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue).Stroked(2)));
        using var filled = OpenText((c, glyphs) => c.DrawGlyphs(glyphs, new Point(10, 30), 20,
            PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue)));

        Assert.AreEqual(1, filled.Scene.PathFills.Length, "the gradient's rectangle");
        CollectionAssert.AreEqual(filled.Scene.PathFills.ToArray(), stroked.Scene.PathFills.ToArray());
        CollectionAssert.AreEqual(filled.Scene.PathVertices.ToArray(), stroked.Scene.PathVertices.ToArray(), "the rectangle is filled, not outlined");
    }

    [TestMethod]
    public void WhereTheRendererHasNoOperatorsTheGlyphsTakeTheFirstStopsColour()
    {
        using var ui = OpenText((c, glyphs) => c.DrawGlyphs(glyphs, new Point(10, 30), 20,
            PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue)), () => new NoEffectRenderer());

        Scene scene = ui.Scene;
        Assert.AreEqual(1, scene.Layers.Length, "the window's layer only");
        Assert.AreEqual(0, scene.LayerEffects.Length);
        Assert.AreEqual(2, scene.MonoSprites.Length);
        foreach (MonoSprite glyph in scene.MonoSprites)
            Assert.AreEqual(Red, glyph.Color);
    }

    [TestMethod]
    public void ASinkReceivesTheBrushWithTheGlyphRunAndTheFillWithoutAPathForARectangle()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(100, 50, c =>
        {
            ShapedGlyph[] glyphs = [new() { Font = new FontId(1), Glyph = 'W', X = 0 }];
            c.DrawGlyphs(glyphs, new Point(10, 30), 20, PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue));
            c.FillRect(new Rect(0, 0, 20, 10), new CornerRadii(2), PaintBrush.RadialGradient(new Point(10, 5), 10, RedToBlue));
        }));

        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "DrawGlyphs");
        StringAssert.Contains(dump, "brush=LinearGradient stops=2");
        StringAssert.Contains(dump, "RadialGradient");
        Assert.IsFalse(dump.Contains("PushLayer", StringComparison.Ordinal), "the sink paints the gradient itself");
    }

    [TestMethod]
    public void ASteadyFrameOfGradientRectanglesAndTextAllocatesNothing()
    {
        GradientStop[] stops = [new(0, Red), new(1, Blue)];
        ShapedGlyph[] glyphs = [new() { Font = new FontId(1), Glyph = 'W', X = 0 }, new() { Font = new FontId(1), Glyph = 'W', X = 50 }];
        TestCanvas.AssertRepaintsAllocateNothing(100, 50, (c, i) =>
        {
            float k = (i & 1) == 0 ? 2 : 6 + i;
            c.FillRect(new Rect(0, 0, 40, 20), new CornerRadii(4), PaintBrush.LinearGradient(new Point(0, 0), new Point(40 + k, 0), stops));
            c.FillRect(new Rect(50, 0, 40, 20), new CornerRadii(4), PaintBrush.LinearGradient(new Point(50, 0), new Point(90, k), stops).Stroked(2));
            c.DrawGlyphs(glyphs, new Point(10, 40), 20, PaintBrush.LinearGradient(new Point(10, 0), new Point(70 + k, 0), stops));
        });
    }
}
