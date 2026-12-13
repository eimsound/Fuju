using Fuju.Editing;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Typography;

/// <summary>
/// What a rich text editor of its own lays out through the public text model: inline objects it draws itself, line
/// breaks inside a paragraph, and each paragraph's own alignment, indents, spacing, line height and direction. Against
/// the fake text system: 7 px per character at 14 px, ascent 11.2, descent 2.8.
/// </summary>
[TestClass]
public sealed class RichTextLayoutTests
{
    private const float Advance = 7;
    private static readonly FontId Font = new(1);
    private static readonly TestTextSystem Text = new();

    /// <summary>A rich text document: paragraphs, each with its styles and options, separated by one <c>\n</c>.</summary>
    private sealed class RichSource(params string[] paragraphs) : TextSource
    {
        private readonly StyleSpan[][] _styles = new StyleSpan[paragraphs.Length][];

        public string[] Paragraphs { get; } = paragraphs;

        public void SetStyles(int paragraph, params StyleSpan[] styles) => _styles[paragraph] = styles;

        public override int ParagraphCount => Paragraphs.Length;

        public override int ParagraphStart(int paragraph)
        {
            int start = 0;
            for (int p = 0; p < paragraph; p++)
                start += Paragraphs[p].Length + 1;
            return start;
        }

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => Paragraphs[paragraph];

        public override int SeparatorLength(int paragraph) => paragraph < Paragraphs.Length - 1 ? 1 : 0;

        public override ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph) => _styles[paragraph];

        public ParagraphOptions[] Options { get; } = new ParagraphOptions[paragraphs.Length];

        public override ParagraphOptions ParagraphOptions(int paragraph) => Options[paragraph];
    }

    private static TextLayout Lay(TextSource source, float width = float.PositiveInfinity, TextWrapping wrapping = TextWrapping.NoWrap)
    {
        var layout = new TextLayout(source);
        layout.Layout(Text, new TextLayoutOptions(Font, 14) { MaxWidth = width, Wrapping = wrapping });
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        return layout;
    }

    [TestMethod]
    public void AnInlineObjectIsABoxOfItsSizeThatTheEditorDrawsWhereTheLayoutPutsIt()
    {
        // "ab", a 32 px square standing on the baseline, "cd"; then one centred on its line's bottom in the next paragraph.
        var source = new RichSource("ab￼cd", "x￼");
        source.SetStyles(0, StyleSpan.InlineObject(2, Font, 14, 32, 32));
        source.SetStyles(1, StyleSpan.InlineObject(1, Font, 14, 20, 30, InlineAlignment.Bottom, style: 5));
        TextLayout layout = Lay(source);

        ParagraphLayout first = layout.Paragraph(0);
        LayoutLine line = first.LineAt(0);
        Assert.AreEqual(32f, line.Baseline, 0.01f, "the box stands on the baseline and lifts it");
        Assert.AreEqual(32f + 2.8f, line.Height, 0.01f);
        Assert.IsTrue(layout.TryGetObjectRect(2, out Rect box));
        Assert.AreEqual(new Rect(2 * Advance, 0, 32, 32), box);
        VisualRun run = default;
        foreach (VisualRun r in first.RunsOf(line))
        {
            if (r.IsObject)
                run = r;
        }

        Assert.AreEqual(2 * Advance, run.X);
        Assert.AreEqual(32f, run.Width);
        Assert.AreEqual(0, first.GlyphsOf(run).Length, "the editor draws the object");
        Assert.AreEqual(4 * Advance + 32, layout.Width);
        Assert.AreEqual(3, first.HitTest(0, (2 * Advance) + 20), "past its middle, the caret goes after it");

        Assert.IsTrue(layout.TryGetObjectRect(source.ParagraphStart(1) + 1, out Rect bottom, originY: 10));
        float top = (float)layout.ParagraphTop(1) - 10;
        Assert.AreEqual(new Rect(Advance, top, 20, 30), bottom, "the line grows to the box, whose bottom is its bottom");
        Assert.AreEqual(30f, layout.Paragraph(1).LineAt(0).Height, 0.01f);

        Assert.IsFalse(layout.TryGetObjectRect(1, out _), "a character that is not an object");
        StyleSpan span = StyleSpan.InlineObject(0, Font, 14, 10, 12, InlineAlignment.Center, style: 2);
        Assert.IsTrue(span.IsObject);
        Assert.AreEqual(InlineAlignment.Center, span.ObjectAlignment);
        Assert.AreEqual(12f, span.ObjectBaseline, "NaN stands the box on the baseline");
        Assert.IsFalse(new StyleSpan(0, 1, Font, 14).IsObject);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => StyleSpan.InlineObject(0, Font, 14, float.NaN, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => StyleSpan.InlineObject(0, Font, 14, 1, -1));
    }

    [TestMethod]
    public void ALineSeparatorInsideAParagraphEndsTheLineAndTheCaretStopsOnEachSideOfIt()
    {
        var source = new RichSource("one\u2028two", "x");
        TextLayout layout = Lay(source);
        ParagraphLayout paragraph = layout.Paragraph(0);
        Assert.AreEqual(2, paragraph.LineCount, "a line break, not a paragraph");
        Assert.AreEqual(2, layout.ParagraphCount);
        LayoutLine first = paragraph.LineAt(0);
        Assert.AreEqual((0, 4, true, 3 * Advance), (first.Start, first.End, first.EndsWithLineBreak, first.Width));
        Assert.IsFalse(paragraph.LineAt(1).EndsWithLineBreak);
        foreach (VisualRun run in paragraph.RunsOf(first))
        {
            foreach (ShapedGlyph glyph in paragraph.GlyphsOf(run))
                Assert.AreNotEqual(0x2028, glyph.Glyph, "never shaped, so no system draws it");
        }

        // Before it is the first line's end; after it, whatever the affinity, the second line's start.
        Assert.AreEqual(new Rect(3 * Advance, 0, 0, 14), layout.CaretRect(new TextPosition(3)));
        Assert.AreEqual(new Rect(0, 14, 0, 14), layout.CaretRect(new TextPosition(4)));
        Assert.AreEqual(new Rect(0, 14, 0, 14), layout.CaretRect(new TextPosition(4, TextAffinity.Upstream)));
        Assert.AreEqual(new TextPosition(3), layout.HitTest(new Point(100, 5)), "a click past the line's end stays on it");
        Assert.AreEqual(new TextPosition(4), layout.HitTest(new Point(-5, 20)));
        Assert.AreEqual(new TextPosition(3), layout.LineEnd(new TextPosition(1)));
        Assert.AreEqual(new TextPosition(7), layout.LineEnd(new TextPosition(5)));
        Assert.AreEqual(new TextPosition(4), layout.LineStart(new TextPosition(6)));
        Assert.AreEqual(new TextPosition(4), layout.MoveVisually(new TextPosition(3), right: true));
        Assert.AreEqual(new TextPosition(3), layout.MoveVisually(new TextPosition(4), right: false));
        Assert.IsTrue(layout.TryMoveToLine(new TextPosition(1), Advance, down: true, out TextPosition down));
        Assert.AreEqual(new TextPosition(5), down);
        Assert.IsTrue(layout.TryMoveToLine(new TextPosition(6), 100, down: false, out TextPosition up));
        Assert.AreEqual(new TextPosition(3), up);

        // Words and graphemes step over it as over a paragraph separator.
        var plain = new StringTextSource();
        plain.SetText("one\ntwo\nx");
        for (int i = 0; i <= source.TotalLength; i++)
        {
            Assert.AreEqual(TextBoundaries.NextWordStart(plain, i), TextBoundaries.NextWordStart(source, i), $"next word start from {i}");
            Assert.AreEqual(TextBoundaries.NextWordEnd(plain, i), TextBoundaries.NextWordEnd(source, i), $"next word end from {i}");
            Assert.AreEqual(TextBoundaries.PreviousWordStart(plain, i), TextBoundaries.PreviousWordStart(source, i), $"previous word start from {i}");
            Assert.AreEqual(TextBoundaries.NextGrapheme(plain, i), TextBoundaries.NextGrapheme(source, i), $"next grapheme from {i}");
        }

        // A selection across it shows the break as the sliver a paragraph's end shows.
        Span<Rect> rects = stackalloc Rect[8];
        int count = layout.GetRangeRects(2, 6, rects);
        Assert.AreEqual(3, count);
        Assert.AreEqual(new Rect(2 * Advance, 0, Advance, 14), rects[0]);
        Assert.AreEqual(new Rect(3 * Advance, 0, 6, 14), rects[1]);
        Assert.AreEqual(new Rect(0, 14, 2 * Advance, 14), rects[2]);

        // Aligned without it; a break at the end leaves an empty last line; wrapping breaks around it as before.
        layout.AlignWidth = 35;
        layout.Alignment = TextAlignment.Center;
        Assert.AreEqual(7f, layout.LineLeft(paragraph, paragraph.LineAt(0)));
        TextLayout trailing = Lay(new RichSource("ab\u2028"));
        Assert.AreEqual(2, trailing.Paragraph(0).LineCount);
        Assert.AreEqual(new Rect(0, 14, 0, 14), trailing.CaretRect(new TextPosition(3)));
        Assert.AreEqual(new TextPosition(2), trailing.LineEnd(new TextPosition(0)));
        TextLayout wrapped = Lay(new RichSource("one two three\u2028x"), 8 * Advance, TextWrapping.Wrap);
        Assert.AreEqual(3, wrapped.Paragraph(0).LineCount);
        Assert.AreEqual((8, false), (wrapped.Paragraph(0).LineAt(0).End, wrapped.Paragraph(0).LineAt(0).EndsWithLineBreak));
        Assert.AreEqual((14, true), (wrapped.Paragraph(0).LineAt(1).End, wrapped.Paragraph(0).LineAt(1).EndsWithLineBreak));

        // Right to left: the break is at the line's left, its end.
        TextLayout hebrew = Lay(new RichSource("\u05D0\u05D1\u2028\u05D2"));
        Assert.IsTrue(hebrew.Paragraph(0).IsRightToLeft);
        Assert.AreEqual(2, hebrew.Paragraph(0).LineCount);
        Assert.AreEqual(new TextPosition(2), hebrew.HitTest(new Point(-100, 5)));
        Assert.AreEqual(0f, hebrew.CaretRect(new TextPosition(2)).X);
        Assert.AreEqual(2 * Advance, hebrew.CaretRect(new TextPosition(0)).X);
    }

    private static RichSource FormattedDocument()
    {
        var source = new RichSource("ab", "cdef", "aaaa bbbb cccc dddd", "xy", "\u05D0\u05D1", "aaaa bbbb cccc dddd");
        source.Options[0] = new ParagraphOptions { Alignment = TextAlignment.Center, SpaceAfter = 4 };
        source.Options[1] = new ParagraphOptions { StartIndent = 24, SpaceBefore = 6 };
        source.Options[2] = new ParagraphOptions { StartIndent = 10, EndIndent = 6, FirstLineIndent = 14, LineHeight = 20 };
        source.Options[3] = new ParagraphOptions { Alignment = TextAlignment.End, EndIndent = 6 };
        source.Options[4] = new ParagraphOptions { Direction = TextDirection.RightToLeft, StartIndent = 12 };
        source.Options[5] = new ParagraphOptions { Alignment = TextAlignment.Justify, StartIndent = 10, EndIndent = 6, FirstLineIndent = 14 };
        return source;
    }

    [TestMethod]
    public void EachParagraphHasItsOwnAlignmentIndentsSpacingLineHeightAndDirectionInOneLayout()
    {
        RichSource source = FormattedDocument();
        var layout = new TextLayout(source);
        layout.UseJustification();
        layout.Layout(Text, new TextLayoutOptions(Font, 14) { MaxWidth = 100, Wrapping = TextWrapping.Wrap });
        layout.AlignWidth = 100;
        float Left(int p, int line) => layout.LineLeft(layout.Paragraph(p), layout.Paragraph(p).LineAt(line));

        // Centred, then space below it.
        Assert.AreEqual(43f, Left(0, 0));
        Assert.AreEqual(18f, layout.Paragraph(0).Height);

        // Indented 24 px, with space above it that its top takes in and its first line starts below.
        Assert.AreEqual(18d, layout.ParagraphTop(1));
        Assert.AreEqual(24f, Left(1, 0));
        int cdef = source.ParagraphStart(1);
        Assert.AreEqual(new Rect(24, 24, 0, 14), layout.CaretRect(new TextPosition(cdef)));
        Assert.AreEqual(new TextPosition(cdef + 1), layout.HitTest(new Point(24 + Advance, 19)), "a click in the space above goes to the first line");
        Span<Rect> rects = stackalloc Rect[4];
        Assert.AreEqual(1, layout.GetRangeRects(cdef, cdef + 4, rects));
        Assert.AreEqual(new Rect(24, 24, 4 * Advance, 14), rects[0]);

        // Broken to 100 - 10 - 6 = 84, the first line to 70; lines 20 px tall.
        ParagraphLayout indented = layout.Paragraph(2);
        Assert.AreEqual(2, indented.LineCount);
        Assert.AreEqual((0, 10), (indented.LineAt(0).Start, indented.LineAt(0).End), "\"aaaa bbbb \" fits 70, \"cccc\" does not");
        Assert.AreEqual((24f, 10f), (Left(2, 0), Left(2, 1)));
        Assert.AreEqual((20f, 20f), (indented.LineAt(0).Height, indented.LineAt(1).Height));
        Assert.AreEqual(38d, layout.ParagraphTop(2));

        // At the end, inside the end indent; right to left from its own direction, so indented from the right.
        Assert.AreEqual(80f, Left(3, 0));
        Assert.IsTrue(layout.Paragraph(4).IsRightToLeft);
        Assert.AreEqual(74f, Left(4, 0));

        // Justified to the first line's narrower width, the last line left alone.
        ParagraphLayout justified = layout.Paragraph(5);
        Assert.AreEqual(70f, justified.LineAt(0).Width, 0.01f);
        Assert.AreEqual(9 * Advance, justified.LineAt(1).Width, 0.01f);

        // A change of the options is a change of the paragraph.
        source.Options[1] = default;
        layout.InvalidateParagraph(1);
        layout.Layout(Text, new TextLayoutOptions(Font, 14) { MaxWidth = 100, Wrapping = TextWrapping.Wrap });
        Assert.AreEqual(0f, Left(1, 0));
        Assert.AreEqual(14f, layout.Paragraph(1).Height);
        Assert.AreEqual(18d + 14 + 40, layout.ParagraphTop(3));

        // Unwrapped, the layout is as wide as its widest paragraph with its indents.
        TextLayout unwrapped = Lay(FormattedDocument());
        Assert.AreEqual(14 + (19 * Advance) + 10 + 6, unwrapped.Width);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ParagraphOptions { SpaceBefore = -1 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ParagraphOptions { StartIndent = float.NaN });
        Assert.AreEqual(default, new ParagraphOptions { Alignment = null });
        Assert.AreNotEqual(default, new ParagraphOptions { Alignment = TextAlignment.Start });
    }

    [TestMethod]
    public void ALazilyShapedLayoutFormatsEachParagraphAsAnEagerOne()
    {
        var eager = new TextLayout(FormattedDocument());
        var lazy = new TextLayout(FormattedDocument());
        lazy.UseLazyShaping();
        lazy.SetViewRange(0, 1000);
        var options = new TextLayoutOptions(Font, 14) { MaxWidth = 100, Wrapping = TextWrapping.Wrap };
        eager.Layout(Text, options);
        lazy.Layout(Text, options);
        eager.AlignWidth = lazy.AlignWidth = 100;
        Assert.AreEqual(eager.TotalHeight, lazy.TotalHeight);
        for (int p = 0; p < eager.ParagraphCount; p++)
            Assert.AreEqual(eager.ParagraphTop(p), lazy.ParagraphTop(p), "paragraph " + p);
        for (int i = 0; i <= eager.Source.TotalLength; i++)
            Assert.AreEqual(eager.CaretRect(new TextPosition(i)), lazy.CaretRect(new TextPosition(i)), "caret at " + i);
    }

    /// <summary>A rich text editor's view: its document laid out and painted, with the objects drawn where the layout puts them.</summary>
    private sealed class RichView(RichSource source) : Node
    {
        private readonly TextLayout _layout = new(source);

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            _layout.Layout(pass.TextSystem, new TextLayoutOptions(Font, 14) { MaxWidth = 200, Wrapping = TextWrapping.Wrap });
            _layout.AlignWidth = 200;
            return new Size(200, (float)_layout.Height);
        }

        protected override void PaintContent(PaintContext context)
        {
            _layout.Paint(context, default, Color.Rgb(0, 0, 0));
            for (int i = 0; i < source.TotalLength; i++)
            {
                if (_layout.TryGetObjectRect(i, out Rect box))
                    context.FillRect(box, Color.Rgb(255, 0, 0));
            }
        }
    }

    [TestMethod]
    public void AnIndentedSpacedParagraphWithALineBreakAndAnObjectPaintsEachPieceWhereItsLineIs()
    {
        var source = new RichSource("ab\u2028cd", "x\ufffc");
        source.Options[0] = new ParagraphOptions { StartIndent = 20, SpaceBefore = 10 };
        source.SetStyles(1, StyleSpan.InlineObject(1, Font, 14, 16, 16));
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new RichView(source));
        string[] painted = ui.Window.RecordingSink!.Describe().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string[] drawn = Array.FindAll(painted, line => line.StartsWith("DrawGlyphs", StringComparison.Ordinal) || line.StartsWith("FillQuad", StringComparison.Ordinal));

        // Indented 20 and 10 below the paragraph's top, the break drawing nothing; the box above the next baseline.
        CollectionAssert.AreEqual(
            new[]
            {
                "DrawGlyphs (20,21.2) size=14 glyphs=2 color=rgba(0,0,0,1) opacity=1 rtl=0 colorGlyphs=1 text=\"ab\"",
                "DrawGlyphs (20,35.2) size=14 glyphs=2 color=rgba(0,0,0,1) opacity=1 rtl=0 colorGlyphs=1 text=\"cd\"",
                "DrawGlyphs (0,54) size=14 glyphs=1 color=rgba(0,0,0,1) opacity=1 rtl=0 colorGlyphs=1 text=\"x\"",
                "FillQuad [7,38,16,16] bg=rgba(1,0,0,1)",
            },
            drawn,
            string.Join('\n', painted));
    }

    [TestMethod]
    public void UpAndDownStepOverTheSpaceBetweenParagraphsAndStopAtTheTextsEnds()
    {
        foreach (bool lazy in new[] { false, true })
        {
            RichSource source = FormattedDocument();
            var layout = new TextLayout(source);
            if (lazy)
            {
                layout.UseLazyShaping();
                layout.SetViewRange(0, 1000);
            }

            layout.Layout(Text, new TextLayoutOptions(Font, 14) { MaxWidth = 100, Wrapping = TextWrapping.Wrap });
            layout.AlignWidth = 100;
            int cdef = source.ParagraphStart(1);

            // From the centred "ab" (4 below it) to the indented "cdef" (6 above it), and back.
            Assert.IsTrue(layout.TryMoveToLine(new TextPosition(1), 24 + (2 * Advance), down: true, out TextPosition down), $"lazy: {lazy}");
            Assert.AreEqual(new TextPosition(cdef + 2), down, $"lazy: {lazy}");
            Assert.IsTrue(layout.TryMoveToLine(down, 43 + Advance, down: false, out TextPosition up));
            Assert.AreEqual(new TextPosition(1), up, $"lazy: {lazy}");

            // Within a paragraph, from its first line to its second.
            int aaaa = source.ParagraphStart(2);
            Assert.IsTrue(layout.TryMoveToLine(new TextPosition(aaaa + 1), 10, down: true, out TextPosition second));
            Assert.AreEqual(new TextPosition(aaaa + 10), second, $"lazy: {lazy}");

            // Space above the first paragraph and below the last is not a line to move to.
            var spaced = new RichSource("a", "b");
            spaced.Options[0] = new ParagraphOptions { SpaceBefore = 10 };
            spaced.Options[1] = new ParagraphOptions { SpaceAfter = 10 };
            var ends = new TextLayout(spaced);
            if (lazy)
                ends.UseLazyShaping();
            ends.Layout(Text, new TextLayoutOptions(Font, 14));
            Assert.IsFalse(ends.TryMoveToLine(new TextPosition(0), 0, down: false, out _), $"lazy: {lazy}");
            Assert.IsFalse(ends.TryMoveToLine(new TextPosition(2), 0, down: true, out _), $"lazy: {lazy}");
            Assert.IsTrue(ends.TryMoveToLine(new TextPosition(0), 0, down: true, out TextPosition next));
            Assert.AreEqual(new TextPosition(2), next);
        }
    }
}
