using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

// Painting: the glyphs and decorations of every run, for the node itself, its glyph layer, its links and the selection.
public sealed partial class TextNode
{
    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (_behavior?.GlyphLayer is not null)
            return;
        PaintBackgrounds(context, default);
        PaintGlyphs(context, default, linkStyles: false);
    }

    private TextStroke _stroke;

    /// <summary>
    /// The line drawn along the outline of the text's glyphs, over or under their fill (see
    /// <see cref="Typography.TextStroke"/>); a span's own (<see cref="TextSpan.Stroke"/>) takes its place in the span.
    /// The default draws none. Changing it only repaints.
    /// </summary>
    public TextStroke TextStroke
    {
        get => _stroke;
        set
        {
            if (_stroke == value)
                return;
            _stroke = value;
            InvalidateTextPaint();
        }
    }

    /// <summary>The node's own text colour resolved, when it sets one and keeps it out of style data; else <see langword="null"/>.</summary>
    internal Color? OwnColorOrNull(Theme theme) => _hasColor && StyleDataOrNull is null ? _color.Resolve(theme) : null;

    /// <summary>The colour of the node's own text.</summary>
    internal Color BaseColor()
    {
        PaintEnvironment environment = Host!.PaintEnvironment;
        return _hasColor && StyleDataOrNull is null ? _color.Resolve(environment.Theme)
            : environment.HasForeground ? environment.Foreground
            : environment.Theme.Get(ThemeColors.Foreground);
    }

    /// <summary>
    /// Draws the text's glyphs and decorations at <paramref name="offset"/> from the node's top-left corner: every run
    /// except links' (which their nodes draw), or, with <paramref name="only"/>, only the runs of that style index.
    /// </summary>
    /// <remarks>
    /// The runs are stroked unless <paramref name="stroke"/> is false: for a pass that draws text again in another colour
    /// over itself, whose stroke was drawn with it.
    /// </remarks>
    internal void PaintGlyphs(PaintContext context, Point offset, bool linkStyles, int only = -1, Color? color = null, float firstY = float.NegativeInfinity, float lastY = float.PositiveInfinity, bool noUnderline = false, bool stroke = true)
    {
        TextLayout? layout = _layout;
        if (layout is null || layout.ParagraphCount == 0)
            return;
        Edges padding = ResolvedPadding;
        Theme theme = Host!.PaintEnvironment.Theme;
        Color baseColor = color ?? BaseColor();
        float originX = offset.X + padding.Left;
        float originY = offset.Y + padding.Top;
        int first = float.IsFinite(firstY) ? layout.ParagraphAtY(firstY - originY) : 0;
        for (int p = first; p < layout.ParagraphCount; p++)
        {
            float top = (float)layout.ParagraphTop(p);
            if (originY + top > lastY)
                break;
            ParagraphLayout paragraph = layout.Paragraph(p);
            int paragraphStart = layout.ParagraphStart(p);
            ReadOnlySpan<char> paragraphText = context.PaintsIntoSink ? layout.Source.ParagraphText(p) : default; // Only a sink reads it.
            ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
            for (int l = 0; l < lines.Length; l++)
            {
                ref readonly LayoutLine line = ref lines[l];
                float left = originX + layout.LineLeft(paragraph, line);
                float baseline = originY + top + line.Baseline;
                // Decorations stop where the white space hanging at the line's end begins (at its right end in a
                // left-to-right paragraph, its left end in a right-to-left one): a link wrapped after its space is
                // not underlined under it.
                float decorationStart = left + (paragraph.IsRightToLeft ? line.TrailingWidth : 0);
                float decorationEnd = decorationStart + line.Width;
                ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(line);
                for (int r = 0; r < runs.Length; r++)
                {
                    ref readonly VisualRun run = ref runs[r];
                    if (run.IsTab || run.IsObject)
                        continue;
                    ref readonly ResolvedRunStyle style = ref _styles[run.Style];
                    if (only >= 0 ? run.Style != only : (style.IsLink && !linkStyles))
                        continue;
                    TextSpan? span = run.Style > 0 && _spans is { } spans ? spans[run.Style - 1] : null;
                    Color runColor = color ?? (span is { HasColor: true } && only < 0 ? span.ColorValue.Resolve(theme) : baseColor);
                    float x = left + run.X;
                    TextDecorations decorations = span is null || run.IsEllipsis ? TextDecorations.None
                        : noUnderline ? span.Decorations & ~TextDecorations.Underline : span.Decorations;
                    TextStroke runStroke = stroke && (span?.TextStroke ?? _stroke) is { IsVisible: true } own ? own.ResolvedIn(theme) : default;
                    if (_effects is { } effects && !run.IsEllipsis && effects.Touches(paragraphStart + run.Start, paragraphStart + run.End))
                    {
                        // A run a revealed range touches is drawn cluster by cluster, each in its effect's state.
                        var decorated = new DecorationSpan(decorations, decorationStart, decorationEnd, runStroke);
                        effects.PaintRun(context, paragraph, paragraphText, run, paragraphStart, new Point(x, baseline), runColor, color is not null, style, decorated);
                        continue;
                    }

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

                    context.DrawGlyphs(glyphs, new Point(x, baseline), run.Size, runColor, colorGlyphs: true, opacity: 1,
                        runText, textStart, run.Width, run.IsRightToLeft, run.Features, runStroke);
                    if (decorations != TextDecorations.None)
                    {
                        float start = MathF.Max(x, decorationStart), end = MathF.Min(x + run.Width, decorationEnd);
                        if (end > start)
                            PaintDecorations(context, style, decorations, start, baseline, end - start, runColor);
                    }
                }
            }
        }
    }

    internal static void PaintDecorations(PaintContext context, in ResolvedRunStyle style, TextDecorations decorations, float x, float baseline, float width, Color color)
    {
        if ((decorations & TextDecorations.Underline) != 0)
        {
            float thickness = Math.Max(style.UnderlineThickness, 1);
            context.DrawUnderline(x, baseline + style.UnderlineOffset - (thickness / 2), width, thickness, color);
        }

        if ((decorations & TextDecorations.Strikethrough) != 0)
        {
            float thickness = Math.Max(style.StrikethroughThickness, 1);
            context.DrawUnderline(x, baseline - style.StrikethroughOffset - (thickness / 2), width, thickness, color);
        }
    }
}
