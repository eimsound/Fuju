using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// Translates AppKit key events: virtual key codes (<c>kVK_*</c> in Carbon's <c>Events.h</c>) to
/// physical <see cref="KeyCode"/>s and named keys, modifier flags to <see cref="KeyModifiers"/>, and the
/// event's characters to a logical <see cref="Key"/>.
/// </summary>
internal static class MacKeys
{
    // NSEventModifierFlags, device-independent.
    internal const nuint FlagCapsLock = 1 << 16;
    internal const nuint FlagShift = 1 << 17;
    internal const nuint FlagControl = 1 << 18;
    internal const nuint FlagOption = 1 << 19;
    internal const nuint FlagCommand = 1 << 20;
    internal const nuint FlagFunction = 1 << 23;

    // The device-dependent bits (NX_DEVICE*KEYMASK in IOKit's IOLLEvent.h) that tell left from right.
    internal const nuint DeviceLeftControl = 0x0001;
    internal const nuint DeviceLeftShift = 0x0002;
    internal const nuint DeviceRightShift = 0x0004;
    internal const nuint DeviceLeftCommand = 0x0008;
    internal const nuint DeviceRightCommand = 0x0010;
    internal const nuint DeviceLeftOption = 0x0020;
    internal const nuint DeviceRightOption = 0x0040;
    internal const nuint DeviceRightControl = 0x2000;

    // Virtual key codes that need special handling.
    internal const ushort VkCapsLock = 0x39;

    /// <summary>The physical key of each virtual key code, indexed by the code; 0x00 to 0x7F.</summary>
    /// <remarks>
    /// Bytes, because a wider element type compiles to <c>RuntimeHelpers.CreateSpan</c>, which the unoptimised JIT
    /// (Debug builds, Hot Reload) calls on every key event, allocating each time. Every <see cref="KeyCode"/> fits.
    /// </remarks>
    private static ReadOnlySpan<byte> Codes =>
    [
        // 0x00
        (byte)KeyCode.KeyA, (byte)KeyCode.KeyS, (byte)KeyCode.KeyD, (byte)KeyCode.KeyF,
        (byte)KeyCode.KeyH, (byte)KeyCode.KeyG, (byte)KeyCode.KeyZ, (byte)KeyCode.KeyX,
        (byte)KeyCode.KeyC, (byte)KeyCode.KeyV, (byte)KeyCode.IntlBackslash, (byte)KeyCode.KeyB,
        (byte)KeyCode.KeyQ, (byte)KeyCode.KeyW, (byte)KeyCode.KeyE, (byte)KeyCode.KeyR,
        // 0x10
        (byte)KeyCode.KeyY, (byte)KeyCode.KeyT, (byte)KeyCode.Digit1, (byte)KeyCode.Digit2,
        (byte)KeyCode.Digit3, (byte)KeyCode.Digit4, (byte)KeyCode.Digit6, (byte)KeyCode.Digit5,
        (byte)KeyCode.Equal, (byte)KeyCode.Digit9, (byte)KeyCode.Digit7, (byte)KeyCode.Minus,
        (byte)KeyCode.Digit8, (byte)KeyCode.Digit0, (byte)KeyCode.BracketRight, (byte)KeyCode.KeyO,
        // 0x20
        (byte)KeyCode.KeyU, (byte)KeyCode.BracketLeft, (byte)KeyCode.KeyI, (byte)KeyCode.KeyP,
        (byte)KeyCode.Enter, (byte)KeyCode.KeyL, (byte)KeyCode.KeyJ, (byte)KeyCode.Quote,
        (byte)KeyCode.KeyK, (byte)KeyCode.Semicolon, (byte)KeyCode.Backslash, (byte)KeyCode.Comma,
        (byte)KeyCode.Slash, (byte)KeyCode.KeyN, (byte)KeyCode.KeyM, (byte)KeyCode.Period,
        // 0x30
        (byte)KeyCode.Tab, (byte)KeyCode.Space, (byte)KeyCode.Backquote, (byte)KeyCode.Backspace,
        (byte)KeyCode.NumpadEnter, (byte)KeyCode.Escape, (byte)KeyCode.MetaRight, (byte)KeyCode.MetaLeft,
        (byte)KeyCode.ShiftLeft, (byte)KeyCode.CapsLock, (byte)KeyCode.AltLeft, (byte)KeyCode.ControlLeft,
        (byte)KeyCode.ShiftRight, (byte)KeyCode.AltRight, (byte)KeyCode.ControlRight, (byte)KeyCode.Fn,
        // 0x40
        (byte)KeyCode.F17, (byte)KeyCode.NumpadDecimal, (byte)KeyCode.Unidentified, (byte)KeyCode.NumpadMultiply,
        (byte)KeyCode.Unidentified, (byte)KeyCode.NumpadAdd, (byte)KeyCode.Unidentified, (byte)KeyCode.NumLock,
        (byte)KeyCode.AudioVolumeUp, (byte)KeyCode.AudioVolumeDown, (byte)KeyCode.AudioVolumeMute, (byte)KeyCode.NumpadDivide,
        (byte)KeyCode.NumpadEnter, (byte)KeyCode.Unidentified, (byte)KeyCode.NumpadSubtract, (byte)KeyCode.F18,
        // 0x50
        (byte)KeyCode.F19, (byte)KeyCode.NumpadEqual, (byte)KeyCode.Numpad0, (byte)KeyCode.Numpad1,
        (byte)KeyCode.Numpad2, (byte)KeyCode.Numpad3, (byte)KeyCode.Numpad4, (byte)KeyCode.Numpad5,
        (byte)KeyCode.Numpad6, (byte)KeyCode.Numpad7, (byte)KeyCode.F20, (byte)KeyCode.Numpad8,
        (byte)KeyCode.Numpad9, (byte)KeyCode.IntlYen, (byte)KeyCode.IntlRo, (byte)KeyCode.NumpadComma,
        // 0x60
        (byte)KeyCode.F5, (byte)KeyCode.F6, (byte)KeyCode.F7, (byte)KeyCode.F3,
        (byte)KeyCode.F8, (byte)KeyCode.F9, (byte)KeyCode.Lang2, (byte)KeyCode.F11,
        (byte)KeyCode.Lang1, (byte)KeyCode.F13, (byte)KeyCode.F16, (byte)KeyCode.F14,
        (byte)KeyCode.Unidentified, (byte)KeyCode.F10, (byte)KeyCode.ContextMenu, (byte)KeyCode.F12,
        // 0x70
        (byte)KeyCode.Unidentified, (byte)KeyCode.F15, (byte)KeyCode.Help, (byte)KeyCode.Home,
        (byte)KeyCode.PageUp, (byte)KeyCode.Delete, (byte)KeyCode.F4, (byte)KeyCode.End,
        (byte)KeyCode.F2, (byte)KeyCode.PageDown, (byte)KeyCode.F1, (byte)KeyCode.ArrowLeft,
        (byte)KeyCode.ArrowRight, (byte)KeyCode.ArrowDown, (byte)KeyCode.ArrowUp, (byte)KeyCode.Unidentified,
    ];

    /// <summary>The physical key of a virtual key code.</summary>
    internal static KeyCode Code(ushort virtualKey) =>
        virtualKey < Codes.Length ? (KeyCode)Codes[virtualKey] : KeyCode.Unidentified;

    /// <summary>
    /// The named key a virtual key code always means, whatever the layout; <see cref="NamedKey.Character"/>
    /// for keys whose meaning comes from the layout's characters.
    /// </summary>
    internal static NamedKey Named(ushort virtualKey) => virtualKey switch
    {
        0x24 or 0x34 or 0x4C => NamedKey.Enter,
        0x30 => NamedKey.Tab,
        0x33 => NamedKey.Backspace,
        0x35 => NamedKey.Escape,
        0x36 or 0x37 => NamedKey.Meta,
        0x38 or 0x3C => NamedKey.Shift,
        0x39 => NamedKey.CapsLock,
        0x3A or 0x3D => NamedKey.Alt,
        0x3B or 0x3E => NamedKey.Control,
        0x3F => NamedKey.Fn,
        0x47 => NamedKey.Clear,
        0x48 => NamedKey.AudioVolumeUp,
        0x49 => NamedKey.AudioVolumeDown,
        0x4A => NamedKey.AudioVolumeMute,
        0x66 => NamedKey.Eisu,
        0x68 => NamedKey.KanaMode,
        0x6E => NamedKey.ContextMenu,
        0x72 => NamedKey.Help,
        0x73 => NamedKey.Home,
        0x74 => NamedKey.PageUp,
        0x75 => NamedKey.Delete,
        0x77 => NamedKey.End,
        0x79 => NamedKey.PageDown,
        0x7B => NamedKey.ArrowLeft,
        0x7C => NamedKey.ArrowRight,
        0x7D => NamedKey.ArrowDown,
        0x7E => NamedKey.ArrowUp,
        0x7A => NamedKey.F1,
        0x78 => NamedKey.F2,
        0x63 => NamedKey.F3,
        0x76 => NamedKey.F4,
        0x60 => NamedKey.F5,
        0x61 => NamedKey.F6,
        0x62 => NamedKey.F7,
        0x64 => NamedKey.F8,
        0x65 => NamedKey.F9,
        0x6D => NamedKey.F10,
        0x67 => NamedKey.F11,
        0x6F => NamedKey.F12,
        0x69 => NamedKey.F13,
        0x6B => NamedKey.F14,
        0x71 => NamedKey.F15,
        0x6A => NamedKey.F16,
        0x40 => NamedKey.F17,
        0x4F => NamedKey.F18,
        0x50 => NamedKey.F19,
        0x5A => NamedKey.F20,
        _ => NamedKey.Character,
    };

    /// <summary>The modifiers and lock states in an event's modifier flags.</summary>
    internal static KeyModifiers Modifiers(nuint flags)
    {
        KeyModifiers modifiers = KeyModifiers.None;
        if ((flags & FlagShift) != 0)
            modifiers |= KeyModifiers.Shift;
        if ((flags & FlagControl) != 0)
            modifiers |= KeyModifiers.Control;
        if ((flags & FlagOption) != 0)
            modifiers |= KeyModifiers.Alt;
        if ((flags & FlagCommand) != 0)
            modifiers |= KeyModifiers.Meta;
        if ((flags & FlagCapsLock) != 0)
            modifiers |= KeyModifiers.CapsLock;
        return modifiers;
    }

    /// <summary>Translates a <c>keyDown:</c> or <c>keyUp:</c> event.</summary>
    /// <remarks>
    /// The logical key of a character key is the event's <c>characters</c>, which include the effect of
    /// <c>Shift</c> and <c>Option</c>. While <c>Control</c> or <c>Command</c> is held it is
    /// <c>charactersIgnoringModifiers</c> instead, which is what AppKit matches key equivalents against
    /// (<c>c</c> for <c>Control</c>+<c>C</c> rather than U+0003). An event without characters is a dead key.
    /// </remarks>
    internal static KeyEvent Translate(nint ev, KeyEventKind kind)
    {
        ushort virtualKey = Msg.UShort(ev, AppKit.Sel.KeyCode);
        KeyModifiers modifiers = Modifiers(Msg.UInt(ev, AppKit.Sel.ModifierFlags));
        NamedKey named = Named(virtualKey);
        Key key;
        if (named != NamedKey.Character)
        {
            key = Key.FromNamed(named);
        }
        else
        {
            nint characters = Msg.Id(ev, (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0
                ? AppKit.Sel.CharactersIgnoringModifiers
                : AppKit.Sel.Characters);
            int codePoint = FirstScalar(characters);
            key = codePoint switch
            {
                < 0 => Key.FromNamed(NamedKey.Dead),
                // AppKit's private-use function-key characters and control characters for keys the table
                // above does not name.
                < 0x20 or 0x7F or (>= 0xF700 and <= 0xF8FF) => Key.FromNamed(NamedKey.Unidentified),
                _ => Key.FromCodePoint(codePoint),
            };
        }

        bool repeat = kind == KeyEventKind.Down && Msg.Bool(ev, AppKit.Sel.IsARepeat) != 0;
        return new KeyEvent(kind, Code(virtualKey), key, modifiers, repeat);
    }

    /// <summary>
    /// Translates a <c>flagsChanged:</c> event: a modifier key went down or up. Caps Lock reports only
    /// that its lock state changed; the caller reports a press and a release for it.
    /// </summary>
    /// <returns>Whether the event is for a modifier key this method knows.</returns>
    internal static bool TranslateFlagsChanged(nint ev, out KeyEvent keyEvent)
    {
        ushort virtualKey = Msg.UShort(ev, AppKit.Sel.KeyCode);
        nuint flags = Msg.UInt(ev, AppKit.Sel.ModifierFlags);
        nuint bit = virtualKey switch
        {
            0x38 => DeviceLeftShift,
            0x3C => DeviceRightShift,
            0x3B => DeviceLeftControl,
            0x3E => DeviceRightControl,
            0x3A => DeviceLeftOption,
            0x3D => DeviceRightOption,
            0x37 => DeviceLeftCommand,
            0x36 => DeviceRightCommand,
            0x3F => FlagFunction,
            VkCapsLock => FlagCapsLock,
            _ => 0,
        };
        if (bit == 0)
        {
            keyEvent = default;
            return false;
        }

        KeyEventKind kind = virtualKey == VkCapsLock || (flags & bit) != 0 ? KeyEventKind.Down : KeyEventKind.Up;
        keyEvent = new KeyEvent(kind, Code(virtualKey), Key.FromNamed(Named(virtualKey)), Modifiers(flags));
        return true;
    }

    /// <summary>The first Unicode scalar of an <c>NSString</c>; -1 if it is empty or nil.</summary>
    private static int FirstScalar(nint nsString)
    {
        if (nsString == 0)
            return -1;
        nuint length = Msg.UInt(nsString, Foundation.Sel.Length);
        if (length == 0)
            return -1;
        char first = (char)Msg.UShort(nsString, AppKit.Sel.CharacterAtIndex, (nuint)0);
        if (char.IsHighSurrogate(first) && length > 1)
        {
            char second = (char)Msg.UShort(nsString, AppKit.Sel.CharacterAtIndex, (nuint)1);
            if (char.IsLowSurrogate(second))
                return char.ConvertToUtf32(first, second);
        }

        return char.IsSurrogate(first) ? 0xFFFD : first;
    }
}
