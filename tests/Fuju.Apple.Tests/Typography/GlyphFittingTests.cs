using Fuju.Apple.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed class GlyphFittingTests
{
    /// <summary>
    /// Core Text draws a small glyph from another, fitted outline when its baseline is on a whole pixel, and only then. The
    /// rasteriser keeps the baseline off it, so that leaving a whole pixel changes the masks no more than the same move does
    /// beside it. The change is summed over a run: a small move can change any one pixel of any one glyph by a lot.
    /// </summary>
    [TestMethod]
    [DataRow("Helvetica Neue", "nogHxe", 14f, 1f)]
    [DataRow("Helvetica Neue", "nogHxe", 8f, 1.25f)]
    [DataRow("PingFang SC", "\u6587\u5b57\u6e05", 12f, 1f)]
    public void ASmallGlyphHasTheSameShapeOnAWholePixelAsBesideIt(string family, string characters, float size, float scale)
    {
        using var text = new CoreTextSystem();
        var shaped = new GlyphBuffer();
        text.ShapeRun(characters, new ShapingRun(0, characters.Length, text.ResolveFont(new FontDescriptor(family, 400, false)), size, 0), shaped);
        Assert.AreEqual(characters.Length, shaped.Glyphs.Length);
        for (int tone = 0; tone <= text.GetGlyphTone(Color.White); tone++)
        {
            int leaving = 0, beside = 0;
            foreach (ShapedGlyph glyph in shaped.Glyphs)
            {
                GlyphBitmap on = At(0), first = At(1 / 32f), second = At(2 / 32f);
                leaving += Difference(on, first);
                beside += Difference(first, second);

                GlyphBitmap At(float y) => text.RasterizeGlyph(glyph.Font, glyph.Glyph, size, scale, 0, y, tone);
            }

            Assert.IsLessThan(1.5, (double)leaving / beside, $"tone {tone}"); // Fitted glyphs change three times as much or more.
        }
    }

    private static int Difference(in GlyphBitmap a, in GlyphBitmap b)
    {
        int sum = 0;
        for (int y = Math.Min(a.Top, b.Top); y < Math.Max(a.Top + a.Height, b.Top + b.Height); y++)
        {
            for (int x = Math.Min(a.Left, b.Left); x < Math.Max(a.Left + a.Width, b.Left + b.Width); x++)
                sum += Math.Abs(At(a, x, y) - At(b, x, y));
        }

        return sum;

        static int At(in GlyphBitmap mask, int x, int y) =>
            x >= mask.Left && x < mask.Left + mask.Width && y >= mask.Top && y < mask.Top + mask.Height
                ? mask.Coverage[(y - mask.Top) * mask.Width + x - mask.Left]
                : 0;
    }
}
