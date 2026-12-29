using System.Text;
using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// The key chords of a menu bar's entries (<see cref="MenuEntry.Shortcut"/>), found among the entries as a key is
/// pressed, so that a menu made by a function answers with the entries of the moment.
/// </summary>
internal sealed class MenuShortcuts(MenuBarNode bar) : Shortcut
{
    internal override Action? Match(in KeyEvent keyEvent, KeyModifiers primary, bool typing)
    {
        // Letters typed and modifiers pressed on their own run nothing, and are not worth making a menu's entries for.
        const KeyModifiers command = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;
        if (keyEvent.Kind != KeyEventKind.Down ||
            (keyEvent.Key.IsCharacter ? (keyEvent.Modifiers & command) == 0 : WindowInput.IsModifierKey(keyEvent.Key)))
            return null;
        foreach (MenuBarItem item in bar.Items)
        {
            if ((item.IsEnabled is not { } enabled || enabled()) && Find(item.Items, keyEvent, primary, typing, made: false) is { } entry)
                return () => bar.InvokeShortcut(entry);
        }

        return null;
    }

    private static MenuEntry? Find(MenuEntry[] entries, in KeyEvent keyEvent, KeyModifiers primary, bool typing, bool made)
    {
        foreach (MenuEntry entry in entries)
        {
            if (entry is not MenuFlyoutSubItemEntry && (entry.Shortcut is not { } chord || !Applies(chord, keyEvent, primary, typing)))
                continue;
            if (entry.IsEnabled is { } enabled && !enabled())
                continue;
            if (entry is not MenuFlyoutSubItemEntry sub)
                return entry;
            bool makes = sub.ItemsSource is not null;
            if (made && makes)
                continue; // A function's submenus may go on without end: a folder in a folder.
            if (Find(sub.Items, keyEvent, primary, typing, made || makes) is { } inner)
                return inner;
        }

        return null;
    }

    /// <summary>A chord as a menu shows it: the symbols of Apple's menus where Command is the primary modifier, names joined by <c>+</c> elsewhere; null for a key without a name.</summary>
    internal static string? TextOf(KeyChord chord)
    {
        KeyModifiers primary = (App.RunningPlatform ?? WindowHost.Ambient?.Platform)?.PrimaryModifier ?? KeyModifiers.Control;
        bool symbols = primary == KeyModifiers.Meta;
        if (chord.IsPhysical || KeyName(chord.Key) is not { } key)
            return null;
        KeyModifiers modifiers = chord.Resolve(primary);
        var text = new StringBuilder();
        Append(KeyModifiers.Control, "⌃", "Ctrl+");
        Append(KeyModifiers.Alt, "⌥", "Alt+");
        Append(KeyModifiers.Shift, "⇧", "Shift+");
        Append(KeyModifiers.Meta, "⌘", "Meta+");
        return text.Append(key).ToString();

        void Append(KeyModifiers modifier, string symbol, string name)
        {
            if ((modifiers & modifier) != 0)
                text.Append(symbols ? symbol : name);
        }
    }

    private static string? KeyName(Key key)
    {
        if (key.IsCharacter)
            return key.CodePoint == ' ' ? "Space" : char.ConvertFromUtf32(key.CodePoint).ToUpperInvariant();
        if (key.Named is >= NamedKey.F1 and <= NamedKey.F20)
            return "F" + (key.Named - NamedKey.F1 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return key.Named switch
        {
            NamedKey.Enter => "Enter",
            NamedKey.Tab => "Tab",
            NamedKey.Escape => "Esc",
            NamedKey.Backspace => "Backspace",
            NamedKey.Delete => "Del",
            NamedKey.Insert => "Insert",
            NamedKey.Home => "Home",
            NamedKey.End => "End",
            NamedKey.PageUp => "PageUp",
            NamedKey.PageDown => "PageDown",
            NamedKey.ArrowUp => "Up",
            NamedKey.ArrowDown => "Down",
            NamedKey.ArrowLeft => "Left",
            NamedKey.ArrowRight => "Right",
            _ => null,
        };
    }
}
