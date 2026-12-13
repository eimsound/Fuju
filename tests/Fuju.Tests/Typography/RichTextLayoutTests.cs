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
}
