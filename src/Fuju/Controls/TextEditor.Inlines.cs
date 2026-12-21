namespace Fuju.Editing;

/// <summary>Edits of an <see cref="InlineDocument"/> that bring in objects, or keep those the text holds.</summary>
internal sealed partial class TextEditor
{
    /// <summary>Checks read-only state and composition conflicts.</summary>
    internal bool CanReplace(int start, int end) => !IsReadOnly && !IsComposing && !_owner.IsComposedElsewhere(start, end, this);

    /// <summary>
    /// Replaces a range with a fragment as one undo step, which restores the selection as it is now, and puts the caret
    /// after it. A fragment that does not fit the length limit is refused whole.
    /// </summary>
    /// <param name="start">Where the range starts.</param>
    /// <param name="end">Where it ends.</param>
    /// <param name="fragment">The replacement, or an empty fragment to delete the range.</param>
    /// <param name="paste">Whether a single line turns the line breaks into spaces, as it does pasted ones, rather than dropping them.</param>
    /// <returns>Whether the content changed.</returns>
    internal bool TryReplace(int start, int end, InlineFragment fragment, bool paste = false)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        if (_owner.Inlines is not { } document)
            throw new InvalidOperationException("Only a text box over an InlineDocument takes a fragment.");
        document.CheckRange(start, end);
        if (!CanReplace(start, end))
            return false;
        string text = fragment.Flatten(document.IsSingleLine, paste, out InlineMark[]? inlines);
        if (text.Length == 0 && start == end)
            return false;
        if (MaxLength > 0 && text.Length > 0 && _document.Length - (end - start) + text.Length > MaxLength)
            return false;
        ApplyEdit(start, end, text, EditKind.Other, inlines);
        return true;
    }

    /// <summary>Deletes one occurrence in one undo step and moves the selection with the text.</summary>
    /// <returns>Whether it was in the document and could be deleted.</returns>
    internal bool TryRemove(InlineOccurrence occurrence)
    {
        int index = occurrence.Index;
        if (index < 0 || !CanReplace(index, index + 1))
            return false;
        ApplyEdit(index, index + 1, default, EditKind.Other, anchor: Map(_anchor), caret: Map(_caret));
        return true;

        int Map(int at) => at > index ? at - 1 : at;
    }

    /// <summary>Preserves tokens through a change of case or transposition.</summary>
    private void ReplaceWithInlines(int start, int end, string text, InlineMark[]? inlines)
    {
        if (inlines is null)
            Replace(start, end, text, EditKind.Other);
        else if (CanReplace(start, end))
            ApplyEdit(start, end, text, EditKind.Other, inlines);
    }
}
