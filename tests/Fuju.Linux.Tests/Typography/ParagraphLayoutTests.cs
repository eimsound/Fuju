using Fuju.Linux.Typography;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// The core's paragraph layout on HarfRust and fontconfig (the cases of the Core Text and DirectWrite tests): runs shaped in the level the core resolved, bidi reordering, wrapping in
/// Latin, CJK and Thai, fallback faces, and the caret geometry that comes from the shaped clusters.
/// </summary>
[TestClass]
public sealed class ParagraphLayoutTests
{
    private const string Hebrew = "\u05E9\u05DC\u05D5\u05DD"; // Shalom.
    private const string Arabic = "\u0645\u0631\u062D\u0628\u0627"; // Marhaba.

    private static LinuxTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new LinuxTextSystem();

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    private static TextLayout Lay(string text, float width = float.PositiveInfinity, TextDirection direction = TextDirection.Auto)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(s_text, new TextLayoutParams
        {
            Direction = direction,
            DefaultFont = s_text.ResolveFont(default),
            DefaultSize = 16,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        });
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        return layout;
    }

    [TestMethod]
    public void ARunShapedRightToLeftComesInVisualOrder()
    {
        var buffer = new GlyphBuffer();
        FontId font = s_text.ResolveFont(default);
        s_text.ShapeRun(Arabic, new ShapingRun(0, Arabic.Length, font, 16, 1), buffer);
        ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
        Assert.IsGreaterThan(0, glyphs.Length);
        Assert.IsGreaterThan(0, buffer.RunWidths[0]);
        // Within a cluster a mark or ligature part may sit left of the base; cluster by cluster, x increases.
        float clusterX = float.NegativeInfinity;
        for (int i = 0; i < glyphs.Length; i++)
        {
            if (i > 0)
                Assert.IsLessThanOrEqualTo(glyphs[i - 1].Cluster, glyphs[i].Cluster, "clusters decrease left to right");
            if (i == 0 || glyphs[i].Cluster != glyphs[i - 1].Cluster)
            {
                Assert.IsGreaterThanOrEqualTo(clusterX, glyphs[i].X, "each cluster starts right of the one before");
                clusterX = glyphs[i].X;
            }
        }
    }

    [TestMethod]
    public void ARunsLevelIsHonouredWhateverItsText()
    {
        // Latin forced right to left (as at level 1) comes out reversed; the text system does not re-run bidi.
        var buffer = new GlyphBuffer();
        FontId font = s_text.ResolveFont(default);
        s_text.ShapeRun("ab", new ShapingRun(0, 2, font, 16, 1), buffer);
        Assert.AreEqual(1, buffer.Glyphs[0].Cluster);
        buffer.Clear();
        s_text.ShapeRun("xab", new ShapingRun(1, 2, font, 16, 0), buffer);
        Assert.AreEqual(1, buffer.Glyphs[0].Cluster, "clusters are indices into the whole text");
    }

    [TestMethod]
    public void HebrewInLatinIsPlacedBetweenTheWords()
    {
        TextLayout layout = Lay("one " + Hebrew + " two");
        ParagraphLayout p = layout.Paragraph(0);
        ReadOnlySpan<VisualRun> runs = p.RunsOf(p.LineAt(0));
        Assert.AreEqual(3, runs.Length);
        Assert.IsTrue(runs[1].IsRightToLeft);
        Assert.IsGreaterThan(runs[0].X, runs[1].X);
        Assert.IsGreaterThan(runs[1].X, runs[2].X);

        // The caret before the first Hebrew letter is at the right end of the Hebrew run.
        Rect caret = layout.CaretRect(4, false);
        Assert.AreEqual(runs[1].X + runs[1].Width, caret.X, 0.5f);
    }

    [TestMethod]
    public void AnArabicParagraphStartingWithLatinStaysRightToLeft()
    {
        TextLayout layout = Lay("Fuju " + Arabic, direction: TextDirection.RightToLeft);
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsTrue(p.IsRightToLeft);
        ReadOnlySpan<VisualRun> runs = p.RunsOf(p.LineAt(0));
        VisualRun latin = runs.ToArray().Single(r => r.Start == 0);
        VisualRun arabic = runs.ToArray().Single(r => r.Start >= 4 && r.IsRightToLeft);
        Assert.IsGreaterThan(arabic.X, latin.X, "the logically first Latin word is at the right");
    }

    [TestMethod]
    public void LatinWrapsAtWords()
    {
        const string text = "The quick brown fox jumps over the lazy dog";
        TextLayout layout = Lay(text, width: 120);
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsGreaterThan(2, p.LineCount);
        foreach (LayoutLine line in p.Lines)
        {
            Assert.IsLessThanOrEqualTo(120.5f, line.Width);
            Assert.IsTrue(line.Start == 0 || text[line.Start - 1] == ' ', "a line starts after a space");
        }
    }

    [TestMethod]
    public void ChineseWrapsBetweenIdeographsInAFallbackFace()
    {
        const string text = "\u6587\u672C\u5E03\u5C40\u5F15\u64CE\u652F\u6301\u4E2D\u6587\u6362\u884C";
        TextLayout layout = Lay(text, width: 70);
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsGreaterThan(1, p.LineCount);
        ShapedGlyph first = p.GlyphsOf(p.RunsOf(p.LineAt(0))[0])[0];
        Assert.AreNotEqual(s_text.ResolveFont(default), first.Font, "the interface font has no ideographs: a fallback face");
        Assert.IsGreaterThan(14, p.LineAt(0).Height);
    }

    [TestMethod]
    public void JapaneseMixingKanaAndKanjiShapes()
    {
        TextLayout layout = Lay("\u65E5\u672C\u8A9E\u306E\u30C6\u30AD\u30B9\u30C8");
        Assert.IsGreaterThan(60, layout.Width);
        Assert.AreEqual(1, layout.LineCount);
    }

    [TestMethod]
    public void ThaiClustersKeepTheCaretOffMarks()
    {
        const string text = "\u0E2A\u0E27\u0E31\u0E2A\u0E14\u0E35";
        TextLayout layout = Lay(text, width: 30);
        foreach (LayoutLine line in layout.Paragraph(0).Lines)
            Assert.IsTrue(UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, line.Start));
    }

    [TestMethod]
    public void AnEllipsisCutsALongLine()
    {
        var source = new StringTextSource();
        source.SetText("A rather long line of text that cannot fit");
        var layout = new TextLayout(source);
        layout.Layout(s_text, new TextLayoutParams
        {
            DefaultFont = s_text.ResolveFont(default),
            DefaultSize = 16,
            Lines = new LineOptions { MaxWidth = 100, MaxLines = 1, Ellipsis = true, LineHeight = float.NaN, TabWidth = float.NaN },
        });
        Assert.IsTrue(layout.IsTruncated);
        Assert.IsLessThanOrEqualTo(100.5f, layout.Width);
    }

    [TestMethod]
    public void AVeryLongRunShapesWithoutFailing()
    {
        // Core Text declined to typeset a run this long (a null line); called directly, the text system
        // must still not fail.
        string text = string.Concat(Enumerable.Repeat("The quick brown fox jumps over the lazy dog while the five boxing wizards jump quickly. ", 120));
        var buffer = new GlyphBuffer();
        s_text.ShapeRun(text, new ShapingRun(0, text.Length, s_text.ResolveFont(default), 14, 0), buffer);
        Assert.AreEqual(1, buffer.RunCount);
    }

    [TestMethod]
    public void ARunOfMoreThanAThousandCharactersWithoutSpacesIsCutBetweenClusters()
    {
        string text = string.Concat(Enumerable.Repeat("e\u0301\u4E2D", 600)); // 1,800 code units, no spaces.
        TextLayout layout = Lay(text, width: 300);
        Assert.IsGreaterThan(1, layout.LineCount);
        float width = 0;
        ParagraphLayout p = layout.Paragraph(0);
        foreach (LayoutLine line in p.Lines)
        {
            Assert.IsTrue(UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, line.Start));
            width = Math.Max(width, line.Width);
        }

        Assert.IsLessThanOrEqualTo(300.5f, width);
    }

    [TestMethod]
    public void FontMetricsArePositiveAndPlaceTheUnderlineBelowTheBaseline()
    {
        FontMetrics metrics = s_text.GetFontMetrics(s_text.ResolveFont(default), 16);
        Assert.IsGreaterThan(10, metrics.Ascent);
        Assert.IsGreaterThan(2, metrics.Descent);
        Assert.IsGreaterThan(0, metrics.UnderlineOffset);
        Assert.IsGreaterThan(0, metrics.StrikethroughOffset);
        Assert.IsGreaterThan(0, metrics.UnderlineThickness);
    }
}
