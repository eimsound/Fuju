namespace Fuju.Editing;

/// <summary>What an input method that sees the text around the caret does to it: replace a range, move the selection.</summary>
internal sealed partial class TextEditor
{
    private bool CutsSurrogatePair(int index)
    {
        int p = _document.ParagraphOf(index);
        ReadOnlySpan<char> text = _document.ParagraphText(p);
        int local = index - _document.ParagraphStart(p);
        return local > 0 && local < text.Length && char.IsLowSurrogate(text[local]) && char.IsHighSurrogate(text[local - 1]);
    }

    /// <summary>
    /// An input method replaces a range (an autocorrection, a suggestion, the text around the caret deleted): one undo
    /// step, filtered as typed text is. A selection after the range moves with the text; one inside it, or a range that
    /// holds the selection, leaves the caret after the new text. A composition in progress stays as it stands, committed.
    /// </summary>
    /// <returns>Whether the text changed.</returns>
    public bool ReplaceFromInputMethod(int start, int end, ReadOnlySpan<char> text)
    {
        if (IsReadOnly)
            return false;
        using TextDocument.EditScope edit = _owner.BeginEdit();
        CommitCompositionAsItStands();
        int length = _document.Length;
        start = Math.Clamp(start, 0, length);
        end = Math.Clamp(end, start, length);
        // The range counts UTF-16 units: one that cuts a surrogate pair takes the whole pair, leaving no half behind.
        if (CutsSurrogatePair(start))
            start--;
        if (CutsSurrogatePair(end))
            end++;
        int anchor = _anchor, caret = _caret;
        if (!Replace(start, end, text, EditKind.Other))
            return false;

        int after = _caret; // Replace leaves it after the new text.
        int delta = _document.Length - length;
        if (Math.Min(anchor, caret) >= start && Math.Max(anchor, caret) <= end)
            return true;
        Select(Map(anchor), Map(caret));
        return true;

        int Map(int index) => index < start ? index : index > end ? index + delta : index == start ? index : after;
    }

    /// <summary>An input method moves the selection; a composition in progress stays as it stands, committed.</summary>
    public void SelectFromInputMethod(int anchor, int caret)
    {
        using TextDocument.EditScope edit = _owner.BeginEdit();
        CommitCompositionAsItStands();
        Select(anchor, caret);
    }

    /// <summary>
    /// The part of a range on its first line, in layout coordinates with y relative to <paramref name="originY"/>; the
    /// caret at <paramref name="start"/> for an empty range.
    /// </summary>
    public Rect FirstLineBounds(int start, int end, double originY = 0)
    {
        Span<Rect> first = stackalloc Rect[1];
        LineBounds(start, end, first, originY);
        return first[0];
    }

    /// <summary>
    /// The part of a range on each line it is on, in text order (<see cref="Typography.TextLayout.GetRangeLineRects"/>),
    /// in layout coordinates with y relative to <paramref name="originY"/>; the caret at <paramref name="start"/> for an
    /// empty range. Returns the number written, which stops when <paramref name="lines"/> is full.
    /// </summary>
    public int LineBounds(int start, int end, Span<Rect> lines, double originY = 0)
    {
        if (lines.IsEmpty)
            return 0;
        EnsureLayout();
        start = Math.Clamp(start, 0, _document.Length);
        end = Math.Clamp(end, start, _document.Length);
        int count = end > start ? _layout.GetRangeLineRects(ToShown(start), ToShown(end, end: true), lines, originY) : 0;
        if (count > 0)
            return count;
        lines[0] = _layout.CaretRect(new Typography.TextPosition(ToShown(start)), originY);
        return 1;
    }

    /// <summary>
    /// The start of the grapheme whose box holds a point in layout coordinates (its y relative to
    /// <paramref name="originY"/>), or -1 where none does: past a line's end, above or below the text.
    /// </summary>
    public int CharacterAt(Point point, double originY = 0)
    {
        int index = HitTest(point, out _, originY);
        int next = TextBoundaries.NextGrapheme(_document, Breaker, index);
        if (next > index && Holds(index, next))
            return index;
        int previous = TextBoundaries.PreviousGrapheme(_document, Breaker, index);
        return previous < index && Holds(previous, index) ? previous : -1;

        bool Holds(int start, int end)
        {
            Span<Rect> rects = stackalloc Rect[4];
            int count = _layout.GetRangeRects(ToShown(start), ToShown(end, end: true), rects, originY);
            for (int i = 0; i < count; i++)
            {
                if (rects[i].Contains(point))
                    return true;
            }

            return false;
        }
    }

    private void CommitCompositionAsItStands()
    {
        if (IsComposing)
            CommitComposition(_document.GetText(_compositionStart, _compositionStart + _compositionLength));
    }
}
