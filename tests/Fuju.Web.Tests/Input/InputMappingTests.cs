using Fuju.Input;
using Fuju.Platform;
using Fuju.Web.Input;

namespace Fuju.Web.Tests.Input;

/// <summary>
/// The platform's input translation, in this process: W3C <c>code</c>/<c>key</c> values to the contract's keys.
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
            Assert.AreEqual(named, key.Named, named.ToString());
        }
        Assert.AreEqual(NamedKey.Escape, KeyMap.Key("Esc", "Escape", KeyModifiers.None).Named, "the older name");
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
    public void TapsAreCountedAsAPhoneCountsADoubleTap()
    {
        var taps = new TapCounter();
        TimeSpan t = TimeSpan.FromSeconds(10);
        TimeSpan Ms(int ms) => t + TimeSpan.FromMilliseconds(ms);
        const PointerType touch = PointerType.Touch;
        const PointerButton primary = PointerButton.Primary;

        Assert.AreEqual(1, taps.Press(Ms(0), new Point(10, 10), touch, primary));
        Assert.AreEqual(1, taps.Release(Ms(80), touch, primary));
        Assert.AreEqual(2, taps.Press(Ms(300), new Point(40, 30), touch, primary), "a tap 220 ms after the last lifted, near it");
        Assert.AreEqual(2, taps.Release(Ms(380), touch, primary));
        Assert.AreEqual(3, taps.Press(Ms(500), new Point(40, 30), touch, primary));
        taps.Release(Ms(560), touch, primary);

        Assert.AreEqual(1, taps.Press(Ms(900), new Point(40, 30), touch, primary), "340 ms after the lift: too late");
        taps.Release(Ms(950), touch, primary);
        Assert.AreEqual(1, taps.Press(Ms(1100), new Point(40 + TapCounter.DoubleTapSlop + 1, 30), touch, primary), "too far");
        taps.Release(Ms(1150), touch, primary);
        Assert.AreEqual(1, taps.Press(Ms(1300), new Point(141, 30), PointerType.Pen, primary), "another device");

        Assert.AreEqual(1, taps.Release(Ms(1800), PointerType.Pen, primary));
        Assert.AreEqual(1, taps.Press(Ms(1900), new Point(141, 30), PointerType.Pen, primary), "after a press held as a long press");
        taps.Move(new Point(141, 30 + TapCounter.TouchSlop + 1));
        taps.Release(Ms(1950), PointerType.Pen, primary);
        Assert.AreEqual(1, taps.Press(Ms(2050), new Point(141, 30), PointerType.Pen, primary), "after a press that dragged");
        Assert.AreEqual(0, taps.Release(Ms(2100), touch, primary), "a release of another device");
    }

    [TestMethod]
    public void TapsAreCountedByTheSystemsLimitsWhereItHasThem()
    {
        var taps = new TapCounter();
        var limits = new TapLimits { DoubleTapTimeout = TimeSpan.FromMilliseconds(500), TouchSlop = 20, DoubleTapSlop = 30 };
        int Press(int ms, float x) => taps.Press(TimeSpan.FromMilliseconds(ms), new Point(x, 0), PointerType.Touch, PointerButton.Primary, limits);
        void Release(int ms) => taps.Release(TimeSpan.FromMilliseconds(ms), PointerType.Touch, PointerButton.Primary);

        Press(1000, 0);
        taps.Move(new Point(15, 0));
        Release(1050);
        Assert.AreEqual(2, Press(1500, 10), "450 ms after a tap that moved by 15");
        Release(1550);
        Assert.AreEqual(1, Press(1700, 50), "40 from the last one");
    }
}
