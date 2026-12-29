using Fuju.Platform;

namespace Fuju.Input;

/// <summary>
/// Implemented by a node that takes typed text, such as a text field. While such a node has focus, the
/// window enables the platform's text input, sends it committed text and input-method compositions, and
/// tells the platform where its caret is.
/// </summary>
/// <remarks>
/// <para>
/// A node that implements this interface is focusable unless <c>.Focusable(false)</c> says otherwise.
/// Key presses still arrive first as key events (see the routing rule on <c>InputModifiers</c>): handle
/// editing keys (<c>Backspace</c>, arrows, <c>Enter</c>) there and mark them handled; leave keys that
/// produce text unhandled, and the text arrives through <see cref="OnTextInput"/>. A key that types a
/// character stops at this node, unhandled, so no ancestor takes it. While it has focus, shortcuts without
/// <c>Control</c> or <c>Meta</c> are not matched, so typing is never taken for a shortcut.
/// </para>
/// <para>
/// The window reads <see cref="CaretBounds"/>, <see cref="Purpose"/> and <see cref="Content"/> when focus arrives,
/// after every frame and after every input-method callback, and passes changes on to the platform, so a caret that
/// moves only needs a repaint.
/// </para>
/// </remarks>
public interface ITextInputTarget
{
    /// <summary>What kind of text the node takes.</summary>
    TextInputPurpose Purpose { get; }

    /// <summary>The caret, or the first line of the selection, in the node's own logical coordinates.</summary>
    Rect CaretBounds { get; }

    /// <summary>Text was entered. Insert it at the caret, replacing the selection and any composition.</summary>
    /// <param name="text">The text. Valid only during the call.</param>
    void OnTextInput(ReadOnlySpan<char> text);

    /// <summary>An input method started a composition at the caret.</summary>
    void OnCompositionStart();

    /// <summary>The composition changed. Show it in place of the previous one, marked as provisional.</summary>
    /// <param name="text">The whole composition. Valid only during the call.</param>
    /// <param name="selectionStart">The input method's selection or caret inside it, in UTF-16 code units.</param>
    /// <param name="selectionLength">The selection's length; zero for a caret.</param>
    void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength);

    /// <summary>
    /// The composition changed, with the clauses the input method marks (see <see cref="CompositionClause"/>). The
    /// default ignores the clauses.
    /// </summary>
    void OnCompositionUpdate(ReadOnlySpan<char> text, int selectionStart, int selectionLength, ReadOnlySpan<CompositionClause> clauses) =>
        OnCompositionUpdate(text, selectionStart, selectionLength);

    /// <summary>
    /// The composition ended. Remove the provisional text; if the input method accepted it, the accepted
    /// text has just arrived through <see cref="OnTextInput"/>.
    /// </summary>
    void OnCompositionEnd();

    /// <summary>
    /// The system turned a key press or a menu action into an editing command (macOS: <c>doCommandBySelector:</c>, the
    /// <c>copy:</c> family). The default performs nothing.
    /// </summary>
    /// <returns>Whether the node performed it; one it did not leaves the key press unhandled, to go on up the tree.</returns>
    bool OnTextCommand(TextCommand command, bool extendSelection) => false;

    /// <summary>
    /// The node's text as the input method may see it (see <see cref="TextInputContent"/>): read with
    /// <see cref="CaretBounds"/> and passed on to the platform when it changes. The default is not available: the input
    /// method sees only its composition, and the platform turns off suggestions, autocorrection and automatic capitals.
    /// </summary>
    TextInputContent Content => default;

    /// <summary>The characters of a range of the text, clamped to it, for the input method. The default gives none.</summary>
    string ReadText(int start, int length) => "";

    /// <summary>
    /// The input method replaces a range of the text (see <see cref="IWindowEvents.OnTextReplace"/>). The default does
    /// nothing.
    /// </summary>
    void ReplaceText(int start, int length, ReadOnlySpan<char> text)
    {
    }

    /// <summary>The input method moves the selection. The default does nothing.</summary>
    void SelectText(int anchor, int caret)
    {
    }

    /// <summary>
    /// Where a range of the text is shown, in the node's own logical coordinates (as <see cref="CaretBounds"/>): the part
    /// of it on its first line, or the caret at its start when it is empty, so that the input method can put its windows
    /// beside the text it works on. The default is <see cref="CaretBounds"/>.
    /// <see cref="TextBounds(int, int, Span{Rect})"/> gives every line.
    /// </summary>
    Rect TextBounds(int start, int length) => CaretBounds;

    /// <summary>
    /// Where a range of the text is shown, line by line: one rectangle for each line the range is on, in text order, each
    /// the part of the range on that line as <see cref="TextBounds(int, int)"/> gives the first line's, which is the
    /// first rectangle; the caret at its start, alone, when the range is empty. For whatever follows a range over several
    /// lines: a highlight or a comment drawn beside a selection, an assistive technology's bounds.
    /// </summary>
    /// <remarks>
    /// The rectangles are in the node's own logical coordinates, as <see cref="CaretBounds"/> is, and are not clipped to
    /// the node: a line scrolled out of view lies outside its bounds. The range is clamped to the text, counted in UTF-16
    /// code units. On a line of both directions a rectangle runs from the leftmost of the range's stretches on that line
    /// to the rightmost. The default gives <see cref="TextBounds(int, int)"/> alone, so a target that answers only for
    /// the first line still answers.
    /// </remarks>
    /// <param name="start">The range's start.</param>
    /// <param name="length">Its length.</param>
    /// <param name="lines">Where the rectangles go; a target writes no more than fit, and shapes no text past them.</param>
    /// <returns>The number of rectangles written: at least one, unless <paramref name="lines"/> is empty.</returns>
    int TextBounds(int start, int length, Span<Rect> lines)
    {
        if (lines.IsEmpty)
            return 0;
        lines[0] = TextBounds(start, length);
        return 1;
    }

    /// <summary>
    /// The offset of the character under a point in the node's own logical coordinates, for the input method; -1 where
    /// there is none (past a line's end, outside the text). The default is -1.
    /// </summary>
    int HitTestText(Point point) => -1;
}
