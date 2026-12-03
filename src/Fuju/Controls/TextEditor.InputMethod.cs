namespace Fuju.Editing;

/// <summary>What an input method that sees the text around the caret does to it: replace a range, move the selection.</summary>
internal sealed partial class TextEditor
{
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
        CommitCompositionAsItStands();
        int length = _document.Length;
        start = Math.Clamp(start, 0, length);
        end = Math.Clamp(end, start, length);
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
        CommitCompositionAsItStands();
        Select(anchor, caret);
    }

    private void CommitCompositionAsItStands()
    {
        if (IsComposing)
            CommitComposition(_document.GetText(_compositionStart, _compositionStart + _compositionLength));
    }
}
