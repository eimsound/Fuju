using Fuju.Platform;

namespace Fuju.Editing;

/// <summary>
/// Whose text editing conventions a window follows: which keys edit text, and the few movements that differ beyond
/// the keys. The core takes it from the platform's primary modifier (<see cref="IPlatform.PrimaryModifier"/>):
/// <c>Command</c> means <see cref="Mac"/>, <c>Control</c> means <see cref="Windows"/>.
/// </summary>
public enum TextEditingConvention : byte
{
    /// <summary>
    /// Windows' text boxes, which Linux, Android and the web outside Apple's systems share: a word step to the right
    /// goes to the next word's start, and <c>Up</c> on the first line of a text (or <c>Down</c> on its last) does not move.
    /// </summary>
    Windows,

    /// <summary>
    /// macOS's text views, which iOS with a hardware keyboard and the web on Apple's systems share: a word step to the
    /// right goes to the word's end, and <c>Up</c> on the first line goes to the text's start (<c>Down</c> on the last, to
    /// its end).
    /// </summary>
    Mac,
}

/// <summary>One entry of a <see cref="TextKeyBindings"/> table: a key pressed with exactly these modifiers runs a command.</summary>
public readonly struct TextKeyBinding : IEquatable<TextKeyBinding>
{
    /// <summary>Binds a named key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The modifiers held with it, exactly.</param>
    /// <param name="command">The command it runs.</param>
    /// <param name="extendsSelection">Whether the command, a movement, extends the selection.</param>
    public TextKeyBinding(NamedKey key, KeyModifiers modifiers, TextCommand command, bool extendsSelection = false)
    {
        Key = key;
        Character = '\0';
        Modifiers = modifiers;
        Command = command;
        ExtendsSelection = extendsSelection;
    }

    /// <summary>Binds a character key, whatever its case.</summary>
    /// <param name="character">The character the key types without modifiers.</param>
    /// <param name="modifiers">The modifiers held with it, exactly.</param>
    /// <param name="command">The command it runs.</param>
    /// <param name="extendsSelection">Whether the command, a movement, extends the selection.</param>
    public TextKeyBinding(char character, KeyModifiers modifiers, TextCommand command, bool extendsSelection = false)
    {
        Key = NamedKey.Character;
        Character = char.ToLowerInvariant(character);
        Modifiers = modifiers;
        Command = command;
        ExtendsSelection = extendsSelection;
    }

    /// <summary>The named key, or <see cref="NamedKey.Character"/> for a character key.</summary>
    public NamedKey Key { get; }

    /// <summary>For a character key, the character in lower case; otherwise U+0000.</summary>
    public char Character { get; }

    /// <summary>The modifiers held with the key, exactly.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>The command the key runs.</summary>
    public TextCommand Command { get; }

    /// <summary>Whether the command, a movement, extends the selection rather than moving the caret.</summary>
    public bool ExtendsSelection { get; }

    /// <inheritdoc/>
    public bool Equals(TextKeyBinding other) =>
        Key == other.Key && Character == other.Character && Modifiers == other.Modifiers && Command == other.Command &&
        ExtendsSelection == other.ExtendsSelection;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextKeyBinding other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Key, Character, (int)Modifiers, (int)Command, ExtendsSelection);

    /// <summary>Whether two bindings are equal.</summary>
    public static bool operator ==(TextKeyBinding left, TextKeyBinding right) => left.Equals(right);

    /// <summary>Whether two bindings differ.</summary>
    public static bool operator !=(TextKeyBinding left, TextKeyBinding right) => !left.Equals(right);
}

/// <summary>
/// The editing keys of one convention's text boxes: the table from key presses to <see cref="TextCommand"/>s that
/// <see cref="Input.KeyEventArgs.InterpretEditingKey"/> uses where the system does not interpret keys itself.
/// </summary>
/// <remarks>
/// <para>
/// A movement bound without <c>Shift</c> is also bound with it, extending the selection. Keys that produce text are not
/// in the tables; they arrive as text input.
/// </para>
/// <para>
/// A node that edits text does not normally read a table: it calls <see cref="Input.KeyEventArgs.InterpretEditingKey"/>
/// from its key handler and carries out the commands that arrive through
/// <see cref="Input.ITextInputTarget.OnTextCommand"/>, which is how the system's own key bindings reach it on macOS. A
/// node that only selects (a selectable text) matches the table itself, since the system interprets keys only for an
/// element that takes text.
/// </para>
/// </remarks>
public sealed class TextKeyBindings
{
    private static TextKeyBindings? s_windows;
    private static TextKeyBindings? s_mac;
    private readonly TextKeyBinding[] _bindings;

    private TextKeyBindings(TextKeyBinding[] bindings, TextEditingConvention convention)
    {
        _bindings = bindings;
        Convention = convention;
    }

    /// <summary>The convention whose keys these are.</summary>
    public TextEditingConvention Convention { get; }

    /// <summary>Every binding, movements first, each followed by its form with <c>Shift</c>.</summary>
    public ReadOnlySpan<TextKeyBinding> Bindings => _bindings;

    /// <summary>The table of a convention.</summary>
    public static TextKeyBindings For(TextEditingConvention convention) => convention == TextEditingConvention.Mac ? Mac : Windows;

    /// <summary>Windows' text box keys, which Linux, Android and the web outside Apple's systems share.</summary>
    public static TextKeyBindings Windows => s_windows ??= new TextKeyBindings(WithShift(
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
    ]), TextEditingConvention.Windows);

    /// <summary>
    /// macOS's text view keys (<c>NSStandardKeyBindingResponding</c>'s defaults, Emacs keys included), used where the
    /// system does not interpret keys itself: on iOS with a hardware keyboard and on the web on Apple's systems. On macOS
    /// the system's own key bindings decide instead (see <see cref="Input.KeyEventArgs.InterpretEditingKey"/>); there
    /// <c>Home</c> and <c>End</c> scroll, and here they move to the text's ends.
    /// </summary>
    public static TextKeyBindings Mac => s_mac ??= new TextKeyBindings(WithShift(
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
    ]), TextEditingConvention.Mac);

    /// <summary>Finds the binding for a key press, if there is one.</summary>
    /// <param name="keyEvent">The press. Its <c>Shift</c>, <c>Control</c>, <c>Alt</c> and <c>Meta</c> must match exactly.</param>
    /// <param name="binding">The binding found.</param>
    /// <returns>Whether a binding matched.</returns>
    public bool TryMatch(in KeyEvent keyEvent, out TextKeyBinding binding)
    {
        const KeyModifiers Held = KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;
        KeyModifiers modifiers = keyEvent.Modifiers & Held;
        Key key = keyEvent.Key;
        char character = key.IsCharacter && key.CodePoint < 0x10000 ? char.ToLowerInvariant((char)key.CodePoint) : '\0';
        foreach (TextKeyBinding b in _bindings)
        {
            if (b.Modifiers != modifiers || b.Key != key.Named)
                continue;
            if (b.Key == NamedKey.Character && b.Character != character)
                continue;
            binding = b;
            return true;
        }

        binding = default;
        return false;
    }

    /// <summary>
    /// The commands of the standard Edit menu (select all, copy, cut, paste, undo, redo), which macOS's key bindings do
    /// not hold: a menu item's key equivalent sends them, and without one the table does.
    /// </summary>
    internal static bool IsMenuCommand(TextCommand command) =>
        command is TextCommand.SelectAll or TextCommand.Copy or TextCommand.Cut or TextCommand.Paste or TextCommand.Undo or TextCommand.Redo;

    /// <summary>The movements, each also with <c>Shift</c> (extending), followed by the other bindings.</summary>
    private static TextKeyBinding[] WithShift(TextKeyBinding[] movements, TextKeyBinding[] others)
    {
        var all = new TextKeyBinding[(movements.Length * 2) + others.Length];
        int n = 0;
        foreach (TextKeyBinding m in movements)
        {
            all[n++] = m;
            all[n++] = m.Key == NamedKey.Character
                ? new TextKeyBinding(m.Character, m.Modifiers | KeyModifiers.Shift, m.Command, extendsSelection: true)
                : new TextKeyBinding(m.Key, m.Modifiers | KeyModifiers.Shift, m.Command, extendsSelection: true);
        }

        others.CopyTo(all, n);
        return all;
    }
}
