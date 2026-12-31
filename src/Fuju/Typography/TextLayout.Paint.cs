using System.Numerics;
using Fuju.Graphics;
using Fuju.Platform;

namespace Fuju.Typography;

public sealed partial class TextLayout
{
    // ---- Painting, in the parts an editor puts together: highlight, text, selected text, composition ----

    private const float SelectionSliver = 6;
    private const float CompositionThin = 1;
    private const float CompositionThick = 2;

    /// <summary>
    /// Draws the glyphs of a range of the text in one colour: the whole text, or the part in view, or one colour of a
    /// text coloured by range (a code editor's tokens), which is painted range by range without laying out again. A
    /// glyph is drawn when the character its cluster starts with is in the range. Colour glyphs (emoji) keep their own
    /// colours.
    /// </summary>
    /// <param name="context">The paint context.</param>
    /// <param name="origin">Where the layout's origin falls, relative to the painting node.</param>
    /// <param name="color">The colour.</param>
    /// <param name="start">The range's start, in whole-text indices.</param>
    /// <param name="end">Its end; the text's end by default. With lazy shaping, give the range in view, as every
    /// paragraph the range reaches is shaped.</param>
    /// <param name="originY">A y subtracted from every paragraph's top, in double precision (a text area's scroll
    /// position), before <paramref name="origin"/> is added.</param>
    public void Paint(PaintContext context, Point origin, Color color, int start = 0, int end = int.MaxValue, double originY = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryParagraphRange(ref start, ref end, out int first, out int last))
            return;
        PaintText(context, origin, color, start, end, first, last + 1, originY);
    }

    /// <summary>
    /// Appends the outline of every glyph of the layout to a path, where <see cref="Paint"/> draws it: the text as a
    /// shape, to stroke, fill with a gradient, clip with or animate as one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each glyph's outline is the text system's (<see cref="ITextSystem.AppendGlyphOutline"/>) at its run's size, from the
    /// text system the layout was last laid out with, in logical pixels with <paramref name="origin"/> at the layout's
    /// origin; contours are closed and fill with the non-zero rule, as glyphs do. Glyphs without an outline (colour
    /// glyphs such as emoji) are left out. With lazy shaping, every paragraph is shaped.
    /// </para>
    /// <para>
    /// For an outline glyph by glyph (a glyph moved, turned or scaled by an animation), walk the layout's lines and runs
    /// (<see cref="Paragraph"/>, <see cref="ParagraphLayout.RunsOf"/>, <see cref="ParagraphLayout.GlyphsOf"/>) and append
    /// each glyph through <see cref="ITextSystem.AppendGlyphOutline"/> with a transform of its own.
    /// </para>
    /// </remarks>
    /// <param name="path">The path the outlines are appended to.</param>
    /// <param name="origin">Where the layout's origin falls in the path's coordinates.</param>
    /// <returns>Whether every glyph had an outline: <see langword="false"/> when some were left out.</returns>
    /// <exception cref="InvalidOperationException">The text has not been laid out.</exception>
    public bool AppendOutline(PathBuilder path, Point origin)
    {
        ArgumentNullException.ThrowIfNull(path);
        ITextSystem text = _textSystem ?? throw new InvalidOperationException("The text has not been laid out.");
        int start = 0, end = int.MaxValue;
        if (!TryParagraphRange(ref start, ref end, out int first, out int last))
            return true;
        bool all = true;
        LineWalk walk = new(this, origin, 0, first, last + 1, readText: false);
        while (walk.Next())
        {
            ParagraphLayout paragraph = walk.Paragraph;
            ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(walk.Line);
            for (int r = 0; r < runs.Length; r++)
            {
                ref readonly VisualRun run = ref runs[r];
                if (run.IsTab || run.IsObject)
                    continue;
                ReadOnlySpan<ShapedGlyph> glyphs = paragraph.GlyphsOf(run);
                float x = walk.Left + run.X;
                for (int g = 0; g < glyphs.Length; g++)
                {
                    ref readonly ShapedGlyph glyph = ref glyphs[g];
                    all &= text.AppendGlyphOutline(glyph.Font, glyph.Glyph, run.Size, path,
                        Matrix3x2.CreateTranslation(x + glyph.X, walk.Baseline + glyph.Y));
                }
            }
        }

        return all;
    }

    /// <summary>
    /// Appends the outline of the layout's first line to a path, laid along another path: text on a curve, a circle, a
    /// wave. Fill or stroke the result with a colour or a brush as any path.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each glyph stands on the path as SVG's <c>textPath</c> sets it: it is placed by the point of the path at the
    /// distance of its advance's middle from the start of the line (plus <paramref name="startOffset"/>), turned to the
    /// direction the path runs there, with its baseline on the path and its own vertical offset (a superscript's) kept
    /// perpendicular to it. A glyph is straight, not bent: a tight curve spreads the letters' far sides. A glyph whose
    /// middle falls off the path's ends is left out. Only the first line is laid along the path, from its start: a line
    /// break, a second line and the alignment are ignored.
    /// </para>
    /// <para>
    /// Glyph outlines come from <see cref="ITextSystem.AppendGlyphOutline"/>, as for <see cref="AppendOutline"/>, so
    /// the text system must be one that gives outlines; the path is measured as <see cref="PathMeasure"/> does, by its
    /// first contour.
    /// </para>
    /// </remarks>
    /// <param name="target">The path the outlines are appended to.</param>
    /// <param name="path">The measured path the text runs along.</param>
    /// <param name="startOffset">The distance along the path where the line starts; negative starts the text before it.</param>
    /// <returns>Whether every glyph that was placed had an outline: <see langword="false"/> when some were left out.</returns>
    /// <exception cref="InvalidOperationException">The text has not been laid out.</exception>
    public bool AppendOutlineAlongPath(PathBuilder target, PathMeasure path, float startOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(path);
        ITextSystem text = _textSystem ?? throw new InvalidOperationException("The text has not been laid out.");
        if (ParagraphCount == 0)
            return true;
        ParagraphLayout paragraph = Paragraph(0);
        if (paragraph.LineCount == 0)
            return true;
        bool all = true;
        ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(paragraph.LineAt(0));
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            if (run.IsTab || run.IsObject)
                continue;
            ReadOnlySpan<ShapedGlyph> glyphs = paragraph.GlyphsOf(run);
            for (int g = 0; g < glyphs.Length; g++)
            {
                ref readonly ShapedGlyph glyph = ref glyphs[g];
                float advance = (g + 1 < glyphs.Length ? glyphs[g + 1].X : run.Width) - glyph.X;
                if (!path.TryGetPosition(startOffset + run.X + glyph.X + (advance / 2), out Point at, out Vector2 along))
                    continue;
                // The glyph's own axes, turned to the path: x along it, y to its right (down, for a path running right).
                var turn = new Matrix3x2(along.X, along.Y, -along.Y, along.X,
                    at.X - (along.X * advance / 2) - (along.Y * glyph.Y),
                    at.Y - (along.Y * advance / 2) + (along.X * glyph.Y));
                all &= text.AppendGlyphOutline(glyph.Font, glyph.Glyph, run.Size, target, turn);
            }
        }

        return all;
    }

    /// <summary>
    /// Fills a selection's highlight: the rectangles of <see cref="GetRangeRects"/>, and a sliver past the end of each
    /// paragraph whose separator the range takes. Paint it before the text.
    /// </summary>
    /// <param name="context">The paint context.</param>
    /// <param name="origin">Where the layout's origin falls, relative to the painting node.</param>
    /// <param name="start">The selection's start, in whole-text indices.</param>
    /// <param name="end">Its end.</param>
    /// <param name="color">The highlight's colour.</param>
    /// <param name="originY">A y subtracted from every paragraph's top, as for <see cref="Paint"/>.</param>
    public void PaintSelectionBackground(PaintContext context, Point origin, int start, int end, Color color, double originY = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryParagraphRange(ref start, ref end, out int first, out int last))
            return;
        PaintHighlight(context, origin, color, start, end, first, last + 1, originY);
    }

    /// <summary>
    /// Draws the selected glyphs again in the selected text's colour, over the text painted by <see cref="Paint"/>:
    /// clipped to the selection, so that a ligature or a cluster the selection cuts changes colour where the highlight
    /// is. Colour glyphs keep their colours and are not drawn again.
    /// </summary>
    /// <param name="context">The paint context.</param>
    /// <param name="origin">Where the layout's origin falls, relative to the painting node.</param>
    /// <param name="start">The selection's start, in whole-text indices.</param>
    /// <param name="end">Its end.</param>
    /// <param name="color">The selected text's colour.</param>
    /// <param name="originY">A y subtracted from every paragraph's top, as for <see cref="Paint"/>.</param>
    public void PaintSelectedText(PaintContext context, Point origin, int start, int end, Color color, double originY = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryParagraphRange(ref start, ref end, out int first, out int last))
            return;
        PaintSelected(context, origin, color, start, end, first, last + 1, originY);
    }

    /// <summary>
    /// Underlines an input method's composition as the systems do: a thin line under each clause with a gap between
    /// clauses, and a thick one under the clause being converted (<see cref="CompositionClause.IsTarget"/>); a thin
    /// line under the whole composition when the input method gives no clauses.
    /// </summary>
    /// <param name="context">The paint context.</param>
    /// <param name="origin">Where the layout's origin falls, relative to the painting node.</param>
    /// <param name="start">Where the composition starts, in whole-text indices.</param>
    /// <param name="length">Its length.</param>
    /// <param name="clauses">Its clauses, relative to <paramref name="start"/> (as <see cref="Input.ITextInputTarget.OnCompositionUpdate(ReadOnlySpan{char}, int, int, ReadOnlySpan{CompositionClause})"/> gives them), or empty.</param>
    /// <param name="color">The underline's colour: the text's.</param>
    /// <param name="originY">A y subtracted from every paragraph's top, as for <see cref="Paint"/>.</param>
    public void PaintComposition(PaintContext context, Point origin, int start, int length, ReadOnlySpan<CompositionClause> clauses, Color color, double originY = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        int end = start + Math.Max(0, length);
        int from = start;
        if (!TryParagraphRange(ref from, ref end, out int first, out int last))
            return;
        PaintUnderlines(context, origin, color, start, end, -1, 0, clauses, first, last + 1, originY);
    }

    /// <summary>
    /// The composition's underlines over paragraphs <paramref name="first"/> to <paramref name="last"/> (exclusive):
    /// the clauses, or a thin line under the composition and a thick one under the target.
    /// </summary>
    internal void PaintUnderlines(PaintContext context, Point origin, Color color, int start, int end, int targetStart, int targetLength,
        ReadOnlySpan<CompositionClause> clauses, int first, int last, double originY)
    {
        if (end <= start)
            return;
        Span<float> extents = stackalloc float[32];
        LineWalk walk = new(this, origin, originY, first, last, readText: false);
        while (walk.Next())
        {
            if (!clauses.IsEmpty)
            {
                foreach (CompositionClause clause in clauses)
                {
                    int clauseStart = start + clause.Start;
                    Underline(context, walk, clauseStart, clauseStart + clause.Length, color, clause.IsTarget ? CompositionThick : CompositionThin, extents);
                }
            }
            else
            {
                Underline(context, walk, start, end, color, CompositionThin, extents);
                if (targetStart >= 0 && targetLength > 0)
                    Underline(context, walk, targetStart, targetStart + targetLength, color, CompositionThick, extents);
            }
        }
    }

    /// <summary>The highlight of a range over paragraphs <paramref name="first"/> to <paramref name="last"/> (exclusive).</summary>
    internal void PaintHighlight(PaintContext context, Point origin, Color color, int start, int end, int first, int last, double originY)
    {
        if (end <= start)
            return;
        Span<float> extents = stackalloc float[32];
        LineWalk walk = new(this, origin, originY, first, last, readText: false);
        while (walk.Next())
        {
            int s = start - walk.ParagraphStart;
            int e = end - walk.ParagraphStart;
            ref readonly LayoutLine line = ref walk.Line;
            if (e <= line.Start || s >= walk.LineEnd)
                continue;
            int n = walk.Paragraph.GetRangeExtents(walk.LineIndex, Math.Max(s, line.Start), Math.Min(e, line.End), extents);
            for (int i = 0; i < n; i++)
                context.FillRect(new Rect(walk.Left + extents[2 * i], walk.Top, extents[(2 * i) + 1] - extents[2 * i], line.Height), color);
            if (walk.IsLastLine && e > walk.Paragraph.Length && walk.Separator > 0)
            {
                float x = walk.Paragraph.IsRightToLeft ? walk.Left - SelectionSliver : walk.Left + line.FullWidth;
                context.FillRect(new Rect(x, walk.Top, SelectionSliver, line.Height), color);
            }
        }
    }

    /// <summary>The selected glyphs in their colour, clipped to the selection, over paragraphs <paramref name="first"/> to <paramref name="last"/>.</summary>
    internal void PaintSelected(PaintContext context, Point origin, Color color, int start, int end, int first, int last, double originY)
    {
        if (end <= start)
            return;
        Span<float> extents = stackalloc float[32];
        LineWalk walk = new(this, origin, originY, first, last, context.ReadsText);
        while (walk.Next())
        {
            int s = start - walk.ParagraphStart;
            int e = end - walk.ParagraphStart;
            ref readonly LayoutLine line = ref walk.Line;
            if (e <= line.Start || s >= walk.LineEnd)
                continue;
            int n = walk.Paragraph.GetRangeExtents(walk.LineIndex, Math.Max(s, line.Start), Math.Min(e, line.End), extents);
            for (int i = 0; i < n; i++)
            {
                // Colour glyphs keep theirs and are already drawn, above the highlight; drawing them twice would darken
                // their anti-aliased edges.
                var clip = new Rect(walk.Left + extents[2 * i], walk.Top, extents[(2 * i) + 1] - extents[2 * i], line.Height);
                if (!context.PushClip(clip, default))
                    continue;
                DrawRuns(context, walk, 0, int.MaxValue, color, colorGlyphs: false);
                context.PopClip();
            }
        }
    }

    /// <summary>The glyphs of a range in a colour over paragraphs <paramref name="first"/> to <paramref name="last"/> (exclusive).</summary>
    internal void PaintText(PaintContext context, Point origin, Color color, int start, int end, int first, int last, double originY)
    {
        LineWalk walk = new(this, origin, originY, first, last, context.ReadsText);
        while (walk.Next())
        {
            int s = start - walk.ParagraphStart;
            int e = end - walk.ParagraphStart;
            if (e <= walk.Line.Start || s >= walk.LineEnd)
                continue;
            DrawRuns(context, walk, s, e, color, colorGlyphs: true);
        }
    }

    private static void DrawRuns(PaintContext context, in LineWalk walk, int start, int end, Color color, bool colorGlyphs)
    {
        ParagraphLayout paragraph = walk.Paragraph;
        ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(walk.Line);
        ReadOnlySpan<char> paragraphText = walk.Text;
        for (int r = 0; r < runs.Length; r++)
        {
            ref readonly VisualRun run = ref runs[r];
            ReadOnlySpan<ShapedGlyph> glyphs = paragraph.GlyphsOf(run);
            if (run.IsTab || run.IsObject || (glyphs.IsEmpty && !run.IsEllipsis))
                continue; // Nothing to draw: a tab, an object the editor draws, a line break inside the paragraph.
            var at = new Point(walk.Left + run.X, walk.Baseline);
            if (run.IsEllipsis)
            {
                if (run.Start >= start && run.Start < end)
                    context.DrawGlyphs(new PaintGlyphRun(glyphs, "…", glyphs.IsEmpty ? 0 : glyphs[0].Cluster, at, run.Size, run.Width, color, opacity: 1, run.IsRightToLeft, colorGlyphs, run.Features));
                continue;
            }

            if (run.End <= start || run.Start >= end)
                continue;
            if (run.Start >= start && run.End <= end)
            {
                context.DrawGlyphs(new PaintGlyphRun(glyphs, Slice(paragraphText, run.Start, run.End), run.Start, at, run.Size, run.Width, color, opacity: 1, run.IsRightToLeft, colorGlyphs, run.Features));
                continue;
            }

            // Part of the run: the stretches of glyphs whose cluster is in the range.
            int g = 0;
            while (g < glyphs.Length)
            {
                if (glyphs[g].Cluster < start || glyphs[g].Cluster >= end)
                {
                    g++;
                    continue;
                }

                int from = g;
                while (g < glyphs.Length && glyphs[g].Cluster >= start && glyphs[g].Cluster < end)
                    g++;
                int s = Math.Max(run.Start, start);
                int e = Math.Min(run.End, end);
                context.DrawGlyphs(new PaintGlyphRun(glyphs[from..g], Slice(paragraphText, s, e), s, at, run.Size, float.NaN, color, opacity: 1, run.IsRightToLeft, colorGlyphs, run.Features));
            }
        }
    }

    private static ReadOnlySpan<char> Slice(ReadOnlySpan<char> text, int start, int end)
    {
        int s = Math.Clamp(start, 0, text.Length);
        int e = Math.Clamp(end, s, text.Length);
        return text[s..e];
    }

    private static void Underline(PaintContext context, in LineWalk walk, int start, int end, Color color, float thickness, Span<float> extents)
    {
        ref readonly LayoutLine line = ref walk.Line;
        int s = Math.Max(start - walk.ParagraphStart, line.Start);
        int e = Math.Min(end - walk.ParagraphStart, line.End);
        if (e <= s)
            return;
        int n = walk.Paragraph.GetRangeExtents(walk.LineIndex, s, e, extents);
        float y = walk.Baseline + Math.Max(1, line.Descent * 0.4f);
        for (int i = 0; i < n; i++)
        {
            // A gap of one pixel at each end, so that neighbouring clauses read as separate.
            float x0 = walk.Left + extents[2 * i] + 1;
            float x1 = walk.Left + extents[(2 * i) + 1] - 1;
            if (x1 > x0)
                context.FillRect(new Rect(x0, y, x1 - x0, thickness), color);
        }
    }

    /// <summary>Clamps a whole-text range and finds the paragraphs it reaches; false when it reaches none.</summary>
    private bool TryParagraphRange(ref int start, ref int end, out int first, out int last)
    {
        first = last = 0;
        if (_laidOut == 0)
            return false;
        int total = _source.TotalLength;
        start = Math.Clamp(start, 0, total);
        end = Math.Clamp(end, start, total);
        first = ParagraphOf(start);
        last = ParagraphOf(Math.Max(start, end - 1));
        return end > start || total == 0;
    }

    /// <summary>The lines of a range of paragraphs, each with where it is drawn.</summary>
    private ref struct LineWalk
    {
        private readonly TextLayout _layout;
        private readonly Point _origin;
        private readonly double _originY;
        private readonly int _last;
        private readonly bool _readText;
        private int _paragraph;
        private int _line;
        private float _paragraphTop;

        public LineWalk(TextLayout layout, Point origin, double originY, int first, int last, bool readText)
        {
            _layout = layout;
            _origin = origin;
            _originY = originY;
            _paragraph = Math.Max(0, first) - 1;
            _last = Math.Min(last, layout.ParagraphCount);
            _line = int.MaxValue - 1;
            _readText = readText;
            Paragraph = null!;
        }

        public ParagraphLayout Paragraph { get; private set; }

        public int ParagraphStart { get; private set; }

        public int Separator { get; private set; }

        /// <summary>The paragraph's text, read only where a paint sink takes the text glyphs stand for.</summary>
        public ReadOnlySpan<char> Text { get; private set; }

        public int LineIndex => _line;

        public readonly ref readonly LayoutLine Line => ref Paragraph.LineAt(_line);

        public bool IsLastLine => _line == Paragraph.LineCount - 1;

        /// <summary>Where the line ends for a range: its end, or past the separator on the paragraph's last line.</summary>
        public int LineEnd => IsLastLine ? Paragraph.Length + Separator : Line.End;

        public float Left { get; private set; }

        public float Top { get; private set; }

        public float Baseline { get; private set; }

        public bool Next()
        {
            while (true)
            {
                if (Paragraph is not null && _line + 1 < Paragraph.LineCount)
                {
                    _line++;
                    ref readonly LayoutLine line = ref Paragraph.LineAt(_line);
                    Left = _origin.X + _layout.LineLeft(Paragraph, line);
                    Top = _paragraphTop + line.Top;
                    Baseline = _paragraphTop + line.Baseline;
                    return true;
                }

                if (++_paragraph >= _last)
                    return false;
                Paragraph = _layout.Paragraph(_paragraph);
                ParagraphStart = _layout.ParagraphStart(_paragraph);
                Separator = _layout._source.SeparatorLength(_paragraph);
                Text = _readText ? _layout._source.ParagraphText(_paragraph) : default; // Only a sink reads it.
                _paragraphTop = _origin.Y + (float)(_layout.ParagraphTop(_paragraph) - _originY);
                _line = -1;
            }
        }
    }
}
