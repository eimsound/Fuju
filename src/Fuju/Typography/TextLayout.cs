namespace Fuju.Typography;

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

    /// <summary>Whether adjacent full-width punctuation marks give up the blank between them.</summary>
    public TextSpacingTrim SpacingTrim;

    /// <summary>The language of the whole text (<see cref="ShapingRun.Language"/>), or null.</summary>
    public string? Language;

    public LineOptions Lines;

    public readonly bool ShapingEquals(in TextLayoutParams other) =>
        Direction == other.Direction && RightToLeft == other.RightToLeft && DefaultFont == other.DefaultFont && DefaultSize == other.DefaultSize &&
        DefaultStyle == other.DefaultStyle && TextLanguage.Same(Language, other.Language) && FontFeatures.Same(DefaultFeatures, other.DefaultFeatures) &&
        DefaultLetterSpacing.Equals(other.DefaultLetterSpacing) && SpacingTrim == other.SpacingTrim;

    public readonly bool Equals(TextLayoutParams other) => ShapingEquals(other) && Lines.Equals(other.Lines);

    public override readonly bool Equals(object? obj) => obj is TextLayoutParams other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine((int)Direction, RightToLeft, DefaultFont, DefaultSize, Lines);
}

/// <summary>
/// A text of one or more paragraphs laid out, as the core's text nodes and text boxes lay theirs out: each paragraph a
/// <see cref="ParagraphLayout"/> (bidirectional text, shaping with font fallback, line breaking by UAX #14, tabs,
/// grapheme clusters as caret stops), stacked, with the line limit applied across them, alignment, the geometry queries
/// an editor needs in whole-text indices (carets, hit tests, range rectangles), caret movement in visual order, and
/// painting.
/// </summary>
/// <remarks>
/// <para>
/// The text is a <see cref="TextSource"/>, which the layout reads paragraph by paragraph with each paragraph's styles
/// (<see cref="TextSource.ParagraphStyles"/>). Results are kept until the text, the styles or the options change:
/// <see cref="Layout(ITextSystem, in TextLayoutOptions)"/> shapes only the paragraphs invalidated since the last call
/// and breaks lines only where the width or the line options changed, so laying out again at the width it was laid
/// out at does nothing. The owner of the source says what changed: one paragraph (<see cref="InvalidateParagraph"/>),
/// a range of paragraphs replaced (<see cref="ReplaceParagraphs"/>), an edit within one (<see cref="EditParagraphs"/>),
/// or everything (<see cref="InvalidateAll"/>); the others keep their shaping and lines, and only the paragraph tops
/// below them move.
/// </para>
/// <para>
/// Positions are in layout coordinates: x from the left of the width lines are aligned in (<see cref="AlignWidth"/>),
/// y from the first paragraph's top (or from <see cref="TextLayoutOptions.TopEdge"/>). Vertical positions are doubles where a text can be taller than a float places to
/// the pixel (<see cref="TotalHeight"/>, <see cref="ParagraphTop"/>); the queries that return rectangles take an origin
/// in double precision their y is measured from, such as a text area's scroll position.
/// </para>
/// <para>
/// A large document is laid out lazily (<see cref="UseLazyShaping"/>): only the paragraphs in view and those asked for
/// are shaped. Neither laying out again nor a query allocates once the layout's buffers have grown. Not thread-safe: the
/// UI thread's.
/// </para>
/// </remarks>
public sealed partial class TextLayout
{
    private TextSource _source;
    private ParagraphLayout[] _paragraphs = new ParagraphLayout[1];
    private float[] _tops = new float[2];
    private float _trimBelow; // How much of the last line is below the text's box (LineOptions.BottomEdge).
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
    private LineJustifier? _justifier;

    /// <summary>Creates a layout of a text; nothing is laid out until <see cref="Layout(ITextSystem, in TextLayoutOptions)"/>.</summary>
    /// <param name="source">The text.</param>
    public TextLayout(TextSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        _count = 0;
    }

    /// <summary>The text laid out.</summary>
    public TextSource Source => _source;

    /// <summary>The number of paragraphs laid out: fewer than the source's when a line limit cut the text short.</summary>
    public int ParagraphCount => _laidOut;

    /// <summary>The width of the widest line, without trailing white space.</summary>
    public float Width => _width;

    /// <summary>
    /// The height of every line laid out (see <see cref="TotalHeight"/> for a tall text), less what
    /// <see cref="TextLayoutOptions.TopEdge"/> and <see cref="TextLayoutOptions.BottomEdge"/> leave out.
    /// </summary>
    public float Height => (float)TotalHeight;

    /// <summary>
    /// How far down the last <see cref="Layout(ITextSystem, in TextLayoutOptions)"/> left the lines as they were:
    /// everything drawn above this y is unchanged; infinity when it changed nothing. A layer drawn over part of the text
    /// repaints only when this reaches it.
    /// </summary>
    public double ChangedTop { get; private set; } = double.PositiveInfinity;

    /// <summary>
    /// The height of every line laid out, in double precision: a lazily shaped document of a million lines is taller
    /// than a float can place to the pixel. Its paragraphs not yet shaped count at an estimate.
    /// </summary>
    public double TotalHeight => _lazy is null ? Math.Max(0, _tops[_laidOut] - _trimBelow) : _lazy.Height;

    /// <summary>The number of lines laid out; with lazy shaping, those of the paragraphs shaped.</summary>
    public int LineCount => _lineCount;

    /// <summary>Whether a line limit or an ellipsis left text out.</summary>
    public bool IsTruncated => _truncated;

    /// <summary>
    /// The width lines are aligned in: the width of the box the text is shown in, usually <see cref="Width"/> or the
    /// width lines wrap at. Set before painting or hit testing; zero by default.
    /// </summary>
    public float AlignWidth { get; set; }

    /// <summary>
    /// How lines are placed across <see cref="AlignWidth"/>, from the side <see cref="TextLayoutOptions.IsRightToLeft"/>
    /// says. <see cref="TextAlignment.Justify"/> stretches wrapped lines only after <see cref="UseJustification"/>.
    /// </summary>
    public TextAlignment Alignment { get; set; }

    /// <summary>
    /// A paragraph's layout; with lazy shaping (<see cref="UseLazyShaping"/>) it is shaped now if it is not yet. A lazy
    /// layout's paragraph is read until the next <see cref="Layout(ITextSystem, in TextLayoutOptions)"/>, which may
    /// release it (<see cref="ShapedParagraphsKept"/>) and lay out another paragraph in the same object.
    /// </summary>
    /// <param name="index">The paragraph, from 0 to <see cref="ParagraphCount"/> - 1.</param>
    public ParagraphLayout Paragraph(int index) => _lazy is null ? _paragraphs[index] : _lazy.Ensure(index);

    /// <summary>Where a paragraph's first line starts, in double precision; see <see cref="TotalHeight"/>.</summary>
    /// <param name="index">The paragraph, from 0 to <see cref="ParagraphCount"/> (the bottom of the last).</param>
    public double ParagraphTop(int index) => _lazy is null ? _tops[index] : _lazy.Top(index);

    /// <summary>Whether paragraphs are shaped only as they are needed (see <see cref="UseLazyShaping"/>).</summary>
    public bool IsLazy => _lazy is not null;

    /// <summary>
    /// With lazy shaping, the vertical range (in layout coordinates) that <see cref="Layout(ITextSystem, in TextLayoutOptions)"/>
    /// shapes and breaks, beyond which paragraphs keep an estimated height until they are needed. Ignored otherwise.
    /// </summary>
    /// <param name="top">The top of the view.</param>
    /// <param name="bottom">Its bottom.</param>
    public void SetViewRange(double top, double bottom) => _lazy?.SetView(top, bottom);

    /// <summary>A paragraph's first character, in whole-text indices (the source's).</summary>
    /// <param name="index">The paragraph.</param>
    public int ParagraphStart(int index) => _source.ParagraphStart(index);

    /// <summary>Replaces the source and drops every paragraph's layout.</summary>
    /// <param name="source">The new text.</param>
    public void SetSource(TextSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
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
    /// <param name="index">The paragraph.</param>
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
    /// <param name="index">The first paragraph replaced.</param>
    /// <param name="removed">The number of paragraphs there were.</param>
    /// <param name="inserted">The number there are now.</param>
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
    /// An edit replaced paragraphs <paramref name="index"/> to <paramref name="index"/> + <paramref name="removed"/>
    /// with <paramref name="inserted"/> new ones, the first of which starts where the old first did and has the same
    /// text and styles before <paramref name="localStart"/>: typing, or a deletion, in one paragraph. That paragraph
    /// keeps its layout and lays out again only what the edit can have changed (see <see cref="ParagraphLayout"/>); the
    /// others are laid out anew, and the paragraphs outside the edit keep theirs.
    /// </summary>
    /// <param name="index">The paragraph the edit starts in.</param>
    /// <param name="removed">The number of paragraphs the edit touched, at least one.</param>
    /// <param name="inserted">The number there are now in their place, at least one.</param>
    /// <param name="localStart">Where the edit starts, relative to the first paragraph.</param>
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

    /// <summary>
    /// Lays out what changed since the last call: shapes the paragraphs whose text, styles or shaping options changed,
    /// and breaks lines where the width or the line options changed.
    /// </summary>
    /// <param name="textSystem">The text system of the window the text is shown in (<see cref="LayoutPass.TextSystem"/>,
    /// <see cref="WindowHost.TextSystem"/>).</param>
    /// <param name="options">The font of text no span covers, the direction and the line options.</param>
    /// <returns>Whether anything was laid out again.</returns>
    public bool Layout(ITextSystem textSystem, in TextLayoutOptions options)
    {
        ArgumentNullException.ThrowIfNull(textSystem);
        TextLayoutParams parameters = options.ToParams(Alignment == TextAlignment.Justify ? _justifier : null);
        return Layout(textSystem, parameters);
    }

    /// <summary>
    /// Makes <see cref="TextAlignment.Justify"/> stretch wrapped lines to the width. Only code that justifies calls it,
    /// so that other programs carry none of justification's code.
    /// </summary>
    public void UseJustification() => _justifier = ParagraphLayout.Justifier;

    /// <summary>Shapes and breaks what changed; returns whether anything was laid out again.</summary>
    internal bool Layout(ITextSystem textSystem, in TextLayoutParams parameters)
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
            width = Math.Max(width, ExtentOf(_paragraphs[p]));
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
            LineOptions own = LineOptionsOf(p, paragraph, parameters, out TextDirection direction);
            ReadOnlySpan<char> text = _source.ParagraphText(p);
            paragraph.Shape(textSystem, text, _source.ParagraphStyles(p), direction, parameters.RightToLeft,
                parameters.DefaultFont, parameters.DefaultSize, parameters.DefaultStyle, parameters.Lines.Breaker, parameters.Language,
                parameters.DefaultFeatures, parameters.DefaultLetterSpacing, parameters.SpacingTrim);
            if (limited)
            {
                own.MaxLines = maxLines - lines;
                own.MoreFollows = p < count - 1;
            }

            paragraph.Break(textSystem, text, own);
            if (p == 0)
            {
                // The box starts at an edge of the first line, not always its top: every paragraph moves with it.
                float edge = Trim(textSystem, paragraph, 0, parameters).Above;
                if (_tops[0] != -edge)
                    ChangedTop = Math.Min(_tops[0], -edge);
                _tops[0] = -edge;
            }

            ChangedTop = Math.Min(ChangedTop, _tops[p] + paragraph.ChangedTop);
            _tops[p + 1] = _tops[p] + paragraph.Height;
            moved = _tops[p + 1] != next || p + 1 > previous;
            lines += paragraph.LineCount;
            width = Math.Max(width, ExtentOf(paragraph));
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
        _trimBelow = laidOut > 0 ? Trim(textSystem, _paragraphs[laidOut - 1], _paragraphs[laidOut - 1].LineCount - 1, parameters).Below : 0;
        _lineCount = lines;
        _width = width;
        _anyDirty = false;
        _firstDirty = count;
        return true;
    }

    private static (float Above, float Below) Trim(ITextSystem textSystem, ParagraphLayout paragraph, int line, in TextLayoutParams parameters) =>
        (parameters.Lines.TopEdge == TextTopEdge.Line && parameters.Lines.BottomEdge == TextBottomEdge.Line) || (uint)line >= (uint)paragraph.LineCount
            ? default
            : ParagraphLayout.Trim(textSystem, paragraph.LineAt(line), parameters.DefaultFont, parameters.DefaultSize, parameters.Lines);

    /// <summary>
    /// The line options and the direction a paragraph is laid out with: the layout's, with the paragraph's own
    /// (<see cref="TextSource.ParagraphOptions"/>) over them, which the paragraph keeps for <see cref="LineLeft"/>.
    /// </summary>
    private LineOptions LineOptionsOf(int p, ParagraphLayout paragraph, in TextLayoutParams parameters, out TextDirection direction)
    {
        ParagraphOptions own = _source.ParagraphOptions(p);
        paragraph.Options = own;
        LineOptions lines = parameters.Lines;
        direction = parameters.Direction;
        if (own.IsDefault)
            return lines;
        if (own.Direction is { } ownDirection)
            direction = ownDirection;
        lines.MaxWidth = Math.Max(0, lines.MaxWidth - own.StartIndent - own.EndIndent);
        lines.FirstLineIndent = own.FirstLineIndent;
        lines.SpaceBefore = own.SpaceBefore;
        lines.SpaceAfter = own.SpaceAfter;
        if (own.LineHeight > 0)
            lines.LineHeight = own.LineHeight;
        if (own.Alignment is { } alignment)
            lines.Justifier = alignment == TextAlignment.Justify ? _justifier ?? parameters.Lines.Justifier : null;
        return lines;
    }

    /// <summary>A paragraph's width with its indents: its widest line, the first with its own indent.</summary>
    private static float ExtentOf(ParagraphLayout paragraph)
    {
        ParagraphOptions own = paragraph.Options;
        if (own.StartIndent == 0 && own.EndIndent == 0 && own.FirstLineIndent == 0)
            return paragraph.Width;
        float width = 0;
        ReadOnlySpan<LayoutLine> lines = paragraph.Lines;
        for (int l = 0; l < lines.Length; l++)
            width = Math.Max(width, lines[l].Width + (lines[l].Start == 0 ? own.FirstLineIndent : 0));
        return Math.Max(0, width + own.StartIndent + own.EndIndent);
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

    /// <summary>
    /// The x of a line's left end after alignment within <see cref="AlignWidth"/>, inside the paragraph's indents
    /// (<see cref="TextSource.ParagraphOptions"/>).
    /// </summary>
    /// <param name="paragraph">The paragraph (<see cref="Paragraph"/>).</param>
    /// <param name="line">One of its lines.</param>
    public float LineLeft(ParagraphLayout paragraph, in LayoutLine line)
    {
        ArgumentNullException.ThrowIfNull(paragraph);
        // Alignment follows the node's direction, so that a mirrored interface keeps its text at the start edge
        // whatever the text's own direction, unless the paragraph is given a direction of its own; the trailing white
        // space hangs on the paragraph's end side.
        ParagraphOptions own = paragraph.Options;
        bool rightToLeft = own.Direction is { } direction && direction != TextDirection.Inherit ? paragraph.IsRightToLeft : _params.RightToLeft;
        float start = own.StartIndent + (line.Start == 0 ? own.FirstLineIndent : 0);
        float width = AlignWidth - start - own.EndIndent;
        float free = width - line.Width;
        float offset = (own.Alignment ?? Alignment) switch
        {
            TextAlignment.Center => free / 2,
            TextAlignment.End => free,
            _ => 0, // Start, and Justify: a stretched line fills the width, and the others stand at the start.
        };
        float contentLeft = rightToLeft ? own.EndIndent + width - offset - line.Width : start + offset;
        return paragraph.IsRightToLeft ? contentLeft - line.TrailingWidth : contentLeft;
    }

    /// <summary>The paragraph holding a whole-text index (a separator belongs to the paragraph it ends), among those laid out.</summary>
    /// <param name="index">The index.</param>
    public int ParagraphOf(int index) => Math.Max(0, Math.Min(_source.ParagraphOf(index), _laidOut - 1));

    /// <summary>The paragraph whose lines span a y position (clamped to the first and last).</summary>
    /// <param name="y">The y, in layout coordinates.</param>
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

    /// <summary>
    /// The caret at a position: its x, and its line's top and height, in layout coordinates; zero wide. At a wrap, an
    /// upstream position's caret is at the end of the earlier line.
    /// </summary>
    /// <param name="position">The position.</param>
    /// <param name="originY">A y subtracted from the result, in double precision, for a layout taller than a float places exactly.</param>
    public Rect CaretRect(TextPosition position, double originY = 0) => CaretRect(position.Index, position.IsUpstream, originY);

    /// <summary>The caret for a whole-text index: x, the line's top and height, in layout coordinates.</summary>
    /// <param name="index">The index.</param>
    /// <param name="upstream">At a wrapped line's end, whether the caret shows at the end of the earlier line.</param>
    /// <param name="originY">A y subtracted from the result, in double precision, for a layout taller than a float places exactly.</param>
    internal Rect CaretRect(int index, bool upstream, double originY = 0)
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

    /// <summary>
    /// Where an inline object (<see cref="StyleSpan.InlineObject"/>) is drawn: its box, inside its padding, in layout
    /// coordinates, placed on its line by its alignment and mirrored with the text in a right-to-left line. False when
    /// the character at the index is not an object shown: not laid out as one, or left out by a line limit or an
    /// ellipsis.
    /// </summary>
    /// <param name="index">The object's U+FFFC, in whole-text indices.</param>
    /// <param name="rect">The box; empty when false.</param>
    /// <param name="originY">A y subtracted from the result, in double precision, for a layout taller than a float places exactly.</param>
    public bool TryGetObjectRect(int index, out Rect rect, double originY = 0)
    {
        rect = default;
        if (_laidOut == 0 || _textSystem is null || index < 0)
            return false;
        int p = ParagraphOf(index);
        ParagraphLayout paragraph = Paragraph(p);
        if (!paragraph.TryGetObjectBox(_textSystem, index - _source.ParagraphStart(p), out int l, out float x, out float y, out float width, out float height))
            return false;
        float left = LineLeft(paragraph, paragraph.LineAt(l));
        rect = new Rect(left + x, (float)(ParagraphTop(p) - originY) + y, width, height);
        return true;
    }

    /// <summary>
    /// The caret position nearest to a point: a grapheme boundary on the line the point's y is in (the first or last
    /// line above or below the text), upstream where it is a wrapped line's end.
    /// </summary>
    /// <param name="point">The point, in layout coordinates, its y relative to <paramref name="originY"/>.</param>
    /// <param name="originY">Where the point's y is measured from, in double precision.</param>
    public TextPosition HitTest(Point point, double originY = 0)
    {
        int index = HitTest(point, out bool upstream, originY);
        return new TextPosition(index, upstream ? TextAffinity.Upstream : TextAffinity.Downstream);
    }

    /// <summary>The whole-text index nearest to a point, and whether it is at a wrapped line's end (upstream).</summary>
    /// <param name="point">The point, its y relative to <paramref name="originY"/>.</param>
    /// <param name="upstream">Whether the index is at a wrapped line's end.</param>
    /// <param name="originY">Where the point's y is measured from, in double precision.</param>
    internal int HitTest(Point point, out bool upstream, double originY = 0)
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
        return HitTestLine(p, paragraph, l, point.X, out upstream);
    }

    /// <summary>The whole-text index nearest to an x on one line of a paragraph, and whether it is at a wrapped line's end.</summary>
    private int HitTestLine(int p, ParagraphLayout paragraph, int l, float x, out bool upstream)
    {
        ref readonly LayoutLine line = ref paragraph.LineAt(l);
        int local = paragraph.HitTest(l, x - LineLeft(paragraph, line));
        upstream = l < paragraph.LineCount - 1 && local == line.End && !line.EndsWithLineBreak;
        return _source.ParagraphStart(p) + local;
    }

    /// <summary>
    /// The rectangles that cover a whole-text range, line by line, in layout coordinates: a selection's highlight. A
    /// line of both directions gives a rectangle for each stretch of the range on it, left to right. A range that takes
    /// a paragraph's separator covers a sliver past the paragraph's end, on its end side, as selections show.
    /// </summary>
    /// <param name="start">The range's start, in whole-text indices.</param>
    /// <param name="end">Its end.</param>
    /// <param name="rects">Where the rectangles go.</param>
    /// <param name="originY">A y subtracted from the results, in double precision, for a layout taller than a float places exactly.</param>
    /// <returns>The number of rectangles written; stops when <paramref name="rects"/> is full. Clamp a long range to
    /// the paragraphs in view first (<see cref="ParagraphAtY"/>), as a lazily shaped layout shapes every paragraph
    /// the range reaches.</returns>
    public int GetRangeRects(int start, int end, Span<Rect> rects, double originY = 0) =>
        RangeRects(start, end, rects, originY, byLine: false);

    /// <summary>
    /// The rectangles that cover a whole-text range, one for each line it is on, in layout coordinates and in text order:
    /// what <see cref="GetRangeRects"/> gives for the line, joined, from the leftmost of the range's stretches on it to the
    /// rightmost (on a line of both directions it can take in text between them that is outside the range), with the
    /// sliver past a paragraph's end where the range takes its separator. For whatever marks or follows a range line by
    /// line: an input method's or a screen reader's bounds, a comment beside a selection.
    /// </summary>
    /// <param name="start">The range's start, in whole-text indices.</param>
    /// <param name="end">Its end.</param>
    /// <param name="rects">Where the rectangles go.</param>
    /// <param name="originY">A y subtracted from the results, in double precision, for a layout taller than a float places exactly.</param>
    /// <returns>The number of rectangles written; stops when <paramref name="rects"/> is full, and shapes no paragraph past
    /// the last line written.</returns>
    public int GetRangeLineRects(int start, int end, Span<Rect> rects, double originY = 0) =>
        RangeRects(start, end, rects, originY, byLine: true);

    private int RangeRects(int start, int end, Span<Rect> rects, double originY, bool byLine)
    {
        if (_laidOut == 0 || end <= start)
            return 0;
        const float Sliver = 6;
        Span<float> extents = stackalloc float[32];
        int count = 0;
        int p0 = ParagraphOf(start);
        int p1 = ParagraphOf(Math.Max(start, end - 1));
        for (int p = p0; p <= p1 && count < rects.Length; p++)
        {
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
                float top = (float)(ParagraphTop(p) - originY) + line.Top;
                int n = paragraph.GetRangeExtents(l, s, Math.Min(e, line.End), extents);

                // Past the paragraph's end, or the line's (its separator or line break is selected): a sliver at the end side.
                bool pastEnd = lastLine ? e > paragraph.Length : line.EndsWithLineBreak && e >= line.End && s < line.End;
                float sliver = paragraph.IsRightToLeft ? left - Sliver : left + line.FullWidth;
                if (!byLine)
                {
                    for (int i = 0; i < n && count < rects.Length; i++)
                        rects[count++] = new Rect(left + extents[2 * i], top, extents[(2 * i) + 1] - extents[2 * i], line.Height);
                    if (pastEnd && count < rects.Length)
                        rects[count++] = new Rect(sliver, top, Sliver, line.Height);
                    continue;
                }

                float from = float.PositiveInfinity, to = float.NegativeInfinity;
                for (int i = 0; i < n; i++)
                {
                    from = MathF.Min(from, left + extents[2 * i]);
                    to = MathF.Max(to, left + extents[(2 * i) + 1]);
                }

                if (pastEnd)
                {
                    from = MathF.Min(from, sliver);
                    to = MathF.Max(to, sliver + Sliver);
                }

                if (from <= to)
                    rects[count++] = new Rect(from, top, to - from, line.Height);
            }
        }

        return count;
    }
}
