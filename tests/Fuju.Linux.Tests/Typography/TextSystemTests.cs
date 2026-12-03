using Fuju.HarfRust;
using Fuju.Linux.Typography;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Font matching, shaping and rasterisation of <see cref="LinuxTextSystem"/> against the fonts the tests need
/// (Noto Sans and its Hebrew, Arabic, Thai and CJK families, Noto Color Emoji, DejaVu Sans, Liberation Sans and Noto
/// Sans Math, which has only a regular face). The cases follow the Core Text and DirectWrite tests.
/// </summary>
[TestClass]
public sealed class TextSystemTests
{
    private static LinuxTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        s_text = new LinuxTextSystem();
        Assert.IsNull(s_text.UnavailableReason, "fontconfig is installed in the test images");
    }

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    internal static GlyphBuffer Shape(LinuxTextSystem text, string value, FontId font, float size = 16, byte level = 0)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(value, new ShapingRun(0, value.Length, font, size, level), buffer);
        return buffer;
    }

    // ---- Fonts ----

    [TestMethod]
    public void TheDefaultDescriptorIsTheInterfaceFontAtIdZero()
    {
        FontId id = s_text.ResolveFont(new FontDescriptor());
        Assert.AreEqual(default, id);
        Assert.IsFalse(string.IsNullOrEmpty(s_text.FamilyOf(id)));
        Assert.IsTrue(File.Exists(s_text.Describe(id).Path));
        Assert.AreEqual(id, s_text.ResolveFont(default(FontDescriptor)), "weight 0 means regular");
        Assert.AreEqual(id, s_text.ResolveFont(new FontDescriptor("")));
        Assert.AreEqual(id, s_text.ResolveFont(new FontDescriptor("sans-serif")), "the interface font is fontconfig's sans-serif");
    }

    [TestMethod]
    public void HanInAParagraphWithKanaComesFromTheJapaneseFace()
    {
        const string japanese = "日本語のテキスト";
        GlyphBuffer buffer = Shape(s_text, japanese, default);
        FontId kana = buffer.Glyphs[3].Font;
        Assert.AreEqual(kana, buffer.Glyphs[0].Font, "Han takes the kana's (Japanese) face");
        StringAssert.Contains(s_text.FamilyOf(kana), "JP");

        GlyphBuffer chinese = Shape(s_text, "文本", default);
        StringAssert.DoesNotMatch(s_text.FamilyOf(chinese.Glyphs[0].Font), new System.Text.RegularExpressions.Regex("JP"));
    }

    [TestMethod]
    public void ArabicJoinsAcrossAChangeOfStyle()
    {
        // سلام: seen, lam, alef, meem. Cut after the seen, as a change of weight would cut it.
        const string word = "سلام";
        FontId regular = s_text.ResolveFont(new FontDescriptor(null, 400));
        FontId bold = s_text.ResolveFont(new FontDescriptor(null, 700));

        var context = new GlyphBuffer();
        s_text.ShapeRun(word, new ShapingRun(0, 1, regular, 16, 1), context);
        s_text.ShapeRun(word, new ShapingRun(1, 3, bold, 16, 1), context);
        ushort seenInWord = context.Glyphs[0].Glyph;
        ushort lamInWord = Glyph(context.Glyphs, 1);

        ushort seenAlone = Shape(s_text, "س", regular, 16, 1).Glyphs[0].Glyph;
        ushort lamAlone = Glyph(Shape(s_text, "لام", bold, 16, 1).Glyphs, 0);
        Assert.AreNotEqual(seenAlone, seenInWord, "the seen takes its initial form, joined to the lam in the next run");
        Assert.AreNotEqual(lamAlone, lamInWord, "the lam takes a medial form, joined to the seen in the previous run");
    }

    private static ushort Glyph(ReadOnlySpan<ShapedGlyph> glyphs, int cluster)
    {
        foreach (ShapedGlyph glyph in glyphs)
        {
            if (glyph.Cluster == cluster)
                return glyph.Glyph;
        }

        Assert.Fail($"no glyph for cluster {cluster}");
        return 0;
    }

    [TestMethod]
    public void SvgTextUsesTheInterfaceFontForSansSerif()
    {
        // The text system names fontconfig's sans-serif family for SVG text; resvg's own default (Arial) is not installed.
        Assert.IsFalse(string.IsNullOrEmpty(Fuju.Imaging.SvgFontFamilies.SansSerif));
        byte[] svg = """<svg xmlns="http://www.w3.org/2000/svg" width="100" height="40"><text x="5" y="30" font-size="30">Hi</text></svg>"""u8.ToArray();
        byte[] pixels = Fuju.Imaging.Svg.SvgRasterizer.Render(svg, 100, 40, monochrome: false, out _);
        int covered = 0;
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] > 0)
                covered++;
        }

        Assert.IsGreaterThan(50, covered, "the text was drawn");
    }

    // ---- Allocation ----

    [TestMethod]
    public void WarmCallsAllocateOnlyTheirResults()
    {
        using var text = new LinuxTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        var buffer = new GlyphBuffer();
        const string latin = "Clicked 3 times";
        const string mixed = "Clicked 3 次 שלום \U0001F600 \U0001F1EF\U0001F1F5 \U0001F44D\U0001F3FD 1️⃣ é";
        void ShapeBoth()
        {
            buffer.Clear();
            text.ShapeRun(latin, new ShapingRun(0, latin.Length, font, 24, 0), buffer);
            text.ShapeRun(mixed, new ShapingRun(0, mixed.Length, font, 24, 0), buffer);
        }

        ShapeBoth();
        ShapeBoth();
        ushort h = Shape(text, "H", font, 24).Glyphs[0].Glyph;
        GlyphBitmap warm = text.RasterizeGlyph(font, h, 24, 2, 0.5f);
        text.GetFontMetrics(buffer.Glyphs[^1].Font, 24);
        text.ResolveFont(new FontDescriptor("DejaVu Sans", 700));

        const int n = 200;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
            ShapeBoth();
        long shapeBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            text.GetFontMetrics(font, 24);
            text.ResolveFont(new FontDescriptor("DejaVu Sans", 700));
        }

        long otherBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
            text.RasterizeGlyph(font, h, 24, 2, 0.5f);
        long rasterBytes = (GC.GetAllocatedBytesForCurrentThread() - before) / n;

        Assert.AreEqual(0, shapeBytes, "shaping, fallback included, allocates nothing once warm");
        Assert.AreEqual(0, otherBytes, "metrics and cached resolution allocate nothing");
        Assert.IsLessThanOrEqualTo(24 + (warm.Width * warm.Height) + 16, rasterBytes, "rasterising allocates only the coverage array");
    }
}
