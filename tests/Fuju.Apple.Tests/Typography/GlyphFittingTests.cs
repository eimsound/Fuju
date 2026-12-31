using Fuju.Apple.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed class GlyphFittingTests
{
    /// <summary>
    /// Core Text draws a small glyph from another, fitted outline when its baseline is on a whole pixel, and only then. The
    /// rasteriser keeps the baseline off it, so that the mask at a whole pixel is the one just beside it.
    /// </summary>
    [TestMethod]
    [DataRow("Helvetica Neue", "nogHxe", 14f, 1f)]
    [DataRow("Helvetica Neue", "nogHxe", 12f, 1.5f)]
    [DataRow("PingFang SC", "\u6587\u5b57\u6e05", 14f, 1f)]
    public void ASmallGlyphHasTheSameShapeOnAWholePixelAsBesideIt(string family, string characters, float size, float scale)
    {
        using var text = new CoreTextSystem();
        var shaped = new GlyphBuffer();
        text.ShapeRun(characters, new ShapingRun(0, characters.Length, text.ResolveFont(new FontDescriptor(family, 400, false)), size, 0), shaped);
        Assert.AreEqual(characters.Length, shaped.Glyphs.Length);
        foreach (ShapedGlyph glyph in shaped.Glyphs)
        {
            for (int tone = 0; tone <= text.GetGlyphTone(Color.White); tone++)
            {
                GlyphBitmap on = text.RasterizeGlyph(glyph.Font, glyph.Glyph, size, scale, 0, 0, tone);
                GlyphBitmap beside = text.RasterizeGlyph(glyph.Font, glyph.Glyph, size, scale, 0, 1 / 32f, tone);
                Assert.IsLessThan(0.1f, LargestDifference(on, beside), $"glyph {glyph.Glyph}, tone {tone}"); // The move alone changes a pixel by a few percent.
            }
        }
    }

    private static float LargestDifference(in GlyphBitmap a, in GlyphBitmap b)
    {
        int largest = 0;
        for (int y = Math.Min(a.Top, b.Top); y < Math.Max(a.Top + a.Height, b.Top + b.Height); y++)
        {
            for (int x = Math.Min(a.Left, b.Left); x < Math.Max(a.Left + a.Width, b.Left + b.Width); x++)
                largest = Math.Max(largest, Math.Abs(At(a, x, y) - At(b, x, y)));
        }

        return largest / 255f;

        static int At(in GlyphBitmap mask, int x, int y) =>
            x >= mask.Left && x < mask.Left + mask.Width && y >= mask.Top && y < mask.Top + mask.Height
                ? mask.Coverage[(y - mask.Top) * mask.Width + x - mask.Left]
                : 0;
    }
}
