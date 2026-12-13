using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Rectangles and text filled with a brush: a gradient across a rectangle, its rounded corners and its stroked border, a
/// solid brush as a colour, a gradient across glyphs where they are, the colour where the renderer composites no operator,
/// what a sink receives, and a steady frame that allocates nothing.
/// </summary>
[TestClass]
public sealed class BrushFillTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly GradientStop[] RedToBlue = [new(0, Red), new(1, Blue)];

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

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

    private static byte[] Render(Harness ui, int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        ui.Renderer.RenderToPixels(ui.Scene, new PixelSize(width, height), Color.Black, pixels);
        return pixels;
    }

    private static (byte R, byte G, byte B) Sample(byte[] pixels, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2]);
    }

    private static Harness OpenText(Action<PaintContext, ShapedGlyph[]> draw, Func<IRenderer>? renderer = null)
    {
        // "W" at 20 px is a box 10 wide and 16 tall (the test text system), here at x 10 and x 60; baseline at y 30.
        ShapedGlyph[] glyphs = [new() { Font = new FontId(1), Glyph = 'W', X = 0 }, new() { Font = new FontId(1), Glyph = 'W', X = 50 }];
        return Harness.Open(new TestOptions { CreateRenderer = renderer }, () => new Canvas(100, 50, c => draw(c, glyphs)));
    }

    [TestMethod]
    public void AGradientFillsARectangleFromItsFirstColourToItsLastWithRoundedCornersClear()
    {
        using var ui = Harness.Open(() => new Canvas(60, 40, c => c.FillRect(new Rect(10, 10, 40, 20), new CornerRadii(8),
            PaintBrush.LinearGradient(new Point(10, 0), new Point(50, 0), RedToBlue))), width: 60, height: 40);

        byte[] pixels = Render(ui, 60, 40);
        (byte r, byte g, byte b) left = Sample(pixels, 60, 14, 20), middle = Sample(pixels, 60, 30, 20), right = Sample(pixels, 60, 46, 20);
        Assert.IsGreaterThan(200, (int)left.r);
        Assert.IsLessThan(60, (int)left.b);
        Assert.IsTrue(Math.Abs(middle.r - 128) < 30 && Math.Abs(middle.b - 128) < 30, "the middle is half way");
        Assert.IsLessThan(60, (int)right.r);
        Assert.IsGreaterThan(200, (int)right.b);
        Assert.AreEqual((0, 0, 0), Sample(pixels, 60, 10, 10), "the corner is clear");
        Assert.AreEqual((0, 0, 0), Sample(pixels, 60, 5, 20), "outside is clear");
    }

    [TestMethod]
    public void ASolidBrushFillsAsAColourDoes()
    {
        var rect = new Rect(3.4f, 4.6f, 30, 20);
        var radii = new CornerRadii(5);
        using var brushUi = Harness.Open(() => new Canvas(40, 30, c => c.FillRect(rect, radii, PaintBrush.Solid(Color.Rgb(10, 200, 90)))), width: 40, height: 30);
        using var colorUi = Harness.Open(() => new Canvas(40, 30, c => c.FillQuad(rect, Color.Rgb(10, 200, 90), default, default, radii)), width: 40, height: 30);
        CollectionAssert.AreEqual(Render(colorUi, 40, 30), Render(brushUi, 40, 30));
    }

    [TestMethod]
    public void AStrokedGradientDrawsABorderAndLeavesTheInsideAlone()
    {
        using var ui = Harness.Open(() => new Canvas(60, 40, c => c.FillRect(new Rect(10, 8, 40, 24), new CornerRadii(4),
            PaintBrush.LinearGradient(new Point(10, 0), new Point(50, 0), RedToBlue).Stroked(4))), width: 60, height: 40);

        byte[] pixels = Render(ui, 60, 40);
        (byte r, byte g, byte b) left = Sample(pixels, 60, 10, 20), right = Sample(pixels, 60, 50, 20);
        Assert.IsGreaterThan(200, (int)left.r);
        Assert.IsGreaterThan(200, (int)right.b);
        Assert.AreEqual((0, 0, 0), Sample(pixels, 60, 30, 20), "the inside is left alone");
    }

    [TestMethod]
    public void AGradientShowsOnGlyphsWhereTheyCoverAndNotBetweenThem()
    {
        using var ui = OpenText((c, glyphs) => c.DrawGlyphs(glyphs, new Point(10, 30), 20,
            PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue)));

        byte[] pixels = Render(ui, 100, 50);
        (byte r, byte g, byte b) first = Sample(pixels, 100, 12, 24), second = Sample(pixels, 100, 67, 24);
        Assert.IsGreaterThan(180, (int)first.r);
        Assert.IsLessThan(80, (int)first.b);
        Assert.IsLessThan(80, (int)second.r);
        Assert.IsGreaterThan(180, (int)second.b);
        Assert.AreEqual((0, 0, 0), Sample(pixels, 100, 40, 24), "between the glyphs is the background");
        Assert.AreEqual((0, 0, 0), Sample(pixels, 100, 12, 8), "above a glyph is the background");
    }

    [TestMethod]
    public void WhereTheRendererHasNoOperatorsTheGlyphsTakeTheFirstStopsColour()
    {
        using var ui = OpenText((c, glyphs) => c.DrawGlyphs(glyphs, new Point(10, 30), 20,
            PaintBrush.LinearGradient(new Point(10, 0), new Point(70, 0), RedToBlue)), () => new NoEffectRenderer());

        byte[] pixels = Render(ui, 100, 50);
        Assert.AreEqual((255, 0, 0), Sample(pixels, 100, 12, 24));
        Assert.AreEqual((255, 0, 0), Sample(pixels, 100, 67, 24));
        Assert.AreEqual((0, 0, 0), Sample(pixels, 100, 40, 24));
    }

    [TestMethod]
    public void ASinkReceivesTheBrushWithTheGlyphRunAndTheFillWithoutAPathForARectangle()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(100, 50, c =>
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
        var t = new Signal<float>(0);
        GradientStop[] stops = [new(0, Red), new(1, Blue)];
        ShapedGlyph[] glyphs = [new() { Font = new FontId(1), Glyph = 'W', X = 0 }, new() { Font = new FontId(1), Glyph = 'W', X = 50 }];
        using var ui = Harness.Open(() => new Canvas(100, 50, c =>
        {
            float k = t.Value;
            c.FillRect(new Rect(0, 0, 40, 20), new CornerRadii(4), PaintBrush.LinearGradient(new Point(0, 0), new Point(40 + k, 0), stops));
            c.FillRect(new Rect(50, 0, 40, 20), new CornerRadii(4), PaintBrush.LinearGradient(new Point(50, 0), new Point(90, k), stops).Stroked(2));
            c.DrawGlyphs(glyphs, new Point(10, 40), 20, PaintBrush.LinearGradient(new Point(10, 0), new Point(70 + k, 0), stops));
        }), width: 100, height: 50);

        Allocations.AssertNone(16, i =>
        {
            t.Value = (i & 1) == 0 ? 2 : 6 + i;
            ui.Settle();
        });
    }
}
