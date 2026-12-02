extern alias ios;

using System.Text;
using Fuju.Platform;
using ios::UIKit;
using FujuKey = Fuju.Key;
using FujuKeyEvent = Fuju.Platform.KeyEvent;

namespace Fuju.iOS.Input;

/// <summary>
/// Translates UIKit hardware keyboard <see cref="UIKey"/> events (USB HID usages and modifier flags) to
/// <see cref="FujuKeyEvent"/>, <see cref="KeyCode"/>, <see cref="FujuKey"/> and <see cref="KeyModifiers"/>.
/// </summary>
internal static class iOSKeyMap
{
    internal static FujuKeyEvent Translate(UIKey key, KeyEventKind kind)
    {
        int usage = (int)key.KeyCode;
        KeyModifiers modifiers = Modifiers(key.ModifierFlags, usage, kind);
        KeyCode code = Code(usage);
        FujuKey logicalKey = LogicalKey(key, usage, modifiers);
        return new FujuKeyEvent(kind, code, logicalKey, modifiers);
    }

    internal static KeyModifiers Modifiers(UIKeyModifierFlags flags, int usage = 0, KeyEventKind kind = KeyEventKind.Up)
    {
        long bits = (long)flags;
        KeyModifiers modifiers = KeyModifiers.None;
        if ((bits & (long)UIKeyModifierFlags.Shift) != 0)
            modifiers |= KeyModifiers.Shift;
        if ((bits & (long)UIKeyModifierFlags.Control) != 0)
            modifiers |= KeyModifiers.Control;
        if ((bits & (long)UIKeyModifierFlags.Alternate) != 0)
            modifiers |= KeyModifiers.Alt;
        if ((bits & (long)UIKeyModifierFlags.Command) != 0)
            modifiers |= KeyModifiers.Meta;
        if ((bits & (long)UIKeyModifierFlags.AlphaShift) != 0)
            modifiers |= KeyModifiers.CapsLock;

        if (kind == KeyEventKind.Down)
        {
            modifiers |= usage switch
            {
                (int)UIKeyboardHidUsage.KeyboardLeftShift or (int)UIKeyboardHidUsage.KeyboardRightShift => KeyModifiers.Shift,
                (int)UIKeyboardHidUsage.KeyboardLeftControl or (int)UIKeyboardHidUsage.KeyboardRightControl => KeyModifiers.Control,
                (int)UIKeyboardHidUsage.KeyboardLeftAlt or (int)UIKeyboardHidUsage.KeyboardRightAlt => KeyModifiers.Alt,
                (int)UIKeyboardHidUsage.KeyboardLeftGui or (int)UIKeyboardHidUsage.KeyboardRightGui => KeyModifiers.Meta,
                (int)UIKeyboardHidUsage.KeyboardCapsLock => KeyModifiers.CapsLock,
                _ => KeyModifiers.None,
            };
        }

        return modifiers;
    }

    internal static KeyCode Code(int usage)
    {
        if (usage is >= (int)UIKeyboardHidUsage.KeyboardA and <= (int)UIKeyboardHidUsage.KeyboardZ)
            return (KeyCode)((int)KeyCode.KeyA + (usage - (int)UIKeyboardHidUsage.KeyboardA));
        if (usage is >= (int)UIKeyboardHidUsage.Keyboard1 and <= (int)UIKeyboardHidUsage.Keyboard9)
            return (KeyCode)((int)KeyCode.Digit1 + (usage - (int)UIKeyboardHidUsage.Keyboard1));
        if (usage == (int)UIKeyboardHidUsage.Keyboard0)
            return KeyCode.Digit0;
        if (usage is >= (int)UIKeyboardHidUsage.KeyboardF1 and <= (int)UIKeyboardHidUsage.KeyboardF12)
            return (KeyCode)((int)KeyCode.F1 + (usage - (int)UIKeyboardHidUsage.KeyboardF1));

        return usage switch
        {
            (int)UIKeyboardHidUsage.KeyboardReturnOrEnter => KeyCode.Enter,
            (int)UIKeyboardHidUsage.KeyboardEscape => KeyCode.Escape,
            (int)UIKeyboardHidUsage.KeyboardDeleteOrBackspace => KeyCode.Backspace,
            (int)UIKeyboardHidUsage.KeyboardTab => KeyCode.Tab,
            (int)UIKeyboardHidUsage.KeyboardSpacebar => KeyCode.Space,
            (int)UIKeyboardHidUsage.KeyboardHyphen => KeyCode.Minus,
            (int)UIKeyboardHidUsage.KeyboardEqualSign => KeyCode.Equal,
            (int)UIKeyboardHidUsage.KeyboardOpenBracket => KeyCode.BracketLeft,
            (int)UIKeyboardHidUsage.KeyboardCloseBracket => KeyCode.BracketRight,
            (int)UIKeyboardHidUsage.KeyboardBackslash => KeyCode.Backslash,
            (int)UIKeyboardHidUsage.KeyboardSemicolon => KeyCode.Semicolon,
            (int)UIKeyboardHidUsage.KeyboardQuote => KeyCode.Quote,
            (int)UIKeyboardHidUsage.KeyboardGraveAccentAndTilde => KeyCode.Backquote,
            (int)UIKeyboardHidUsage.KeyboardComma => KeyCode.Comma,
            (int)UIKeyboardHidUsage.KeyboardPeriod => KeyCode.Period,
            (int)UIKeyboardHidUsage.KeyboardSlash => KeyCode.Slash,
            (int)UIKeyboardHidUsage.KeyboardCapsLock => KeyCode.CapsLock,
            (int)UIKeyboardHidUsage.KeyboardInsert => KeyCode.Insert,
            (int)UIKeyboardHidUsage.KeyboardHome => KeyCode.Home,
            (int)UIKeyboardHidUsage.KeyboardPageUp => KeyCode.PageUp,
            (int)UIKeyboardHidUsage.KeyboardDeleteForward => KeyCode.Delete,
            (int)UIKeyboardHidUsage.KeyboardEnd => KeyCode.End,
            (int)UIKeyboardHidUsage.KeyboardPageDown => KeyCode.PageDown,
            (int)UIKeyboardHidUsage.KeyboardRightArrow => KeyCode.ArrowRight,
            (int)UIKeyboardHidUsage.KeyboardLeftArrow => KeyCode.ArrowLeft,
            (int)UIKeyboardHidUsage.KeyboardDownArrow => KeyCode.ArrowDown,
            (int)UIKeyboardHidUsage.KeyboardUpArrow => KeyCode.ArrowUp,
            (int)UIKeyboardHidUsage.KeypadNumLock => KeyCode.NumLock,
            (int)UIKeyboardHidUsage.KeypadSlash => KeyCode.NumpadDivide,
            (int)UIKeyboardHidUsage.KeypadAsterisk => KeyCode.NumpadMultiply,
            (int)UIKeyboardHidUsage.KeypadHyphen => KeyCode.NumpadSubtract,
            (int)UIKeyboardHidUsage.KeypadPlus => KeyCode.NumpadAdd,
            (int)UIKeyboardHidUsage.KeypadEnter => KeyCode.NumpadEnter,
            (int)UIKeyboardHidUsage.Keypad0 => KeyCode.Numpad0,
            (int)UIKeyboardHidUsage.KeypadPeriod => KeyCode.NumpadDecimal,
            (int)UIKeyboardHidUsage.KeyboardLeftControl => KeyCode.ControlLeft,
            (int)UIKeyboardHidUsage.KeyboardLeftShift => KeyCode.ShiftLeft,
            (int)UIKeyboardHidUsage.KeyboardLeftAlt => KeyCode.AltLeft,
            (int)UIKeyboardHidUsage.KeyboardLeftGui => KeyCode.MetaLeft,
            (int)UIKeyboardHidUsage.KeyboardRightControl => KeyCode.ControlRight,
            (int)UIKeyboardHidUsage.KeyboardRightShift => KeyCode.ShiftRight,
            (int)UIKeyboardHidUsage.KeyboardRightAlt => KeyCode.AltRight,
            (int)UIKeyboardHidUsage.KeyboardRightGui => KeyCode.MetaRight,
            _ when usage is >= (int)UIKeyboardHidUsage.Keypad1 and <= (int)UIKeyboardHidUsage.Keypad9 =>
                (KeyCode)((int)KeyCode.Numpad1 + (usage - (int)UIKeyboardHidUsage.Keypad1)),
            _ => KeyCode.Unidentified,
        };
    }

    internal static NamedKey Named(int usage) => usage switch
    {
        (int)UIKeyboardHidUsage.KeyboardReturnOrEnter or (int)UIKeyboardHidUsage.KeypadEnter => NamedKey.Enter,
        (int)UIKeyboardHidUsage.KeyboardEscape => NamedKey.Escape,
        (int)UIKeyboardHidUsage.KeyboardDeleteOrBackspace => NamedKey.Backspace,
        (int)UIKeyboardHidUsage.KeyboardTab => NamedKey.Tab,
        (int)UIKeyboardHidUsage.KeyboardCapsLock => NamedKey.CapsLock,
        (int)UIKeyboardHidUsage.KeyboardInsert => NamedKey.Insert,
        (int)UIKeyboardHidUsage.KeyboardHome => NamedKey.Home,
        (int)UIKeyboardHidUsage.KeyboardPageUp => NamedKey.PageUp,
        (int)UIKeyboardHidUsage.KeyboardDeleteForward => NamedKey.Delete,
        (int)UIKeyboardHidUsage.KeyboardEnd => NamedKey.End,
        (int)UIKeyboardHidUsage.KeyboardPageDown => NamedKey.PageDown,
        (int)UIKeyboardHidUsage.KeyboardRightArrow => NamedKey.ArrowRight,
        (int)UIKeyboardHidUsage.KeyboardLeftArrow => NamedKey.ArrowLeft,
        (int)UIKeyboardHidUsage.KeyboardDownArrow => NamedKey.ArrowDown,
        (int)UIKeyboardHidUsage.KeyboardUpArrow => NamedKey.ArrowUp,
        (int)UIKeyboardHidUsage.KeypadNumLock => NamedKey.NumLock,
        (int)UIKeyboardHidUsage.KeyboardLeftControl or (int)UIKeyboardHidUsage.KeyboardRightControl => NamedKey.Control,
        (int)UIKeyboardHidUsage.KeyboardLeftShift or (int)UIKeyboardHidUsage.KeyboardRightShift => NamedKey.Shift,
        (int)UIKeyboardHidUsage.KeyboardLeftAlt or (int)UIKeyboardHidUsage.KeyboardRightAlt => NamedKey.Alt,
        (int)UIKeyboardHidUsage.KeyboardLeftGui or (int)UIKeyboardHidUsage.KeyboardRightGui => NamedKey.Meta,
        _ when usage is >= (int)UIKeyboardHidUsage.KeyboardF1 and <= (int)UIKeyboardHidUsage.KeyboardF12 =>
            (NamedKey)((int)NamedKey.F1 + (usage - (int)UIKeyboardHidUsage.KeyboardF1)),
        _ => NamedKey.Character,
    };

    private static FujuKey LogicalKey(UIKey key, int usage, KeyModifiers modifiers)
    {
        NamedKey named = Named(usage);
        if (named != NamedKey.Character)
            return FujuKey.FromNamed(named);

        string chars = (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0
            ? key.CharactersIgnoringModifiers
            : key.Characters;
        if (string.IsNullOrEmpty(chars))
            return FujuKey.FromNamed(NamedKey.Dead);

        if (Rune.DecodeFromUtf16(chars, out Rune first, out _) != System.Buffers.OperationStatus.Done)
            return FujuKey.FromNamed(NamedKey.Unidentified);

        int codePoint = first.Value;
        if (codePoint < 0x20 || codePoint == 0x7F || codePoint is >= 0xF700 and <= 0xF8FF)
            return FujuKey.FromNamed(NamedKey.Unidentified);

        return FujuKey.FromCodePoint(codePoint);
    }
}
