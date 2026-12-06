using Fuju.Platform;

namespace Fuju.Editing;

/// <summary>One entry of a key binding table: a key with exactly these modifiers runs a command.</summary>
internal readonly struct EditBinding
{
    public EditBinding(NamedKey key, KeyModifiers modifiers, TextCommand command, bool extends = false)
    {
        Named = key;
        Character = (char)0;
        Modifiers = modifiers;
        Command = command;
        Extends = extends;
    }

    public EditBinding(char character, KeyModifiers modifiers, TextCommand command, bool extends = false)
    {
        Named = NamedKey.Character;
        Character = char.ToLowerInvariant(character);
        Modifiers = modifiers;
        Command = command;
        Extends = extends;
    }

    public NamedKey Named { get; }

    public char Character { get; }

    public KeyModifiers Modifiers { get; }

    public TextCommand Command { get; }

    /// <summary>Whether the command extends the selection rather than moving the caret.</summary>
    public bool Extends { get; }
}

/// <summary>
/// The editing keys of one platform's text fields. The core picks the table from the platform's primary modifier:
/// <c>Command</c> means macOS conventions (<see cref="Mac"/>), which iOS and the web on Apple systems share,
/// <c>Control</c> Windows' (<see cref="Windows"/>), which Linux, Android and the web elsewhere share.
/// </summary>
/// <remarks>
/// A movement bound without <c>Shift</c> is also bound with it, extending the selection. Keys that produce text are
/// not in the tables; they arrive as text input.
/// </remarks>
internal sealed class EditingKeyBindings
{
    private static EditingKeyBindings? s_windows;
    private static EditingKeyBindings? s_mac;
    private readonly EditBinding[] _bindings;

    private EditingKeyBindings(EditBinding[] bindings, bool isMac)
    {
        _bindings = bindings;
        IsMac = isMac;
    }

    /// <summary>Whether these are macOS conventions, which also decide some behaviour beyond keys (Up on the first line goes to the start).</summary>
    public bool IsMac { get; }

    public ReadOnlySpan<EditBinding> Bindings => _bindings;

    /// <summary>The table for a platform whose shortcuts use <paramref name="primary"/>.</summary>
    public static EditingKeyBindings For(KeyModifiers primary) => primary == KeyModifiers.Meta ? Mac : Windows;

    /// <summary>The Windows text box keys (also used on Linux, Android and the web outside Apple systems).</summary>
    public static EditingKeyBindings Windows => s_windows ??= new EditingKeyBindings(WithShift(
    [
        new(NamedKey.ArrowLeft, KeyModifiers.None, TextCommand.MoveLeft),
        new(NamedKey.ArrowRight, KeyModifiers.None, TextCommand.MoveRight),
        new(NamedKey.ArrowLeft, KeyModifiers.Control, TextCommand.MoveWordLeft),
        new(NamedKey.ArrowRight, KeyModifiers.Control, TextCommand.MoveWordRight),
        new(NamedKey.ArrowUp, KeyModifiers.None, TextCommand.MoveUp),
        new(NamedKey.ArrowDown, KeyModifiers.None, TextCommand.MoveDown),
        new(NamedKey.ArrowUp, KeyModifiers.Control, TextCommand.MoveParagraphStart),
        new(NamedKey.ArrowDown, KeyModifiers.Control, TextCommand.MoveParagraphEnd),
        new(NamedKey.Home, KeyModifiers.None, TextCommand.MoveLineStart),
        new(NamedKey.End, KeyModifiers.None, TextCommand.MoveLineEnd),
        new(NamedKey.Home, KeyModifiers.Control, TextCommand.MoveDocumentStart),
        new(NamedKey.End, KeyModifiers.Control, TextCommand.MoveDocumentEnd),
        new(NamedKey.PageUp, KeyModifiers.None, TextCommand.MovePageUp),
        new(NamedKey.PageDown, KeyModifiers.None, TextCommand.MovePageDown),
    ],
    [
        new(NamedKey.Backspace, KeyModifiers.None, TextCommand.DeleteBackward),
        new(NamedKey.Backspace, KeyModifiers.Shift, TextCommand.DeleteBackward),
        new(NamedKey.Delete, KeyModifiers.None, TextCommand.DeleteForward),
        new(NamedKey.Backspace, KeyModifiers.Control, TextCommand.DeleteWordBackward),
        new(NamedKey.Delete, KeyModifiers.Control, TextCommand.DeleteWordForward),
        new('a', KeyModifiers.Control, TextCommand.SelectAll),
        new('c', KeyModifiers.Control, TextCommand.Copy),
        new(NamedKey.Insert, KeyModifiers.Control, TextCommand.Copy),
        new('x', KeyModifiers.Control, TextCommand.Cut),
        new(NamedKey.Delete, KeyModifiers.Shift, TextCommand.Cut),
        new('v', KeyModifiers.Control, TextCommand.Paste),
        new(NamedKey.Insert, KeyModifiers.Shift, TextCommand.Paste),
        new('z', KeyModifiers.Control, TextCommand.Undo),
        new(NamedKey.Backspace, KeyModifiers.Alt, TextCommand.Undo),
        new('y', KeyModifiers.Control, TextCommand.Redo),
        new('z', KeyModifiers.Control | KeyModifiers.Shift, TextCommand.Redo),
        new(NamedKey.Enter, KeyModifiers.None, TextCommand.InsertLineBreak),
        new(NamedKey.Enter, KeyModifiers.Shift, TextCommand.InsertLineBreak),
    ]), isMac: false);

    /// <summary>The macOS text field keys (<c>NSStandardKeyBindingResponding</c>'s defaults, Emacs keys included).</summary>
    public static EditingKeyBindings Mac => s_mac ??= new EditingKeyBindings(WithShift(
    [
        new(NamedKey.ArrowLeft, KeyModifiers.None, TextCommand.MoveLeft),
        new(NamedKey.ArrowRight, KeyModifiers.None, TextCommand.MoveRight),
        new(NamedKey.ArrowLeft, KeyModifiers.Alt, TextCommand.MoveWordStartLeft),
        new(NamedKey.ArrowRight, KeyModifiers.Alt, TextCommand.MoveWordEndRight),
        new(NamedKey.ArrowLeft, KeyModifiers.Meta, TextCommand.MoveLineStart),
        new(NamedKey.ArrowRight, KeyModifiers.Meta, TextCommand.MoveLineEnd),
        new(NamedKey.ArrowUp, KeyModifiers.None, TextCommand.MoveUp),
        new(NamedKey.ArrowDown, KeyModifiers.None, TextCommand.MoveDown),
        new(NamedKey.ArrowUp, KeyModifiers.Alt, TextCommand.MoveParagraphStart),
        new(NamedKey.ArrowDown, KeyModifiers.Alt, TextCommand.MoveParagraphEnd),
        new(NamedKey.ArrowUp, KeyModifiers.Meta, TextCommand.MoveDocumentStart),
        new(NamedKey.ArrowDown, KeyModifiers.Meta, TextCommand.MoveDocumentEnd),
        new(NamedKey.Home, KeyModifiers.None, TextCommand.MoveDocumentStart),
        new(NamedKey.End, KeyModifiers.None, TextCommand.MoveDocumentEnd),
        new(NamedKey.PageUp, KeyModifiers.None, TextCommand.MovePageUp),
        new(NamedKey.PageDown, KeyModifiers.None, TextCommand.MovePageDown),
        new('a', KeyModifiers.Control, TextCommand.MoveParagraphStart),
        new('e', KeyModifiers.Control, TextCommand.MoveParagraphEnd),
        new('b', KeyModifiers.Control, TextCommand.MoveLeft),
        new('f', KeyModifiers.Control, TextCommand.MoveRight),
        new('p', KeyModifiers.Control, TextCommand.MoveUp),
        new('n', KeyModifiers.Control, TextCommand.MoveDown),
    ],
    [
        new(NamedKey.Backspace, KeyModifiers.None, TextCommand.DeleteBackward),
        new(NamedKey.Backspace, KeyModifiers.Shift, TextCommand.DeleteBackward),
        new(NamedKey.Delete, KeyModifiers.None, TextCommand.DeleteForward),
        new(NamedKey.Backspace, KeyModifiers.Alt, TextCommand.DeleteWordBackward),
        new(NamedKey.Delete, KeyModifiers.Alt, TextCommand.DeleteWordForward),
        new(NamedKey.Backspace, KeyModifiers.Meta, TextCommand.DeleteToLineStart),
        new('h', KeyModifiers.Control, TextCommand.DeleteBackward),
        new('d', KeyModifiers.Control, TextCommand.DeleteForward),
        new('k', KeyModifiers.Control, TextCommand.DeleteToParagraphEnd),
        new('a', KeyModifiers.Meta, TextCommand.SelectAll),
        new('c', KeyModifiers.Meta, TextCommand.Copy),
        new('x', KeyModifiers.Meta, TextCommand.Cut),
        new('v', KeyModifiers.Meta, TextCommand.Paste),
        new('z', KeyModifiers.Meta, TextCommand.Undo),
        new('z', KeyModifiers.Meta | KeyModifiers.Shift, TextCommand.Redo),
        new(NamedKey.Enter, KeyModifiers.None, TextCommand.InsertLineBreak),
        new(NamedKey.Enter, KeyModifiers.Shift, TextCommand.InsertLineBreak),
        new(NamedKey.Enter, KeyModifiers.Alt, TextCommand.InsertLineBreak),
    ]), isMac: true);

    /// <summary>Finds the binding for a key press, if any.</summary>
    public bool TryMatch(in KeyEvent keyEvent, out EditBinding binding)
    {
        const KeyModifiers Held = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;
        KeyModifiers modifiers = keyEvent.Modifiers & Held;
        Key key = keyEvent.Key;
        char character = key.IsCharacter && key.CodePoint < 0x10000 ? char.ToLowerInvariant((char)key.CodePoint) : '\0';
        foreach (EditBinding b in _bindings)
        {
            if (b.Modifiers != modifiers || b.Named != key.Named)
                continue;
            if (b.Named == NamedKey.Character && b.Character != character)
                continue;
            binding = b;
            return true;
        }

        binding = default;
        return false;
    }

    /// <summary>The movements, each also with <c>Shift</c> (extending), followed by the other bindings.</summary>
    private static EditBinding[] WithShift(EditBinding[] movements, EditBinding[] others)
    {
        var all = new EditBinding[(movements.Length * 2) + others.Length];
        int n = 0;
        foreach (EditBinding m in movements)
        {
            all[n++] = m;
            all[n++] = m.Named == NamedKey.Character
                ? new EditBinding(m.Character, m.Modifiers | KeyModifiers.Shift, m.Command, extends: true)
                : new EditBinding(m.Named, m.Modifiers | KeyModifiers.Shift, m.Command, extends: true);
        }

        others.CopyTo(all, n);
        return all;
    }
}
