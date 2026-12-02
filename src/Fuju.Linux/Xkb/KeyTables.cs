using Fuju.Platform;

namespace Fuju.Linux.Xkb;

/// <summary>
/// Linux key codes (<c>linux/input-event-codes.h</c>, what Wayland sends; X11 key codes are the same plus 8) to
/// physical <see cref="KeyCode"/>s, and keysyms (<c>xkbcommon-keysyms.h</c>) to <see cref="NamedKey"/>s. The pairings
/// are those of the W3C UI Events code and key tables, which list the Linux codes and X11 keysyms beside each value.
/// </summary>
internal static class KeyTables
{
    /// <summary>The physical key of a Linux key code (an X11 or XKB key code minus 8).</summary>
    public static KeyCode Code(uint linuxCode) => linuxCode switch
    {
        1 => KeyCode.Escape,
        2 => KeyCode.Digit1, 3 => KeyCode.Digit2, 4 => KeyCode.Digit3, 5 => KeyCode.Digit4, 6 => KeyCode.Digit5,
        7 => KeyCode.Digit6, 8 => KeyCode.Digit7, 9 => KeyCode.Digit8, 10 => KeyCode.Digit9, 11 => KeyCode.Digit0,
        12 => KeyCode.Minus, 13 => KeyCode.Equal, 14 => KeyCode.Backspace, 15 => KeyCode.Tab,
        16 => KeyCode.KeyQ, 17 => KeyCode.KeyW, 18 => KeyCode.KeyE, 19 => KeyCode.KeyR, 20 => KeyCode.KeyT,
        21 => KeyCode.KeyY, 22 => KeyCode.KeyU, 23 => KeyCode.KeyI, 24 => KeyCode.KeyO, 25 => KeyCode.KeyP,
        26 => KeyCode.BracketLeft, 27 => KeyCode.BracketRight, 28 => KeyCode.Enter, 29 => KeyCode.ControlLeft,
        30 => KeyCode.KeyA, 31 => KeyCode.KeyS, 32 => KeyCode.KeyD, 33 => KeyCode.KeyF, 34 => KeyCode.KeyG,
        35 => KeyCode.KeyH, 36 => KeyCode.KeyJ, 37 => KeyCode.KeyK, 38 => KeyCode.KeyL,
        39 => KeyCode.Semicolon, 40 => KeyCode.Quote, 41 => KeyCode.Backquote, 42 => KeyCode.ShiftLeft, 43 => KeyCode.Backslash,
        44 => KeyCode.KeyZ, 45 => KeyCode.KeyX, 46 => KeyCode.KeyC, 47 => KeyCode.KeyV, 48 => KeyCode.KeyB,
        49 => KeyCode.KeyN, 50 => KeyCode.KeyM, 51 => KeyCode.Comma, 52 => KeyCode.Period, 53 => KeyCode.Slash,
        54 => KeyCode.ShiftRight, 55 => KeyCode.NumpadMultiply, 56 => KeyCode.AltLeft, 57 => KeyCode.Space, 58 => KeyCode.CapsLock,
        59 => KeyCode.F1, 60 => KeyCode.F2, 61 => KeyCode.F3, 62 => KeyCode.F4, 63 => KeyCode.F5,
        64 => KeyCode.F6, 65 => KeyCode.F7, 66 => KeyCode.F8, 67 => KeyCode.F9, 68 => KeyCode.F10,
        69 => KeyCode.NumLock, 70 => KeyCode.ScrollLock,
        71 => KeyCode.Numpad7, 72 => KeyCode.Numpad8, 73 => KeyCode.Numpad9, 74 => KeyCode.NumpadSubtract,
        75 => KeyCode.Numpad4, 76 => KeyCode.Numpad5, 77 => KeyCode.Numpad6, 78 => KeyCode.NumpadAdd,
        79 => KeyCode.Numpad1, 80 => KeyCode.Numpad2, 81 => KeyCode.Numpad3, 82 => KeyCode.Numpad0, 83 => KeyCode.NumpadDecimal,
        86 => KeyCode.IntlBackslash, 87 => KeyCode.F11, 88 => KeyCode.F12, 89 => KeyCode.IntlRo,
        // Katakana (90) and Hiragana (91): the contract has no Lang3/Lang4; W3C gives KanaMode to the key that toggles both.
        90 => KeyCode.KanaMode, 91 => KeyCode.KanaMode,
        92 => KeyCode.Convert, 93 => KeyCode.KanaMode, 94 => KeyCode.NonConvert, 95 => KeyCode.NumpadComma,
        96 => KeyCode.NumpadEnter, 97 => KeyCode.ControlRight, 98 => KeyCode.NumpadDivide, 99 => KeyCode.PrintScreen,
        100 => KeyCode.AltRight, 102 => KeyCode.Home, 103 => KeyCode.ArrowUp, 104 => KeyCode.PageUp,
        105 => KeyCode.ArrowLeft, 106 => KeyCode.ArrowRight, 107 => KeyCode.End, 108 => KeyCode.ArrowDown,
        109 => KeyCode.PageDown, 110 => KeyCode.Insert, 111 => KeyCode.Delete,
        113 => KeyCode.AudioVolumeMute, 114 => KeyCode.AudioVolumeDown, 115 => KeyCode.AudioVolumeUp, 116 => KeyCode.Power,
        117 => KeyCode.NumpadEqual, 119 => KeyCode.Pause, 121 => KeyCode.NumpadComma,
        122 => KeyCode.Lang1, 123 => KeyCode.Lang2, 124 => KeyCode.IntlYen,
        125 => KeyCode.MetaLeft, 126 => KeyCode.MetaRight, 127 => KeyCode.ContextMenu,
        128 => KeyCode.BrowserStop, 138 => KeyCode.Help, 139 => KeyCode.ContextMenu, 140 => KeyCode.LaunchApp2,
        142 => KeyCode.Sleep, 143 => KeyCode.WakeUp, 155 => KeyCode.LaunchMail, 156 => KeyCode.BrowserFavorites,
        157 => KeyCode.LaunchApp1, 158 => KeyCode.BrowserBack, 159 => KeyCode.BrowserForward, 161 => KeyCode.Eject,
        163 => KeyCode.MediaTrackNext, 164 => KeyCode.MediaPlayPause, 165 => KeyCode.MediaTrackPrevious, 166 => KeyCode.MediaStop,
        172 => KeyCode.BrowserHome, 173 => KeyCode.BrowserRefresh,
        183 => KeyCode.F13, 184 => KeyCode.F14, 185 => KeyCode.F15, 186 => KeyCode.F16, 187 => KeyCode.F17, 188 => KeyCode.F18,
        189 => KeyCode.F19, 190 => KeyCode.F20, 191 => KeyCode.F21, 192 => KeyCode.F22, 193 => KeyCode.F23, 194 => KeyCode.F24,
        217 => KeyCode.BrowserSearch, 226 => KeyCode.MediaSelect, 464 => KeyCode.Fn,
        _ => KeyCode.Unidentified,
    };


    /// <summary>
    /// The named key of a keysym, <see cref="NamedKey.Character"/> for one that produces a character, or
    /// <see cref="NamedKey.Unidentified"/>.
    /// </summary>
    public static NamedKey Named(uint keysym)
    {
        // Dead keys: XKB_KEY_dead_grave (0xfe50) to XKB_KEY_dead_greek (0xfe8c) and the later lowercase/capital
        // schwa range up to 0xfe93.
        if (keysym is >= 0xfe50 and <= 0xfe93)
            return NamedKey.Dead;
        // Function keys F1 (0xffbe) to F24 (0xffd5).
        if (keysym is >= 0xffbe and <= 0xffd5)
            return (NamedKey)((int)NamedKey.F1 + (int)(keysym - 0xffbe));

        return keysym switch
        {
            0xff08 => NamedKey.Backspace,
            0xff09 or 0xfe20 => NamedKey.Tab, // Tab, ISO_Left_Tab (Shift+Tab)
            0xff0b => NamedKey.Clear,
            0xff0d or 0xff8d => NamedKey.Enter, // Return, KP_Enter
            0xff13 => NamedKey.Pause,
            0xff14 => NamedKey.ScrollLock,
            0xff1b => NamedKey.Escape,
            0xff20 => NamedKey.Compose, // Multi_key
            0xff21 => NamedKey.Convert, // Kanji
            0xff22 => NamedKey.NonConvert, // Muhenkan
            0xff23 => NamedKey.Convert, // Henkan_Mode
            0xff25 or 0xff26 or 0xff27 => NamedKey.KanaMode, // Hiragana, Katakana, Hiragana_Katakana
            0xff2f or 0xff30 => NamedKey.Eisu, // Eisu_Shift, Eisu_toggle
            0xff31 => NamedKey.HangulMode, // Hangul
            0xff34 => NamedKey.HanjaMode, // Hangul_Hanja
            0xff7e => NamedKey.ModeChange, // Mode_switch
            0xff50 or 0xff95 => NamedKey.Home,
            0xff51 or 0xff96 => NamedKey.ArrowLeft,
            0xff52 or 0xff97 => NamedKey.ArrowUp,
            0xff53 or 0xff98 => NamedKey.ArrowRight,
            0xff54 or 0xff99 => NamedKey.ArrowDown,
            0xff55 or 0xff9a => NamedKey.PageUp,
            0xff56 or 0xff9b => NamedKey.PageDown,
            0xff57 or 0xff9c => NamedKey.End,
            0xff61 => NamedKey.PrintScreen,
            0xff63 or 0xff9e => NamedKey.Insert,
            0xff67 => NamedKey.ContextMenu, // Menu
            0xff6a => NamedKey.Help,
            0xff6b => NamedKey.Pause, // Break
            0xff7f => NamedKey.NumLock,
            0xff9f or 0xffff => NamedKey.Delete, // KP_Delete, Delete
            0xff9d => NamedKey.Clear, // KP_Begin
            0xffe1 or 0xffe2 => NamedKey.Shift,
            0xffe3 or 0xffe4 => NamedKey.Control,
            0xffe5 => NamedKey.CapsLock,
            0xffe7 or 0xffe8 or 0xffeb or 0xffec => NamedKey.Meta, // Meta_L/R, Super_L/R
            0xffe9 or 0xffea => NamedKey.Alt,
            0xfe03 => NamedKey.AltGraph, // ISO_Level3_Shift
            0x1008ff11 => NamedKey.AudioVolumeDown,
            0x1008ff12 => NamedKey.AudioVolumeMute,
            0x1008ff13 => NamedKey.AudioVolumeUp,
            0x1008ff14 => NamedKey.MediaPlayPause,
            0x1008ff15 => NamedKey.MediaStop,
            0x1008ff16 => NamedKey.MediaTrackPrevious,
            0x1008ff17 => NamedKey.MediaTrackNext,
            0x1008ff18 => NamedKey.BrowserHome,
            0x1008ff19 => NamedKey.LaunchMail,
            0x1008ff1b => NamedKey.BrowserSearch,
            0x1008ff26 => NamedKey.BrowserBack,
            0x1008ff27 => NamedKey.BrowserForward,
            0x1008ff28 => NamedKey.BrowserStop,
            0x1008ff29 => NamedKey.BrowserRefresh,
            0x1008ff2a => NamedKey.Power,
            0x1008ff2b => NamedKey.WakeUp,
            0x1008ff2c => NamedKey.Eject,
            0x1008ff2f => NamedKey.Standby,
            0x1008ff30 => NamedKey.BrowserFavorites,
            0x1008ff5d => NamedKey.LaunchApplication1, // XF86Explorer
            0x1008ff1d => NamedKey.LaunchApplication2, // XF86Calculator
            _ => NamedKey.Unidentified,
        };
    }

    /// <summary>
    /// The spacing character a dead key stands for, shown while a dead-key sequence is composed (as the accent alone
    /// would be typed); zero for keysyms without one.
    /// </summary>
    public static char DeadKeyCharacter(uint keysym) => keysym switch
    {
        0xfe50 => '`',      // dead_grave
        0xfe51 => '´', // dead_acute
        0xfe52 => '^',      // dead_circumflex
        0xfe53 => '~',      // dead_tilde
        0xfe54 => '¯', // dead_macron
        0xfe55 => '˘', // dead_breve
        0xfe56 => '˙', // dead_abovedot
        0xfe57 => '¨', // dead_diaeresis
        0xfe58 => '˚', // dead_abovering
        0xfe59 => '˝', // dead_doubleacute
        0xfe5a => 'ˇ', // dead_caron
        0xfe5b => '¸', // dead_cedilla
        0xfe5c => '˛', // dead_ogonek
        0xfe5d => 'ͺ', // dead_iota
        0xfe60 => '.', // dead_belowdot
        0xfe63 => '/',      // dead_stroke
        _ => '\0',
    };
}
