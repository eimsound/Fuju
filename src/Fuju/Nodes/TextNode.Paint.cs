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
    internal void PaintGlyphs(PaintContext context, Point offset, bool linkStyles, int only = -1, Color? color = null, float firstY = float.NegativeInfinity, float lastY = float.PositiveInfinity, bool noUnderline = false)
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
        bool strokePasses = context.StrokesGlyphsAcrossRuns && HasStroke();
        for (int p = first; p < layout.ParagraphCount; p++)
        {
            float top = (float)layout.ParagraphTop(p);
            if (originY + top > lastY)
                break;
            ParagraphLayout paragraph = layout.Paragraph(p);
            int paragraphStart = layout.ParagraphStart(p);
            ReadOnlySpan<char> paragraphText = context.ReadsText ? layout.Source.ParagraphText(p) : default; // Only a target that draws text reads it.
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

                // A line with strokes is drawn in three passes: the strokes under the fill, the fills, the strokes over
                // it, each run of strokes alike as one path. So the halo of a run (text of another font, a span) never
                // covers its neighbour's glyphs, and where two runs' strokes meet they are one shape, blended once.
                int passes = strokePasses ? 3 : 1;
                for (int pass = 0; pass < passes; pass++)
                {
                    TextStroke pending = default;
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
                        TextStroke runStroke = (span?.TextStroke ?? _stroke) is { IsVisible: true } own ? own.ResolvedIn(theme) : default;
                        bool revealed = _effects is { } touching && !run.IsEllipsis && touching.Touches(paragraphStart + run.Start, paragraphStart + run.End);
                        if (strokePasses && !revealed)
                        {
                            if (pass != 1)
                            {
                                if (!runStroke.IsVisible || runStroke.Color.A <= 0 || runStroke.OverFill != (pass == 2))
                                    continue;
                                if (pending.IsVisible && pending != runStroke)
                                    context.StrokeGlyphOutlines(pending, 1);
                                context.AddGlyphOutlines(paragraph.GlyphsOf(run), new Point(x, baseline), run.Size);
                                pending = runStroke;
                                continue;
                            }

                            runStroke = default; // Drawn by the passes before and after this one.
                        }
                        else if (strokePasses && pass != 1)
                        {
                            continue; // A revealed run draws its strokes cluster by cluster, with its fill.
                        }

                        if (revealed)
                        {
                            // A run a revealed range touches is drawn cluster by cluster, each in its effect's state.
                            var decorated = new DecorationSpan(decorations, decorationStart, decorationEnd, runStroke);
                            _effects!.PaintRun(context, paragraph, paragraphText, run, paragraphStart, new Point(x, baseline), runColor, color is not null, style, decorated);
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

                        context.DrawGlyphs(new PaintGlyphRun(glyphs, runText, textStart, new Point(x, baseline), run.Size, run.Width, runColor, opacity: 1,
                            run.IsRightToLeft, drawsColorGlyphs: true, run.Features), in runStroke);
                        if (decorations != TextDecorations.None)
                        {
                            float start = MathF.Max(x, decorationStart), end = MathF.Min(x + run.Width, decorationEnd);
                            if (end > start)
                                PaintDecorations(context, style, decorations, start, baseline, end - start, runColor);
                        }
                    }

                    if (pending.IsVisible)
                        context.StrokeGlyphOutlines(pending, 1);
                }
            }
        }
    }

    /// <summary>Whether the node or one of its spans has a stroke that shows.</summary>
    private bool HasStroke()
    {
        if (_stroke.IsVisible)
            return true;
        for (int i = 0; i < _spanCount; i++)
        {
            if (_spanList![i].TextStroke is { IsVisible: true })
                return true;
        }

        return false;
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
