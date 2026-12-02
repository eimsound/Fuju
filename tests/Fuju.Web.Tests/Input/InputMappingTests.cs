using Fuju.Platform;
using Fuju.Web.Input;

namespace Fuju.Web.Tests.Input;

/// <summary>
/// The platform's input translation, in this process: W3C <c>code</c>/<c>key</c> values to the contract's keys,
/// wheel events to scroll events, and the click counter of touch and pen.
/// </summary>
[TestClass]
public sealed class InputMappingTests
{
    [TestMethod]
    public void EveryKeyCodeIsReachedByItsW3cName()
    {
        foreach (KeyCode code in Enum.GetValues<KeyCode>())
        {
            if (code == KeyCode.Unidentified)
                continue;
            Assert.AreEqual(code, KeyMap.Code(code.ToString()), code.ToString());
        }
        Assert.AreEqual(KeyCode.Unidentified, KeyMap.Code(""));
        Assert.AreEqual(KeyCode.Unidentified, KeyMap.Code("NoSuchKey"));
        Assert.AreEqual(KeyCode.MetaLeft, KeyMap.Code("OSLeft"), "the older name some browsers report");
    }

    [TestMethod]
    public void EveryNamedKeyIsReachedByItsW3cName()
    {
        foreach (NamedKey named in Enum.GetValues<NamedKey>())
        {
            if (named is NamedKey.Unidentified or NamedKey.Character)
                continue;
            Key key = KeyMap.Key(named.ToString(), "", KeyModifiers.None);
            Assert.IsFalse(key.IsCharacter, named.ToString());
            Assert.AreEqual(named, key.Named, named.ToString());
        }
        Assert.AreEqual(NamedKey.Escape, KeyMap.Key("Esc", "Escape", KeyModifiers.None).Named, "the older name");
    }

    [TestMethod]
    public void CharactersAreCodePoints()
    {
        Assert.AreEqual('a', KeyMap.Key("a", "KeyA", KeyModifiers.None).CodePoint);
        Assert.AreEqual('A', KeyMap.Key("A", "KeyA", KeyModifiers.Shift).CodePoint);
        Assert.AreEqual(' ', KeyMap.Key(" ", "Space", KeyModifiers.None).CodePoint);
        Assert.AreEqual(0x1F600, KeyMap.Key("\U0001F600", "", KeyModifiers.None).CodePoint, "a surrogate pair is one code point");
        Assert.AreEqual('ф', KeyMap.Key("ф", "KeyA", KeyModifiers.None).CodePoint, "a non-Latin layout without shortcut modifiers");
        Assert.AreEqual('é', KeyMap.Key("é", "KeyE", KeyModifiers.None).CodePoint);
        Assert.AreEqual(NamedKey.Dead, KeyMap.Key("Dead", "Quote", KeyModifiers.None).Named);
        Assert.AreEqual(NamedKey.Unidentified, KeyMap.Key("", "", KeyModifiers.None).Named);
    }

    [TestMethod]
    public void ShortcutsOnNonLatinLayoutsUseTheLatinLetterOfTheKey()
    {
        Assert.AreEqual('c', KeyMap.Key("с", "KeyC", KeyModifiers.Meta).CodePoint, "Cyrillic es with Command");
        Assert.AreEqual('C', KeyMap.Key("С", "KeyC", KeyModifiers.Control | KeyModifiers.Shift).CodePoint);
        Assert.AreEqual('α', KeyMap.Key("α", "Digit1", KeyModifiers.Control).CodePoint, "not a letter key: unchanged");
        Assert.AreEqual('/', KeyMap.Key("/", "KeyC", KeyModifiers.Control).CodePoint, "not a letter: unchanged");
    }

    [TestMethod]
    public void ModifierBitsAreTheContracts()
    {
        Assert.AreEqual(KeyModifiers.Shift | KeyModifiers.Meta, KeyMap.Modifiers(1 | 8));
        Assert.AreEqual(KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.CapsLock | KeyModifiers.NumLock, KeyMap.Modifiers(2 | 4 | 256 | 512));
        Assert.AreEqual(KeyModifiers.None, KeyMap.Modifiers(0x10000), "unknown bits are dropped");
    }

    [TestMethod]
    public void WheelModesBecomeLogicalPixels()
    {
        var at = new Point(5, 6);
        ScrollEvent pixels = WheelMapping.Map(at, 3, -40, 0, notched: false, KeyModifiers.Shift, 300);
        Assert.AreEqual(at, pixels.Position);
        Assert.AreEqual(3, pixels.DeltaX);
        Assert.AreEqual(-40, pixels.DeltaY);
        Assert.IsTrue(pixels.IsPrecise);
        Assert.AreEqual(ScrollPhase.None, pixels.Phase);
        Assert.AreEqual(KeyModifiers.Shift, pixels.Modifiers);

        ScrollEvent lines = WheelMapping.Map(at, 0, 3, 1, notched: true, KeyModifiers.None, 300);
        Assert.AreEqual(3 * WheelMapping.LineHeight, lines.DeltaY);
        Assert.IsFalse(lines.IsPrecise);

        ScrollEvent pages = WheelMapping.Map(at, 0, 1, 2, notched: true, KeyModifiers.None, 300);
        Assert.AreEqual(300, pages.DeltaY);
        Assert.AreEqual(WheelMapping.LineHeight * 20, WheelMapping.Map(at, 0, 1, 2, true, KeyModifiers.None, 0).DeltaY, "a window without a height");
    }

    [TestMethod]
    public void TouchPressesAreCountedWithinTimeAndDistance()
    {
        var counter = new ClickCounter();
        TimeSpan t = TimeSpan.FromSeconds(10);
        Assert.AreEqual(1, counter.Press(t, new Point(10, 10), PointerType.Touch, PointerButton.Primary));
        Assert.AreEqual(1, counter.Release(PointerType.Touch, PointerButton.Primary));
        Assert.AreEqual(2, counter.Press(t + TimeSpan.FromMilliseconds(300), new Point(14, 13), PointerType.Touch, PointerButton.Primary));
        Assert.AreEqual(3, counter.Press(t + TimeSpan.FromMilliseconds(600), new Point(14, 13), PointerType.Touch, PointerButton.Primary));
        Assert.AreEqual(1, counter.Press(t + TimeSpan.FromMilliseconds(1200), new Point(14, 13), PointerType.Touch, PointerButton.Primary), "too late");
        Assert.AreEqual(1, counter.Press(t + TimeSpan.FromMilliseconds(1300), new Point(14 + ClickCounter.Slop + 1, 13), PointerType.Touch, PointerButton.Primary), "too far");
        Assert.AreEqual(1, counter.Press(t + TimeSpan.FromMilliseconds(1400), new Point(14 + ClickCounter.Slop + 1, 13), PointerType.Pen, PointerButton.Primary), "another device");
        Assert.AreEqual(0, counter.Release(PointerType.Touch, PointerButton.Primary), "a release of another device");
    }
}
