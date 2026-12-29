namespace Fuju.Platform;

/// <summary>
/// Implemented by a platform window whose system shows the edit menu over text itself (iOS's
/// <c>UIEditMenuInteraction</c>). A text's edit bar, the commands a finger gets on a selection, is then that menu
/// instead of a drawn one: it looks and behaves as the system's own text views' does, and its Paste reads the clipboard
/// without the system's permission prompt, which a drawn Paste cannot. The core finds it by a type test; a platform
/// without it keeps the drawn bar.
/// </summary>
public interface IPlatformEditMenu
{
    /// <summary>
    /// Shows the system's edit menu beside a selection, with the source's commands, replacing one already shown. The
    /// menu runs the command the user picks through <see cref="IEditMenuSource.Perform"/> and reports through
    /// <see cref="IEditMenuSource.OnDismissed"/> when it goes by itself (a tap elsewhere).
    /// </summary>
    /// <param name="around">The selection (or the caret), in logical pixels of the window's content; the menu keeps clear of it.</param>
    /// <param name="source">The commands and where they go.</param>
    void ShowEditMenu(Rect around, IEditMenuSource source);

    /// <summary>Hides the edit menu, if shown, without reporting it to its source.</summary>
    void HideEditMenu();
}

/// <summary>What a system edit menu shows and where its commands go (see <see cref="IPlatformEditMenu"/>).</summary>
public interface IEditMenuSource
{
    /// <summary>
    /// The commands that apply now, in order: <see cref="TextCommand.Cut"/>, <see cref="TextCommand.Copy"/>,
    /// <see cref="TextCommand.Paste"/> and <see cref="TextCommand.SelectAll"/>, which the system shows as its own items.
    /// </summary>
    ReadOnlySpan<TextCommand> EditCommands { get; }

    /// <summary>
    /// Everything the menu shows, in order: the commands of <see cref="EditCommands"/> and, among them, items of the
    /// application's own, which the system shows by their titles and runs through <see cref="PerformItem"/>. Empty from a
    /// source that has only the commands.
    /// </summary>
    ReadOnlySpan<EditMenuItem> EditItems => default;

    /// <summary>Runs an item of the application's own the user picked, by its place in <see cref="EditItems"/>. The menu has closed.</summary>
    /// <param name="index">The item's place.</param>
    void PerformItem(int index)
    {
    }

    /// <summary>The command's title, for a system that does not name it itself.</summary>
    string TitleOf(TextCommand command);

    /// <summary>Runs a command the user picked. The menu has closed.</summary>
    void Perform(TextCommand command);

    /// <summary>The menu went by itself: the user tapped elsewhere.</summary>
    void OnDismissed();
}

/// <summary>An item of a system edit menu: a standard command, or an item of the application's own (see <see cref="IEditMenuSource.EditItems"/>).</summary>
public readonly struct EditMenuItem : IEquatable<EditMenuItem>
{
    private readonly byte _command; // A TextCommand: FUJU0204.

    /// <summary>Creates an item.</summary>
    /// <param name="Command">The standard command, or <see cref="TextCommand.None"/> for an item of the application's own.</param>
    /// <param name="Title">The title.</param>
    public EditMenuItem(TextCommand Command, string Title)
    {
        _command = (byte)Command;
        this.Title = Title;
    }

    /// <summary>The standard command, or <see cref="TextCommand.None"/> for an item of the application's own.</summary>
    public TextCommand Command => (TextCommand)_command;

    /// <summary>The title, in the window's language.</summary>
    public string Title { get; }

    /// <inheritdoc/>
    public bool Equals(EditMenuItem other) => _command == other._command && string.Equals(Title, other.Title, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is EditMenuItem other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_command, Title);

    /// <summary>Whether two items are the same.</summary>
    public static bool operator ==(EditMenuItem left, EditMenuItem right) => left.Equals(right);

    /// <summary>Whether two items differ.</summary>
    public static bool operator !=(EditMenuItem left, EditMenuItem right) => !left.Equals(right);
}
