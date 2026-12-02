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
    private static Key Character(int virtualKey, int scanCode, nint layout, KeyModifiers modifiers, params int[] held)
    {
        byte* state = stackalloc byte[256];
        new Span<byte>(state, 256).Clear();
        foreach (int key in held)
            state[key] = 0x80;
        return Win32Keys.Character(virtualKey, scanCode, modifiers, false, state, layout);
    }

    [TestMethod]
    public void CharacterKeysAreTheLayoutsCharactersAndShortcutsGetTheirShortcutCharacter()
    {
        using var _ = new UsKeyboardScope();
        nint layout = NativeWindows.GetKeyboardLayout(0);
        Assert.AreNotEqual(0, layout);
        Assert.AreEqual(0x0409, (int)((long)layout & 0xFFFF));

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
}
