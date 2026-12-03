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

    /// <summary>The command's title, for a system that does not name it itself.</summary>
    string TitleOf(TextCommand command);

    /// <summary>Runs a command the user picked. The menu has closed.</summary>
    void Perform(TextCommand command);

    /// <summary>The menu went by itself: the user tapped elsewhere.</summary>
    void OnDismissed();
}
