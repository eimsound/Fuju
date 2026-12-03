using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Typography;

/// <summary>
/// Justified text (<see cref="TextAlignment.Justify"/>) against the fake text system (every character 7 px wide at
/// 14 px): which lines are stretched and where the space goes, and that carets and selections agree with the glyphs.
/// </summary>
[TestClass]
public sealed class JustifyTests
{
    private const float Advance = 7;
    private const string Hebrew = "אבג"; // Alef, bet, gimel.

    private static readonly TestTextSystem Text = new() { ColorGlyphs = true };

    private static TextLayout Lay(string text, float width, bool justify = true, int maxLines = 0, bool rightToLeft = false,
        TextDirection direction = TextDirection.Auto, TextLayout? layout = null)
    {
        if (layout is null)
        {
            var source = new StringTextSource();
            source.SetText(text);
            layout = new TextLayout(source);
        }

        layout.Layout(Text, new TextLayoutParams
        {
            Direction = direction,
            RightToLeft = rightToLeft,
            DefaultFont = new FontId(1),
            DefaultSize = 14,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = TextWrapping.Wrap,
                Breaker = UnicodeTextBreaker.Instance,
                MaxLines = maxLines,
                Ellipsis = maxLines > 0,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
                Justifier = justify ? ParagraphLayout.Justifier : null,
            },
        });
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        layout.Alignment = justify ? TextAlignment.Justify : TextAlignment.Start;
        return layout;
    }

    /// <summary>The left edge of each glyph of a line, in visual order, relative to the line's left end.</summary>
    private static List<float> GlyphLefts(ParagraphLayout paragraph, int line)
    {
        var lefts = new List<float>();
        foreach (VisualRun run in paragraph.RunsOf(paragraph.LineAt(line)))
        {
            foreach (ShapedGlyph glyph in paragraph.GlyphsOf(run))
                lefts.Add(run.X + glyph.X);
        }

        return lefts;
    }

    /// <summary>
    /// Every glyph stands where the caret and the selection put its character: at the caret before it in a
    /// left-to-right run, ending at it in a right-to-left one (the space added after a character is on its far side),
    /// and inside the character's selection extent.
    /// </summary>
    private static void AssertGlyphsAgreeWithCarets(TextLayout layout, string what)
    {
        Span<float> extents = stackalloc float[8];
        for (int p = 0; p < layout.ParagraphCount; p++)
        {
            ParagraphLayout paragraph = layout.Paragraph(p);
            for (int l = 0; l < paragraph.LineCount; l++)
            {
                foreach (VisualRun run in paragraph.RunsOf(paragraph.LineAt(l)))
                {
                    if (run.IsEllipsis || run.IsTab)
                        continue;
                    foreach (ShapedGlyph glyph in paragraph.GlyphsOf(run))
                    {
                        float left = run.X + glyph.X;
                        float width = glyph.Font == TestTextSystem.ColorFont ? 14 : Advance;
                        float caret = paragraph.CaretX(l, glyph.Cluster);
                        string where = $"{what}: paragraph {p} line {l} cluster {glyph.Cluster}";
                        Assert.AreEqual(caret, run.IsRightToLeft ? left + width : left, 0.01f, where + ", against the caret");
                        int next = glyph.Cluster + 1;
                        while (next < paragraph.Length && paragraph.AdvanceAt(next) == 0)
                            next++;
                        Assert.AreEqual(1, paragraph.GetRangeExtents(l, glyph.Cluster, next, extents), where + ", one extent");
                        Assert.IsTrue(left >= extents[0] - 0.01f && left + width <= extents[1] + 0.01f, $"{where}, inside its extent {extents[0]}..{extents[1]} at {left}");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void EveryWrappedLineButTheLastFillsTheWidthAtItsSpaces()
    {
        // "aaa bbb " and "ccc ddd": the first line's one space takes the 21 px left over.
        TextLayout layout = Lay("aaa bbb ccc ddd", 10 * Advance);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual(70, paragraph.LineAt(0).Width, 0.01f);
        CollectionAssert.AreEqual(new List<float> { 0, 7, 14, 21, 49, 56, 63, 70 }, GlyphLefts(paragraph, 0));
        Assert.AreEqual(7 * Advance, paragraph.LineAt(1).Width, "the last line stays at its natural width");
        CollectionAssert.AreEqual(new List<float> { 0, 7, 14, 21, 28, 35, 42 }, GlyphLefts(paragraph, 1));
        Assert.AreEqual(70, layout.Width, 0.01f, "a justified text measures as wide as its space");
        Assert.AreEqual(0, layout.LineLeft(paragraph, paragraph.LineAt(1)), "the last line at the start");
        AssertGlyphsAgreeWithCarets(layout, "plain");
    }

    [TestMethod]
    public void HardBreaksEllipsesAndLinesWithoutOpportunitiesAreNotStretched()
    {
        TextLayout hard = Lay("aa bb\ncc dd", 20 * Advance);
        Assert.AreEqual(5 * Advance, hard.Paragraph(0).LineAt(0).Width, "a line a hard break ends");

        TextLayout word = Lay("aaaaaaaaaaaaaaa", 10 * Advance);
        Assert.AreEqual(2, word.Paragraph(0).LineCount);
        Assert.AreEqual(10 * Advance, word.Paragraph(0).LineAt(0).Width, "a broken word already fills the line");
        Assert.AreEqual(5 * Advance, word.Paragraph(0).LineAt(1).Width);

        TextLayout overflow = Lay("aaaaaaaaaaaaaaa bb", 20 * Advance);
        Assert.AreEqual(1, overflow.Paragraph(0).LineCount);

        TextLayout ellipsis = Lay("aaa bbb ccc ddd eee", 10 * Advance, maxLines: 2);
        ParagraphLayout paragraph = ellipsis.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual(70, paragraph.LineAt(0).Width, 0.01f, "the first line is stretched");
        Assert.IsLessThan(70, paragraph.LineAt(1).Width, "the line the ellipsis ends is not");
        AssertGlyphsAgreeWithCarets(ellipsis, "ellipsis");
    }

    [TestMethod]
    public void ChineseAndJapaneseAreSpacedOutBetweenCharacters()
    {
        // Twelve ideographs in 60 px: eight fit (56 px), and the 4 px left are shared by the seven gaps between them.
        TextLayout layout = Lay("漢字漢字漢字漢字かなカナ", 60);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual(60, paragraph.LineAt(0).Width, 0.01f);
        List<float> lefts = GlyphLefts(paragraph, 0);
        Assert.AreEqual(7 + 4f / 7, lefts[1], 0.01f);
        Assert.AreEqual(60 - 7, lefts[7], 0.01f, "the last character ends at the end edge");
        Assert.AreEqual(4 * Advance, paragraph.LineAt(1).Width, "the last line is not spaced out");
        AssertGlyphsAgreeWithCarets(layout, "ideographs");
    }

    [TestMethod]
    public void RightToLeftAndMixedLinesAgreeWithTheirCarets()
    {
        string rtl = Hebrew + " " + Hebrew + " " + Hebrew + " " + Hebrew;
        TextLayout hebrew = Lay(rtl, 10 * Advance, rightToLeft: true);
        Assert.AreEqual(70, hebrew.Paragraph(0).LineAt(0).Width, 0.01f);
        AssertGlyphsAgreeWithCarets(hebrew, "right to left");

        // The first glyph (visually) starts at the left edge and the last ends at the right, the trailing space hanging outside.
        ParagraphLayout paragraph = hebrew.Paragraph(0);
        List<float> lefts = GlyphLefts(paragraph, 0);
        float lineLeft = hebrew.LineLeft(paragraph, paragraph.LineAt(0));
        Assert.AreEqual(0, lineLeft + lefts[1], 0.01f);
        Assert.AreEqual(70, lineLeft + lefts[^1] + Advance, 0.01f);

        string mixed = "abc " + Hebrew + " " + Hebrew + " def ghi jkl " + Hebrew;
        AssertGlyphsAgreeWithCarets(Lay(mixed, 13 * Advance), "mixed, left to right");
        AssertGlyphsAgreeWithCarets(Lay(mixed, 13 * Advance, direction: TextDirection.RightToLeft), "mixed, right to left");
        AssertGlyphsAgreeWithCarets(Lay(mixed, 13 * Advance, rightToLeft: true), "mixed, in a mirrored node");
    }

    [TestMethod]
    public void OnlyTextAfterTheLastTabIsWidenedSoEveryTabKeepsItsStop()
    {
        // Tab stops are 4 * 14 = 56 px. "a b\tc d e " wraps before "fff" at width 16 * 7 = 112 px:
        // "a b" ends at 21, "\t" reaches 56, "c d e" ends at 91 (21 px short).
        // Only the two spaces after the tab widen (+10.5 px each), leaving "a b" and the tab stop at 56 intact.
        TextLayout layout = Lay("a b\tc d e fff", 16 * Advance);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual(112, paragraph.LineAt(0).Width, 0.01f);
        Assert.AreEqual(56, paragraph.CaretX(0, 4), 0.01f, "tab stop stays at 56");
        Assert.AreEqual(14, paragraph.CaretX(0, 2), 0.01f, "space before the tab is not widened");
        Assert.AreEqual(80.5f, paragraph.CaretX(0, 6), 0.01f, "first space after tab widens by 10.5");
        Assert.AreEqual(105, paragraph.CaretX(0, 8), 0.01f, "second space after tab widens by 10.5");
        AssertGlyphsAgreeWithCarets(layout, "tab before justified tail");
    }

    [TestMethod]
    public void ReshapingAfterJustifyingResetsWidenedStateCleanly()
    {
        var source = new StringTextSource();
        const string first = "a b c d e f g h";
        source.SetText(first);
        var layout = new TextLayout(source);
        Lay(first, 10 * Advance, justify: true, layout: layout);
        Assert.AreEqual(70, layout.Paragraph(0).LineAt(0).Width, 0.01f);

        // Reshape to shorter text whose line-0 spaces sit at different indices; stale _widenedAt entries from `first`
        // must not survive Shape() and overwrite advances when un-justifying later.
        const string second = "x y zzzzz www";
        source.SetText(second);
        layout.InvalidateAll();
        Lay(second, 10 * Advance, justify: true, layout: layout);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount);
        Assert.AreEqual(70, paragraph.LineAt(0).Width, 0.01f);
        AssertGlyphsAgreeWithCarets(layout, "re-justified after reshape");

        Lay(second, 10 * Advance, justify: false, layout: layout);
        Assert.AreEqual(9 * Advance, paragraph.LineAt(0).Width, 0.01f, "unjustifying restores reshaped advances");
        AssertGlyphsAgreeWithCarets(layout, "unjustified after reshape");
    }
}
