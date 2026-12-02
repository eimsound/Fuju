using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Typography;

/// <summary>
/// The core's paragraph layout against the fake text system (every character one glyph, 7 px wide at 14 px, lines
/// 14 px tall; a right-to-left run's glyphs reversed): paragraphs, bidi, wrapping, line limits, tabs, alignment and
/// the geometry editing uses.
/// </summary>
[TestClass]
public sealed class TextLayoutTests
{
    private const float Advance = 7;
    private const float LineHeight = 14;
    private const string Hebrew = "\u05D0\u05D1\u05D2"; // Alef, bet, gimel.
    private const string Arabic = "\u0645\u0631\u062D\u0628\u0627"; // Marhaba.

    private static readonly TestTextSystem Text = new();

    private static TextLayout Lay(string text, float width = float.PositiveInfinity, TextWrapping wrapping = TextWrapping.NoWrap,
        int maxLines = 0, bool rightToLeft = false, TextDirection direction = TextDirection.Auto, TextAlignment alignment = TextAlignment.Start)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(Text, Parameters(width, wrapping, maxLines, rightToLeft, direction));
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        layout.Alignment = alignment;
        return layout;
    }

    private static TextLayoutParams Parameters(float width, TextWrapping wrapping = TextWrapping.Wrap, int maxLines = 0, bool rightToLeft = false,
        TextDirection direction = TextDirection.Auto) => new()
        {
            Direction = direction,
            RightToLeft = rightToLeft,
            DefaultFont = new FontId(1),
            DefaultSize = 14,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = wrapping,
                Breaker = UnicodeTextBreaker.Instance,
                MaxLines = maxLines,
                Ellipsis = maxLines > 0,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        };

    /// <summary>The text of a line's visual runs, left to right, glyph by glyph as drawn.</summary>
    private static string Visual(TextLayout layout, int paragraph, int line)
    {
        ParagraphLayout p = layout.Paragraph(paragraph);
        var chars = new List<char>();
        foreach (VisualRun run in p.RunsOf(p.LineAt(line)))
        {
            if (run.IsTab)
                chars.Add('\t');
            foreach (ShapedGlyph glyph in p.GlyphsOf(run))
                chars.Add((char)glyph.Glyph);
        }

        return new string(chars.ToArray());
    }

    private static string LineText(string text, TextLayout layout, int paragraph, int line)
    {
        ref readonly LayoutLine l = ref layout.Paragraph(paragraph).LineAt(line);
        int start = layout.ParagraphStart(paragraph);
        return text.Substring(start + l.Start, l.End - l.Start);
    }

    [TestMethod]
    public void APlainLineMeasuresItsAdvanceByItsLineHeight()
    {
        TextLayout layout = Lay("Hello");
        Assert.AreEqual(5 * Advance, layout.Width);
        Assert.AreEqual(LineHeight, layout.Height);
        Assert.AreEqual(1, layout.LineCount);
        Assert.AreEqual(14 * 0.8f, layout.Paragraph(0).LineAt(0).Baseline, 0.001f);
    }

    [TestMethod]
    public void HardLineBreaksStartParagraphs()
    {
        TextLayout layout = Lay("ab\ncd\r\nef\u2029g");
        Assert.AreEqual(4, layout.ParagraphCount);
        Assert.AreEqual(4 * LineHeight, layout.Height);
        Assert.AreEqual(0, layout.ParagraphStart(0));
        Assert.AreEqual(3, layout.ParagraphStart(1));
        Assert.AreEqual(7, layout.ParagraphStart(2), "CR LF is one break");
        Assert.AreEqual(10, layout.ParagraphStart(3));
        Assert.AreEqual(2 * Advance, layout.Width);
    }

    [TestMethod]
    public void AnEmptyTextIsOneLineHigh()
    {
        TextLayout layout = Lay("");
        Assert.AreEqual(1, layout.LineCount);
        Assert.AreEqual(LineHeight, layout.Height);
        Assert.AreEqual(0, layout.Width);
    }

    [TestMethod]
    public void WordWrapBreaksBetweenWordsAndSpacesHang()
    {
        const string text = "aaa bbb ccc";
        TextLayout layout = Lay(text, width: 8 * Advance, wrapping: TextWrapping.Wrap);
        Assert.AreEqual(2, layout.LineCount);
        Assert.AreEqual("aaa bbb ", LineText(text, layout, 0, 0));
        Assert.AreEqual("ccc", LineText(text, layout, 0, 1));
        Assert.AreEqual(7 * Advance, layout.Paragraph(0).LineAt(0).Width, "the trailing space hangs");
        Assert.AreEqual(2 * LineHeight, layout.Height);
    }

    [TestMethod]
    public void AWordWiderThanTheLineBreaksBetweenGraphemes()
    {
        const string text = "abcdefghij";
        TextLayout layout = Lay(text, width: 4 * Advance, wrapping: TextWrapping.Wrap);
        Assert.AreEqual(3, layout.LineCount);
        Assert.AreEqual("abcd", LineText(text, layout, 0, 0));
        Assert.AreEqual("ij", LineText(text, layout, 0, 2));
    }

    [TestMethod]
    public void AnEmergencyBreakKeepsAGraphemeClusterWhole()
    {
        // e + combining acute, twice: the cut falls between clusters, never inside one.
        const string text = "e\u0301e\u0301e\u0301";
        TextLayout layout = Lay(text, width: 3 * Advance, wrapping: TextWrapping.Wrap);
        foreach (LayoutLine line in layout.Paragraph(0).Lines)
            Assert.AreNotEqual('\u0301', text[line.Start], "a line starts with a combining mark");
    }

    [TestMethod]
    public void ThaiWithoutSpacesFallsBackToGraphemeBreaks()
    {
        // Thai has no dictionary breaking here: the run is one word, broken at grapheme boundaries when too wide.
        const string text = "\u0E2A\u0E27\u0E31\u0E2A\u0E14\u0E35\u0E04\u0E23\u0E31\u0E1A";
        TextLayout layout = Lay(text, width: 4 * Advance, wrapping: TextWrapping.Wrap);
        Assert.IsGreaterThan(1, layout.LineCount);
        foreach (LayoutLine line in layout.Paragraph(0).Lines)
            Assert.IsTrue(UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, line.Start));
    }

    [TestMethod]
    public void CjkBreaksBetweenIdeographs()
    {
        const string text = "\u4E2D\u6587\u6587\u672C\u6D4B\u8BD5"; // Six ideographs, no spaces.
        TextLayout layout = Lay(text, width: 4 * Advance, wrapping: TextWrapping.Wrap);
        Assert.AreEqual(2, layout.LineCount);
        Assert.AreEqual(4, layout.Paragraph(0).LineAt(0).End);
    }

    [TestMethod]
    public void WrapAnywhereFillsEachLine()
    {
        const string text = "aa bbbbbb";
        TextLayout layout = Lay(text, width: 4 * Advance, wrapping: TextWrapping.WrapAnywhere);
        Assert.AreEqual("aa b", LineText(text, layout, 0, 0));
    }

    [TestMethod]
    public void NoWrapIgnoresTheWidth()
    {
        TextLayout layout = Lay("aaa bbb ccc", width: 4 * Advance);
        Assert.AreEqual(1, layout.LineCount);
        Assert.AreEqual(11 * Advance, layout.Width);
    }

    [TestMethod]
    public void MaxLinesEndsTheLastLineWithAnEllipsis()
    {
        const string text = "aaa bbb ccc ddd";
        TextLayout layout = Lay(text, width: 8 * Advance, wrapping: TextWrapping.Wrap, maxLines: 1);
        Assert.AreEqual(1, layout.LineCount);
        Assert.IsTrue(layout.IsTruncated);
        string visual = Visual(layout, 0, 0);
        Assert.AreEqual('\u2026', visual[^1]);
        Assert.IsLessThanOrEqualTo(8 * Advance, layout.Paragraph(0).LineAt(0).FullWidth);
    }

    [TestMethod]
    public void OneLineThatOverflowsIsCutWithAnEllipsis()
    {
        TextLayout layout = Lay("abcdefghij", width: 5 * Advance, maxLines: 1);
        Assert.AreEqual("abcd\u2026", Visual(layout, 0, 0));
        Assert.AreEqual(5 * Advance, layout.Width);
    }

    [TestMethod]
    public void ALineLimitAcrossParagraphsCutsTheLastShownOne()
    {
        TextLayout layout = Lay("one\ntwo\nthree", maxLines: 2);
        Assert.AreEqual(2, layout.ParagraphCount);
        Assert.AreEqual(2, layout.LineCount);
        Assert.AreEqual('\u2026', Visual(layout, 1, 0)[^1]);
    }

    [TestMethod]
    public void TabsAdvanceToStopsFourFontSizesApart()
    {
        TextLayout layout = Lay("a\tb");
        ParagraphLayout p = layout.Paragraph(0);
        ReadOnlySpan<VisualRun> runs = p.RunsOf(p.LineAt(0));
        Assert.AreEqual(3, runs.Length);
        Assert.IsTrue(runs[1].IsTab);
        Assert.AreEqual(56, runs[2].X, "the stop after a 7 px letter is at 4 x 14 px");
        Assert.AreEqual(56 + Advance, layout.Width);
    }

    [TestMethod]
    public void HebrewInsideLatinIsReorderedAndShapedRightToLeft()
    {
        Text.Runs = [];
        try
        {
            string text = "ab " + Hebrew + " cd";
            TextLayout layout = Lay(text);
            Assert.IsFalse(layout.Paragraph(0).IsRightToLeft);
            Assert.AreEqual("ab \u05D2\u05D1\u05D0 cd", Visual(layout, 0, 0));
            ShapingRun hebrew = Text.Runs.Single(r => r.Start == 3);
            Assert.AreEqual(3, hebrew.Length);
            Assert.AreEqual(1, hebrew.BidiLevel, "the core resolves the level and the text system shapes in it");
        }
        finally
        {
            Text.Runs = null;
        }
    }

    [TestMethod]
    public void AParagraphTakesTheDirectionOfItsFirstStrongCharacter()
    {
        string text = Hebrew + " ab";
        TextLayout layout = Lay(text);
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsTrue(p.IsRightToLeft);

        // Right to left: the Latin word, logically last, is at the left.
        Assert.AreEqual("ab \u05D2\u05D1\u05D0", Visual(layout, 0, 0));
    }

    [TestMethod]
    public void ALatinStartInARightToLeftParagraphKeepsTheParagraphDirection()
    {
        // The flaw of the line-only contract: a line starting with Latin in a right-to-left paragraph.
        Text.Runs = [];
        try
        {
            string text = "ab " + Hebrew;
            TextLayout layout = Lay(text, direction: TextDirection.RightToLeft);
            Assert.IsTrue(layout.Paragraph(0).IsRightToLeft);
            Assert.AreEqual("\u05D2\u05D1\u05D0 ab", Visual(layout, 0, 0));
            Assert.AreEqual(2, Text.Runs.Single(r => r.Start == 0).BidiLevel, "Latin in a right-to-left paragraph is at level 2");
        }
        finally
        {
            Text.Runs = null;
        }
    }

    [TestMethod]
    public void NumbersInArabicFormTheirOwnLeftToRightRun()
    {
        string text = Arabic + " 123";
        TextLayout layout = Lay(text);
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsTrue(p.IsRightToLeft);
        ReadOnlySpan<VisualRun> runs = p.RunsOf(p.LineAt(0));
        Assert.AreEqual(2, runs[0].Level, "the digits are at the left, at level 2");
        Assert.AreEqual("123", new string(Visual(layout, 0, 0).AsSpan(0, 3)));
    }

    [TestMethod]
    public void WithoutStrongCharactersAParagraphTakesTheNodeDirection()
    {
        TextLayout layout = Lay("123 !", rightToLeft: true);
        Assert.IsTrue(layout.Paragraph(0).IsRightToLeft);
        layout = Lay("123 !", rightToLeft: false);
        Assert.IsFalse(layout.Paragraph(0).IsRightToLeft);
    }

    [TestMethod]
    public void AlignmentFollowsTheNodeDirection()
    {
        const float width = 100;
        Assert.AreEqual(0, LeftOf(Lay("abc", width, alignment: TextAlignment.Start)));
        Assert.AreEqual(width - 3 * Advance, LeftOf(Lay("abc", width, alignment: TextAlignment.End)));
        Assert.AreEqual((width - 3 * Advance) / 2, LeftOf(Lay("abc", width, alignment: TextAlignment.Center)));
        Assert.AreEqual(width - 3 * Advance, LeftOf(Lay("abc", width, rightToLeft: true)), "start is the right in a mirrored layout");

        static float LeftOf(TextLayout layout) => layout.LineLeft(layout.Paragraph(0), layout.Paragraph(0).LineAt(0));
    }

    [TestMethod]
    public void CaretsAndHitTestsFollowTheGlyphs()
    {
        TextLayout layout = Lay("abc\nde");
        Assert.AreEqual(0, layout.CaretRect(0, false).X);
        Assert.AreEqual(2 * Advance, layout.CaretRect(2, false).X);
        Assert.AreEqual(3 * Advance, layout.CaretRect(3, false).X, "the end of the first paragraph");
        Rect second = layout.CaretRect(5, false);
        Assert.AreEqual(Advance, second.X);
        Assert.AreEqual(LineHeight, second.Y);
        Assert.AreEqual(LineHeight, second.Height);

        Assert.AreEqual(1, layout.HitTest(new Point(Advance * 1.4f, 5), out _));
        Assert.AreEqual(2, layout.HitTest(new Point(Advance * 1.6f, 5), out _));
        Assert.AreEqual(3, layout.HitTest(new Point(500, 5), out _));
        Assert.AreEqual(6, layout.HitTest(new Point(500, 20), out _));
    }

    [TestMethod]
    public void CaretsInARightToLeftRunAdvanceLeftwards()
    {
        string text = Hebrew;
        TextLayout layout = Lay(text);
        float width = 3 * Advance;
        Assert.AreEqual(width, layout.CaretRect(0, false).X);
        Assert.AreEqual(width - Advance, layout.CaretRect(1, false).X);
        Assert.AreEqual(0, layout.CaretRect(3, false).X);
        Assert.AreEqual(1, layout.HitTest(new Point(width - Advance * 1.2f, 5), out _));
    }

    [TestMethod]
    public void SelectionRectanglesFollowVisualRuns()
    {
        string text = "ab" + Hebrew + "cd";
        TextLayout layout = Lay(text);
        Span<Rect> rects = stackalloc Rect[8];

        // Selecting "b" and the first Hebrew letter: two pieces, because the Hebrew letter is drawn at the far end of its run.
        int n = layout.GetRangeRects(1, 3, rects);
        Assert.AreEqual(2, n);
        Assert.AreEqual(Advance, rects[0].X);
        Assert.AreEqual(Advance, rects[0].Width);
        Assert.AreEqual(4 * Advance, rects[1].X);
    }

    [TestMethod]
    public void AWidthChangeBreaksAgainWithoutShaping()
    {
        var source = new StringTextSource();
        source.SetText("one two three four five six");
        var layout = new TextLayout(source);
        var text = new TestTextSystem();
        layout.Layout(text, Parameters(10 * Advance));
        int shaped = text.ShapeCalls;
        Assert.IsFalse(layout.Layout(text, Parameters(10 * Advance)), "the same width lays out nothing");
        layout.Layout(text, Parameters(14 * Advance));
        Assert.AreEqual(shaped, text.ShapeCalls, "Latin is sliced at the breaks, not shaped again");
        Assert.AreEqual(2, layout.LineCount);
    }

    [TestMethod]
    public void ArabicCutByABreakIsShapedAgainOnEachSide()
    {
        var source = new StringTextSource();
        source.SetText(Arabic + Arabic);
        var layout = new TextLayout(source);
        var text = new TestTextSystem();
        layout.Layout(text, Parameters(6 * Advance));
        Assert.AreEqual(2, layout.LineCount);
        Assert.IsGreaterThan(1, text.ShapeCalls, "the pieces of a joining script are reshaped");
    }

    [TestMethod]
    public void MeasuringAtAWidthAllocatesNothingOnceWarm()
    {
        var source = new StringTextSource();
        source.SetText("The quick brown fox jumps over the lazy dog. " + Hebrew + " and " + Arabic + " too, 12 34.");
        var layout = new TextLayout(source);
        TextLayoutParams narrow = Parameters(12 * Advance);
        TextLayoutParams wide = Parameters(30 * Advance);
        for (int i = 0; i < 4; i++)
        {
            layout.Layout(Text, narrow);
            layout.Layout(Text, wide);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            layout.Layout(Text, narrow);
            layout.Layout(Text, wide);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "breaking lines again at alternating widths");
    }
}
