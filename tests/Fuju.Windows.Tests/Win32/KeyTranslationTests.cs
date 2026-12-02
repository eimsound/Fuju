using Fuju.Platform;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The key identities of <see cref="Win32Keys"/>: scan codes to physical keys, virtual keys to named keys, and a
/// layout's characters to logical keys. No window is needed, so these run in session 0 as well.
/// </summary>
[TestClass]
public sealed unsafe class KeyTranslationTests
{
    /// <summary>Whether a layout types letters, digits and the slash key as the US layout does.</summary>
    internal static bool LayoutIsUsLike(nint layout)
    {
        byte* state = stackalloc byte[256];
        new Span<byte>(state, 256).Clear();
        Key q = Win32Keys.Character('Q', 0x10, KeyModifiers.None, false, state, layout);
        state[User32.VK_SHIFT] = 0x80;
        Key bang = Win32Keys.Character('1', 0x02, KeyModifiers.Shift, false, state, layout);
        state[User32.VK_SHIFT] = 0;
        Key slash = Win32Keys.Character(0xBF, 0x35, KeyModifiers.None, false, state, layout);
        return q == (Key)'q' && bang == (Key)'!' && slash == (Key)'/';
    }

    /// <summary>A loaded layout that types as the US layout does, or zero.</summary>
    private static nint UsLikeLayout()
    {
        nint* layouts = stackalloc nint[32];
        int count = NativeWindows.GetKeyboardLayoutList(32, layouts);
        nint current = NativeWindows.GetKeyboardLayout(0);
        if (LayoutIsUsLike(current))
            return current;
        for (int i = 0; i < count; i++)
        {
            if (LayoutIsUsLike(layouts[i]))
                return layouts[i];
        }

        return 0;
    }

    private static Key Character(int virtualKey, int scanCode, nint layout, KeyModifiers modifiers, params int[] held)
    {
        byte* state = stackalloc byte[256];
        new Span<byte>(state, 256).Clear();
        foreach (int key in held)
            state[key] = 0x80;
        return Win32Keys.Character(virtualKey, scanCode, modifiers, false, state, layout);
    }

    [TestMethod]
    public void ScanCodesAreThePhysicalKeysOfTheUiEventsCodeTable()
    {
        Assert.AreEqual(KeyCode.KeyQ, Win32Keys.Code('Q', 0x10));
        Assert.AreEqual(KeyCode.KeyQ, Win32Keys.Code('A', 0x10), "the position, whatever the layout makes of it (AZERTY)");
        Assert.AreEqual(KeyCode.KeyA, Win32Keys.Code('A', 0x1E));
        Assert.AreEqual(KeyCode.Enter, Win32Keys.Code(User32.VK_RETURN, 0x1C));
        Assert.AreEqual(KeyCode.NumpadEnter, Win32Keys.Code(User32.VK_RETURN, 0xE01C));
        Assert.AreEqual(KeyCode.ControlLeft, Win32Keys.Code(User32.VK_CONTROL, 0x1D));
        Assert.AreEqual(KeyCode.ControlRight, Win32Keys.Code(User32.VK_CONTROL, 0xE01D));
        Assert.AreEqual(KeyCode.ShiftLeft, Win32Keys.Code(User32.VK_SHIFT, 0x2A));
        Assert.AreEqual(KeyCode.ShiftRight, Win32Keys.Code(User32.VK_SHIFT, 0x36));
        Assert.AreEqual(KeyCode.AltLeft, Win32Keys.Code(User32.VK_MENU, 0x38));
        Assert.AreEqual(KeyCode.AltRight, Win32Keys.Code(User32.VK_MENU, 0xE038));
        Assert.AreEqual(KeyCode.MetaLeft, Win32Keys.Code(User32.VK_LWIN, 0xE05B));
        Assert.AreEqual(KeyCode.MetaRight, Win32Keys.Code(User32.VK_RWIN, 0xE05C));
        Assert.AreEqual(KeyCode.ArrowUp, Win32Keys.Code(User32.VK_UP, 0xE048));
        Assert.AreEqual(KeyCode.Numpad8, Win32Keys.Code(User32.VK_UP, 0x48), "the keypad's 8 with Num Lock off is still Numpad8");
        Assert.AreEqual(KeyCode.Delete, Win32Keys.Code(User32.VK_DELETE, 0xE053));
        Assert.AreEqual(KeyCode.NumpadDivide, Win32Keys.Code(0x6F, 0xE035));
        Assert.AreEqual(KeyCode.IntlBackslash, Win32Keys.Code(0xE2, 0x56));
        Assert.AreEqual(KeyCode.IntlRo, Win32Keys.Code(0xC1, 0x73));
        Assert.AreEqual(KeyCode.IntlYen, Win32Keys.Code(0xDC, 0x7D));
        Assert.AreEqual(KeyCode.Convert, Win32Keys.Code(User32.VK_CONVERT, 0x79));
        Assert.AreEqual(KeyCode.Lang1, Win32Keys.Code(0x15, 0xE0F2));
        Assert.AreEqual(KeyCode.F13, Win32Keys.Code(0x7C, 0x64));
        Assert.AreEqual(KeyCode.AudioVolumeUp, Win32Keys.Code(User32.VK_VOLUME_UP, 0xE030));
        Assert.AreEqual(KeyCode.NumLock, Win32Keys.Code(User32.VK_NUMLOCK, 0x45));
        Assert.AreEqual(KeyCode.Pause, Win32Keys.Code(User32.VK_PAUSE, 0x45));
        Assert.AreEqual(KeyCode.PrintScreen, Win32Keys.Code(User32.VK_SNAPSHOT, 0x54));
        Assert.AreEqual(KeyCode.Unidentified, Win32Keys.Code(0, 0));
        Assert.AreEqual(KeyCode.Unidentified, Win32Keys.Code(0, 0xE0FF));

        Assert.AreEqual(0xE048, Win32Keys.ScanCode(NativeWindows.KeyLParam(0x48, extended: true)));
        Assert.AreEqual(0x1E, Win32Keys.ScanCode(NativeWindows.KeyLParam(0x1E, repeat: true)));
    }

    [TestMethod]
    public void NamedKeysComeFromTheVirtualKeyWhateverTheLayout()
    {
        nint us = 0x04090409, korean = 0x04120412, japanese = 0x04110411;
        Assert.AreEqual(NamedKey.Enter, Win32Keys.Named(User32.VK_RETURN, us, false));
        Assert.AreEqual(NamedKey.Tab, Win32Keys.Named(User32.VK_TAB, us, false));
        Assert.AreEqual(NamedKey.Backspace, Win32Keys.Named(User32.VK_BACK, us, false));
        Assert.AreEqual(NamedKey.Escape, Win32Keys.Named(User32.VK_ESCAPE, us, false));
        Assert.AreEqual(NamedKey.F1, Win32Keys.Named(User32.VK_F1, us, false));
        Assert.AreEqual(NamedKey.F10, Win32Keys.Named(User32.VK_F10, us, false));
        Assert.AreEqual(NamedKey.F24, Win32Keys.Named(User32.VK_F24, us, false));
        Assert.AreEqual(NamedKey.Shift, Win32Keys.Named(User32.VK_LSHIFT, us, false));
        Assert.AreEqual(NamedKey.Control, Win32Keys.Named(User32.VK_CONTROL, us, false));
        Assert.AreEqual(NamedKey.Alt, Win32Keys.Named(User32.VK_MENU, us, false));
        Assert.AreEqual(NamedKey.AltGraph, Win32Keys.Named(User32.VK_MENU, us, true));
        Assert.AreEqual(NamedKey.Meta, Win32Keys.Named(User32.VK_RWIN, us, false));
        Assert.AreEqual(NamedKey.CapsLock, Win32Keys.Named(User32.VK_CAPITAL, us, false));
        Assert.AreEqual(NamedKey.Home, Win32Keys.Named(User32.VK_HOME, us, false));
        Assert.AreEqual(NamedKey.PageDown, Win32Keys.Named(User32.VK_NEXT, us, false));
        Assert.AreEqual(NamedKey.Clear, Win32Keys.Named(User32.VK_CLEAR, us, false));
        Assert.AreEqual(NamedKey.ContextMenu, Win32Keys.Named(User32.VK_APPS, us, false));
        Assert.AreEqual(NamedKey.Process, Win32Keys.Named(User32.VK_PROCESSKEY, us, false));
        Assert.AreEqual(NamedKey.MediaPlayPause, Win32Keys.Named(User32.VK_MEDIA_PLAY_PAUSE, us, false));
        Assert.AreEqual(NamedKey.HangulMode, Win32Keys.Named(User32.VK_KANA, korean, false));
        Assert.AreEqual(NamedKey.HanjaMode, Win32Keys.Named(User32.VK_HANJA, korean, false));
        Assert.AreEqual(NamedKey.KanaMode, Win32Keys.Named(User32.VK_KANA, japanese, false));
        Assert.AreEqual(NamedKey.Eisu, Win32Keys.Named(User32.VK_OEM_ATTN, japanese, false));
        Assert.AreEqual(NamedKey.Convert, Win32Keys.Named(User32.VK_CONVERT, japanese, false));
        Assert.AreEqual(NamedKey.Character, Win32Keys.Named('A', us, false));
        Assert.AreEqual(NamedKey.Character, Win32Keys.Named(User32.VK_SPACE, us, false));
        Assert.AreEqual(NamedKey.Character, Win32Keys.Named(User32.VK_NUMPAD0 + 7, us, false));
        Assert.AreEqual(NamedKey.Character, Win32Keys.Named(0xBA, us, false)); // VK_OEM_1
        Assert.AreEqual(NamedKey.Unidentified, Win32Keys.Named(User32.VK_PACKET, us, false));
        Assert.AreEqual(NamedKey.Unidentified, Win32Keys.Named(0xFF, us, false));
    }

    [TestMethod]
    public void CharacterKeysAreTheLayoutsCharactersAndShortcutsGetTheirShortcutCharacter()
    {
        nint layout = UsLikeLayout();
        if (layout == 0)
            Assert.Inconclusive("No keyboard layout that types as the US layout does is loaded.");

        Assert.AreEqual((Key)'a', Character('A', 0x1E, layout, KeyModifiers.None));
        Assert.AreEqual((Key)'A', Character('A', 0x1E, layout, KeyModifiers.Shift, User32.VK_SHIFT));
        Assert.AreEqual((Key)'!', Character('1', 0x02, layout, KeyModifiers.Shift, User32.VK_SHIFT));
        Assert.AreEqual(Key.Space, Character(User32.VK_SPACE, 0x39, layout, KeyModifiers.None));
        Assert.AreEqual((Key)'7', Character(User32.VK_NUMPAD0 + 7, 0x47, layout, KeyModifiers.NumLock));
        Assert.AreEqual((Key)'/', Character(0x6F, 0xE035, layout, KeyModifiers.None));

        // With Control or the Windows key: the shortcut character, not a control character.
        Assert.AreEqual((Key)'c', Character('C', 0x2E, layout, KeyModifiers.Control, User32.VK_CONTROL, User32.VK_LCONTROL));
        Assert.AreEqual((Key)'Z', Character('Z', 0x2C, layout, KeyModifiers.Control | KeyModifiers.Shift, User32.VK_CONTROL, User32.VK_SHIFT));
        Assert.AreEqual((Key)'s', Character('S', 0x1F, layout, KeyModifiers.Control | KeyModifiers.Alt, User32.VK_CONTROL, User32.VK_MENU));
        Assert.AreEqual((Key)'l', Character('L', 0x26, layout, KeyModifiers.Meta, User32.VK_LWIN));
        Assert.AreEqual((Key)'[', Character(0xDB, 0x1A, layout, KeyModifiers.Control, User32.VK_CONTROL));
        Assert.AreEqual((Key)'2', Character('2', 0x03, layout, KeyModifiers.Control, User32.VK_CONTROL));
    }

    [TestMethod]
    public void ModifierKeysCountThemselvesWhileDown()
    {
        NativeWindows.SetKeys([]);
        try
        {
            Assert.AreEqual(KeyModifiers.Shift, Win32Keys.ForModifierKey(KeyCode.ShiftLeft, KeyEventKind.Down, KeyModifiers.None));
            Assert.AreEqual(KeyModifiers.None, Win32Keys.ForModifierKey(KeyCode.ShiftLeft, KeyEventKind.Up, KeyModifiers.Shift));
            NativeWindows.SetKeys([User32.VK_RCONTROL, User32.VK_CONTROL]);
            Assert.AreEqual(KeyModifiers.Control, Win32Keys.ForModifierKey(KeyCode.ControlLeft, KeyEventKind.Up, KeyModifiers.Control), "the right Control is still held");
            Assert.AreEqual(KeyModifiers.Alt | KeyModifiers.Meta, Win32Keys.ForModifierKey(KeyCode.MetaRight, KeyEventKind.Down, KeyModifiers.Alt));
            Assert.AreEqual(KeyModifiers.Shift, Win32Keys.ForModifierKey(KeyCode.KeyA, KeyEventKind.Down, KeyModifiers.Shift));
            NativeWindows.SetKeys([User32.VK_SHIFT, User32.VK_MENU, User32.VK_LWIN], [User32.VK_CAPITAL]);
            Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Meta | KeyModifiers.CapsLock, Win32Keys.Modifiers());
        }
        finally
        {
            NativeWindows.SetKeys([]);
        }
    }
}
