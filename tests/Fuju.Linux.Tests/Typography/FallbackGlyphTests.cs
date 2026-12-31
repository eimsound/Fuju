using Fuju.HarfRust;
using Fuju.Tests.TestFonts;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Text no face covers, handed to the platform's own text drawing (<see cref="IFallbackGlyphSource"/>, the browser's on
/// the web): the shared HarfRust text system makes a glyph of each grapheme cluster, or of each word where the script
/// joins, and keeps what a face covers in that face.
/// </summary>
[TestClass]
public sealed class FallbackGlyphTests
{
    private const float Size = 20;

    [TestMethod]
    public void WhatNoFaceCoversBecomesOneMeasuredGlyphPerCluster()
    {
        var source = new Source();
        using var text = new HarfRustTextSystem(catalog: null, unavailableReason: null, source);
        text.AddFont(TestFontBuilder.Face("Fallback Test", weight: 700, advance: 500));
        FontId font = text.ResolveFont(new FontDescriptor("Fallback Test", 700));

        ReadOnlySpan<ShapedGlyph> glyphs = Shape(text, "Ab你好", font);

        Assert.AreEqual(4, glyphs.Length);
        Assert.AreEqual(font, glyphs[0].Font, "the face covers the Latin letters");
        Assert.AreEqual(font, glyphs[1].Font);
        FontId fallback = glyphs[2].Font;
        Assert.AreNotEqual(font, fallback);
        Assert.AreEqual(fallback, glyphs[3].Font);
        Assert.AreEqual(2, glyphs[2].Cluster);
        Assert.AreEqual(3, glyphs[3].Cluster);
        Assert.AreEqual(20f, glyphs[2].X, 0.01f, "after two half-em letters");
        Assert.AreEqual(40f, glyphs[3].X, 0.01f, "after the platform's one-em advance");
        Assert.AreEqual(60f, _widths[0], 0.01f);

        Assert.AreEqual("你", source.Rasterized(text, glyphs[2]), "the glyph is drawn from its text");
        Assert.AreEqual("好", source.Rasterized(text, glyphs[3]));
        Assert.AreEqual(700, source.LastFont.Weight, "in the requested weight");
        Assert.AreEqual(Source.Ascent, text.GetFontMetrics(fallback, Size).Ascent, "with the platform's metrics");
    }

    [TestMethod]
    public void AJoiningScriptBecomesAGlyphPerWordInVisualOrder()
    {
        var source = new Source();
        using var text = new HarfRustTextSystem(catalog: null, unavailableReason: null, source);
        text.AddFont(TestFontBuilder.Face("Fallback Test"));
        FontId font = text.ResolveFont(new FontDescriptor("Fallback Test"));

        ReadOnlySpan<ShapedGlyph> glyphs = Shape(text, "سلام عليكم", font, level: 1);

        Assert.AreEqual(3, glyphs.Length, "two words and the space between them, which the face covers");
        Assert.AreEqual(5, glyphs[0].Cluster, "right to left: the second word first");
        Assert.AreEqual(4, glyphs[1].Cluster);
        Assert.AreEqual(font, glyphs[1].Font);
        Assert.AreEqual(0, glyphs[2].Cluster);
        Assert.AreEqual("عليكم", source.Rasterized(text, glyphs[0]));
        Assert.IsTrue(source.LastRightToLeft);
        Assert.AreEqual("سلام", source.Rasterized(text, glyphs[2]));
    }

    private float[] _widths = [];

    private ReadOnlySpan<ShapedGlyph> Shape(HarfRustTextSystem text, string value, FontId font, byte level = 0)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(value, new ShapingRun(0, value.Length, font, Size, level, Language: "zh-Hans"), buffer);
        _widths = buffer.RunWidths.ToArray();
        return buffer.Glyphs;
    }

    // A platform whose every glyph is a one-em square; its rasteriser reports what it was asked to draw.
    private sealed class Source : IFallbackGlyphSource
    {
        public const float Ascent = 17;

        public FallbackFont LastFont { get; private set; }
        public bool LastRightToLeft { get; private set; }
        private string _last = "";

        public float Advance(in FallbackGlyph glyph, float size) => size;

        public FontMetrics Metrics(in FallbackFont font, float size) => new(Ascent, 3, 0, 2, 1, 5, 1);

        public GlyphBitmap Rasterize(in FallbackGlyph glyph, float size, float scale, float subpixelX, float subpixelY)
        {
            _last = glyph.Text;
            LastFont = glyph.Font;
            LastRightToLeft = glyph.RightToLeft;
            return new GlyphBitmap(1, 1, 0, -1, [255]);
        }

        public ColorGlyphBitmap RasterizeColor(in FallbackGlyph glyph, float size, float scale, float subpixelX, float subpixelY) => default;

        public string Rasterized(HarfRustTextSystem text, ShapedGlyph glyph)
        {
            text.RasterizeGlyph(glyph.Font, glyph.Glyph, Size, 1, 0, 0, 0);
            return _last;
        }
    }
}
