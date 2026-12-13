namespace Fuju.Typography;

/// <summary>Where a <see cref="TextLayout"/> gets its paragraphs from.</summary>
internal abstract class TextSource
{
    /// <summary>The number of paragraphs; at least one (an empty text is one empty paragraph).</summary>
    public abstract int ParagraphCount { get; }

    /// <summary>The index of a paragraph's first character in the whole text.</summary>
    public abstract int ParagraphStart(int paragraph);

    /// <summary>A paragraph's text, without its separator.</summary>
    public abstract ReadOnlySpan<char> ParagraphText(int paragraph);

    /// <summary>The separator's length after a paragraph: 0 for the last, 2 for CR LF, else 1.</summary>
    public abstract int SeparatorLength(int paragraph);

    /// <summary>The paragraph holding a whole-text index; an index at a separator belongs to the paragraph it ends.</summary>
    public virtual int ParagraphOf(int index)
    {
        int lo = 0;
        int hi = ParagraphCount - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (ParagraphStart(mid) <= index)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    /// <summary>A paragraph's style spans, relative to the paragraph; empty for one style throughout.</summary>
    public virtual ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph) => default;

    /// <summary>The length of the whole text.</summary>
    public int TotalLength
    {
        get
        {
            int last = ParagraphCount - 1;
            return ParagraphStart(last) + ParagraphText(last).Length;
        }
    }

    /// <summary>Whether a character separates paragraphs: CR, LF, VT, FF, NEL, LS or PS.</summary>
    public static bool IsSeparator(char c) => c is '\n' or '\r' or '\u000B' or '\u000C' or '\u0085' or '\u2028' or '\u2029';
}

/// <summary>Everything a <see cref="TextLayout"/> is laid out with besides its text.</summary>
internal struct TextLayoutParams : IEquatable<TextLayoutParams>
{
    public TextDirection Direction;

    /// <summary>The node's direction.</summary>
    public bool RightToLeft;

    public FontId DefaultFont;

    public float DefaultSize;

    public int DefaultStyle;

    /// <summary>The feature settings of text no style span covers, or null.</summary>
    public FontFeatures? DefaultFeatures;

    /// <summary>The letter spacing of text no style span covers, in logical pixels.</summary>
    public float DefaultLetterSpacing;

    /// <summary>The language of the whole text (<see cref="ShapingRun.Language"/>), or null.</summary>
    public string? Language;

    public LineOptions Lines;

    public readonly bool ShapingEquals(in TextLayoutParams other) =>
        Direction == other.Direction && RightToLeft == other.RightToLeft && DefaultFont == other.DefaultFont && DefaultSize == other.DefaultSize &&
        DefaultStyle == other.DefaultStyle && TextLanguage.Same(Language, other.Language) && FontFeatures.Same(DefaultFeatures, other.DefaultFeatures) &&
        DefaultLetterSpacing.Equals(other.DefaultLetterSpacing);

    public readonly bool Equals(TextLayoutParams other) => ShapingEquals(other) && Lines.Equals(other.Lines);

    public override readonly bool Equals(object? obj) => obj is TextLayoutParams other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine((int)Direction, RightToLeft, DefaultFont, DefaultSize, Lines);
}

/// <summary>
/// A text of one or more paragraphs laid out: each paragraph a <see cref="ParagraphLayout"/>, stacked, with the line
/// limit applied across them, alignment, and the geometry queries in whole-text indices.
/// </summary>
/// <remarks>
/// <para>
/// Results are kept until the text, the styles or the parameters change: <see cref="Layout"/> shapes only the
/// paragraphs invalidated since the last call and breaks lines only where the width or the line options changed, so
/// laying out again at the width it was laid out at does nothing. A source that edits one paragraph invalidates only
/// that one (<see cref="InvalidateParagraph"/>, <see cref="ReplaceParagraphs"/>); the others keep their shaping and
/// lines, and only the paragraph tops below it move.
/// </para>
/// <para>Not thread-safe: the UI thread's.</para>
/// </remarks>
internal sealed partial class TextLayout
{
    private TextSource _source;
    private ParagraphLayout[] _paragraphs = new ParagraphLayout[1];
    private float[] _tops = new float[2];
    private int _count;
    private int _laidOut;
    private int _firstDirty;
    private bool _anyDirty = true;
    private ITextSystem? _textSystem;
    private TextLayoutParams _params;
    private bool _hasParams;
    private float _width;
    private int _lineCount;
    private bool _truncated;
    private LazyMode? _lazy;

    public TextLayout(TextSource source)
    {
        _source = source;
        _count = 0;
    }

    public TextSource Source => _source;

    /// <summary>The number of paragraphs laid out: fewer than the source's when a line limit cut the text short.</summary>
    public int ParagraphCount => _laidOut;

    /// <summary>The width of the widest line, without trailing white space.</summary>
    public float Width => _width;

    /// <summary>The height of every line laid out.</summary>
    public float Height => (float)TotalHeight;

    /// <summary>
    /// How far down the last <see cref="Layout"/> left the lines as they were: everything drawn above this y is
    /// unchanged; infinity when it changed nothing. A layer drawn over part of the text repaints only when this reaches it.
    /// </summary>
    public double ChangedTop { get; private set; } = double.PositiveInfinity;

    /// <summary>
    /// The height of every line laid out, in double precision: a lazily shaped document of a million lines is taller
    /// than a float can place to the pixel. Its paragraphs not yet shaped count at an estimate.
    /// </summary>
    public double TotalHeight => _lazy is null ? _tops[_laidOut] : _lazy.Height;

    public int LineCount => _lineCount;

    /// <summary>Whether a line limit or an ellipsis left text out.</summary>
    public bool IsTruncated => _truncated;

    /// <summary>The width lines are aligned in; set before painting or hit testing.</summary>
    public float AlignWidth { get; set; }

    public TextAlignment Alignment { get; set; }

    /// <summary>A paragraph's layout; with lazy shaping (<see cref="UseLazyShaping"/>) it is shaped now if it is not yet.</summary>
    public ParagraphLayout Paragraph(int index) => _lazy is null ? _paragraphs[index] : _lazy.Ensure(index);

    /// <summary>Where a paragraph's first line starts, in double precision; see <see cref="TotalHeight"/>.</summary>
    public double ParagraphTop(int index) => _lazy is null ? _tops[index] : _lazy.Top(index);

    /// <summary>Whether paragraphs are shaped only as they are needed (see <see cref="UseLazyShaping"/>).</summary>
    public bool IsLazy => _lazy is not null;

    /// <summary>
    /// With lazy shaping, the vertical range (in layout coordinates) that <see cref="Layout"/> shapes and breaks, beyond
    /// which paragraphs keep an estimated height until they are needed. Ignored otherwise.
    /// </summary>
    public void SetViewRange(double top, double bottom) => _lazy?.SetView(top, bottom);

    public int ParagraphStart(int index) => _source.ParagraphStart(index);

    /// <summary>Replaces the source and drops every paragraph's layout.</summary>
    public void SetSource(TextSource source)
    {
        _source = source;
        InvalidateAll();
    }

    /// <summary>The whole text changed.</summary>
    public void InvalidateAll()
    {
        if (_lazy is not null)
        {
            _lazy.InvalidateAll();
            return;
        }

        for (int i = 0; i < _count; i++)
            _paragraphs[i].Invalidate();
        _anyDirty = true;
        _firstDirty = 0;
    }

    /// <summary>One paragraph's text or styles changed.</summary>
    public void InvalidateParagraph(int index)
    {
        if (_lazy is not null)
        {
            _lazy.Replace(index, 1, 1);
            return;
        }

        if (index < _count)
            _paragraphs[index].Invalidate();
        MarkDirty(index);
    }

    /// <summary>
    /// Paragraphs <paramref name="index"/> to <paramref name="index"/> + <paramref name="removed"/> were replaced by
    /// <paramref name="inserted"/> new ones; the layouts of the others are kept.
    /// </summary>
    public void ReplaceParagraphs(int index, int removed, int inserted)
    {
        if (_lazy is not null)
        {
            _lazy.Replace(index, removed, inserted);
            return;
        }

        if (index + removed > _count)
        {
            // Not laid out that far yet: everything is laid out from scratch anyway.
            InvalidateAll();
            return;
        }

        int delta = inserted - removed;
        if (delta > 0)
        {
            EnsureCapacity(_count + delta);
            Array.Copy(_paragraphs, index + removed, _paragraphs, index + inserted, _count - index - removed);
            for (int i = index + removed; i < index + inserted; i++)
                _paragraphs[i] = new ParagraphLayout();
        }
        else if (delta < 0)
        {
            Array.Copy(_paragraphs, index + removed, _paragraphs, index + inserted, _count - index - removed);
            for (int i = _count + delta; i < _count; i++)
                _paragraphs[i] = null!;
        }

        _count += delta;
        for (int i = index; i < index + inserted; i++)
            (_paragraphs[i] ??= new ParagraphLayout()).Invalidate();
        MarkDirty(index);
    }

    /// <summary>
    /// An edit (<see cref="ParagraphEdit"/>) replaced paragraphs <paramref name="index"/> to <paramref name="index"/> +
    /// <paramref name="removed"/> with <paramref name="inserted"/> new ones, the first of which starts where the old
    /// first did and has the same text and styles before <paramref name="localStart"/>. That paragraph keeps its layout
    /// and lays out again only what the edit can have changed (<see cref="ParagraphLayout.Edit"/>); the others are
    /// laid out anew, and the paragraphs outside the edit keep theirs.
    /// </summary>
    public void EditParagraphs(int index, int removed, int inserted, int localStart)
    {
        if (_lazy is not null || removed < 1 || inserted < 1 || index >= _count)
        {
            ReplaceParagraphs(index, removed, inserted);
            return;
        }

        ReplaceParagraphs(index + 1, removed - 1, inserted - 1);
        _paragraphs[index].Edit(localStart);
        MarkDirty(index);
    }

    private void MarkDirty(int index)
    {
        if (!_anyDirty || index < _firstDirty)
            _firstDirty = index;
        _anyDirty = true;
    }

    /// <summary>Shapes and breaks what changed; returns whether anything was laid out again.</summary>
    public bool Layout(ITextSystem textSystem, in TextLayoutParams parameters)
    {
        ChangedTop = double.PositiveInfinity;
        if (!ReferenceEquals(textSystem, _textSystem) || !_hasParams || !parameters.ShapingEquals(_params))
        {
            _textSystem = textSystem;
            InvalidateAll();
        }
        else if (!parameters.Lines.Equals(_params.Lines))
        {
            if (_lazy is not null)
            {
                _lazy.InvalidateLines();
            }
            else
            {
                for (int i = 0; i < _count; i++)
                    _paragraphs[i].InvalidateLines();
                MarkDirty(0);
            }
        }

        _params = parameters;
        _hasParams = true;
        if (_lazy is not null)
        {
            bool changed = _lazy.Layout(textSystem, parameters);
            ChangedTop = changed ? 0 : double.PositiveInfinity;
            return changed;
        }

        if (!_anyDirty)
            return false;

        int count = _source.ParagraphCount;
        EnsureCount(count);
        LineOptions options = parameters.Lines;
        int maxLines = options.MaxLines;
        bool limited = maxLines > 0;

        // A line limit couples paragraphs; without one, paragraphs above the first change keep their place.
        int first = limited ? 0 : Math.Min(_firstDirty, Math.Min(_laidOut, count));
        int lines = 0;
        float width = 0;
        for (int p = 0; p < first; p++)
        {
            lines += _paragraphs[p].LineCount;
            width = Math.Max(width, _paragraphs[p].Width);
        }

        _truncated = false;
        int laidOut = count;
        int previous = _laidOut;
        bool moved = false;
        for (int p = first; p < count; p++)
        {
            if (moved)
                ChangedTop = Math.Min(ChangedTop, _tops[p]); // Moved, by a change above.
            double next = _tops[p + 1];
            ParagraphLayout paragraph = _paragraphs[p];
            ReadOnlySpan<char> text = _source.ParagraphText(p);
            paragraph.Shape(textSystem, text, _source.ParagraphStyles(p), parameters.Direction, parameters.RightToLeft,
                parameters.DefaultFont, parameters.DefaultSize, parameters.DefaultStyle, parameters.Lines.Breaker, parameters.Language,
                parameters.DefaultFeatures, parameters.DefaultLetterSpacing);
            LineOptions own = options;
            if (limited)
            {
                own.MaxLines = maxLines - lines;
                own.MoreFollows = p < count - 1;
            }

            paragraph.Break(textSystem, text, own);
            ChangedTop = Math.Min(ChangedTop, _tops[p] + paragraph.ChangedTop);
            _tops[p + 1] = _tops[p] + paragraph.Height;
            moved = _tops[p + 1] != next || p + 1 > previous;
            lines += paragraph.LineCount;
            width = Math.Max(width, paragraph.Width);
            if (paragraph.IsTruncated)
                _truncated = true;
            if (limited && lines >= maxLines && p < count - 1)
            {
                laidOut = p + 1;
                _truncated = true;
                break;
            }
        }

        if (laidOut < previous || moved)
            ChangedTop = Math.Min(ChangedTop, _tops[laidOut]); // Paragraphs left at the end.
        _laidOut = laidOut;
        _lineCount = lines;
        _width = width;
        _anyDirty = false;
        _firstDirty = count;
        return true;
    }

    private void EnsureCount(int count)
    {
        EnsureCapacity(count);
        for (int i = _count; i < count; i++)
            _paragraphs[i] = new ParagraphLayout();
        for (int i = count; i < _count; i++)
            _paragraphs[i] = null!;
        _count = count;
    }

    private void EnsureCapacity(int count)
    {
        if (_paragraphs.Length < count)
            Array.Resize(ref _paragraphs, Math.Max(count, _paragraphs.Length * 2));
        if (_tops.Length < count + 1)
            Array.Resize(ref _tops, Math.Max(count + 1, _tops.Length * 2));
    }

    // ---- Geometry, in whole-text indices and layout coordinates ----

    /// <summary>The x of a line's left end after alignment within <see cref="AlignWidth"/>.</summary>
    public float LineLeft(ParagraphLayout paragraph, in LayoutLine line)
    {
        // Alignment follows the node's direction, so that a mirrored interface keeps its text at the start edge
        // whatever the text's own direction; the trailing white space hangs on the paragraph's end side.
        float width = AlignWidth;
        float free = width - line.Width;
        float offset = Alignment switch
        {
            TextAlignment.Center => free / 2,
            TextAlignment.End => free,
            _ => 0, // Start, and Justify: a stretched line fills the width, and the others stand at the start.
        };
        float contentLeft = _params.RightToLeft ? width - offset - line.Width : offset;
        return paragraph.IsRightToLeft ? contentLeft - line.TrailingWidth : contentLeft;
    }

    /// <summary>The paragraph holding a whole-text index.</summary>
    public int ParagraphOf(int index) => Math.Max(0, Math.Min(_source.ParagraphOf(index), _laidOut - 1));

    /// <summary>The paragraph whose lines span a y position (clamped to the first and last).</summary>
    public int ParagraphAtY(double y)
    {
        if (_lazy is not null)
            return _lazy.AtY(y);
        int lo = 0;
        int hi = _laidOut - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_tops[mid] <= y)
                lo = mid;
            else
                hi = mid - 1;
        }

        return Math.Max(lo, 0);
    }

    /// <summary>The caret for a whole-text index: x, the line's top and height, in layout coordinates.</summary>
    /// <param name="index">The index.</param>
    /// <param name="upstream">At a wrapped line's end, whether the caret shows at the end of the earlier line.</param>
    /// <param name="originY">A y subtracted from the result, in double precision, for a layout taller than a float places exactly.</param>
    public Rect CaretRect(int index, bool upstream, double originY = 0)
    {
        if (_laidOut == 0)
            return default;
        int p = ParagraphOf(index);
        ParagraphLayout paragraph = Paragraph(p);
        int local = Math.Clamp(index - _source.ParagraphStart(p), 0, paragraph.Length);
        int l = paragraph.LineOf(local, upstream);
        ref readonly LayoutLine line = ref paragraph.LineAt(l);
        float x = LineLeft(paragraph, line) + paragraph.CaretX(l, Math.Min(local, Math.Max(line.Start, line.End)));
        if (upstream && local == line.End && l < paragraph.LineCount - 1)
            x = LineLeft(paragraph, line) + paragraph.CaretX(l, local);
        return new Rect(x, (float)(ParagraphTop(p) - originY) + line.Top, 0, line.Height);
    }

    /// <summary>The whole-text index nearest to a point, and whether it is at a wrapped line's end (upstream).</summary>
    /// <param name="point">The point, its y relative to <paramref name="originY"/>.</param>
    /// <param name="upstream">Whether the index is at a wrapped line's end.</param>
    /// <param name="originY">Where the point's y is measured from, in double precision.</param>
    public int HitTest(Point point, out bool upstream, double originY = 0)
    {
        upstream = false;
        if (_laidOut == 0)
            return 0;
        int p = ParagraphAtY(originY + point.Y);
        ParagraphLayout paragraph = Paragraph(p);
        float y = (float)(originY + point.Y - ParagraphTop(p));
        int l = 0;
        ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
        while (l < lines.Length - 1 && y >= lines[l].Top + lines[l].Height)
            l++;
        if (lines.IsEmpty)
            return _source.ParagraphStart(p);
        int local = paragraph.HitTest(l, point.X - LineLeft(paragraph, lines[l]));
        upstream = l < lines.Length - 1 && local == lines[l].End;
        return _source.ParagraphStart(p) + local;
    }

    /// <summary>
    /// The rectangles that cover a whole-text range, line by line, in layout coordinates. A range that runs past a
    /// line's end covers the line's end as well (to the right for left-to-right paragraphs), as selections show.
    /// </summary>
    /// <returns>The number of rectangles written; stops when <paramref name="rects"/> is full.</returns>
    public int GetRangeRects(int start, int end, Span<Rect> rects, float firstY = float.NegativeInfinity, float lastY = float.PositiveInfinity)
    {
        if (_laidOut == 0 || end <= start)
            return 0;
        Span<float> extents = stackalloc float[32];
        int count = 0;
        int p0 = ParagraphOf(start);
        int p1 = ParagraphOf(Math.Max(start, end - 1));
        for (int p = p0; p <= p1 && count < rects.Length; p++)
        {
            if (ParagraphTop(p + 1) < firstY)
                continue;
            if (ParagraphTop(p) > lastY)
                break;
            ParagraphLayout paragraph = Paragraph(p);
            int pStart = _source.ParagraphStart(p);
            int s = Math.Max(0, start - pStart);
            int e = Math.Min(paragraph.Length + _source.SeparatorLength(p), end - pStart);
            ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
            for (int l = 0; l < lines.Length && count < rects.Length; l++)
            {
                ref readonly LayoutLine line = ref lines[l];
                bool lastLine = l == lines.Length - 1;
                int lineEnd = lastLine ? paragraph.Length + _source.SeparatorLength(p) : line.End;
                if (e <= line.Start || s >= lineEnd)
                    continue;
                float left = LineLeft(paragraph, line);
                float top = (float)ParagraphTop(p) + line.Top;
                int n = paragraph.GetRangeExtents(l, s, Math.Min(e, line.End), extents);
                for (int i = 0; i < n && count < rects.Length; i++)
                    rects[count++] = new Rect(left + extents[2 * i], top, extents[(2 * i) + 1] - extents[2 * i], line.Height);

                // Past the paragraph's end (its separator is selected): a sliver at the end side.
                if (lastLine && e > paragraph.Length && count < rects.Length)
                {
                    const float Sliver = 6;
                    float x = paragraph.IsRightToLeft ? left - Sliver : left + line.FullWidth;
                    rects[count++] = new Rect(x, top, Sliver, line.Height);
                }
            }
        }

        return count;
    }
}
