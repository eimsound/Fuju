using Fuju.Platform;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// Translates Win32 key messages: scan codes to physical <see cref="KeyCode"/>s, virtual keys to named keys,
/// the thread's key state to <see cref="KeyModifiers"/>, and the keyboard layout's characters to a logical
/// <see cref="Key"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Physical keys</b> come from the scan code in bits 16 to 23 of a key message's <c>LPARAM</c>, with
/// <c>0xE0</c> in front when bit 24 (the extended-key flag) is set, mapped as the W3C <c>code</c> table maps
/// Windows scan codes. A message without a scan code (one a program posted with only a virtual key) gets the
/// scan code the layout gives the virtual key. <c>NumLock</c>, <c>Pause</c> and <c>PrintScreen</c>, whose scan
/// codes Windows reports inconsistently, are identified by their virtual key.
/// </para>
/// <para>
/// <b>Logical keys.</b> Keys that never produce characters are named from their virtual key. For the others
/// the layout is asked (<c>ToUnicodeEx</c> with the flag that leaves the keyboard state alone) what the key
/// produces with the current <c>Shift</c>, Caps Lock and <c>AltGr</c> state. While <c>Control</c> or the Windows
/// key is held (and the press is not <c>AltGr</c>), it is asked again without <c>Control</c>, <c>Alt</c> and the
/// Windows key, which gives the shortcut character (<c>c</c> for <c>Control</c>+<c>C</c>); on a layout whose
/// letter keys produce no Latin letters, a letter key's shortcut character is the Latin letter of its virtual
/// key, which is what Windows' own accelerators match. A dead key is recognised by the <c>WM_DEADCHAR</c> that
/// <c>TranslateMessage</c> has already queued for it (asking the layout again would combine the dead key with
/// itself), or by the layout when nothing was translated.
/// </para>
/// </remarks>
internal static unsafe class Win32Keys
{
    /// <summary><c>ToUnicodeEx</c> flag (Windows 10 1607 and later): the keyboard state, including a pending dead key, is not changed.</summary>
    private const uint NoStateChange = 0x4;

    private const int LangJapanese = 0x11;
    private const int LangKorean = 0x12;

    /// <summary>The physical key of each scan code without the extended flag, indexed by the code; 0x00 to 0x7F.</summary>
    /// <remarks>
    /// Bytes, because a wider element type compiles to <c>RuntimeHelpers.CreateSpan</c>, which the unoptimised JIT
    /// (Debug builds, Hot Reload) calls on every key event, allocating each time. Every <see cref="KeyCode"/> fits.
    /// </remarks>
    private static ReadOnlySpan<byte> Codes =>
    [
        // 0x00
        (byte)KeyCode.Unidentified, (byte)KeyCode.Escape, (byte)KeyCode.Digit1, (byte)KeyCode.Digit2,
        (byte)KeyCode.Digit3, (byte)KeyCode.Digit4, (byte)KeyCode.Digit5, (byte)KeyCode.Digit6,
        (byte)KeyCode.Digit7, (byte)KeyCode.Digit8, (byte)KeyCode.Digit9, (byte)KeyCode.Digit0,
        (byte)KeyCode.Minus, (byte)KeyCode.Equal, (byte)KeyCode.Backspace, (byte)KeyCode.Tab,
        // 0x10
        (byte)KeyCode.KeyQ, (byte)KeyCode.KeyW, (byte)KeyCode.KeyE, (byte)KeyCode.KeyR,
        (byte)KeyCode.KeyT, (byte)KeyCode.KeyY, (byte)KeyCode.KeyU, (byte)KeyCode.KeyI,
        (byte)KeyCode.KeyO, (byte)KeyCode.KeyP, (byte)KeyCode.BracketLeft, (byte)KeyCode.BracketRight,
        (byte)KeyCode.Enter, (byte)KeyCode.ControlLeft, (byte)KeyCode.KeyA, (byte)KeyCode.KeyS,
        // 0x20
        (byte)KeyCode.KeyD, (byte)KeyCode.KeyF, (byte)KeyCode.KeyG, (byte)KeyCode.KeyH,
        (byte)KeyCode.KeyJ, (byte)KeyCode.KeyK, (byte)KeyCode.KeyL, (byte)KeyCode.Semicolon,
        (byte)KeyCode.Quote, (byte)KeyCode.Backquote, (byte)KeyCode.ShiftLeft, (byte)KeyCode.Backslash,
        (byte)KeyCode.KeyZ, (byte)KeyCode.KeyX, (byte)KeyCode.KeyC, (byte)KeyCode.KeyV,
        // 0x30
        (byte)KeyCode.KeyB, (byte)KeyCode.KeyN, (byte)KeyCode.KeyM, (byte)KeyCode.Comma,
        (byte)KeyCode.Period, (byte)KeyCode.Slash, (byte)KeyCode.ShiftRight, (byte)KeyCode.NumpadMultiply,
        (byte)KeyCode.AltLeft, (byte)KeyCode.Space, (byte)KeyCode.CapsLock, (byte)KeyCode.F1,
        (byte)KeyCode.F2, (byte)KeyCode.F3, (byte)KeyCode.F4, (byte)KeyCode.F5,
        // 0x40
        (byte)KeyCode.F6, (byte)KeyCode.F7, (byte)KeyCode.F8, (byte)KeyCode.F9,
        (byte)KeyCode.F10, (byte)KeyCode.Pause, (byte)KeyCode.ScrollLock, (byte)KeyCode.Numpad7,
        (byte)KeyCode.Numpad8, (byte)KeyCode.Numpad9, (byte)KeyCode.NumpadSubtract, (byte)KeyCode.Numpad4,
        (byte)KeyCode.Numpad5, (byte)KeyCode.Numpad6, (byte)KeyCode.NumpadAdd, (byte)KeyCode.Numpad1,
        // 0x50
        (byte)KeyCode.Numpad2, (byte)KeyCode.Numpad3, (byte)KeyCode.Numpad0, (byte)KeyCode.NumpadDecimal,
        (byte)KeyCode.PrintScreen, (byte)KeyCode.Unidentified, (byte)KeyCode.IntlBackslash, (byte)KeyCode.F11,
        (byte)KeyCode.F12, (byte)KeyCode.NumpadEqual, (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified,
        (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified,
        // 0x60
        (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified,
        (byte)KeyCode.F13, (byte)KeyCode.F14, (byte)KeyCode.F15, (byte)KeyCode.F16,
        (byte)KeyCode.F17, (byte)KeyCode.F18, (byte)KeyCode.F19, (byte)KeyCode.F20,
        (byte)KeyCode.F21, (byte)KeyCode.F22, (byte)KeyCode.F23, (byte)KeyCode.Unidentified,
        // 0x70
        (byte)KeyCode.KanaMode, (byte)KeyCode.Lang2, (byte)KeyCode.Lang1, (byte)KeyCode.IntlRo,
        (byte)KeyCode.Unidentified, (byte)KeyCode.Unidentified, (byte)KeyCode.F24, (byte)KeyCode.Unidentified,
        (byte)KeyCode.Unidentified, (byte)KeyCode.Convert, (byte)KeyCode.Unidentified, (byte)KeyCode.NonConvert,
        (byte)KeyCode.Unidentified, (byte)KeyCode.IntlYen, (byte)KeyCode.NumpadComma, (byte)KeyCode.Unidentified,
    ];

    /// <summary>The scan code of a key message, with <c>0xE000</c> added for extended keys; zero if the message has none.</summary>
    internal static int ScanCode(nint lParam) =>
        (int)((lParam >> 16) & 0xFF) | ((lParam & (1 << 24)) != 0 ? 0xE000 : 0);

    /// <summary>The scan code the layout gives a virtual key, in the form <see cref="ScanCode"/> returns.</summary>
    internal static int ScanCodeOf(int virtualKey, nint layout)
    {
        uint code = User32.MapVirtualKeyExW((uint)virtualKey, User32.MAPVK_VK_TO_VSC_EX, layout);
        // MAPVK_VK_TO_VSC_EX writes extended codes as 0xE0nn (or 0xE1nn for Pause).
        return (code & 0xFF00) == 0xE000 ? (int)code : (int)(code & 0xFF);
    }

    /// <summary>The physical key of a key message.</summary>
    internal static KeyCode Code(int virtualKey, int scanCode)
    {
        switch (virtualKey)
        {
            case User32.VK_NUMLOCK:
                return KeyCode.NumLock;
            case User32.VK_PAUSE:
            case 0x03: // VK_CANCEL: Control+Pause.
                return KeyCode.Pause;
            case User32.VK_SNAPSHOT:
                return KeyCode.PrintScreen;
        }

        if (scanCode < 0x80)
            return (KeyCode)Codes[scanCode];
        return scanCode switch
        {
            0xE010 => KeyCode.MediaTrackPrevious,
            0xE019 => KeyCode.MediaTrackNext,
            0xE01C => KeyCode.NumpadEnter,
            0xE01D => KeyCode.ControlRight,
            0xE020 => KeyCode.AudioVolumeMute,
            0xE021 => KeyCode.LaunchApp2,
            0xE022 => KeyCode.MediaPlayPause,
            0xE024 => KeyCode.MediaStop,
            0xE02E => KeyCode.AudioVolumeDown,
            0xE030 => KeyCode.AudioVolumeUp,
            0xE032 => KeyCode.BrowserHome,
            0xE035 => KeyCode.NumpadDivide,
            0xE037 => KeyCode.PrintScreen,
            0xE038 => KeyCode.AltRight,
            0xE045 => KeyCode.NumLock,
            0xE046 => KeyCode.Pause,
            0xE047 => KeyCode.Home,
            0xE048 => KeyCode.ArrowUp,
            0xE049 => KeyCode.PageUp,
            0xE04B => KeyCode.ArrowLeft,
            0xE04D => KeyCode.ArrowRight,
            0xE04F => KeyCode.End,
            0xE050 => KeyCode.ArrowDown,
            0xE051 => KeyCode.PageDown,
            0xE052 => KeyCode.Insert,
            0xE053 => KeyCode.Delete,
            0xE05B => KeyCode.MetaLeft,
            0xE05C => KeyCode.MetaRight,
            0xE05D => KeyCode.ContextMenu,
            0xE05E => KeyCode.Power,
            0xE05F => KeyCode.Sleep,
            0xE063 => KeyCode.WakeUp,
            0xE065 => KeyCode.BrowserSearch,
            0xE066 => KeyCode.BrowserFavorites,
            0xE067 => KeyCode.BrowserRefresh,
            0xE068 => KeyCode.BrowserStop,
            0xE069 => KeyCode.BrowserForward,
            0xE06A => KeyCode.BrowserBack,
            0xE06B => KeyCode.LaunchApp1,
            0xE06C => KeyCode.LaunchMail,
            0xE06D => KeyCode.MediaSelect,
            0xE0F1 => KeyCode.Lang2,
            0xE0F2 => KeyCode.Lang1,
            _ => KeyCode.Unidentified,
        };
    }

    /// <summary>
    /// The named key a virtual key always means, whatever the layout's characters; <see cref="NamedKey.Character"/>
    /// for keys whose meaning comes from the layout.
    /// </summary>
    /// <param name="virtualKey">The virtual key.</param>
    /// <param name="layout">The keyboard layout, whose language decides the meaning of the input method keys.</param>
    /// <param name="altGraph">Whether a right <c>Alt</c> press is the layout's <c>AltGr</c>.</param>
    internal static NamedKey Named(int virtualKey, nint layout, bool altGraph)
    {
        if (virtualKey >= User32.VK_F1 && virtualKey <= User32.VK_F24)
            return (NamedKey)((int)NamedKey.F1 + (virtualKey - User32.VK_F1));
        int language = (int)(layout & 0x3FF);
        return virtualKey switch
        {
            User32.VK_BACK => NamedKey.Backspace,
            User32.VK_TAB => NamedKey.Tab,
            User32.VK_CLEAR => NamedKey.Clear,
            User32.VK_RETURN => NamedKey.Enter,
            User32.VK_SHIFT or User32.VK_LSHIFT or User32.VK_RSHIFT => NamedKey.Shift,
            User32.VK_CONTROL or User32.VK_LCONTROL or User32.VK_RCONTROL => NamedKey.Control,
            User32.VK_MENU or User32.VK_LMENU or User32.VK_RMENU => altGraph ? NamedKey.AltGraph : NamedKey.Alt,
            User32.VK_PAUSE or 0x03 => NamedKey.Pause,
            User32.VK_CAPITAL => NamedKey.CapsLock,
            User32.VK_KANA => language == LangKorean ? NamedKey.HangulMode : NamedKey.KanaMode,
            User32.VK_HANJA => language == LangKorean ? NamedKey.HanjaMode : NamedKey.Unidentified,
            User32.VK_ESCAPE => NamedKey.Escape,
            User32.VK_CONVERT => NamedKey.Convert,
            User32.VK_NONCONVERT => NamedKey.NonConvert,
            User32.VK_MODECHANGE => NamedKey.ModeChange,
            User32.VK_PRIOR => NamedKey.PageUp,
            User32.VK_NEXT => NamedKey.PageDown,
            User32.VK_END => NamedKey.End,
            User32.VK_HOME => NamedKey.Home,
            User32.VK_LEFT => NamedKey.ArrowLeft,
            User32.VK_UP => NamedKey.ArrowUp,
            User32.VK_RIGHT => NamedKey.ArrowRight,
            User32.VK_DOWN => NamedKey.ArrowDown,
            User32.VK_SNAPSHOT => NamedKey.PrintScreen,
            User32.VK_INSERT => NamedKey.Insert,
            User32.VK_DELETE => NamedKey.Delete,
            User32.VK_HELP => NamedKey.Help,
            User32.VK_LWIN or User32.VK_RWIN => NamedKey.Meta,
            User32.VK_APPS => NamedKey.ContextMenu,
            User32.VK_SLEEP => NamedKey.Standby,
            User32.VK_NUMLOCK => NamedKey.NumLock,
            User32.VK_SCROLL => NamedKey.ScrollLock,
            User32.VK_BROWSER_BACK => NamedKey.BrowserBack,
            User32.VK_BROWSER_FORWARD => NamedKey.BrowserForward,
            User32.VK_BROWSER_REFRESH => NamedKey.BrowserRefresh,
            User32.VK_BROWSER_STOP => NamedKey.BrowserStop,
            User32.VK_BROWSER_SEARCH => NamedKey.BrowserSearch,
            User32.VK_BROWSER_FAVORITES => NamedKey.BrowserFavorites,
            User32.VK_BROWSER_HOME => NamedKey.BrowserHome,
            User32.VK_VOLUME_MUTE => NamedKey.AudioVolumeMute,
            User32.VK_VOLUME_DOWN => NamedKey.AudioVolumeDown,
            User32.VK_VOLUME_UP => NamedKey.AudioVolumeUp,
            User32.VK_MEDIA_NEXT_TRACK => NamedKey.MediaTrackNext,
            User32.VK_MEDIA_PREV_TRACK => NamedKey.MediaTrackPrevious,
            User32.VK_MEDIA_STOP => NamedKey.MediaStop,
            User32.VK_MEDIA_PLAY_PAUSE => NamedKey.MediaPlayPause,
            User32.VK_LAUNCH_MAIL => NamedKey.LaunchMail,
            User32.VK_LAUNCH_APP1 => NamedKey.LaunchApplication1,
            User32.VK_LAUNCH_APP2 => NamedKey.LaunchApplication2,
            User32.VK_PROCESSKEY => NamedKey.Process,
            // The Japanese input method keys: 英数, カタカナ, ひらがな (VK_DBE_ALPHANUMERIC, _KATAKANA, _HIRAGANA).
            User32.VK_OEM_ATTN => language == LangJapanese ? NamedKey.Eisu : NamedKey.Unidentified,
            User32.VK_OEM_FINISH or User32.VK_OEM_COPY => language == LangJapanese ? NamedKey.KanaMode : NamedKey.Unidentified,
            // VK_PACKET carries a character typed by a program; the character itself arrives as WM_CHAR.
            User32.VK_PACKET => NamedKey.Unidentified,
            // Numpad digits and operators, letters, digits, punctuation, the space bar and the OEM keys: the layout's.
            _ => virtualKey is >= 0x20 and <= 0x5A or >= User32.VK_NUMPAD0 and <= User32.VK_DIVIDE or >= 0xBA and <= 0xF5
                ? NamedKey.Character
                : NamedKey.Unidentified,
        };
    }

    /// <summary>Whether a key's high (down) bit is set in <c>GetKeyState</c>.</summary>
    internal static bool IsDown(int virtualKey) => User32.GetKeyState(virtualKey) < 0;

    /// <summary>Whether a key's toggle bit is set in <c>GetKeyState</c>.</summary>
    internal static bool IsToggled(int virtualKey) => (User32.GetKeyState(virtualKey) & 1) != 0;

    /// <summary>The modifiers and lock states of the thread's key state for the message being processed.</summary>
    internal static KeyModifiers Modifiers()
    {
        KeyModifiers modifiers = KeyModifiers.None;
        if (IsDown(User32.VK_SHIFT))
            modifiers |= KeyModifiers.Shift;
        if (IsDown(User32.VK_CONTROL))
            modifiers |= KeyModifiers.Control;
        if (IsDown(User32.VK_MENU))
            modifiers |= KeyModifiers.Alt;
        if (IsDown(User32.VK_LWIN) || IsDown(User32.VK_RWIN))
            modifiers |= KeyModifiers.Meta;
        return modifiers | Locks();
    }

    /// <summary>Caps Lock and Num Lock.</summary>
    internal static KeyModifiers Locks()
    {
        KeyModifiers modifiers = KeyModifiers.None;
        if (IsToggled(User32.VK_CAPITAL))
            modifiers |= KeyModifiers.CapsLock;
        if (IsToggled(User32.VK_NUMLOCK))
            modifiers |= KeyModifiers.NumLock;
        return modifiers;
    }

    /// <summary>
    /// The modifiers for a modifier key's own event: <see cref="Modifiers"/>, with the key itself counted
    /// while it goes down and not while it comes up (unless its twin on the other side is still held).
    /// </summary>
    internal static KeyModifiers ForModifierKey(KeyCode code, KeyEventKind kind, KeyModifiers modifiers)
    {
        (KeyModifiers flag, int twin) = code switch
        {
            KeyCode.ShiftLeft => (KeyModifiers.Shift, User32.VK_RSHIFT),
            KeyCode.ShiftRight => (KeyModifiers.Shift, User32.VK_LSHIFT),
            KeyCode.ControlLeft => (KeyModifiers.Control, User32.VK_RCONTROL),
            KeyCode.ControlRight => (KeyModifiers.Control, User32.VK_LCONTROL),
            KeyCode.AltLeft => (KeyModifiers.Alt, User32.VK_RMENU),
            KeyCode.AltRight => (KeyModifiers.Alt, User32.VK_LMENU),
            KeyCode.MetaLeft => (KeyModifiers.Meta, User32.VK_RWIN),
            KeyCode.MetaRight => (KeyModifiers.Meta, User32.VK_LWIN),
            _ => (KeyModifiers.None, 0),
        };
        if (flag == KeyModifiers.None)
            return modifiers;
        if (kind == KeyEventKind.Down)
            return modifiers | flag;
        return IsDown(twin) ? modifiers | flag : modifiers & ~flag;
    }

    /// <summary>The logical key of a key that produces characters (<see cref="Named"/> returned <see cref="NamedKey.Character"/>).</summary>
    /// <param name="virtualKey">The virtual key.</param>
    /// <param name="scanCode">Its scan code, as <see cref="ScanCode"/> returns it.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <param name="altGraph">Whether <c>AltGr</c> is held (so <c>Control</c>+<c>Alt</c> is not a shortcut).</param>
    /// <param name="dead">Whether the press is already known to be a dead key.</param>
    /// <param name="layout">The keyboard layout.</param>
    internal static Key Character(int virtualKey, int scanCode, KeyModifiers modifiers, bool altGraph, bool dead, nint layout)
    {
        if (dead)
            return Key.FromNamed(NamedKey.Dead);
        byte* state = stackalloc byte[256];
        if (User32.GetKeyboardState(state) == 0)
            new Span<byte>(state, 256).Clear();
        return Character(virtualKey, scanCode, modifiers, altGraph, state, layout);
    }

    /// <summary>The logical key of a character key with a given key state (256 bytes, as <c>GetKeyboardState</c> fills it), which is changed.</summary>
    internal static Key Character(int virtualKey, int scanCode, KeyModifiers modifiers, bool altGraph, byte* state, nint layout)
    {
        bool shortcut = (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 && !altGraph;
        int codePoint;
        if (!shortcut)
        {
            codePoint = Translate(virtualKey, scanCode, state, layout);
            if (codePoint == -1)
                return Key.FromNamed(NamedKey.Dead);
            if (codePoint > 0)
                return Key.FromCodePoint(codePoint);
        }

        // The shortcut character: Shift and the locks still apply; Control, Alt and the Windows key do not.
        state[User32.VK_CONTROL] = state[User32.VK_LCONTROL] = state[User32.VK_RCONTROL] = 0;
        state[User32.VK_MENU] = state[User32.VK_LMENU] = state[User32.VK_RMENU] = 0;
        state[User32.VK_LWIN] = state[User32.VK_RWIN] = 0;
        codePoint = Translate(virtualKey, scanCode, state, layout);
        bool letterKey = virtualKey is >= 'A' and <= 'Z';
        if (letterKey && !(codePoint is >= 'a' and <= 'z' or >= 'A' and <= 'Z'))
        {
            // A layout without Latin letters: the letter of the virtual key, as accelerators match it.
            bool upper = (state[User32.VK_SHIFT] & 0x80) != 0;
            return Key.FromCodePoint(upper ? virtualKey : virtualKey + ('a' - 'A'));
        }

        if (codePoint == -1)
            return Key.FromNamed(NamedKey.Dead);
        return codePoint > 0 ? Key.FromCodePoint(codePoint) : Key.FromNamed(NamedKey.Unidentified);
    }

    /// <summary>
    /// What the layout produces for a key with a key state, without changing the keyboard state: the first
    /// character as a scalar value, -1 for a dead key, 0 for nothing (or a control character).
    /// </summary>
    private static int Translate(int virtualKey, int scanCode, byte* state, nint layout)
    {
        char* buffer = stackalloc char[8];
        int count = User32.ToUnicodeEx((uint)virtualKey, (uint)(scanCode & 0xFF), state, buffer, 8, NoStateChange, layout);
        if (count < 0)
            return -1;
        if (count == 0)
            return 0;
        int codePoint = buffer[0];
        if (char.IsHighSurrogate(buffer[0]) && count > 1 && char.IsLowSurrogate(buffer[1]))
            codePoint = char.ConvertToUtf32(buffer[0], buffer[1]);
        else if (char.IsSurrogate(buffer[0]))
            codePoint = 0xFFFD;
        return codePoint < 0x20 || codePoint == 0x7F ? 0 : codePoint;
    }
}
