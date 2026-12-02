using Fuju.Graphics;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju;

// Span backgrounds (TextSpan.Background): boxes drawn under the glyphs, by the node or its glyph layer.
public sealed partial class TextNode
{
    // Whether a span of the node has a background: 0 not known since the spans changed, 1 none, 2 some.
    private byte _backgrounds;

    /// <summary>A span of this node set its first background.</summary>
    internal void OnSpanBackgroundAdded() => _backgrounds = 2;

    /// <summary>A span's background colour or corners changed: only what draws the glyphs repaints, not the links or the selection.</summary>
    internal void OnSpanBackgroundChanged()
    {
        if (_behavior?.GlyphLayer is { } layer)
            layer.InvalidateOwnPaint();
        else
            InvalidatePaint();
    }

    /// <summary>Draws the spans' backgrounds at <paramref name="offset"/> from the node's top-left corner, under the glyphs.</summary>
    internal void PaintBackgrounds(PaintContext context, Point offset)
    {
        if (_backgrounds == 0)
        {
            _backgrounds = 1;
            for (int i = 0; i < _spanCount; i++)
            {
                if (_spanList![i].HasBackground)
                {
                    _backgrounds = 2;
                    break;
                }
            }
        }

        if (_backgrounds == 2 && _layout is { ParagraphCount: > 0 })
            SpanBackgrounds.Instance?.Paint(this, context, offset);
    }

    /// <summary>Where span <paramref name="index"/> starts in the text.</summary>
    internal int SpanStart(int index) => _spanStarts[index];

    /// <summary>The node's revealed ranges, if any.</summary>
    internal TextEffectRanges? Effects => _effects;
}

/// <summary>
/// Draws spans' backgrounds. Created by the first <see cref="TextSpan.Background(Color)"/>, so that an application
/// whose text sets none carries none of this code.
/// </summary>
internal abstract class SpanBackgrounds
{
    public static SpanBackgrounds? Instance { get; private set; }

    public static void Ensure() => Instance ??= new Painter();

    /// <summary>Draws a node's span backgrounds; see <see cref="TextSpan.Background(Color)"/> for what is drawn where.</summary>
    public abstract void Paint(TextNode node, PaintContext context, Point offset);

    private sealed class Painter : SpanBackgrounds
    {
        public override void Paint(TextNode node, PaintContext context, Point offset)
        {
            TextLayout layout = node.Layout!;
            Edges padding = node.ResolvedPadding;
            Theme theme = node.Host!.PaintEnvironment.Theme;
            ReadOnlySpan<ResolvedRunStyle> styles = node.RunStyles;
            float originX = offset.X + padding.Left;
            float originY = offset.Y + padding.Top;
            Span<float> extents = stackalloc float[32];
            for (int p = 0; p < layout.ParagraphCount; p++)
            {
                ParagraphLayout paragraph = layout.Paragraph(p);
                int paragraphStart = layout.ParagraphStart(p);
                float paragraphTop = originY + (float)layout.ParagraphTop(p);
                ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
                for (int l = 0; l < lines.Length; l++)
                {
                    ref readonly LayoutLine line = ref lines[l];
                    ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(line);
                    float left = originX + layout.LineLeft(paragraph, line);

                    // As decorations: not under the white space hanging at the line's end.
                    float contentStart = left + (paragraph.IsRightToLeft ? line.TrailingWidth : 0);
                    float contentEnd = contentStart + line.Width;
                    float lineTop = paragraphTop + line.Top;
                    float lineBottom = lineTop + line.Height;
                    float baseline = paragraphTop + line.Baseline;
                    for (int r = 0; r < runs.Length; r++)
                    {
                        ref readonly VisualRun run = ref runs[r];
                        if (run.IsEllipsis || run.Style == 0 || node.SpanOfStyle(run.Style) is not { HasBackground: true } span || SeenBefore(runs, r))
                            continue;

                        // The span's whole extent on this line, its pieces merged where they touch.
                        int spanStart = node.SpanStart(span.Index) - paragraphStart;
                        int from = Math.Max(spanStart, line.Start);
                        int to = Math.Min(spanStart + span.Length, line.End);
                        int n = paragraph.GetRangeExtents(l, from, to, extents);
                        if (n == 0)
                            continue;
                        ref readonly ResolvedRunStyle style = ref styles[run.Style];
                        Color color = span.BackgroundValue.Resolve(theme);
                        if (node.Effects is { } effects && effects.Touches(paragraphStart + from, paragraphStart + from + 1))
                            color = color.WithAlpha(color.A * effects.OpacityAt(paragraphStart + from, style.Size, color, run.IsRightToLeft));
                        if (color.A <= 0)
                            continue;
                        float top = MathF.Max(lineTop, baseline - style.Ascent);
                        float bottom = MathF.Min(lineBottom, baseline + style.Descent);
                        if (!(bottom > top))
                            continue;
                        var radii = new CornerRadii(span.BackgroundCornerRadius);
                        for (int i = 0; i < n; i++)
                        {
                            float x0 = MathF.Max(left + extents[2 * i], contentStart);
                            float x1 = MathF.Min(left + extents[(2 * i) + 1], contentEnd);
                            if (x1 > x0)
                                context.FillQuad(new Rect(x0, top, x1 - x0, bottom - top), color, default, default, radii);
                        }
                    }
                }
            }
        }

        /// <summary>Whether an earlier run of the line has the same style, whose span's boxes are drawn already.</summary>
        private static bool SeenBefore(ReadOnlySpan<VisualRun> runs, int r)
        {
            int style = runs[r].Style;
            for (int k = 0; k < r; k++)
            {
                if (runs[k].Style == style)
                    return true;
            }

            return false;
        }
    }
}
