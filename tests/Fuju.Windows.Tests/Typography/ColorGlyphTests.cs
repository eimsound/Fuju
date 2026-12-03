using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography;
using Fuju.Windows.Typography.Interop;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed unsafe class ColorGlyphTests
{
    private const string EmojiFace = "SegoeUIEmoji";

    /// <summary>
    /// The colour check, which asks the paint reader first, agrees for a representative sample of glyphs of Segoe UI
    /// Emoji (notdef, outline digits and regional indicators, COLRv1 paint graphs and older colour glyphs) with
    /// <c>TranslateColorGlyphRun</c>.
    /// </summary>
    [TestMethod]
    public void TheColourCheckAgreesWithTranslateColorGlyphRunForSegoeUIEmoji()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI Emoji"));
        Assert.AreEqual(EmojiFace, text.GetPostScriptName(font));
        IDWriteFontFace5* face = text.GetFontFace(font);
        var glyphs = new List<ushort> { 0 };
        foreach (uint c in (uint[])['0', '1', '#', 0x1F1EF, 0x2600, 0x2601, 0x2764])
        {
            ushort glyph;
            uint codePoint = c;
            Com.Check(face->GetGlyphIndices(&codePoint, 1, &glyph), "GetGlyphIndices");
            if (glyph != 0 && !glyphs.Contains(glyph))
                glyphs.Add(glyph);
        }

        for (uint c = 0x1F600; c <= 0x1F64F && glyphs.Count < 45; c++)
        {
            ushort glyph;
            uint codePoint = c;
            Com.Check(face->GetGlyphIndices(&codePoint, 1, &glyph), "GetGlyphIndices");
            if (glyph != 0 && !glyphs.Contains(glyph))
                glyphs.Add(glyph);
        }

        int colour = 0;
        foreach (ushort glyph in glyphs)
        {
            bool expected = text.TranslateColorGlyph(face, glyph, 24) == 0;
            Assert.AreEqual(expected, text.RasterizeGlyph(font, glyph, 24, 1, 0).IsColor, $"glyph {glyph}");
            if (expected)
                colour++;
        }

        Assert.IsGreaterThan(20, colour, $"{colour} colour glyphs of {glyphs.Count}");
    }
}
