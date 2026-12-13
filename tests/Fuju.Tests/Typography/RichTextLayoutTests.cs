using Fuju.Editing;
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
}
