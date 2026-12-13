using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>
/// What a test window does with a key press it interprets (<see cref="TestOptions.InterpretsKeys"/>): the selectors of
/// AppKit's standard key bindings (<c>StandardKeyBinding.dict</c>), as <see cref="TextCommand"/>s, sent through
/// <see cref="IWindowEvents.OnTextCommand"/> as a Mac's window sends what <c>interpretKeyEvents:</c> makes of a press.
/// </summary>
/// <remarks>
/// A press bound to two selectors sends both, in order (<c>Option</c>+<c>Up</c>: back a character, then to the paragraph's
/// start). Selectors that are not editing commands (<c>insertTab:</c>, <c>cancelOperation:</c>) send nothing, so the press
/// goes on up the tree. Keys that type text are left alone: as on the test platform's other keys, text arrives only through
/// <see cref="TestWindow.Type"/>.
/// </remarks>
internal static class SystemKeyBindings
{
    private readonly struct Binding(NamedKey key, char character, KeyModifiers modifiers, TextCommand first, TextCommand second, bool extend)
    {
        public readonly NamedKey Key = key;
        public readonly char Character = character;
        public readonly KeyModifiers Modifiers = modifiers;
        public readonly TextCommand First = first;
        public readonly TextCommand Second = second;
        public readonly bool Extend = extend;
    }

    private static Binding[]? s_bindings;

    /// <summary>Sends the commands bound to a press; returns whether any is bound.</summary>
    public static bool Interpret(in KeyEvent keyEvent, IWindowEvents events)
    {
        const KeyModifiers Held = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;
        KeyModifiers modifiers = keyEvent.Modifiers & Held;
        Key key = keyEvent.Key;
        char character = key.IsCharacter && key.CodePoint < 0x10000 ? char.ToLowerInvariant((char)key.CodePoint) : '\0';
        foreach (Binding b in s_bindings ??= Create())
        {
            if (b.Modifiers != modifiers || b.Key != key.Named || (b.Key == NamedKey.Character && b.Character != character))
                continue;
            events.OnTextCommand(b.First, b.Extend);
            if (b.Second != TextCommand.None)
                events.OnTextCommand(b.Second, b.Extend);
            return true;
        }

        return false;
    }

    private static Binding[] Create()
    {
        const KeyModifiers None = KeyModifiers.None, Shift = KeyModifiers.Shift, Control = KeyModifiers.Control, Alt = KeyModifiers.Alt, Command = KeyModifiers.Meta;
        var list = new List<Binding>(96);

        void Named(NamedKey key, KeyModifiers modifiers, TextCommand command, TextCommand second = TextCommand.None, bool extend = false) =>
            list.Add(new Binding(key, '\0', modifiers, command, second, extend));

        void Letter(char c, KeyModifiers modifiers, TextCommand command, TextCommand second = TextCommand.None, bool extend = false) =>
            list.Add(new Binding(NamedKey.Character, c, modifiers, command, second, extend));

        // A movement and its "AndModifySelection" form with Shift.
        void Move(NamedKey key, KeyModifiers modifiers, TextCommand command)
        {
            Named(key, modifiers, command);
            Named(key, modifiers | Shift, command, extend: true);
        }

        Move(NamedKey.ArrowLeft, None, TextCommand.MoveLeft);
        Move(NamedKey.ArrowRight, None, TextCommand.MoveRight);
        Move(NamedKey.ArrowUp, None, TextCommand.MoveUp);
        Move(NamedKey.ArrowDown, None, TextCommand.MoveDown);
        Move(NamedKey.ArrowLeft, Alt, TextCommand.MoveWordStartLeft);
        Move(NamedKey.ArrowRight, Alt, TextCommand.MoveWordEndRight);
        Move(NamedKey.ArrowLeft, Command, TextCommand.MoveLineStart);
        Move(NamedKey.ArrowRight, Command, TextCommand.MoveLineEnd);
        Move(NamedKey.ArrowUp, Command, TextCommand.MoveDocumentStart);
        Move(NamedKey.ArrowDown, Command, TextCommand.MoveDocumentEnd);
        Named(NamedKey.ArrowUp, Alt, TextCommand.MoveBackward, TextCommand.MoveParagraphStart);
        Named(NamedKey.ArrowDown, Alt, TextCommand.MoveForward, TextCommand.MoveParagraphEnd);
        Named(NamedKey.ArrowUp, Alt | Shift, TextCommand.MoveParagraphStart, extend: true);
        Named(NamedKey.ArrowDown, Alt | Shift, TextCommand.MoveParagraphEnd, extend: true);
        Named(NamedKey.ArrowUp, Control, TextCommand.ScrollPageUp);
        Named(NamedKey.ArrowDown, Control, TextCommand.ScrollPageDown);

        Named(NamedKey.Home, None, TextCommand.ScrollToStart);
        Named(NamedKey.End, None, TextCommand.ScrollToEnd);
        Named(NamedKey.Home, Shift, TextCommand.MoveDocumentStart, extend: true);
        Named(NamedKey.End, Shift, TextCommand.MoveDocumentEnd, extend: true);
        Named(NamedKey.PageUp, None, TextCommand.ScrollPageUp);
        Named(NamedKey.PageDown, None, TextCommand.ScrollPageDown);
        Named(NamedKey.PageUp, Shift, TextCommand.MovePageUp, extend: true);
        Named(NamedKey.PageDown, Shift, TextCommand.MovePageDown, extend: true);
        Named(NamedKey.PageUp, Alt, TextCommand.MovePageUp);
        Named(NamedKey.PageDown, Alt, TextCommand.MovePageDown);

        Named(NamedKey.Backspace, None, TextCommand.DeleteBackward);
        Named(NamedKey.Backspace, Shift, TextCommand.DeleteBackward);
        Named(NamedKey.Backspace, Control, TextCommand.DeleteBackward);
        Named(NamedKey.Backspace, Alt, TextCommand.DeleteWordBackward);
        Named(NamedKey.Backspace, Command, TextCommand.DeleteToLineStart);
        Named(NamedKey.Delete, None, TextCommand.DeleteForward);
        Named(NamedKey.Delete, Alt, TextCommand.DeleteWordForward);
        Named(NamedKey.Delete, Command, TextCommand.DeleteToLineEnd);
        Named(NamedKey.Enter, None, TextCommand.InsertLineBreak);
        Named(NamedKey.Enter, Shift, TextCommand.InsertLineBreak);
        Named(NamedKey.Enter, Alt, TextCommand.InsertLineBreak);
        Named(NamedKey.Enter, Control, TextCommand.InsertLineBreak);

        // The Emacs keys.
        Letter('a', Control, TextCommand.MoveParagraphStart);
        Letter('a', Control | Shift, TextCommand.MoveParagraphStart, extend: true);
        Letter('e', Control, TextCommand.MoveParagraphEnd);
        Letter('e', Control | Shift, TextCommand.MoveParagraphEnd, extend: true);
        Letter('b', Control, TextCommand.MoveBackward);
        Letter('b', Control | Shift, TextCommand.MoveBackward, extend: true);
        Letter('f', Control, TextCommand.MoveForward);
        Letter('f', Control | Shift, TextCommand.MoveForward, extend: true);
        Letter('p', Control, TextCommand.MoveUp);
        Letter('p', Control | Shift, TextCommand.MoveUp, extend: true);
        Letter('n', Control, TextCommand.MoveDown);
        Letter('n', Control | Shift, TextCommand.MoveDown, extend: true);
        Letter('v', Control, TextCommand.MovePageDown);
        Letter('d', Control, TextCommand.DeleteForward);
        Letter('h', Control, TextCommand.DeleteBackward);
        Letter('k', Control, TextCommand.DeleteToParagraphEnd);
        Letter('y', Control, TextCommand.Yank);
        Letter('t', Control, TextCommand.Transpose);
        Letter('o', Control, TextCommand.InsertLineBreak, TextCommand.MoveBackward);
        Letter('l', Control, TextCommand.CenterCaret);
        return [.. list];
    }
}
