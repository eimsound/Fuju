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
    private const string Keycap = "1️⃣";
    private const string ThumbsUpSkinTone = "\U0001F44D\U0001F3FD";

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

    private static ShapedGlyph Letter(char c, float x) => new() { Font = new FontId(1), Glyph = c, X = x };

    private static void AssertEveryColorSpriteIsHeld(Harness ui, string what)
    {
        ColorGlyphAtlas colors = ui.Host.Atlas!.Colors!;
        foreach (PolySprite sprite in ui.Scene.PolySprites)
            Assert.IsTrue(colors.Allocator.Holds(sprite.Texture, sprite.Source), what + ": a drawn colour sprite samples an evicted entry");
    }

    // ---- Drawing ----

    [TestMethod]
    public void AnEmojiInARunIsAColourSpriteInItsOwnColoursBetweenItsNeighbours()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("a" + Grin + "b").FontSize(20).Color(new Color(0.5f, 0.5f, 0.5f, 1))));
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length, "the letters are masks");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length, "the emoji is one colour sprite");
        PolySprite emoji = ui.Scene.PolySprites[0];
        Assert.AreEqual(new Color(1, 1, 1, 1), emoji.Tint, "drawn in its own colours, not the text's");
        Assert.AreEqual(1u, emoji.Nearest, "copied texel for texel at the drawn size");
        Assert.AreEqual(new Size(20, 16), emoji.Bounds.Size, "as large as the glyph at the device scale");
        Rect a = ui.Scene.MonoSprites[0].Bounds, b = ui.Scene.MonoSprites[1].Bounds;
        Assert.AreEqual(a.X + 10, emoji.Bounds.X, "after the a");
        Assert.AreEqual(emoji.Bounds.X + 20, b.X, "before the b");

        Fuju.Testing.Image image = ui.Renderer.Capture();
        Fuju.Testing.Pixel inside = image[(int)emoji.Bounds.X + 5, (int)emoji.Bounds.Y + 3];
        Assert.AreEqual(255, inside.A);
        Assert.IsTrue(Math.Max(inside.R, Math.Max(inside.G, inside.B)) - Math.Min(inside.R, Math.Min(inside.G, inside.B)) > 100, "in colour: " + inside);
    }

    [TestMethod]
    public void NeitherTheTextsColourNorItsAlphaReachTheEmoji()
    {
        // As Core Text and Direct2D draw colour glyphs: Fluent's text colours are translucent black, which would wash
        // emoji out (primary text is 89 % opaque, secondary 62 %, disabled 36 %).
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Grin).FontSize(20).Color(Color.Black)).Background(Color.White));
        PolySprite emoji = ui.Scene.PolySprites[0];
        int x = (int)emoji.Bounds.X + 5, y = (int)emoji.Bounds.Y + 3;
        Fuju.Testing.Pixel opaque = ui.Renderer.Capture()[x, y];
        foreach (Color color in new[] { new Color(0, 0, 0, 0.36f), new Color(1, 0, 0, 0.5f), Color.Rgb(0, 0, 255) })
        {
            text.Color(color);
            ui.Settle();
            Assert.AreEqual(new Color(1, 1, 1, 1), ui.Scene.PolySprites[0].Tint);
            Assert.AreEqual(opaque, ui.Renderer.Capture()[x, y], color.ToString());
        }

        text.Color(Color.Transparent);
        ui.Settle();
        Assert.AreEqual(0, ui.Scene.PolySprites.Length, "text in a fully transparent colour draws nothing");
    }

    [TestMethod]
    public void TheNodesOpacityFadesTheEmojiWithTheText()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text(Grin).FontSize(20).Color(Color.Black)).Background(Color.White));
        PolySprite emoji = ui.Scene.PolySprites[0];
        int x = (int)emoji.Bounds.X + 5, y = (int)emoji.Bounds.Y + 3;
        Fuju.Testing.Pixel opaque = ui.Renderer.Capture()[x, y];
        text.Opacity(0.5f);
        ui.Settle();
        Fuju.Testing.Pixel half = ui.Renderer.Capture()[x, y];
        Assert.AreEqual((opaque.R + 255) / 2f, half.R, 1.5f);
        Assert.AreEqual((opaque.G + 255) / 2f, half.G, 1.5f);
        Assert.AreEqual((opaque.B + 255) / 2f, half.B, 1.5f);
    }

    [TestMethod]
    public void ColourAndMonochromeGlyphsAreDrawnInTheRunsOrderWhereTheyOverlap()
    {
        // An emoji, then a letter over its left part; then the other way round. The later glyph is on top.
        ShapedGlyph[] emojiFirst = [Emoji(2, 0), Letter('a', 2)];
        ShapedGlyph[] letterFirst = [Letter('a', 2), Emoji(2, 0)];
        Color ink = Color.Rgb(0, 0, 0);
        using Harness ui = Open(() => Column(
            new Canvas(40, 30, c => c.DrawGlyphs(emojiFirst, new Point(0, 20), 20, ink)),
            new Canvas(40, 30, c => c.DrawGlyphs(letterFirst, new Point(0, 20), 20, ink))));
        Fuju.Testing.Image image = ui.Renderer.Capture();
        Fuju.Testing.Pixel letterOnTop = image[6, 30 - 30 + 10];
        Fuju.Testing.Pixel emojiOnTop = image[6, 30 + 10];
        Assert.AreEqual(new Fuju.Testing.Pixel(0, 0, 0, 255), letterOnTop, "the letter drawn after the emoji covers it");
        Assert.AreNotEqual(new Fuju.Testing.Pixel(0, 0, 0, 255), emojiOnTop, "the emoji drawn after the letter covers it");
    }

    /// <summary>One channel of a colour drawn at <paramref name="alpha"/> over a background channel.</summary>
    private static float Over(float color, float background, float alpha) => (color * alpha) + (background * (1 - alpha));

    /// <summary>A pixel's colour recovered from it drawn at <paramref name="alpha"/> over a known background.</summary>
    private static (float R, float G, float B) Under(Fuju.Testing.Pixel drawn, Fuju.Testing.Pixel background, float alpha) =>
        ((drawn.R - (background.R * (1 - alpha))) / alpha, (drawn.G - (background.G * (1 - alpha))) / alpha, (drawn.B - (background.B * (1 - alpha))) / alpha);

    private static void AssertDrawnOver((float R, float G, float B) color, Fuju.Testing.Pixel background, float alpha, Fuju.Testing.Pixel actual, string what)
    {
        Assert.AreEqual(Over(color.R, background.R, alpha), actual.R, 2f, what + ", red");
        Assert.AreEqual(Over(color.G, background.G, alpha), actual.G, 2f, what + ", green");
        Assert.AreEqual(Over(color.B, background.B, alpha), actual.B, 2f, what + ", blue");
    }

    [TestMethod]
    public void ASelectedEmojiInATextFieldIsDrawnOnceAboveTheHighlight()
    {
        TextEditorNode field = null!;
        using Harness ui = Open(() => Column(field = TextField("x" + Grin + "y")));
        ui.Window.Click(field);
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.PolySprites.Length, "unselected");
        PolySprite sprite = ui.Scene.PolySprites[0];
        Rect bounds = sprite.Bounds;
        float alpha = sprite.Tint.A;
        Assert.AreEqual(1, alpha, "full opacity, though Fluent's primary text is #E4000000 in light");
        Fuju.Testing.Image before = ui.Renderer.Capture();
        int cx = (int)bounds.X + 4, cy = (int)bounds.Y + 3;
        (float R, float G, float B) emoji = Under(before[cx, cy], before[cx, (int)bounds.Bottom + 1], alpha);

        field.Select(0, 4);
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.PolySprites.Length, "the selected-text pass leaves the emoji alone");
        Fuju.Testing.Image after = ui.Renderer.Capture();
        Fuju.Testing.Pixel highlight = after[cx, (int)bounds.Bottom + 1];
        AssertDrawnOver(emoji, highlight, alpha, after[cx, cy], "the inside, once over the highlight");
        AssertDrawnOver(emoji, highlight, alpha / 2, after[(int)bounds.X, cy], "the half-transparent edge, once over the highlight");
    }

    [TestMethod]
    public void ASelectedEmojiInSelectableTextKeepsItsColoursAboveTheHighlight()
    {
        TextNode text = null!;
        using Harness ui = Open(() => Column(text = Text("x" + Grin + "y").FontSize(20).Selectable()));
        PolySprite sprite = ui.Scene.PolySprites[0];
        Rect bounds = sprite.Bounds;
        int cx = (int)bounds.X + 4, cy = (int)bounds.Y + 3;
        Fuju.Testing.Image before = ui.Renderer.Capture();
        (float R, float G, float B) emoji = Under(before[cx, cy], before[cx, (int)bounds.Bottom + 1], sprite.Tint.A);
        ((SelectableText)text.Behavior!).Select(0, 4);
        ui.Settle();
        Assert.AreEqual(2, ui.Scene.PolySprites.Length, "below the highlight and again above it");
        Fuju.Testing.Image after = ui.Renderer.Capture();
        AssertDrawnOver(emoji, after[cx, (int)bounds.Bottom + 1], ui.Scene.PolySprites[1].Tint.A, after[cx, cy], "above the opaque highlight, in its own colours");
    }

    // ---- Caching ----

    [TestMethod]
    public void AGlyphThatUsesTheTextColourIsCachedPerColourAndOthersOnce()
    {
        TextNode node = null!;
        using Harness ui = Open(() => Column(node = Text(Grin + Keycap).FontSize(20).Color(Color.Black)));
        TestTextSystem text = ui.Text;
        Assert.AreEqual(2, text.RasterizeColorCalls);
        node.Color(Color.Rgb(200, 0, 0));
        ui.Settle();
        Assert.AreEqual(3, text.RasterizeColorCalls, "only the keycap, whose centre is the text colour, again");
        node.Color(Color.Black);
        ui.Settle();
        Assert.AreEqual(3, text.RasterizeColorCalls, "both colours stay cached");
        Fuju.Testing.Image image = ui.Renderer.Capture();
        PolySprite keycap = ui.Scene.PolySprites[1];
        Assert.AreEqual(new Fuju.Testing.Pixel(0, 0, 0, 255), image[(int)keycap.Bounds.X + 10, (int)keycap.Bounds.Y + 8], "the keycap's centre is the text colour");
    }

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

    [TestMethod]
    public void TheRasterScaleLadderIsQuarterOctavesAtOrAboveTheScale()
    {
        Assert.AreEqual(1.5f, ColorGlyphAtlas.RasterScale(1.5f, paintScaled: false));
        Assert.AreEqual(1f, ColorGlyphAtlas.RasterScale(1f, paintScaled: true), 1e-5f);
        Assert.AreEqual(MathF.Pow(2, 0.25f), ColorGlyphAtlas.RasterScale(1.05f, paintScaled: true), 1e-5f);
        Assert.AreEqual(2f, ColorGlyphAtlas.RasterScale(1.9f, paintScaled: true), 1e-5f);
        Assert.AreEqual(2f, ColorGlyphAtlas.RasterScale(2f, paintScaled: true), 1e-5f);
        Assert.AreEqual(MathF.Pow(2, 0.75f), ColorGlyphAtlas.RasterScale(1.5f, paintScaled: true), 1e-5f);
    }

    // ---- Replay, eviction, reset ----

    [TestMethod]
    public void AFrameThatReplaysEmojiEqualsAFullRepaint()
    {
        var counter = new Signal<int>(0);
        using Harness ui = Open(() => Column(
            Text("Hello " + Grin + " " + Family + " " + Flag).FontSize(16),
            Text(() => "count " + counter.Value + " " + ThumbsUpSkinTone).FontSize(16),
            Text(Keycap + " " + Grin).FontSize(24).Color(Color.Rgb(0, 0, 200))));
        for (int i = 1; i <= 3; i++)
        {
            counter.Value = i;
            ui.Settle();
            Assert.IsGreaterThan(0, ui.Host.PaintContext!.ReplayedNodes, "the unchanged texts replay");
            PolySprite[] retained = ui.Scene.PolySprites.ToArray();
            MonoSprite[] retainedMono = ui.Scene.MonoSprites.ToArray();
            Batch[] retainedBatches = ui.Scene.Batches.ToArray();
            ui.Host.InvalidatePaint();
            Assert.IsTrue(ui.Window.FrameAtSameTime());
            Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes);
            CollectionAssert.AreEqual(ui.Scene.PolySprites.ToArray(), retained, "colour sprites, frame " + i);
            CollectionAssert.AreEqual(ui.Scene.MonoSprites.ToArray(), retainedMono, "masks, frame " + i);
            CollectionAssert.AreEqual(ui.Scene.Batches.ToArray(), retainedBatches, "batches, frame " + i);
        }
    }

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
        for (frame = 1; frame <= 200; frame++)
        {
            churn.Repaint();
            ui.Settle();
            AssertEveryColorSpriteIsHeld(ui, "frame " + frame);
            Assert.IsLessThanOrEqualTo(budget, colors.Allocator.Bytes, "frame " + frame);
        }

        Assert.AreEqual(still, ui.Scene.PolySprites[0], "the replayed emoji kept their entries throughout");
        Assert.IsGreaterThan(0, colors.Allocator.EvictedCount);
        TestContext.WriteLine($"200 frames of 30 new emoji: {colors.Allocator.EvictedCount} evicted, {colors.Allocator.PagesRecycled} pages recycled, peak {colors.Allocator.PeakBytes} of {budget} bytes");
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

    [TestMethod]
    public void SteadyFramesThatDrawEmojiAllocateNothing()
    {
        ShapedGlyph[] glyphs = [Letter('a', 0), Emoji(2, 10), Emoji(3, 30), Letter('b', 50)];
        var canvas = new Canvas(100, 30, c => c.DrawGlyphs(glyphs, new Point(0, 20), 20, Color.Black));
        using Harness ui = Open(() => Column(canvas, Text(Grin + Family).FontSize(20)));
        for (int i = 0; i < 3; i++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine($"100 frames repainting emoji: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }
}
