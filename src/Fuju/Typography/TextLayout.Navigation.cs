using Fuju.Editing;

namespace Fuju.Typography;

public sealed partial class TextLayout
{
    // ---- Caret movement, in visual order, over the lines laid out ----

    /// <summary>
    /// One caret stop to the left or right on the screen, as an arrow key moves: on a line of one direction the next or
    /// previous grapheme boundary (a paragraph separator is one step), on a line that mixes directions the nearest caret
    /// position on that side by x, and past the line's last one on that side, a logical step into the neighbouring line.
    /// </summary>
    /// <param name="from">The caret.</param>
    /// <param name="right">Whether to move right; otherwise left.</param>
    /// <returns>The new position; <paramref name="from"/> at the text's end in that direction.</returns>
    public TextPosition MoveVisually(TextPosition from, bool right)
    {
        int caret = Math.Clamp(from.Index, 0, _source.TotalLength);
        if (_laidOut == 0)
            return new TextPosition(caret);
        TextBreaker breaker = Breaker;
        int p = ParagraphOf(caret);
        ParagraphLayout paragraph = Paragraph(p);
        int start = _source.ParagraphStart(p);
        int local = caret - start;
        if (paragraph.LineCount == 0)
            return new TextPosition(caret);
        int l = paragraph.LineOf(local, from.IsUpstream);
        ref readonly LayoutLine line = ref paragraph.LineAt(l);
        bool forward = right != paragraph.IsRightToLeft;
        if (IsUnidirectional(paragraph, line))
            return new TextPosition(Step(breaker, caret, forward));

        // Mixed directions: the nearest boundary on this line on that side of the caret's x.
        float x = CaretRect(caret, from.IsUpstream).X;
        bool wrapped = l < paragraph.LineCount - 1 && !line.EndsWithLineBreak;
        int lineEnd = l == paragraph.LineCount - 1 ? paragraph.Length : line.EndsWithLineBreak ? line.End - 1 : line.End;
        int best = -1;
        float bestDistance = float.MaxValue;
        ReadOnlySpan<char> text = _source.ParagraphText(p);
        for (int i = line.Start; i <= lineEnd; i = i < text.Length ? breaker.NextGrapheme(text, i) : i + 1)
        {
            if (i == local)
                continue;
            float cx = CaretRect(start + i, upstream: i == lineEnd && wrapped).X;
            float d = right ? cx - x : x - cx;
            if (d > 0.01f && d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }

        if (best >= 0)
            return new TextPosition(start + best, best == lineEnd && wrapped ? TextAffinity.Upstream : TextAffinity.Downstream);

        // Nothing further on this line: step logically into the neighbouring line.
        return new TextPosition(Step(breaker, caret, forward));
    }

    /// <summary>The logical start of the line a position is on, as <c>Home</c> moves on Windows.</summary>
    /// <param name="position">The position.</param>
    public TextPosition LineStart(TextPosition position)
    {
        if (!TryFindLine(position, out ParagraphLayout? paragraph, out int start, out int l))
            return new TextPosition(Math.Clamp(position.Index, 0, _source.TotalLength));
        return new TextPosition(start + paragraph.LineAt(l).Start);
    }

    /// <summary>
    /// The logical end of the line a position is on, as <c>End</c> moves on Windows: before the paragraph's separator on
    /// its last line, before the line break that ends a line inside the paragraph (<see cref="LayoutLine.EndsWithLineBreak"/>),
    /// and on a wrapped line after its trailing white space, upstream, so that the caret shows at the end of that line
    /// and not at the start of the next.
    /// </summary>
    /// <param name="position">The position.</param>
    public TextPosition LineEnd(TextPosition position)
    {
        if (!TryFindLine(position, out ParagraphLayout? paragraph, out int start, out int l))
            return new TextPosition(Math.Clamp(position.Index, 0, _source.TotalLength));
        if (l == paragraph.LineCount - 1)
            return new TextPosition(start + paragraph.Length);
        if (paragraph.LineAt(l).EndsWithLineBreak)
            return new TextPosition(start + paragraph.LineAt(l).End - 1);
        return new TextPosition(start + paragraph.LineAt(l).End, TextAffinity.Upstream);
    }

    /// <summary>
    /// The caret position on the line above or below, nearest to an x: the goal an editor keeps while the caret moves up
    /// and down, so that it comes back to its column after a shorter line. The next line is the next by index, across
    /// paragraphs, whatever space lies between them (<see cref="ParagraphOptions.SpaceBefore"/>). False, leaving <paramref name="to"/> at
    /// <paramref name="from"/>, above the first line or below the last, where each convention decides (the Mac goes to
    /// the text's start or end, Windows stays).
    /// </summary>
    /// <param name="from">The caret.</param>
    /// <param name="x">The goal x, in layout coordinates (the caret's own x, <see cref="CaretRect(TextPosition, double)"/>, at the first move).</param>
    /// <param name="down">Whether to move down; otherwise up.</param>
    /// <param name="to">The new position.</param>
    public bool TryMoveToLine(TextPosition from, float x, bool down, out TextPosition to) =>
        TryMoveVertically(from, x, down ? 1 : -1, 0, out to);

    /// <summary>
    /// The caret position a distance above or below the caret, nearest to an x, as page movement moves it (the distance
    /// a page's height). False, leaving <paramref name="to"/> at <paramref name="from"/>, where that falls outside the
    /// text.
    /// </summary>
    /// <param name="from">The caret.</param>
    /// <param name="x">The goal x, in layout coordinates.</param>
    /// <param name="distance">How far to move, in logical pixels: positive down, negative up.</param>
    /// <param name="to">The new position.</param>
    public bool TryMoveByDistance(TextPosition from, float x, double distance, out TextPosition to) =>
        TryMoveVertically(from, x, Math.Sign(distance), Math.Abs(distance), out to);

    private bool TryMoveVertically(TextPosition from, float x, int direction, double distance, out TextPosition to)
    {
        to = from;
        if (_laidOut == 0 || direction == 0)
            return false;
        if (distance == 0)
            return TryMoveOneLine(from, x, direction > 0, out to);

        // Relative to the caret's paragraph, in double precision: a document of a million lines is taller than a float
        // places to the pixel.
        double origin = ParagraphTop(ParagraphOf(from.Index));
        Rect caret = CaretRect(from.Index, from.IsUpstream, origin);
        bool down = direction > 0;
        double y = caret.Y + (down ? distance : -distance) + (caret.Height / 2);
        if (origin + y < 0 || origin + y >= TotalHeight)
            return false;
        to = HitTest(new Point(x, (float)y), origin);
        return true;
    }

    /// <summary>
    /// The caret position on the next or previous line by index, across paragraphs, nearest to an x: by line and not
    /// by y, so that the space between paragraphs (<see cref="ParagraphOptions.SpaceBefore"/>) is stepped over.
    /// </summary>
    private bool TryMoveOneLine(TextPosition from, float x, bool down, out TextPosition to)
    {
        to = from;
        if (!TryFindLine(from, out ParagraphLayout? paragraph, out _, out int l))
            return false;
        int p = ParagraphOf(Math.Clamp(from.Index, 0, _source.TotalLength));
        if (down)
        {
            if (++l >= paragraph.LineCount)
            {
                if (++p >= _laidOut)
                    return false;
                paragraph = Paragraph(p);
                l = 0;
            }
        }
        else if (--l < 0)
        {
            if (--p < 0)
                return false;
            paragraph = Paragraph(p);
            l = paragraph.LineCount - 1;
        }

        if (paragraph.LineCount == 0)
            return false;
        int index = HitTestLine(p, paragraph, l, x, out bool upstream);
        to = new TextPosition(index, upstream ? TextAffinity.Upstream : TextAffinity.Downstream);
        return true;
    }

    private bool TryFindLine(TextPosition position, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ParagraphLayout? paragraph, out int start, out int line)
    {
        paragraph = null;
        start = 0;
        line = 0;
        if (_laidOut == 0)
            return false;
        int index = Math.Clamp(position.Index, 0, _source.TotalLength);
        int p = ParagraphOf(index);
        paragraph = Paragraph(p);
        if (paragraph.LineCount == 0)
            return false;
        start = _source.ParagraphStart(p);
        line = paragraph.LineOf(Math.Clamp(index - start, 0, paragraph.Length), position.IsUpstream);
        return true;
    }

    /// <summary>The breaker the layout marked caret stops with, or the Unicode rules for one laid out without.</summary>
    private TextBreaker Breaker => _params.Lines.Breaker ?? UnicodeTextBreaker.Instance;

    private int Step(TextBreaker breaker, int index, bool forward) =>
        forward ? TextBoundaries.NextGrapheme(_source, breaker, index) : TextBoundaries.PreviousGrapheme(_source, breaker, index);

    private static bool IsUnidirectional(ParagraphLayout paragraph, in LayoutLine line)
    {
        ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(line);
        for (int r = 0; r < runs.Length; r++)
        {
            if (runs[r].IsRightToLeft != paragraph.IsRightToLeft)
                return false;
        }

        return true;
    }
}
