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

    /// <summary>
    /// Value types compare their floats with <c>float.Equals</c>, so a value equals itself even when a font leaves a
    /// metric undefined (NaN): a cache or a state keyed by it finds it again and does not invalidate forever.
    /// </summary>
    [TestMethod]
    public void AValueWithANaNFieldEqualsItself()
    {
        FontMetrics metrics = new FontMetrics(10, 3, 0, 1, 1, 4, 1) with { CapHeight = float.NaN };
        FontMetrics copy = metrics;
        Assert.IsTrue(metrics.Equals(copy));
        Assert.IsTrue(metrics == copy);
        Assert.AreEqual(metrics.GetHashCode(), copy.GetHashCode());
    }

    [TestMethod]
    public void ALayoutsOutlineIsItsGlyphsWhereItDrawsThem()
    {
        TextLayout layout = Lay("Ab c");
        var path = new PathBuilder();
        Assert.IsTrue(layout.AppendOutline(path, new Point(100, 50)), "every glyph has an outline");
        VectorPath outline = path.ToPath();

        // The test text system's boxes, 7 wide and 11.2 tall at 14 px, standing on the first baseline; the space has none.
        Rect bounds = outline.Bounds;
        Assert.AreEqual(100, bounds.X, 0.001f);
        Assert.AreEqual(50 + layout.Paragraph(0).Lines[0].Baseline - (14 * 0.8f), bounds.Y, 0.001f);
        Assert.AreEqual(4 * 7, bounds.Width, 0.001f);
        Assert.AreEqual(14 * 0.8f, bounds.Height, 0.001f);
        int contours = 0;
        foreach (byte command in outline.Commands)
            contours += command == (byte)Fuju.Typography.Rasterization.OutlineVerb.MoveTo ? 1 : 0;
        Assert.AreEqual(3, contours, "one per letter");
    }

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
    public void AnEmergencyBreakKeepsAGraphemeClusterWhole()
    {
        // e + combining acute, twice: the cut falls between clusters, never inside one.
        const string text = "e\u0301e\u0301e\u0301";
        TextLayout layout = Lay(text, width: 3 * Advance, wrapping: TextWrapping.Wrap);
        foreach (LayoutLine line in layout.Paragraph(0).Lines)
            Assert.AreNotEqual('\u0301', text[line.Start], "a line starts with a combining mark");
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
        Allocations.AssertNone(100, _ =>
        {
            layout.Layout(Text, narrow);
            layout.Layout(Text, wide);
        }, "breaking lines again at alternating widths");
    }
}
