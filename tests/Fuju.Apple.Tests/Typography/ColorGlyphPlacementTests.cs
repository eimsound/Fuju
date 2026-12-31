using Fuju.Apple.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed class ColorGlyphPlacementTests
{
    /// <summary>
    /// Core Text draws an emoji's bitmap on whole pixels, up to three quarters of one beside where its line puts it. The
    /// offsets returned with it take that out: its centre is where a rendering sixteen times as large has it.
    /// </summary>
    [TestMethod]
    [DataRow(13f, 1f, 0f, 0f)]
    [DataRow(14f, 1f, 0f, 0f)]
    [DataRow(14f, 1.25f, 0f, 0f)]
    [DataRow(12f, 1.5f, 0f, 0f)]
    [DataRow(14f, 2f, 0.5f, 0.25f)]
    public void AnEmojiIsPlacedWhereItsOriginPutsIt(float size, float scale, float subpixelX, float subpixelY)
    {
        const string Emoji = "\U0001F600";
        using var text = new CoreTextSystem();
        var shaped = new GlyphBuffer();
        text.ShapeRun(Emoji, new ShapingRun(0, Emoji.Length, text.ResolveFont(new FontDescriptor("Apple Color Emoji", 400, false)), size, 0), shaped);
        ShapedGlyph glyph = shaped.Glyphs[0];
        (float x, float y) = Centre(text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, size, scale, subpixelX, subpixelY, Color.Black));
        (float largeX, float largeY) = Centre(text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, size, scale * 16, 0, 0, Color.Black));
        Assert.AreEqual(largeX / 16 + subpixelX, x, 0.2f);
        Assert.AreEqual(largeY / 16 + subpixelY, y, 0.2f);
    }

    /// <summary>The centre of what is opaque, from the glyph's origin.</summary>
    private static (float X, float Y) Centre(in ColorGlyphBitmap bitmap)
    {
        double x = 0, y = 0, sum = 0;
        for (int row = 0; row < bitmap.Height; row++)
        {
            for (int column = 0; column < bitmap.Width; column++)
            {
                double alpha = bitmap.Pixels![(((row * bitmap.Width) + column) * 4) + 3];
                sum += alpha;
                x += alpha * (column + 0.5);
                y += alpha * (row + 0.5);
            }
        }

        return ((float)(x / sum) + bitmap.Left, (float)(y / sum) + bitmap.Top);
    }
}
