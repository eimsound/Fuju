namespace Fuju.Editing;

internal sealed partial class TextEditor
{
    /// <summary>
    /// Reports each replacement before the edit completes, with its start and the lengths removed and inserted.
    /// </summary>
    internal Action<int, int, int>? RangeReplaced { get; set; }

    /// <summary>
    /// Places the caret during change delivery without issuing a second notification.
    /// </summary>
    internal void PlaceCaretAfterEdit(int index)
    {
        History.EndCoalescing();
        SetSelectionRaw(index, index);
    }
}
