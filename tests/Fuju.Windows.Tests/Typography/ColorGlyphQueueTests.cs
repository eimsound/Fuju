using Fuju.Typography;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

/// <summary>Colour glyphs drawn on another thread are those drawn on this one, and none outlives the text system.</summary>
[TestClass]
public sealed class ColorGlyphQueueTests
{
    private static List<ShapedGlyph> Emoji(DirectWriteTextSystem text)
    {
        string emoji = "";
        for (int i = 0; i < 40; i++)
            emoji += char.ConvertFromUtf32(0x1F600 + i);
        var output = new GlyphBuffer();
        text.ShapeRun(emoji, new ShapingRun { Font = text.ResolveFont(default), Size = 20, Start = 0, Length = emoji.Length }, output);
        var glyphs = new List<ShapedGlyph>();
        foreach (ShapedGlyph glyph in output.Glyphs)
        {
            if (text.RasterizeGlyph(glyph.Font, glyph.Glyph, 20, 1.5f, 0, 0, 0).IsColor)
                glyphs.Add(glyph);
        }

        Assert.IsNotEmpty(glyphs, "Segoe UI Emoji's glyphs are colour glyphs.");
        return glyphs;
    }

    [TestMethod]
    public async Task GlyphsDrawnInTheBackgroundHaveTheSamePixels()
    {
        using var text = new DirectWriteTextSystem { DrawsColorGlyphsInBackground = true };
        List<ShapedGlyph> glyphs = Emoji(text);
        Task<ColorGlyphBitmap>[] tasks = [.. glyphs.Select(g => text.RasterizeColorGlyphAsync(g.Font, g.Glyph, 20, 1.5f, 0, 0, Color.Black)!)];
        for (int i = 0; i < tasks.Length; i++)
        {
            ColorGlyphBitmap here = text.RasterizeColorGlyph(glyphs[i].Font, glyphs[i].Glyph, 20, 1.5f, 0, 0, Color.Black);
            ColorGlyphBitmap there = await tasks[i].WaitAsync(TimeSpan.FromSeconds(30));
            Assert.AreEqual((here.Width, here.Height, here.Left, here.Top, here.UsesForeground), (there.Width, there.Height, there.Left, there.Top, there.UsesForeground));
            CollectionAssert.AreEqual(here.Pixels, there.Pixels);
        }
    }

    [TestMethod]
    public void DisposingTheTextSystemEndsWhatIsWaiting()
    {
        var text = new DirectWriteTextSystem { DrawsColorGlyphsInBackground = true };
        Task<ColorGlyphBitmap>[] tasks = [.. Emoji(text).Select(g => text.RasterizeColorGlyphAsync(g.Font, g.Glyph, 20, 1.5f, 0, 0, Color.Black)!)];
        text.Dispose();
        foreach (Task<ColorGlyphBitmap> task in tasks)
            Assert.IsTrue(task.IsCompletedSuccessfully || task.IsCanceled);
    }

    [TestMethod]
    public void ATextSystemOutsideAnApplicationDrawsEveryGlyphAtOnce()
    {
        using var text = new DirectWriteTextSystem();
        ShapedGlyph glyph = Emoji(text)[0];
        Assert.IsNull(text.RasterizeColorGlyphAsync(glyph.Font, glyph.Glyph, 20, 1, 0, 0, Color.Black));
    }
}
