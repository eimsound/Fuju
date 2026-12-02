using System.Diagnostics;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// The memory budget of the atlases (<see cref="AtlasAllocator"/>): a long-running application's atlas stays
/// bounded however many masks it cycles through, no drawn or replayable sprite ever samples an evicted entry, and
/// eviction is cheap.
/// </summary>
[TestClass]
public sealed class AtlasEvictionTests
{
    /// <summary>A dot half as wide as the default 16-unit view box, centred: the sizes below are worked out for it.</summary>
    private static readonly VectorPath HalfDot = new PathBuilder().AddCircle(new Point(8, 8), 4).ToPath();

    public TestContext TestContext { get; set; } = null!;

    private void Report(string line) => TestContext.WriteLine(line);

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static void AssertEverySpriteIsHeld(Harness ui, string what)
    {
        GlyphAtlas atlas = ui.Host.Atlas!;
        foreach (MonoSprite sprite in ui.Scene.MonoSprites)
            Assert.IsTrue(atlas.Holds(sprite.Texture, sprite.Source), what + ": a drawn sprite samples an evicted entry");
    }

    [TestMethod]
    public void AnAnimatedPathCyclingThroughSizesStaysWithinTheBudget()
    {
        // Pages of 64 x 64 texels (4 KB) and a budget of four. Every frame draws a path at a new size, as an
        // animated scale does, next to text and an icon that are only replayed; the default age of 120 frames
        // means aged eviction alone could never keep up, so whole pages are recycled.
        int frame = 0;
        var animated = new Canvas(64, 64, c => c.FillPath(HalfDot, new Point(0, 0), 1 + frame % 50 / 25f, Color.Black));
        using var ui = Harness.Open(() => Column(Row(Icon(Glyphs.Checkmark), Text("Still")), animated), maxTextureSize: 64);
        ui.Text.GlyphSizeOverride = (6, 10);
        GlyphAtlas atlas = ui.Host.Atlas!;
        long budget = 4 * 64 * 64;
        atlas.BudgetBytes = budget;
        MonoSprite still = ui.Scene.MonoSprites[0];

        for (frame = 1; frame <= 600; frame++)
        {
            animated.Repaint();
            ui.Settle();
            AssertEverySpriteIsHeld(ui, "frame " + frame);
            Assert.IsTrue(atlas.Allocator.Bytes <= budget, "frame " + frame + ": " + atlas.Allocator.Bytes + " bytes");
        }

        Assert.AreEqual(still, ui.Scene.MonoSprites[0], "the replayed icon kept its entry throughout");
        Assert.IsTrue(atlas.Allocator.PagesRecycled > 0, "pages were recycled");
        Assert.IsTrue(atlas.EvictedCount > 0);
        Assert.IsTrue(atlas.Allocator.PeakBytes <= budget, "peak " + atlas.Allocator.PeakBytes);
        Report($"600 frames: {atlas.EvictedCount} masks evicted, {atlas.Allocator.PagesRecycled} pages recycled, peak {atlas.Allocator.PeakBytes} bytes of {budget}");
    }

    [TestMethod]
    public void FramesReplayedAcrossEvictionsEqualFullRepaints()
    {
        int frame = 0;
        var churn = new Canvas(200, 40, c =>
        {
            for (int i = 0; i < 4; i++)
                c.FillPath(Glyphs.Search, new Point(i * 40, 0), 1 + (frame * 4 + i) % 37 / 20f, Color.Black);
        });
        using var ui = Harness.Open(() => Column(
            Row(Icon(Glyphs.ChevronDown), Icon(Glyphs.Close), Text("Replayed")).Gap(2),
            churn), maxTextureSize: 128);
        ui.Text.GlyphSizeOverride = (8, 12);
        GlyphAtlas atlas = ui.Host.Atlas!;
        atlas.BudgetBytes = 3 * 128 * 128;
        for (frame = 1; frame <= 200; frame++)
        {
            churn.Repaint();
            ui.Settle();
            AssertEverySpriteIsHeld(ui, "frame " + frame);
            if (frame % 20 == 0)
            {
                Assert.IsTrue(ui.Host.PaintContext!.ReplayedNodes > 0);
                MonoSprite[] retained = ui.Scene.MonoSprites.ToArray();
                ui.Host.InvalidatePaint();
                ui.Settle();
                CollectionAssert.AreEqual(retained, ui.Scene.MonoSprites.ToArray(), "frame " + frame + ": replay equals a full repaint");
            }
        }

        Assert.IsTrue(atlas.EvictedCount > 0);
    }

    [TestMethod]
    public void MasksTooLargeForAPageGetTexturesOfTheirOwnWithinTheBudget()
    {
        int size = 0;
        // Pages are 1024 texels; a dot 8 units across at 130 pixels per unit is 1040 wide.
        var big = new Canvas(1200, 1200, c => c.FillPath(HalfDot, new Point(0, 0), 130 + size, Color.Black));
        using var ui = Harness.Open(() => big, width: 1200, height: 1200);
        GlyphAtlas atlas = ui.Host.Atlas!;
        atlas.BudgetBytes = 2 * 1024 * 1024;
        Assert.AreEqual(1, atlas.Allocator.OwnTextureCount);
        Assert.AreEqual(0, atlas.PageCount);
        Assert.AreEqual(new Rect(0, 0, 1040, 1040), ui.Scene.MonoSprites[0].Source, "in a texture of its own");

        for (size = 1; size <= 20; size++)
        {
            big.Repaint();
            ui.Settle();
            AssertEverySpriteIsHeld(ui, "size " + size);
            Assert.IsTrue(atlas.Allocator.Bytes <= atlas.BudgetBytes || atlas.Allocator.OwnTextureCount <= 2, "size " + size);
        }

        Assert.IsTrue(atlas.Allocator.OwnTextureCount <= 2, "only what the current and the previous frame draw: " + atlas.Allocator.OwnTextureCount);
        Assert.AreEqual(atlas.Allocator.OwnTextureCount + atlas.PageCount, ui.Renderer.LiveTextures, "evicted textures are destroyed");
    }

    [TestMethod]
    public void ImagesStayWithinTheirBudgetToo()
    {
        var bitmaps = new List<Bitmap>();
        for (int i = 0; i < 40; i++)
            bitmaps.Add(new Bitmap(30, 30, new byte[30 * 30 * 4]));
        int shown = 0;
        var moving = new Canvas(10, 10, c => c.DrawImage(bitmaps[shown], new Rect(0, 0, 10, 10)));
        using var ui = Harness.Open(() => moving, maxTextureSize: 64);
        ImageAtlas images = ui.Host.Images!;
        images.BudgetBytes = 2 * 64 * 64 * 4;
        for (shown = 1; shown < 40; shown++)
        {
            moving.Repaint();
            ui.Settle();
            Assert.IsTrue(images.PageCount <= 2, "image " + shown + ": " + images.PageCount + " pages");
        }

        Assert.IsTrue(images.EvictedCount > 0);
        foreach (Bitmap bitmap in bitmaps)
            bitmap.Dispose();
    }

    [TestMethod]
    public void EvictingWithTenThousandSpritesOnScreenTakesLessThanAFrame()
    {
        // The worst case: a full budget, the previous scene drawing ten thousand sprites (all protected, scanned
        // once), and a page to recycle on every allocation of the frame.
        var renderer = new TestRenderer(maxTextureSize: 256);
        var text = new TestTextSystem { GlyphSizeOverride = (9, 9) };
        using var atlas = new GlyphAtlas(renderer, text) { BudgetBytes = 8 * 256 * 256 };
        var previous = new Scene();
        var font = new Fuju.Typography.FontId(1);
        atlas.BeginFrame(previous, null);
        GlyphEntry drawn = atlas.Get(font, 1, 14, 1, 0);
        for (int i = 0; i < 10_000; i++)
            previous.Add(new MonoSprite { Bounds = new Rect(i % 100 * 10, i / 100 * 10, 9, 9), Texture = drawn.Texture, Source = drawn.Source });

        ushort glyph = 2;
        for (; atlas.PageCount < 8; glyph++)
            atlas.Get(font, glyph, 14, 1, 0); // Fill the budget.

        // The first frame is not counted: under the JIT it includes compiling what it runs.
        double worst = 0;
        for (int frame = 0; frame <= 20; frame++)
        {
            atlas.BeginFrame(new Scene(), previous);
            var watch = Stopwatch.StartNew();
            int before = atlas.Allocator.PagesRecycled;
            while (atlas.Allocator.PagesRecycled == before)
                atlas.Get(font, glyph++, 14, 1, 0);
            if (frame > 0)
                worst = Math.Max(worst, watch.Elapsed.TotalMilliseconds);
            Assert.IsTrue(atlas.Holds(drawn.Texture, drawn.Source), "the drawn glyph survives");
        }

        Report($"Worst frame that recycles a page with 10,000 sprites protected: {worst:F3} ms");
        Assert.IsTrue(worst < 16, worst + " ms"); // A frame at 60 Hz, generous for a loaded Debug build: the Native AOT figure is about 0.2 ms.
    }
}
