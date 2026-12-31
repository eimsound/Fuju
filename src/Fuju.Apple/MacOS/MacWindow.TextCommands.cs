using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// Text editing commands through the system for <see cref="MacWindow"/>: key presses in a text box go through
/// <c>interpretKeyEvents:</c>, so that the user's key bindings (<c>~/Library/KeyBindings/DefaultKeyBinding.dict</c>, over
/// AppKit's <c>StandardKeyBinding.dict</c>) decide what they do, and the selectors the system sends back through
/// <c>doCommandBySelector:</c>, or to the first responder from a menu item (<c>copy:</c>), become the core's
/// <see cref="TextCommand"/>s.
/// </summary>
/// <remarks>
/// <para>
/// <b>Order.</b> <c>keyDown:</c> reports the press to the core first, so the application's handlers see it first. A text
/// box, at its place in the key's route, calls <see cref="InterpretKey"/>: the press goes through
/// <c>interpretKeyEvents:</c> then and there, and the text, marked text and commands it produces arrive before the call
/// returns. A command the box does not perform leaves the press unhandled, to go on up the tree. A press nobody
/// interpreted while text input is active still goes to the input context afterwards, as before; while marked text
/// exists, presses go to the input context directly.
/// </para>
/// <para>
/// The selector table is created by the first <see cref="InterpretKey"/>, which only the core's text box calls, and is
/// reached through <see cref="TextCommandMap"/>: an application without a text box keeps none of it.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacWindow
{
    private nint _keyEvent;
    private bool _keyInterpreted;
    private TextCommandMap? _commands;

    /// <inheritdoc />
    public bool InterpretKey()
    {
        if (_popupOwner is { } owner)
            return owner.InterpretKey(); // A popup's keys arrive through its owner's view.
        if (_closed || _keyEvent == 0 || _keyInterpreted || !_textInput.IsActive)
            return false;
        _commands ??= new SystemTextCommands();
        _keyInterpreted = true;
        nint array = Msg.Id(ObjC.Class("NSArray"u8), TextSel.ArrayWithObject, _keyEvent);
        Msg.Void(_view, TextSel.InterpretKeyEvents, array);
        return true;
    }

    /// <summary><c>doCommandBySelector:</c>: a command from the key bindings, for the focused text box.</summary>
    internal void DoCommand(nint selector)
    {
        if (_closed || _commands is null || !_commands.TryMap(selector, out TextCommand command, out bool extend))
            return; // Unknown selectors and noop: are dropped rather than passed up the responder chain, which beeps.
        _events.OnTextCommand(command, extend);
    }

    /// <summary>A standard action sent to the first responder (<c>copy:</c> from a menu item's key equivalent).</summary>
    internal void PerformAction(TextCommand command)
    {
        if (!_closed)
            _events.OnTextCommand(command, false);
    }

    /// <summary>
    /// <c>validateUserInterfaceItem:</c> for those actions: enabled while a text box has focus. Paste is while there is
    /// something to paste, in a text box or where the application takes pastes.
    /// </summary>
    internal bool ValidatesTextAction(bool isPaste) => !_closed && (isPaste ? _events.MayPaste : _textInput.IsActive);

    private static class TextSel
    {
        internal static readonly nint ArrayWithObject = ObjC.Sel("arrayWithObject:"u8);
        internal static readonly nint InterpretKeyEvents = ObjC.Sel("interpretKeyEvents:"u8);
    }

    /// <summary>Maps the system's selectors to commands; see <see cref="SystemTextCommands"/>.</summary>
    internal abstract class TextCommandMap
    {
        public abstract bool TryMap(nint selector, out TextCommand command, out bool extend);

        /// <summary>The clauses of marked text that is an attributed string (see <c>MacWindow.Clauses.cs</c>).</summary>
        public abstract ReadOnlySpan<CompositionClause> ReadClauses(nint text, int length);

        /// <summary>The attributes the view accepts in marked text.</summary>
        public abstract nint MarkedTextAttributes();
    }

    /// <summary>
    /// The selectors of <c>NSStandardKeyBindingResponding</c> that an <c>NSTextView</c> responds to and the core can
    /// perform, with the command each becomes. Not mapped, so that the press goes on up the tree or nothing happens:
    /// <c>insertTab:</c>, <c>insertBacktab:</c>, <c>insertTabIgnoringFieldEditor:</c> (focus moves), <c>cancelOperation:</c>
    /// (<c>Escape</c> reaches a dialog), <c>complete:</c>, <c>noop:</c>, <c>insertContainerBreak:</c>,
    /// <c>insertSingleQuoteIgnoringSubstitution:</c>, <c>insertDoubleQuoteIgnoringSubstitution:</c>, <c>changeCaseOfLetter:</c>,
    /// <c>transposeWords:</c>, <c>indent:</c>, <c>makeBaseWritingDirection...:</c>, <c>makeTextWritingDirection...:</c>,
    /// <c>quickLookPreviewItems:</c>, <c>showContextHelp:</c>, <c>moveParagraphBackward:</c>/<c>moveParagraphForward:</c>
    /// without selection (AppKit binds only the selecting forms), <c>scrollLeft:</c>-style horizontal scrolling and
    /// <c>pageUp:</c>-style horizontal paging. <c>deleteBackwardByDecomposingPreviousCharacter:</c> is mapped to a plain
    /// <c>deleteBackward:</c> (the core does not decompose).
    /// </summary>
    private sealed class SystemTextCommands : TextCommandMap
    {
        private readonly Entry[] _entries;
        private readonly MarkedTextClauses _clauses = new();

        public override ReadOnlySpan<CompositionClause> ReadClauses(nint text, int length) => _clauses.Read(text, length);

        public override nint MarkedTextAttributes() => MarkedTextClauses.Attributes();

        public SystemTextCommands()
        {
            _entries =
            [
                new("moveLeft:"u8, TextCommand.MoveLeft), new("moveLeftAndModifySelection:"u8, TextCommand.MoveLeft, true),
                new("moveRight:"u8, TextCommand.MoveRight), new("moveRightAndModifySelection:"u8, TextCommand.MoveRight, true),
                new("moveBackward:"u8, TextCommand.MoveBackward), new("moveBackwardAndModifySelection:"u8, TextCommand.MoveBackward, true),
                new("moveForward:"u8, TextCommand.MoveForward), new("moveForwardAndModifySelection:"u8, TextCommand.MoveForward, true),
                new("moveWordLeft:"u8, TextCommand.MoveWordStartLeft), new("moveWordLeftAndModifySelection:"u8, TextCommand.MoveWordStartLeft, true),
                new("moveWordRight:"u8, TextCommand.MoveWordEndRight), new("moveWordRightAndModifySelection:"u8, TextCommand.MoveWordEndRight, true),
                new("moveWordBackward:"u8, TextCommand.MoveWordBackward), new("moveWordBackwardAndModifySelection:"u8, TextCommand.MoveWordBackward, true),
                new("moveWordForward:"u8, TextCommand.MoveWordForward), new("moveWordForwardAndModifySelection:"u8, TextCommand.MoveWordForward, true),
                new("moveUp:"u8, TextCommand.MoveUp), new("moveUpAndModifySelection:"u8, TextCommand.MoveUp, true),
                new("moveDown:"u8, TextCommand.MoveDown), new("moveDownAndModifySelection:"u8, TextCommand.MoveDown, true),
                new("moveToBeginningOfLine:"u8, TextCommand.MoveLineStart), new("moveToBeginningOfLineAndModifySelection:"u8, TextCommand.MoveLineStart, true),
                new("moveToEndOfLine:"u8, TextCommand.MoveLineEnd), new("moveToEndOfLineAndModifySelection:"u8, TextCommand.MoveLineEnd, true),
                new("moveToLeftEndOfLine:"u8, TextCommand.MoveLineStart), new("moveToLeftEndOfLineAndModifySelection:"u8, TextCommand.MoveLineStart, true),
                new("moveToRightEndOfLine:"u8, TextCommand.MoveLineEnd), new("moveToRightEndOfLineAndModifySelection:"u8, TextCommand.MoveLineEnd, true),
                new("moveToBeginningOfParagraph:"u8, TextCommand.MoveParagraphStart), new("moveToBeginningOfParagraphAndModifySelection:"u8, TextCommand.MoveParagraphStart, true),
                new("moveToEndOfParagraph:"u8, TextCommand.MoveParagraphEnd), new("moveToEndOfParagraphAndModifySelection:"u8, TextCommand.MoveParagraphEnd, true),
                new("moveParagraphBackwardAndModifySelection:"u8, TextCommand.MoveParagraphStart, true),
                new("moveParagraphForwardAndModifySelection:"u8, TextCommand.MoveParagraphEnd, true),
                new("moveToBeginningOfDocument:"u8, TextCommand.MoveDocumentStart), new("moveToBeginningOfDocumentAndModifySelection:"u8, TextCommand.MoveDocumentStart, true),
                new("moveToEndOfDocument:"u8, TextCommand.MoveDocumentEnd), new("moveToEndOfDocumentAndModifySelection:"u8, TextCommand.MoveDocumentEnd, true),
                new("pageUp:"u8, TextCommand.MovePageUp), new("pageUpAndModifySelection:"u8, TextCommand.MovePageUp, true),
                new("pageDown:"u8, TextCommand.MovePageDown), new("pageDownAndModifySelection:"u8, TextCommand.MovePageDown, true),
                new("scrollPageUp:"u8, TextCommand.ScrollPageUp), new("scrollPageDown:"u8, TextCommand.ScrollPageDown),
                new("scrollLineUp:"u8, TextCommand.ScrollLineUp), new("scrollLineDown:"u8, TextCommand.ScrollLineDown),
                new("scrollToBeginningOfDocument:"u8, TextCommand.ScrollToStart), new("scrollToEndOfDocument:"u8, TextCommand.ScrollToEnd),
                new("centerSelectionInVisibleArea:"u8, TextCommand.CenterCaret),
                new("deleteBackward:"u8, TextCommand.DeleteBackward), new("deleteBackwardByDecomposingPreviousCharacter:"u8, TextCommand.DeleteBackward),
                new("deleteForward:"u8, TextCommand.DeleteForward),
                new("deleteWordBackward:"u8, TextCommand.DeleteWordBackward), new("deleteWordForward:"u8, TextCommand.DeleteWordForward),
                new("deleteToBeginningOfLine:"u8, TextCommand.DeleteToLineStart), new("deleteToEndOfLine:"u8, TextCommand.DeleteToLineEnd),
                new("deleteToBeginningOfParagraph:"u8, TextCommand.DeleteToParagraphStart), new("deleteToEndOfParagraph:"u8, TextCommand.DeleteToParagraphEnd),
                new("deleteToMark:"u8, TextCommand.DeleteToMark), new("setMark:"u8, TextCommand.SetMark),
                new("selectToMark:"u8, TextCommand.SelectToMark), new("swapWithMark:"u8, TextCommand.SwapWithMark),
                new("yank:"u8, TextCommand.Yank), new("transpose:"u8, TextCommand.Transpose),
                new("insertNewline:"u8, TextCommand.InsertLineBreak), new("insertLineBreak:"u8, TextCommand.InsertLineBreak),
                new("insertParagraphSeparator:"u8, TextCommand.InsertLineBreak), new("insertNewlineIgnoringFieldEditor:"u8, TextCommand.InsertLineBreak),
                new("selectAll:"u8, TextCommand.SelectAll), new("selectWord:"u8, TextCommand.SelectWord),
                new("selectLine:"u8, TextCommand.SelectLine), new("selectParagraph:"u8, TextCommand.SelectParagraph),
                new("uppercaseWord:"u8, TextCommand.UppercaseWord), new("lowercaseWord:"u8, TextCommand.LowercaseWord),
                new("capitalizeWord:"u8, TextCommand.CapitalizeWord),
                new("copy:"u8, TextCommand.Copy), new("cut:"u8, TextCommand.Cut), new("paste:"u8, TextCommand.Paste),
                new("pasteAsPlainText:"u8, TextCommand.Paste), new("delete:"u8, TextCommand.DeleteSelection),
                new("undo:"u8, TextCommand.Undo), new("redo:"u8, TextCommand.Redo),
            ];
        }

        public override bool TryMap(nint selector, out TextCommand command, out bool extend)
        {
            foreach (Entry entry in _entries)
            {
                if (entry.Selector == selector)
                {
                    command = entry.Command;
                    extend = entry.Extend;
                    return true;
                }
            }

            command = TextCommand.None;
            extend = false;
            return false;
        }

        private readonly struct Entry(ReadOnlySpan<byte> name, TextCommand command, bool extend = false)
        {
            public readonly nint Selector = ObjC.Sel(name);
            public readonly TextCommand Command = command;
            public readonly bool Extend = extend;
        }
    }
}
