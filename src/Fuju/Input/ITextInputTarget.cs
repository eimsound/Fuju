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
/// The window reads <see cref="CaretBounds"/> and <see cref="Purpose"/> when focus arrives and after
/// every frame, and passes changes on to the platform, so a caret that moves only needs a repaint.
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
}
