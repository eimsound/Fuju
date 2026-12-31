using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Colour glyphs of a text system that rasterises them on another thread: a frame draws one new glyph at once and goes
/// without the others, whose nodes paint again when they are done.
/// </summary>
[TestClass]
public sealed class SlowColorGlyphTests
{
    private const string Grin = "\U0001F600";

    /// <summary>The test text system, whose colour glyphs are done when the test says so.</summary>
    private sealed class SlowTextSystem : ITextSystem
    {
        public readonly TestTextSystem Inner = new() { ColorGlyphs = true };
        public readonly List<(TaskCompletionSource<ColorGlyphBitmap> Task, Func<ColorGlyphBitmap> Draw)> Asked = [];
        public int AtOnce;

        /// <summary>Finishes the first glyphs asked for.</summary>
        public void Finish(int count)
        {
            for (int i = 0; i < count; i++)
                Asked[i].Task.SetResult(Asked[i].Draw());
            Asked.RemoveRange(0, count);
        }

        public FontId ResolveFont(in FontDescriptor descriptor) => Inner.ResolveFont(descriptor);

        public FontMetrics GetFontMetrics(FontId font, float size) => Inner.GetFontMetrics(font, size);

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) => Inner.ShapeRun(text, run, output);

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone) =>
            Inner.RasterizeGlyph(font, glyph, size, scale, subpixelX, subpixelY, tone);

        public ColorGlyphBitmap RasterizeColorGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)
        {
            AtOnce++;
            return Inner.RasterizeColorGlyph(font, glyph, size, scale, subpixelX, subpixelY, foreground);
        }

        public Task<ColorGlyphBitmap>? RasterizeColorGlyphAsync(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, Color foreground)
        {
            var task = new TaskCompletionSource<ColorGlyphBitmap>();
            Asked.Add((task, () => Inner.RasterizeColorGlyph(font, glyph, size, scale, subpixelX, subpixelY, foreground)));
            return task.Task;
        }
    }

    private static Harness Open(SlowTextSystem text, Func<Node> content) => Harness.Open(new TestOptions { TextSystem = text }, content);

    private static ShapedGlyph[] Emoji(int first, int count)
    {
        var glyphs = new ShapedGlyph[count];
        for (int i = 0; i < count; i++)
            glyphs[i] = new ShapedGlyph { Font = TestTextSystem.ColorFont, Glyph = (ushort)(2 * (first + i)), X = i * 12 };
        return glyphs;
    }

    private static TestCanvas Row(ShapedGlyph[] glyphs) => new(300, 20, c => c.DrawGlyphs(glyphs, new Point(0, 15), 12, Color.Black));

    [TestMethod]
    public void OneNewEmojiIsInItsFirstFrame()
    {
        var text = new SlowTextSystem();
        using Harness ui = Open(text, () => Text(Grin).FontSize(20));
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        Assert.AreEqual(1, text.AtOnce);
        Assert.IsEmpty(text.Asked);
    }

    [TestMethod]
    public void AScreenfulArrivesOverSeveralFramesAndOnlyTheNodesThatLackSomePaintAgain()
    {
        var text = new SlowTextSystem();
        int painted = 0;
        TestCanvas letters = new(300, 20, c =>
        {
            painted++;
            c.FillRect(new Rect(0, 0, 5, 5), Color.Black);
        });
        TestCanvas emoji = Row(Emoji(100, 20));
        using Harness ui = Open(text, () => Column(letters, emoji));
        Assert.AreEqual(1, ui.Scene.PolySprites.Length, "the first at once");
        Assert.HasCount(ColorGlyphAtlas.MaxRequests, text.Asked);
        int still = painted;

        text.Finish(3);
        ui.PumpUntil(() => ui.Scene.PolySprites.Length == 4);
        Assert.HasCount(ColorGlyphAtlas.MaxRequests, text.Asked, "asked for as many as came");
        ui.PumpUntil(() =>
        {
            text.Finish(text.Asked.Count);
            return ui.Scene.PolySprites.Length == 20;
        });
        Assert.AreEqual(20, ui.Host.Atlas!.Colors!.RasterizeCount, "each once");
        Assert.AreEqual(still, painted);
        foreach (PolySprite sprite in ui.Scene.PolySprites)
            Assert.AreEqual(sprite.Source.Size, sprite.Bounds.Size, "at its own size");
    }

    [TestMethod]
    public void WhatIsNoLongerShownDoesNotKeepOthersWaiting()
    {
        var text = new SlowTextSystem();
        ShapedGlyph[] shown = Emoji(100, 9);
        TestCanvas canvas = new(300, 20, c => c.DrawGlyphs(shown, new Point(0, 15), 12, Color.Black));
        using Harness ui = Open(text, () => canvas);
        shown = Emoji(500, 9);
        canvas.Repaint();
        ui.Settle();
        Assert.IsEmpty(ui.Scene.PolySprites.ToArray(), "eight others are being drawn");
        ui.PumpUntil(() =>
        {
            text.Finish(text.Asked.Count);
            return ui.Scene.PolySprites.Length == 9;
        });
    }

    [TestMethod]
    public void AnEmojiWhoseSizeChangesIsShownFromItsOldPixelsMeanwhile()
    {
        var text = new SlowTextSystem();
        float size = 20;
        ShapedGlyph[] two = Emoji(100, 2);
        TestCanvas canvas = new(300, 60, c => c.DrawGlyphs(two, new Point(0, 40), size, Color.Black));
        using Harness ui = Open(text, () => canvas);
        text.Finish(1);
        ui.PumpUntil(() => ui.Scene.PolySprites.Length == 2);

        size = 30;
        canvas.Repaint();
        ui.Settle();
        Assert.AreEqual(2, ui.Scene.PolySprites.Length);
        PolySprite standIn = ui.Scene.PolySprites[1];
        Assert.AreEqual(20, standIn.Source.Width);
        Assert.AreEqual(30, standIn.Bounds.Width);
        text.Finish(1);
        ui.PumpUntil(() => ui.Scene.PolySprites[1].Source.Width == 30);
        Assert.AreEqual(ui.Scene.PolySprites[1].Source.Size, ui.Scene.PolySprites[1].Bounds.Size);
    }

    [TestMethod]
    public void ARecordingWithoutAGlyphIsMadeAgainWhenItIsDone()
    {
        var text = new SlowTextSystem();
        ShapedGlyph[] two = Emoji(100, 2);
        var recording = new PaintRecording(c => c.DrawGlyphs(two, new Point(0, 15), 12, Color.Black));
        TestCanvas canvas = new(300, 20, c => c.DrawRecording(recording, AffineTransform.Identity));
        using Harness ui = Open(text, () => canvas);
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        text.Finish(1);
        ui.PumpUntil(() => ui.Scene.PolySprites.Length == 2);
        canvas.Repaint();
        ui.Settle();
        Assert.AreEqual(2, recording.Recordings);
    }

    [TestMethod]
    public void AGlyphDoneAfterItsWindowClosedIsDropped()
    {
        var text = new SlowTextSystem();
        Harness ui = Open(text, () => Row(Emoji(100, 5)));
        ui.Dispose();
        text.Finish(4);
        ui.Platform.DrainPosted();
    }
}
