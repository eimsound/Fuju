using Fuju.Platform;

namespace Fuju.Testing;

/// <summary>The physical keys that give logical keys on a US keyboard layout, for simulated key events.</summary>
public static class KeyCodes
{
    /// <summary>
    /// The physical key that produces a logical key on a US layout: letters, digits, punctuation, and the named keys
    /// (editing, navigation, modifiers, F1 to F12). <see cref="KeyCode.Unidentified"/> for any other.
    /// </summary>
    public static KeyCode Of(Key key)
    {
        if (!key.IsCharacter)
        {
            return key.Named switch
            {
                NamedKey.Enter => KeyCode.Enter,
                NamedKey.Tab => KeyCode.Tab,
                NamedKey.Escape => KeyCode.Escape,
                NamedKey.Backspace => KeyCode.Backspace,
                NamedKey.Delete => KeyCode.Delete,
                NamedKey.Insert => KeyCode.Insert,
                NamedKey.ArrowLeft => KeyCode.ArrowLeft,
                NamedKey.ArrowRight => KeyCode.ArrowRight,
                NamedKey.ArrowUp => KeyCode.ArrowUp,
                NamedKey.ArrowDown => KeyCode.ArrowDown,
                NamedKey.Home => KeyCode.Home,
                NamedKey.End => KeyCode.End,
                NamedKey.PageUp => KeyCode.PageUp,
                NamedKey.PageDown => KeyCode.PageDown,
                NamedKey.Shift => KeyCode.ShiftLeft,
                NamedKey.Control => KeyCode.ControlLeft,
                NamedKey.Alt => KeyCode.AltLeft,
                NamedKey.Meta => KeyCode.MetaLeft,
                NamedKey.CapsLock => KeyCode.CapsLock,
                NamedKey.ContextMenu => KeyCode.ContextMenu,
                NamedKey.F1 => KeyCode.F1,
                NamedKey.F2 => KeyCode.F2,
                NamedKey.F3 => KeyCode.F3,
                NamedKey.F4 => KeyCode.F4,
                NamedKey.F5 => KeyCode.F5,
                NamedKey.F6 => KeyCode.F6,
                NamedKey.F7 => KeyCode.F7,
                NamedKey.F8 => KeyCode.F8,
                NamedKey.F9 => KeyCode.F9,
                NamedKey.F10 => KeyCode.F10,
                NamedKey.F11 => KeyCode.F11,
                NamedKey.F12 => KeyCode.F12,
                _ => KeyCode.Unidentified,
            };
        }

        int c = key.CodePoint;
        if (c is >= 'a' and <= 'z')
            return (KeyCode)((int)KeyCode.KeyA + c - 'a');
        if (c is >= 'A' and <= 'Z')
            return (KeyCode)((int)KeyCode.KeyA + c - 'A');
        if (c is >= '0' and <= '9')
            return (KeyCode)((int)KeyCode.Digit0 + c - '0');
        return c switch
        {
            ' ' => KeyCode.Space,
            '/' or '?' => KeyCode.Slash,
            '=' or '+' => KeyCode.Equal,
            '-' or '_' => KeyCode.Minus,
            '.' or '>' => KeyCode.Period,
            ',' or '<' => KeyCode.Comma,
            ';' or ':' => KeyCode.Semicolon,
            '\'' or '"' => KeyCode.Quote,
            '[' or '{' => KeyCode.BracketLeft,
            ']' or '}' => KeyCode.BracketRight,
            '\\' or '|' => KeyCode.Backslash,
            '`' or '~' => KeyCode.Backquote,
            '!' => KeyCode.Digit1,
            '@' => KeyCode.Digit2,
            '#' => KeyCode.Digit3,
            '$' => KeyCode.Digit4,
            '%' => KeyCode.Digit5,
            '^' => KeyCode.Digit6,
            '&' => KeyCode.Digit7,
            '*' => KeyCode.Digit8,
            '(' => KeyCode.Digit9,
            ')' => KeyCode.Digit0,
            _ => KeyCode.Unidentified,
        };
    }
}
