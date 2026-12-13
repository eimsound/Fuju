using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>Resolves the inherited text style of a node that is not a <see cref="TextNode"/> (an editor).</summary>
internal static class TextFonts
{
    /// <summary>The language a node's text inherits (see <see cref="Node.LanguageAt"/>).</summary>
    public static string? Language(Node node) => TextLanguage.Resolver?.Invoke(node);

    /// <summary>The font, size, line height, features and letter spacing a node inherits, as a text node without its own settings would.</summary>
    public static InheritedFont Resolve(Node node, ITextSystem textSystem)
    {
        Theme theme = node.ThemeAt();
        var text = default(TextInheritance);
        text.Collect(node, theme);
        float textScale = node.Host?.TextScale ?? 1; // SystemAppearance.TextScale, as text nodes apply it.
        float size = (text.Size > 0 ? text.Size : TextNode.DefaultFontSize) * textScale;
        FontId font = FontFallback.Resolve(textSystem, text.Family, text.Weight, text.Italic, text.Variations, text.OpticalSizing);
        return new InheritedFont(font, size, text.LineHeight * textScale, text.Features, text.LetterSpacing * size);
    }
}

/// <summary>What a node's text inherits, resolved: see <see cref="TextFonts.Resolve"/>.</summary>
internal readonly struct InheritedFont(FontId font, float size, float lineHeight, FontFeatures? features, float letterSpacing)
{
    public FontId Font { get; } = font;

    /// <summary>The size, in logical pixels.</summary>
    public float Size { get; } = size;

    /// <summary>The line height, in logical pixels, or NaN for the font's own.</summary>
    public float LineHeight { get; } = lineHeight;

    public FontFeatures? Features { get; } = features;

    /// <summary>The letter spacing, in logical pixels.</summary>
    public float LetterSpacing { get; } = letterSpacing;
}

/// <summary>
/// Paints a <see cref="TextLayout"/> in one colour with an optional selection (highlight, and the selected glyphs in
/// their own colour) and composition (a thin underline, thick under the input method's target clause).
/// </summary>
internal static class TextPainter
{
    private const float CompositionThin = 1;
    private const float CompositionThick = 2;

    /// <param name="context">The paint context.</param>
    /// <param name="layout">The layout.</param>
    /// <param name="origin">Where the layout's origin falls, relative to the painting node.</param>
    /// <param name="text">The text colour.</param>
    /// <param name="selectionBackground">The selection highlight.</param>
    /// <param name="selectionStart">The selection's start in whole-text indices, or -1 for none.</param>
    /// <param name="selectionEnd">Its end.</param>
    /// <param name="selectedText">The colour of selected glyphs.</param>
    /// <param name="compositionStart">The composition's start, or -1 for none.</param>
    /// <param name="compositionEnd">Its end.</param>
    /// <param name="targetStart">The input method's target clause, or -1.</param>
    /// <param name="targetLength">Its length.</param>
    /// <param name="firstParagraph">The first paragraph painted.</param>
    /// <param name="lastParagraph">One past the last paragraph painted.</param>
    /// <param name="clauses">The input method's clauses, relative to the composition; empty to derive them from the target.</param>
    /// <param name="originY">Added to the paragraph tops in double precision before <paramref name="origin"/>, for a layout taller than a float places exactly.</param>
    public static void Paint(PaintContext context, TextLayout layout, Point origin, Color text, Color selectionBackground,
        int selectionStart, int selectionEnd, Color selectedText, int compositionStart, int compositionEnd, int targetStart, int targetLength,
        int firstParagraph = 0, int lastParagraph = int.MaxValue, double originY = 0, ReadOnlySpan<Platform.CompositionClause> clauses = default)
    {
        Span<float> extents = stackalloc float[32];
        int end = Math.Min(lastParagraph, layout.ParagraphCount);
        for (int p = Math.Max(0, firstParagraph); p < end; p++)
        {
            ParagraphLayout paragraph = layout.Paragraph(p);
            int start = layout.ParagraphStart(p);
            ReadOnlySpan<char> paragraphText = context.PaintsIntoSink ? layout.Source.ParagraphText(p) : default; // Only a sink reads it.
            float top = origin.Y + (float)(layout.ParagraphTop(p) + originY);
            int separator = layout.Source.SeparatorLength(p);
            ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
            for (int l = 0; l < lines.Length; l++)
            {
                ref readonly LayoutLine line = ref lines[l];
                float left = origin.X + layout.LineLeft(paragraph, line);
                float lineTop = top + line.Top;
                float baseline = top + line.Baseline;
                bool lastLine = l == lines.Length - 1;

                // The selection's extents on this line.
                int extentCount = 0;
                bool sliver = false;
                if (selectionStart >= 0 && selectionEnd > selectionStart)
                {
                    int s = selectionStart - start;
                    int e = selectionEnd - start;
                    int lineEnd = lastLine ? paragraph.Length + separator : line.End;
                    if (e > line.Start && s < lineEnd)
                    {
                        extentCount = paragraph.GetRangeExtents(l, Math.Max(s, line.Start), Math.Min(e, line.End), extents);
                        sliver = lastLine && e > paragraph.Length && separator > 0;
                        for (int i = 0; i < extentCount; i++)
                            context.FillRect(new Rect(left + extents[2 * i], lineTop, extents[(2 * i) + 1] - extents[2 * i], line.Height), selectionBackground);
                        if (sliver)
                        {
                            float x = paragraph.IsRightToLeft ? left - 6 : left + line.FullWidth;
                            context.FillRect(new Rect(x, lineTop, 6, line.Height), selectionBackground);
                        }
                    }
                }

                DrawRuns(context, paragraph, paragraphText, line, left, baseline, text, colorGlyphs: true);
                for (int i = 0; i < extentCount; i++)
                {
                    // The selected glyphs again, in their colour; colour glyphs keep theirs and are already drawn,
                    // above the highlight, and drawing them twice would darken their anti-aliased edges.
                    var clip = new Rect(left + extents[2 * i], lineTop, extents[(2 * i) + 1] - extents[2 * i], line.Height);
                    if (!context.PushClip(clip, default))
                        continue;
                    DrawRuns(context, paragraph, paragraphText, line, left, baseline, selectedText, colorGlyphs: false);
                    context.PopClip();
                }

                if (compositionStart >= 0 && compositionEnd > compositionStart && !clauses.IsEmpty)
                {
                    // The input method's own clauses: thin under each, thick under the target, a gap between them.
                    foreach (Platform.CompositionClause clause in clauses)
                    {
                        int clauseStart = compositionStart + clause.Start;
                        PaintUnderline(context, paragraph, l, start, clauseStart, clauseStart + clause.Length, left, baseline, line, text,
                            clause.IsTarget ? CompositionThick : CompositionThin, extents);
                    }
                }
                else if (compositionStart >= 0 && compositionEnd > compositionStart)
                {
                    PaintUnderline(context, paragraph, l, start, compositionStart, compositionEnd, left, baseline, line, text, CompositionThin, extents);
                    if (targetStart >= 0 && targetLength > 0)
                        PaintUnderline(context, paragraph, l, start, targetStart, targetStart + targetLength, left, baseline, line, text, CompositionThick, extents);
                }
            }
        }
    }

    private static void DrawRuns(PaintContext context, ParagraphLayout paragraph, ReadOnlySpan<char> paragraphText, in LayoutLine line, float left, float baseline, Color color, bool colorGlyphs)
    {
        ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(line);
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (!run.IsTab)
            {
                ReadOnlySpan<ShapedGlyph> glyphs = paragraph.GlyphsOf(run);
                ReadOnlySpan<char> runText;
                int textStart;
                if (run.IsEllipsis)
                {
                    runText = "\u2026".AsSpan();
                    textStart = glyphs.IsEmpty ? 0 : glyphs[0].Cluster;
                }
                else
                {
                    int s = Math.Clamp(run.Start, 0, paragraphText.Length);
                    int e = Math.Clamp(run.End, s, paragraphText.Length);
                    runText = paragraphText.Slice(s, e - s);
                    textStart = s;
                }

                context.DrawGlyphs(glyphs, new Point(left + run.X, baseline), run.Size, color, colorGlyphs,
                    opacity: 1, runText, textStart, run.Width, run.IsRightToLeft);
            }
        }
    }

    private static void PaintUnderline(PaintContext context, ParagraphLayout paragraph, int l, int paragraphStart, int start, int end,
        float left, float baseline, in LayoutLine line, Color color, float thickness, Span<float> extents)
    {
        int s = Math.Max(start - paragraphStart, line.Start);
        int e = Math.Min(end - paragraphStart, line.End);
        if (e <= s)
            return;
        int n = paragraph.GetRangeExtents(l, s, e, extents);
        float y = baseline + Math.Max(1, line.Descent * 0.4f);
        for (int i = 0; i < n; i++)
        {
            // A gap of one pixel at each end, so that neighbouring clauses read as separate.
            float x0 = left + extents[2 * i] + 1;
            float x1 = left + extents[(2 * i) + 1] - 1;
            if (x1 > x0)
                context.FillRect(new Rect(x0, y, x1 - x0, thickness), color);
        }
    }
}
