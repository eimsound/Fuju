using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Colour glyphs (emoji) in the core: drawn from the colour atlas as colour sprites in their own colours with the text's
/// opacity, in order with the run's other glyphs, once per pass that should draw them; cached at the drawn size with
/// the atlases' budget and eviction rules, safe under replay and after a renderer reset; without allocation once warm.
/// The text system is Fuju.Testing's with <see cref="TestTextSystem.ColorGlyphs"/>: an emoji is a glyph as wide as the
/// font size, its top and bottom halves in two colours, its edge pixels half transparent.
/// </summary>
[TestClass]
public sealed class ColorGlyphTests
{
    private const string Grin = "\U0001F600";
    private const string Family = "\U0001F469‍\U0001F469‍\U0001F467‍\U0001F466";
    private const string Flag = "\U0001F1EF\U0001F1F5";

    public TestContext TestContext { get; set; } = null!;

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static Harness Open(Func<Node> content, float scale = 1, int maxTextureSize = 8192, float width = 400, float height = 200) =>
        Harness.Open(content, width, height, scale, maxTextureSize, configure: p => ((TestTextSystem)p.TextSystem).ColorGlyphs = true);

    private static ShapedGlyph Emoji(ushort glyph, float x) => new() { Font = TestTextSystem.ColorFont, Glyph = glyph, X = x };

    private static void AssertEveryColorSpriteIsHeld(Harness ui, string what)
    {
        ColorGlyphAtlas colors = ui.Host.Atlas!.Colors!;
        foreach (PolySprite sprite in ui.Scene.PolySprites)
            Assert.IsTrue(colors.Allocator.Holds(sprite.Texture, sprite.Source), what + ": a drawn colour sprite samples an evicted entry");
    }

    // ---- Caching ----

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void AtEveryWindowScaleAnEmojiIsRasterisedAtItsDrawnSizeOnAWholePixel(float scale)
    {
        using Harness ui = Open(() => Column(Text("ab" + Grin).FontSize(13)), scale);
        PolySprite emoji = ui.Scene.PolySprites[0];
        Assert.AreEqual(MathF.Ceiling(13 * scale), emoji.Bounds.Width);
        Assert.AreEqual(MathF.Ceiling(13 * 0.8f * scale), emoji.Bounds.Height);
        Assert.AreEqual(MathF.Round(emoji.Bounds.X), emoji.Bounds.X, "on a whole pixel");
        Assert.AreEqual(emoji.Bounds.Size, emoji.Source.Size, "copied, not scaled");
        Assert.AreEqual(1u, emoji.Nearest);
    }

    [TestMethod]
    public void UnderAPaintTimeScaleAnimationAnEmojiIsRasterisedOncePerLadderStep()
    {
        TextNode node = null!;
        using Harness ui = Open(() => Column(node = Text(Grin).FontSize(20)));
        TestTextSystem text = ui.Text;
        int before = text.RasterizeColorCalls;
        int masks = text.RasterizeCalls;
        int cached = ui.Host.Atlas!.Count;
        for (int i = 1; i <= 40; i++)
        {
            float scale = 1 + (i * 0.01f);
            node.Scale(scale);
            ui.Settle();
            PolySprite emoji = ui.Scene.PolySprites[0];
            Assert.AreEqual(0u, emoji.Nearest, "filtered while scaled");
            Assert.AreEqual(20 * scale, emoji.Bounds.Width, 1f, "drawn at the scaled size, within a rasterised pixel");
        }

        // From 1.01 to 1.4: the steps 2^(1/4) = 1.19 and 2^(2/4) = 1.41.
        Assert.AreEqual(2, text.RasterizeColorCalls - before, "one rasterisation per quarter octave, not per frame");
        Assert.AreEqual(masks, text.RasterizeCalls, "the text system is not asked again whether the glyph is a colour glyph");
        Assert.AreEqual(cached, ui.Host.Atlas!.Count, "nor does the glyph cache grow");
    }

    // ---- Eviction, reset ----

    [TestMethod]
    public void APageFullOfEmojiCyclingThroughThousandsStaysWithinTheBudget()
    {
        // Pages of 64 x 64 texels (16 KB of colour) and a budget of six; every frame draws 30 new emoji of 12 x 10
        // pixels, next to emoji in another node that are only replayed. The previous frame's 30 cannot be evicted while
        // the new ones are drawn, so three pages are always in use.
        int frame = 0;
        var churn = new Canvas(400, 40, c =>
        {
            Span<ShapedGlyph> glyphs = stackalloc ShapedGlyph[30];
            for (int i = 0; i < glyphs.Length; i++)
                glyphs[i] = Emoji((ushort)(2 * (1000 + (frame * 30) + i)), i * 12);
            c.DrawGlyphs(glyphs, new Point(0, 20), 12, Color.Black);
        });
        using Harness ui = Open(() => Column(Text(Grin + Flag + Family).FontSize(12), churn), maxTextureSize: 64);
        ColorGlyphAtlas colors = ui.Host.Atlas!.Colors!;
        long budget = 6 * 64 * 64 * 4;
        colors.BudgetBytes = budget;
        PolySprite still = ui.Scene.PolySprites[0];
        for (frame = 1; frame <= 60; frame++)
        {
            churn.Repaint();
            ui.Settle();
            AssertEveryColorSpriteIsHeld(ui, "frame " + frame);
            Assert.IsLessThanOrEqualTo(budget, colors.Allocator.Bytes, "frame " + frame);
        }

        Assert.AreEqual(still, ui.Scene.PolySprites[0], "the replayed emoji kept their entries throughout");
        Assert.IsGreaterThan(0, colors.Allocator.EvictedCount);
    }

    [TestMethod]
    public void AfterARendererResetEmojiAreRasterisedAgainAndDrawn()
    {
        using Harness ui = Open(() => Column(Text(Grin + Flag).FontSize(20)));
        TestTextSystem text = ui.Text;
        int calls = text.RasterizeColorCalls;
        ui.Host.OnRendererReset();
        ui.Settle();
        Assert.AreEqual(calls + 2, text.RasterizeColorCalls, "rasterised again from the text system");
        Assert.AreEqual(2, ui.Scene.PolySprites.Length);
        AssertEveryColorSpriteIsHeld(ui, "after the reset");
    }
}
