using System.Text;
using Fuju.Platform;
using AndroidKeycode = Android.Views.Keycode;
using AndroidKeyEvent = Android.Views.KeyEvent;
using AndroidKeyCharacterMap = Android.Views.KeyCharacterMap;
using AndroidMetaKeyStates = Android.Views.MetaKeyStates;

namespace Fuju.Android.Input;

/// <summary>
/// Translates Android <see cref="AndroidKeyEvent"/> values to <see cref="KeyEvent"/>, <see cref="KeyCode"/>,
/// <see cref="Key"/> and <see cref="KeyModifiers"/>.
/// </summary>
internal static class AndroidKeyMap
{
    internal static KeyEvent Translate(AndroidKeyEvent ev, KeyEventKind kind)
    {
        KeyModifiers modifiers = Modifiers(ev.MetaState, ev.KeyCode, kind);
        KeyCode code = Code(ev.KeyCode);
        Key logicalKey = LogicalKey(ev, modifiers);
        return new KeyEvent(kind, code, logicalKey, modifiers, ev.RepeatCount > 0);
    }

    internal static KeyModifiers Modifiers(AndroidMetaKeyStates metaState, AndroidKeycode keyCode = AndroidKeycode.Unknown, KeyEventKind kind = KeyEventKind.Up)
    {
        int bits = (int)metaState;
        KeyModifiers modifiers = KeyModifiers.None;
        if ((bits & (int)AndroidMetaKeyStates.ShiftOn) != 0)
            modifiers |= KeyModifiers.Shift;
        if ((bits & (int)AndroidMetaKeyStates.CtrlOn) != 0)
            modifiers |= KeyModifiers.Control;
        if ((bits & (int)AndroidMetaKeyStates.AltOn) != 0)
            modifiers |= KeyModifiers.Alt;
        if ((bits & (int)AndroidMetaKeyStates.MetaOn) != 0)
            modifiers |= KeyModifiers.Meta;
        if ((bits & (int)AndroidMetaKeyStates.CapsLockOn) != 0)
            modifiers |= KeyModifiers.CapsLock;
        if ((bits & (int)AndroidMetaKeyStates.NumLockOn) != 0)
            modifiers |= KeyModifiers.NumLock;

        if (kind == KeyEventKind.Down)
        {
            modifiers |= (int)keyCode switch
            {
                (int)AndroidKeycode.ShiftLeft or (int)AndroidKeycode.ShiftRight => KeyModifiers.Shift,
                (int)AndroidKeycode.CtrlLeft or (int)AndroidKeycode.CtrlRight => KeyModifiers.Control,
                (int)AndroidKeycode.AltLeft or (int)AndroidKeycode.AltRight => KeyModifiers.Alt,
                (int)AndroidKeycode.MetaLeft or (int)AndroidKeycode.MetaRight => KeyModifiers.Meta,
                _ => KeyModifiers.None,
            };
        }

        return modifiers;
    }

    internal static KeyCode Code(AndroidKeycode keyCode)
    {
        int code = (int)keyCode;
        if (code is >= (int)AndroidKeycode.A and <= (int)AndroidKeycode.Z)
            return (KeyCode)((int)KeyCode.KeyA + (code - (int)AndroidKeycode.A));
        if (code is >= (int)AndroidKeycode.Num0 and <= (int)AndroidKeycode.Num9)
            return (KeyCode)((int)KeyCode.Digit0 + (code - (int)AndroidKeycode.Num0));
        if (code is >= (int)AndroidKeycode.Numpad0 and <= (int)AndroidKeycode.Numpad9)
            return (KeyCode)((int)KeyCode.Numpad0 + (code - (int)AndroidKeycode.Numpad0));
        if (code is >= (int)AndroidKeycode.F1 and <= (int)AndroidKeycode.F12)
            return (KeyCode)((int)KeyCode.F1 + (code - (int)AndroidKeycode.F1));

        return code switch
        {
            (int)AndroidKeycode.Del => KeyCode.Backspace,
            (int)AndroidKeycode.ForwardDel => KeyCode.Delete,
            (int)AndroidKeycode.Enter => KeyCode.Enter,
            (int)AndroidKeycode.NumpadEnter => KeyCode.NumpadEnter,
            (int)AndroidKeycode.Tab => KeyCode.Tab,
            (int)AndroidKeycode.Space => KeyCode.Space,
            (int)AndroidKeycode.Escape => KeyCode.Escape,
            (int)AndroidKeycode.CapsLock => KeyCode.CapsLock,
            (int)AndroidKeycode.NumLock => KeyCode.NumLock,
            (int)AndroidKeycode.ScrollLock => KeyCode.ScrollLock,
            (int)AndroidKeycode.Insert => KeyCode.Insert,
            (int)AndroidKeycode.MoveHome => KeyCode.Home,
            (int)AndroidKeycode.MoveEnd => KeyCode.End,
            (int)AndroidKeycode.PageUp => KeyCode.PageUp,
            (int)AndroidKeycode.PageDown => KeyCode.PageDown,
            (int)AndroidKeycode.DpadLeft => KeyCode.ArrowLeft,
            (int)AndroidKeycode.DpadRight => KeyCode.ArrowRight,
            (int)AndroidKeycode.DpadUp => KeyCode.ArrowUp,
            (int)AndroidKeycode.DpadDown => KeyCode.ArrowDown,
            (int)AndroidKeycode.ShiftLeft => KeyCode.ShiftLeft,
            (int)AndroidKeycode.ShiftRight => KeyCode.ShiftRight,
            (int)AndroidKeycode.CtrlLeft => KeyCode.ControlLeft,
            (int)AndroidKeycode.CtrlRight => KeyCode.ControlRight,
            (int)AndroidKeycode.AltLeft => KeyCode.AltLeft,
            (int)AndroidKeycode.AltRight => KeyCode.AltRight,
            (int)AndroidKeycode.MetaLeft => KeyCode.MetaLeft,
            (int)AndroidKeycode.MetaRight => KeyCode.MetaRight,
            (int)AndroidKeycode.Function => KeyCode.Fn,
            (int)AndroidKeycode.Minus => KeyCode.Minus,
            (int)AndroidKeycode.Equals => KeyCode.Equal,
            (int)AndroidKeycode.LeftBracket => KeyCode.BracketLeft,
            (int)AndroidKeycode.RightBracket => KeyCode.BracketRight,
            (int)AndroidKeycode.Backslash => KeyCode.Backslash,
            (int)AndroidKeycode.Semicolon => KeyCode.Semicolon,
            (int)AndroidKeycode.Apostrophe => KeyCode.Quote,
            (int)AndroidKeycode.Grave => KeyCode.Backquote,
            (int)AndroidKeycode.Comma => KeyCode.Comma,
            (int)AndroidKeycode.Period => KeyCode.Period,
            (int)AndroidKeycode.Slash => KeyCode.Slash,
            (int)AndroidKeycode.NumpadDivide => KeyCode.NumpadDivide,
            (int)AndroidKeycode.NumpadMultiply => KeyCode.NumpadMultiply,
            (int)AndroidKeycode.NumpadSubtract => KeyCode.NumpadSubtract,
            (int)AndroidKeycode.NumpadAdd => KeyCode.NumpadAdd,
            (int)AndroidKeycode.NumpadDot => KeyCode.NumpadDecimal,
            (int)AndroidKeycode.NumpadComma => KeyCode.NumpadComma,
            (int)AndroidKeycode.NumpadEquals => KeyCode.NumpadEqual,
            (int)AndroidKeycode.Sysrq => KeyCode.PrintScreen,
            (int)AndroidKeycode.Break => KeyCode.Pause,
            (int)AndroidKeycode.VolumeUp => KeyCode.AudioVolumeUp,
            (int)AndroidKeycode.VolumeDown => KeyCode.AudioVolumeDown,
            (int)AndroidKeycode.VolumeMute => KeyCode.AudioVolumeMute,
            (int)AndroidKeycode.MediaPlayPause => KeyCode.MediaPlayPause,
            (int)AndroidKeycode.MediaStop => KeyCode.MediaStop,
            (int)AndroidKeycode.MediaNext => KeyCode.MediaTrackNext,
            (int)AndroidKeycode.MediaPrevious => KeyCode.MediaTrackPrevious,
            (int)AndroidKeycode.Power => KeyCode.Power,
            (int)AndroidKeycode.Back => KeyCode.BrowserBack,
            (int)AndroidKeycode.Forward => KeyCode.BrowserForward,
            (int)AndroidKeycode.Menu => KeyCode.ContextMenu,
            _ => KeyCode.Unidentified,
        };
    }

    internal static NamedKey Named(AndroidKeycode keyCode) => (int)keyCode switch
    {
        (int)AndroidKeycode.Enter or (int)AndroidKeycode.NumpadEnter => NamedKey.Enter,
        (int)AndroidKeycode.Tab => NamedKey.Tab,
        (int)AndroidKeycode.Escape => NamedKey.Escape,
        (int)AndroidKeycode.Del => NamedKey.Backspace,
        (int)AndroidKeycode.ForwardDel => NamedKey.Delete,
        (int)AndroidKeycode.Insert => NamedKey.Insert,
        (int)AndroidKeycode.MoveHome => NamedKey.Home,
        (int)AndroidKeycode.MoveEnd => NamedKey.End,
        (int)AndroidKeycode.PageUp => NamedKey.PageUp,
        (int)AndroidKeycode.PageDown => NamedKey.PageDown,
        (int)AndroidKeycode.DpadLeft => NamedKey.ArrowLeft,
        (int)AndroidKeycode.DpadRight => NamedKey.ArrowRight,
        (int)AndroidKeycode.DpadUp => NamedKey.ArrowUp,
        (int)AndroidKeycode.DpadDown => NamedKey.ArrowDown,
        (int)AndroidKeycode.DpadCenter => NamedKey.Enter,
        (int)AndroidKeycode.ShiftLeft or (int)AndroidKeycode.ShiftRight => NamedKey.Shift,
        (int)AndroidKeycode.CtrlLeft or (int)AndroidKeycode.CtrlRight => NamedKey.Control,
        (int)AndroidKeycode.AltLeft or (int)AndroidKeycode.AltRight => NamedKey.Alt,
        (int)AndroidKeycode.MetaLeft or (int)AndroidKeycode.MetaRight => NamedKey.Meta,
        (int)AndroidKeycode.CapsLock => NamedKey.CapsLock,
        (int)AndroidKeycode.NumLock => NamedKey.NumLock,
        (int)AndroidKeycode.ScrollLock => NamedKey.ScrollLock,
        (int)AndroidKeycode.Function => NamedKey.Fn,
        (int)AndroidKeycode.Sysrq => NamedKey.PrintScreen,
        (int)AndroidKeycode.Break => NamedKey.Pause,
        (int)AndroidKeycode.Menu => NamedKey.ContextMenu,
        (int)AndroidKeycode.Back => NamedKey.BrowserBack,
        (int)AndroidKeycode.Forward => NamedKey.BrowserForward,
        (int)AndroidKeycode.VolumeUp => NamedKey.AudioVolumeUp,
        (int)AndroidKeycode.VolumeDown => NamedKey.AudioVolumeDown,
        (int)AndroidKeycode.VolumeMute => NamedKey.AudioVolumeMute,
        (int)AndroidKeycode.MediaPlayPause => NamedKey.MediaPlayPause,
        (int)AndroidKeycode.MediaStop => NamedKey.MediaStop,
        (int)AndroidKeycode.MediaNext => NamedKey.MediaTrackNext,
        (int)AndroidKeycode.MediaPrevious => NamedKey.MediaTrackPrevious,
        (int)AndroidKeycode.Power => NamedKey.Power,
        >= (int)AndroidKeycode.F1 and <= (int)AndroidKeycode.F12 => (NamedKey)((int)NamedKey.F1 + ((int)keyCode - (int)AndroidKeycode.F1)),
        _ => NamedKey.Character,
    };

    private static Key LogicalKey(AndroidKeyEvent ev, KeyModifiers modifiers)
    {
        NamedKey named = Named(ev.KeyCode);
        if (named != NamedKey.Character)
            return Key.FromNamed(named);

        // When Control or Meta is held, Android's GetUnicodeChar(MetaState) suppresses or strips the character;
        // read the key's unmodified or Shift character for shortcut matching instead.
        int unicode;
        if ((modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            AndroidMetaKeyStates shortcutMeta = (modifiers & KeyModifiers.Shift) != 0 ? AndroidMetaKeyStates.ShiftOn : AndroidMetaKeyStates.None;
            unicode = ev.GetUnicodeChar(shortcutMeta);
        }
        else
        {
            unicode = ev.GetUnicodeChar(ev.MetaState);
        }

        if ((unicode & unchecked((int)0x80000000)) != 0)
            return Key.FromNamed(NamedKey.Dead);

        unicode &= AndroidKeyCharacterMap.CombiningAccentMask;
        if (unicode >= 0x20 && unicode != 0x7F && Rune.IsValid(unicode))
            return Key.FromCodePoint(unicode);

        int code = (int)ev.KeyCode;
        if ((modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && code is >= (int)AndroidKeycode.A and <= (int)AndroidKeycode.Z)
        {
            int letter = ((modifiers & KeyModifiers.Shift) != 0 ? 'A' : 'a') + (code - (int)AndroidKeycode.A);
            return Key.FromCodePoint(letter);
        }

        return Key.FromNamed(NamedKey.Unidentified);
    }
}
