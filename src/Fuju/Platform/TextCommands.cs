namespace Fuju.Platform;

/// <summary>
/// A text editing command: what an editing key does in a text box. The core's key tables (Windows', which Linux shares,
/// and macOS's) map key presses to these; on macOS the system decides instead, through its key bindings (the user's
/// <c>DefaultKeyBinding.dict</c> included), and the platform reports the commands it sends
/// (<c>doCommandBySelector:</c>) through <see cref="IWindowEvents.OnTextCommand"/>.
/// </summary>
/// <remarks>
/// "Left" and "right" are visual, in the direction of the arrow; "backward" and "forward" are logical, in reading order.
/// Each movement extends the selection instead when it is sent with <c>extendSelection</c>.
/// </remarks>
public enum TextCommand : byte
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>One character to the left (visual).</summary>
    MoveLeft,

    /// <summary>One character to the right (visual).</summary>
    MoveRight,

    /// <summary>To the start of the previous word, in the direction of the arrow (visual).</summary>
    MoveWordLeft,

    /// <summary>Windows: to the start of the next word, past white space (visual).</summary>
    MoveWordRight,

    /// <summary>macOS: to the end of the next word (visual).</summary>
    MoveWordEndRight,

    /// <summary>macOS: to the start of the previous word; the same as <see cref="MoveWordLeft"/>, kept apart for the tables.</summary>
    MoveWordStartLeft,

    /// <summary>To the start of the visual line.</summary>
    MoveLineStart,

    /// <summary>To the end of the visual line.</summary>
    MoveLineEnd,

    /// <summary>To the start of the paragraph, or of the previous one if already there.</summary>
    MoveParagraphStart,

    /// <summary>To the end of the paragraph, or of the next one if already there.</summary>
    MoveParagraphEnd,

    /// <summary>One line up.</summary>
    MoveUp,

    /// <summary>One line down.</summary>
    MoveDown,

    /// <summary>One page up, the caret moving with the view.</summary>
    MovePageUp,

    /// <summary>One page down, the caret moving with the view.</summary>
    MovePageDown,

    /// <summary>To the start of the text.</summary>
    MoveDocumentStart,

    /// <summary>To the end of the text.</summary>
    MoveDocumentEnd,

    /// <summary>Deletes the selection, or the character before the caret.</summary>
    DeleteBackward,

    /// <summary>Deletes the selection, or the character after the caret.</summary>
    DeleteForward,

    /// <summary>Deletes the selection, or back to the start of the word.</summary>
    DeleteWordBackward,

    /// <summary>Deletes the selection, or on to the next word.</summary>
    DeleteWordForward,

    /// <summary>Deletes the selection, or back to the start of the visual line.</summary>
    DeleteToLineStart,

    /// <summary>To the paragraph's end, or the line break if the caret is there (macOS <c>Control</c>+<c>K</c>).</summary>
    DeleteToParagraphEnd,

    /// <summary>Selects all the text.</summary>
    SelectAll,

    /// <summary>Copies the selection to the clipboard.</summary>
    Copy,

    /// <summary>Cuts the selection to the clipboard.</summary>
    Cut,

    /// <summary>Pastes the clipboard's text.</summary>
    Paste,

    /// <summary>Undoes the last edit.</summary>
    Undo,

    /// <summary>Redoes the last undone edit.</summary>
    Redo,

    /// <summary>Inserts a line break where line breaks are accepted.</summary>
    InsertLineBreak,

    /// <summary>One character backward (logical).</summary>
    MoveBackward,

    /// <summary>One character forward (logical).</summary>
    MoveForward,

    /// <summary>To the start of the previous word (logical).</summary>
    MoveWordBackward,

    /// <summary>To the end of the next word (logical).</summary>
    MoveWordForward,

    /// <summary>Deletes the selection, or on to the end of the visual line.</summary>
    DeleteToLineEnd,

    /// <summary>Deletes the selection, or back to the start of the paragraph.</summary>
    DeleteToParagraphStart,

    /// <summary>Deletes the selection and nothing else.</summary>
    DeleteSelection,

    /// <summary>Swaps the characters around the caret (the two before it at the end of a line).</summary>
    Transpose,

    /// <summary>Inserts the text the last deletion to a line or paragraph edge removed (the kill buffer).</summary>
    Yank,

    /// <summary>Remembers the caret position as the mark.</summary>
    SetMark,

    /// <summary>Deletes from the caret to the mark.</summary>
    DeleteToMark,

    /// <summary>Selects from the caret to the mark.</summary>
    SelectToMark,

    /// <summary>Swaps the caret and the mark.</summary>
    SwapWithMark,

    /// <summary>Selects the word around the caret.</summary>
    SelectWord,

    /// <summary>Selects the visual line around the caret.</summary>
    SelectLine,

    /// <summary>Selects the paragraph around the caret.</summary>
    SelectParagraph,

    /// <summary>Makes the selection, or the word at the caret, upper case.</summary>
    UppercaseWord,

    /// <summary>Makes the selection, or the word at the caret, lower case.</summary>
    LowercaseWord,

    /// <summary>Capitalises each word of the selection, or the word at the caret.</summary>
    CapitalizeWord,

    /// <summary>Scrolls the view a page up without moving the caret.</summary>
    ScrollPageUp,

    /// <summary>Scrolls the view a page down without moving the caret.</summary>
    ScrollPageDown,

    /// <summary>Scrolls the view a line up without moving the caret.</summary>
    ScrollLineUp,

    /// <summary>Scrolls the view a line down without moving the caret.</summary>
    ScrollLineDown,

    /// <summary>Scrolls the view to the start of the text without moving the caret.</summary>
    ScrollToStart,

    /// <summary>Scrolls the view to the end of the text without moving the caret.</summary>
    ScrollToEnd,

    /// <summary>Scrolls the view so that the caret is in its middle.</summary>
    CenterCaret,
}
