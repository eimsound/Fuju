using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Justified text (<see cref="TextAlignment.Justify"/>) against the fake text system (every character 7 px wide at
/// 14 px; an emoji sequence one colour glyph 14 px wide): which lines are stretched and where the space goes, and that
/// carets, hit testing, selections, links, retained paint and steady frames all agree with the stretched glyphs.
/// </summary>
[TestClass]
public sealed class JustifyTests
{
    private const float Advance = 7;
    private const string Hebrew = "אבג"; // Alef, bet, gimel.
    private const string Family = "\U0001F469‍\U0001F469‍\U0001F467‍\U0001F466";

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
    public void TheSpaceIsSharedEquallyAmongTheSpaces()
    {
        // "a b c d" (7 characters, 49 px) on a line of 63 px: 14 px over its three spaces.
        TextLayout layout = Lay("a b c d eeeeeee", 9 * Advance);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual("a b c d ", "a b c d eeeeeee"[paragraph.LineAt(0).Start..paragraph.LineAt(0).End]);
        float share = 14f / 3;
        List<float> lefts = GlyphLefts(paragraph, 0);
        Assert.AreEqual(7 + share + 7, lefts[2], 0.01f);
        Assert.AreEqual(6 * 7 + 3 * share, lefts[6], 0.01f);
        Assert.AreEqual(63, lefts[6] + 7, 0.01f);
        Assert.AreEqual(63, paragraph.LineAt(0).Width, 0.01f);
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
    public void CaretsHitTestsAndSelectionsFollowTheStretchedLine()
    {
        TextLayout layout = Lay("aaa bbb ccc ddd", 10 * Advance);
        Assert.AreEqual(49, layout.CaretRect(4, false).X, 0.01f, "before the first b");
        Assert.AreEqual(21, layout.CaretRect(3, false).X, 0.01f, "before the space");
        Assert.AreEqual(3, layout.HitTest(new Point(30, 5), out _), "the first half of the widened space");
        Assert.AreEqual(4, layout.HitTest(new Point(40, 5), out _), "its second half");
        Assert.AreEqual(5, layout.HitTest(new Point(53, 5), out _));
        Span<Rect> rects = stackalloc Rect[4];
        Assert.AreEqual(1, layout.GetRangeRects(3, 7, rects));
        Assert.AreEqual(new Rect(21, 0, 49, 14), rects[0], "the space and bbb");
    }

    [TestMethod]
    public void BreakingAgainStartsFromTheShapedAdvances()
    {
        TextLayout layout = Lay("aaa bbb ccc ddd", 10 * Advance);
        Lay("aaa bbb ccc ddd", float.PositiveInfinity, layout: layout);
        Assert.AreEqual(15 * Advance, layout.Width, "one line, unstretched");
        Assert.AreEqual(Advance, layout.Paragraph(0).AdvanceAt(3));
        Lay("aaa bbb ccc ddd", 12 * Advance, layout: layout);
        Assert.AreEqual(84, layout.Paragraph(0).LineAt(0).Width, 0.01f);
        Assert.AreEqual(Advance + 3.5f, layout.Paragraph(0).AdvanceAt(3), 0.01f, "84 - 77 over the two spaces of \"aaa bbb ccc \"");
        Lay("aaa bbb ccc ddd", 12 * Advance, justify: false, layout: layout);
        Assert.AreEqual(Advance, layout.Paragraph(0).AdvanceAt(3), "turning it off puts the advance back");
        Assert.AreEqual(11 * Advance, layout.Width);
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
    public void LatinNextToIdeographsGetsTheGapsBesideThem()
    {
        // "ab漢字cd ef " (63 px without the space that ends it): gaps between b and 漢, 漢 and 字, 字 and c, and the space.
        TextLayout layout = Lay("ab漢字cd ef ghijklm", 10 * Advance);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(70, paragraph.LineAt(0).Width, 0.01f);
        List<float> lefts = GlyphLefts(paragraph, 0);
        Assert.AreEqual(7, lefts[1], "none between a and b");
        float share = (70 - 63) / 4f;
        Assert.AreEqual(14 + share, lefts[2], 0.01f);
        Assert.AreEqual(5 * 7 + 3 * share, lefts[5], 0.01f, "d after three gaps, none between c and d");
    }

    [TestMethod]
    public void AnEmojiSequenceIsNeverSpacedOutInside()
    {
        string text = "漢" + Family + "漢 " + Family + " aaaa bbbb";
        TextLayout layout = Lay(text, 100);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(100, paragraph.LineAt(0).Width, 0.01f);
        for (int i = 2; i < 1 + Family.Length; i++)
            Assert.AreEqual(0, paragraph.AdvanceAt(i), "inside the sequence, at " + i);
        Assert.AreEqual(1, layout.HitTest(new Point(paragraph.CaretX(0, 1) + 1, 5), out _), "no stop inside the sequence");
        AssertGlyphsAgreeWithCarets(layout, "emoji");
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
    public void JustifiedTextInATextNodeStretchesItsLinksAndUnderlines()
    {
        using Harness ui = Harness.Open(() => Column(
            Text(Span("aaa "), Hyperlink("bbb ccc", () => { }), Span(" ddd").Underline()).Wrap().TextAlign(TextAlignment.Justify).Width(10 * Advance))
            .AlignItems(Align.Start));
        HyperlinkNode link = ui.One<HyperlinkNode>();
        Assert.AreEqual(2, link.Rects.Length);
        Assert.AreEqual(49, link.Position.X + link.Rects[0].X - ui.One<TextNode>().Position.X, 0.01f, "bbb starts where the stretched line puts it");
        Assert.AreEqual(70, ui.One<TextNode>().Size.Width);
    }

    [TestMethod]
    public void ChangingTheAlignmentAndSelectingMatchAFullRepaint()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(
            text = Text("aaa bbb ccc ddd eee fff " + Hebrew + " ggg").Wrap().Selectable().Width(10 * Advance)).AlignItems(Align.Start));
        ui.Settle();
        AssertSameAsFullRepaint(ui, "start");
        text.TextAlignment = TextAlignment.Justify;
        ui.Settle();
        AssertSameAsFullRepaint(ui, "justified");
        Point origin = text.Position;
        ui.Window.Down(new Point(origin.X + 30, origin.Y + 5));
        ui.Window.Move(new Point(origin.X + 60, origin.Y + 20));
        ui.Window.Up(new Point(origin.X + 60, origin.Y + 20));
        ui.Settle();
        AssertSameAsFullRepaint(ui, "selected");
        text.TextAlignment = TextAlignment.End;
        ui.Settle();
        AssertSameAsFullRepaint(ui, "end");
    }

    [TestMethod]
    public void SteadyFramesOverJustifiedTextAllocateNothing()
    {
        using Harness ui = Harness.Open(() => Column(
            Text(Span("aaa bbb ccc "), Hyperlink("ddd eee", () => { }), Span(" fff ggg 漢字漢字 hhh")).Wrap().Selectable().TextAlign(TextAlignment.Justify).Width(10 * Advance))
            .AlignItems(Align.Start));
        TextNode text = ui.One<TextNode>();
        Point origin = text.Position;

        Point link = UITest.CenterOf(ui.One<HyperlinkNode>());

        void Round()
        {
            ui.Window.Move(new Point(origin.X + 5, origin.Y + 5));
            ui.Settle();
            ui.Window.Move(link);
            ui.Settle();
            ui.Window.Down(new Point(origin.X + 20, origin.Y + 5));
            ui.Window.Move(new Point(origin.X + 50, origin.Y + 30));
            ui.Window.Up(new Point(origin.X + 50, origin.Y + 30));
            ui.Settle();
        }

        for (int i = 0; i < 3; i++)
            Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            Round();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine("allocation: 20 rounds of hover, link hover and selection over justified text: " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes");
        Assert.AreEqual(0, bytes);
    }

    /// <summary>Asserts that the last frame equals a full repaint at the same timestamp.</summary>
    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        Scene scene = ui.Scene;
        var retained = (scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(), scene.Underlines.ToArray());
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference repaints everything");
        scene = ui.Scene;
        CollectionAssert.AreEqual(scene.Quads.ToArray(), retained.Item1, what + ": quads");
        CollectionAssert.AreEqual(scene.MonoSprites.ToArray(), retained.Item2, what + ": sprites");
        CollectionAssert.AreEqual(scene.PolySprites.ToArray(), retained.Item3, what + ": colour sprites");
        CollectionAssert.AreEqual(scene.Underlines.ToArray(), retained.Item4, what + ": underlines");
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
