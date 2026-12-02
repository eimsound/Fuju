using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class KeyboardTests
{
    private static readonly Color Normal = Color.Rgb(10, 10, 10);
    private static readonly Color Down = Color.Rgb(30, 30, 30);

    private static StackLayout Item() => Stack().Width(20).Height(20).Focusable();

    [TestMethod]
    public void KeysGoToTheFocusedNodeAndBubbleUntilHandled()
    {
        var log = new List<string>();
        StackLayout inner = Item().OnKeyDown(e => log.Add("inner " + (char)e.Key.CodePoint));
        StackLayout middle = Stack(inner).OnKeyDown(e =>
        {
            log.Add("middle");
            e.Handled = e.Key == (Key)'x';
        });
        ColumnLayout outer = Column(middle).OnKeyDown(_ => log.Add("outer"));
        using var ui = Harness.Open(() => outer);
        inner.Focus();

        Assert.IsFalse(ui.Window.KeyDown('a'), "Unhandled: the platform may turn it into text.");
        CollectionAssert.AreEqual(new[] { "inner a", "middle", "outer" }, log);

        log.Clear();
        Assert.IsTrue(ui.Window.KeyDown('x'));
        CollectionAssert.AreEqual(new[] { "inner x", "middle" }, log, "Handled: the ancestors never see it.");
    }

    [TestMethod]
    public void HandlersSeeTheEventTheTargetAndTheWindow()
    {
        KeyEvent seen = default;
        Node? target = null;
        AppWindow? window = null;
        StackLayout item = Item();
        using var ui = Harness.Open(() => Column(item).OnKeyDown(e =>
        {
            seen = e.Event;
            target = e.Target;
            window = e.Window;
        }));
        item.Focus();

        ui.Window.KeyDown('q', KeyModifiers.Shift | KeyModifiers.CapsLock, repeat: true);
        Assert.AreEqual(new KeyEvent(KeyEventKind.Down, KeyCode.KeyQ, 'q', KeyModifiers.Shift | KeyModifiers.CapsLock, true), seen);
        Assert.AreSame(item, target);
        Assert.AreSame(ui.Host.AppWindow, window);
    }

    [TestMethod]
    public void KeyUpBubblesToo()
    {
        int ups = 0;
        StackLayout item = Item().OnKeyUp(e => { ups++; e.Handled = true; });
        using var ui = Harness.Open(() => Column(item).OnKeyUp(_ => ups += 100));
        item.Focus();
        Assert.IsTrue(ui.Window.KeyUp('a'));
        Assert.AreEqual(1, ups);
    }

    [TestMethod]
    public void WithNothingFocusedKeysReachOnlyShortcuts()
    {
        int handler = 0, shortcut = 0;
        using var ui = Harness.Open(() => Column(Item()).OnKeyDown(_ => handler++).Shortcut(new KeyChord('k', KeyModifiers.Primary), () => shortcut++));
        ui.Window.KeyDown('k', KeyModifiers.Control);
        Assert.AreEqual(0, handler);
        Assert.AreEqual(1, shortcut);
    }

    [TestMethod]
    public void EnterClicksAFocusedButtonOnPressAndShowsItPressedUntilRelease()
    {
        int clicks = 0;
        StackLayout box = Stack().Width(50).Height(50).Background(Normal).Pressed(s => s.Background(Down)).Clickable(() => clicks++);
        using var ui = Harness.Open(() => Stack(box));
        box.Focus();

        Assert.IsTrue(ui.Window.KeyDown(Key.Enter));
        Assert.AreEqual(1, clicks);
        ui.Settle();
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background);

        Assert.IsTrue(ui.Window.KeyDown(Key.Enter, repeat: true));
        Assert.AreEqual(1, clicks, "Repeats do not click again.");

        Assert.IsTrue(ui.Window.KeyUp(Key.Enter));
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void SpaceClicksOnRelease()
    {
        int clicks = 0;
        StackLayout box = Stack().Width(50).Height(50).Background(Normal).Pressed(s => s.Background(Down)).Clickable(() => clicks++);
        using var ui = Harness.Open(() => Stack(box));
        box.Focus();

        Assert.IsTrue(ui.Window.KeyDown(Key.Space));
        ui.Settle();
        Assert.AreEqual(0, clicks);
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background, "Pressed while Space is held.");

        ui.Window.KeyDown(Key.Space, repeat: true);
        Assert.IsTrue(ui.Window.KeyUp(Key.Space));
        ui.Settle();
        Assert.AreEqual(1, clicks);
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);
    }

    [TestMethod]
    public void SpaceReleasedAfterFocusMovedOrTheWindowLostFocusDoesNotClick()
    {
        int clicks = 0;
        StackLayout box = Stack().Width(50).Height(50).Clickable(() => clicks++);
        StackLayout other = Item();
        using var ui = Harness.Open(() => Column(box, other));

        box.Focus();
        ui.Window.KeyDown(Key.Space);
        other.Focus();
        ui.Window.KeyUp(Key.Space);
        Assert.AreEqual(0, clicks);

        box.Focus();
        ui.Window.KeyDown(Key.Space);
        ui.Window.SetFocused(false);
        ui.Window.SetFocused(true);
        ui.Window.KeyUp(Key.Space);
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void ActivationKeysWithCommandModifiersOrOnAnAncestorDoNotClick()
    {
        int clicks = 0;
        StackLayout child = Item();
        StackLayout clickable = Stack(child).Clickable(() => clicks++);
        using var ui = Harness.Open(() => Column(clickable));

        clickable.Focus();
        Assert.IsFalse(ui.Window.Press(Key.Enter, KeyModifiers.Control));
        child.Focus();
        Assert.IsFalse(ui.Window.Press(Key.Enter), "Only the focused node itself is activated.");
        Assert.AreEqual(0, clicks);
    }

    [TestMethod]
    public void AKeyHandlerOnTheButtonRunsBeforeItsActivation()
    {
        int clicks = 0;
        StackLayout box = Stack().Width(50).Height(50).Clickable(() => clicks++).OnKeyDown(e => e.Handled = e.Key.Named == NamedKey.Enter);
        using var ui = Harness.Open(() => Column(box));
        box.Focus();
        ui.Window.Press(Key.Enter);
        Assert.AreEqual(0, clicks);
        ui.Window.Press(Key.Space);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void TheCounterIsOperableFromTheKeyboard()
    {
        Counter counter = null!;
        using var ui = Harness.Open(() => counter = new Counter());
        ui.Window.Tab();
        ui.Window.Tab();
        ui.Window.Press(Key.Enter);
        ui.Window.Press(Key.Space);
        Assert.AreEqual(2, counter.Count);
        ui.Window.Tab(backward: true);
        ui.Window.Press(Key.Space);
        Assert.AreEqual(1, counter.Count);
    }

    [TestMethod]
    public void ADisabledButtonIsNotReachedByTab()
    {
        int clicks = 0;
        var enabled = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(Button("Go", () => clicks++).Enabled(() => enabled.Value)));
        Assert.IsFalse(ui.Window.Tab());
        Assert.IsFalse(ui.Window.Press(Key.Enter));
        Assert.AreEqual(0, clicks);

        enabled.Value = true;
        ui.Settle();
        ui.Window.Tab();
        ui.Window.Press(Key.Enter);
        Assert.AreEqual(1, clicks);
    }
}

[TestClass]
public sealed class ShortcutTests
{
    private static StackLayout Item() => Stack().Width(20).Height(20).Focusable();

    [TestMethod]
    public void AShortcutFiresAnywhereInTheWindowWithExactlyItsModifiers()
    {
        int saves = 0;
        StackLayout item = Item();
        using var ui = Harness.Open(() => Column(Stack().Shortcut(new KeyChord('s', KeyModifiers.Control), () => saves++), item));

        Assert.IsTrue(ui.Window.KeyDown('s', KeyModifiers.Control));
        item.Focus();
        Assert.IsTrue(ui.Window.KeyDown('s', KeyModifiers.Control | KeyModifiers.CapsLock), "Lock states are ignored.");
        Assert.AreEqual(2, saves);

        Assert.IsFalse(ui.Window.KeyDown('s'));
        Assert.IsFalse(ui.Window.KeyDown('s', KeyModifiers.Control | KeyModifiers.Shift));
        Assert.IsFalse(ui.Window.KeyDown('s', KeyModifiers.Meta));
        Assert.IsFalse(ui.Window.KeyUp('s', KeyModifiers.Control), "Releases never trigger.");
        Assert.AreEqual(2, saves);
    }

    [TestMethod]
    public void PrimaryIsCommandOnApplePlatformsAndControlElsewhere()
    {
        int count = 0;
        var chord = new KeyChord('z', KeyModifiers.Primary);
        Assert.IsTrue(chord.Matches(new KeyEvent(KeyEventKind.Down, KeyCode.KeyZ, 'z', KeyModifiers.Meta), KeyModifiers.Meta));
        Assert.IsFalse(chord.Matches(new KeyEvent(KeyEventKind.Down, KeyCode.KeyZ, 'z', KeyModifiers.Control), KeyModifiers.Meta));

        var platform = new TestPlatform { PrimaryModifier = KeyModifiers.Meta };
        WindowHost host = WindowHost.Open(platform, new Window("Test", () => Column(Stack().Shortcut(chord, () => count++))));
        TestWindow window = platform.Windows[0];
        window.Settle();

        Assert.IsFalse(window.KeyDown('z', KeyModifiers.Control));
        Assert.IsTrue(window.KeyDown('z', KeyModifiers.Meta));
        Assert.AreEqual(1, count);
        host.Close();
    }

    [TestMethod]
    public void LettersMatchWithoutRegardToCaseAndShiftMustBeListed()
    {
        int undo = 0, redo = 0;
        using var ui = Harness.Open(() => Column(Stack()
            .Shortcut(new KeyChord('z', KeyModifiers.Primary), () => undo++)
            .Shortcut(new KeyChord('z', KeyModifiers.Primary | KeyModifiers.Shift), () => redo++)));

        ui.Window.KeyDown('Z', KeyModifiers.Control | KeyModifiers.Shift);
        ui.Window.KeyDown('z', KeyModifiers.Control | KeyModifiers.Shift);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual(1, undo);
        Assert.AreEqual(2, redo);
    }

    [TestMethod]
    public void ShiftNeedNotBeListedForACharacterWithoutCase()
    {
        int zoom = 0, equal = 0;
        using var ui = Harness.Open(() => Column(Stack()
            .Shortcut(new KeyChord('+', KeyModifiers.Primary), () => zoom++)
            .Shortcut(new KeyChord('=', KeyModifiers.Primary), () => equal++)));

        ui.Window.KeyDown('+', KeyModifiers.Control | KeyModifiers.Shift); // Shift+= on a US layout.
        ui.Window.KeyDown('+', KeyModifiers.Control); // A layout with its own + key.
        Assert.AreEqual(2, zoom);
        Assert.AreEqual(0, equal);
    }

    [TestMethod]
    public void APhysicalChordMatchesThePositionWhateverTheLayout()
    {
        int count = 0;
        using var ui = Harness.Open(() => Column(Stack().Shortcut(KeyChord.Physical(KeyCode.Digit1, KeyModifiers.Primary | KeyModifiers.Shift), () => count++)));
        ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Digit1, '!', KeyModifiers.Control | KeyModifiers.Shift));
        ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Digit1, '&', KeyModifiers.Control | KeyModifiers.Shift));
        ui.Window.Events.OnKey(new KeyEvent(KeyEventKind.Down, KeyCode.Digit2, '!', KeyModifiers.Control | KeyModifiers.Shift));
        Assert.AreEqual(2, count);
        Assert.ThrowsExactly<ArgumentException>(() => KeyChord.Physical(KeyCode.Unidentified));
    }

    [TestMethod]
    public void TheShortcutNearestTheFocusedNodeWinsThenTheFrontMost()
    {
        var log = new List<string>();
        var chord = new KeyChord(Key.Escape);
        StackLayout inPanel = Item();
        ColumnLayout panel = Column(inPanel).Shortcut(chord, () => log.Add("panel"));
        StackLayout back = Stack().Shortcut(chord, () => log.Add("back"));
        StackLayout front = Stack().Shortcut(chord, () => log.Add("front"));
        using var ui = Harness.Open(() => Stack(back, Row(panel, front)));

        ui.Window.KeyDown(Key.Escape);
        inPanel.Focus();
        ui.Window.KeyDown(Key.Escape);
        CollectionAssert.AreEqual(new[] { "front", "panel" }, log);
    }

    [TestMethod]
    public void KeyHandlersOnTheFocusPathRunBeforeShortcuts()
    {
        int shortcut = 0;
        StackLayout item = Item().OnKeyDown(e => e.Handled = e.Matches(new KeyChord('a', KeyModifiers.Primary)));
        using var ui = Harness.Open(() => Column(item).Shortcut(new KeyChord('a', KeyModifiers.Primary), () => shortcut++));
        item.Focus();
        Assert.IsTrue(ui.Window.KeyDown('a', KeyModifiers.Control));
        Assert.AreEqual(0, shortcut);
    }

    [TestMethod]
    public void ShortcutsOnHiddenDisabledOrRemovedNodesAreInactive()
    {
        int count = 0;
        var shown = new Signal<bool>(true);
        var visible = new Signal<bool>(true);
        var enabled = new Signal<bool>(true);
        var chord = new KeyChord(NamedKey.F1);
        using var ui = Harness.Open(() => Column(
            Show(() => shown.Value, () => Stack().Shortcut(chord, () => count++)),
            Stack(Stack().Shortcut(chord, () => count += 10)).Visible(() => visible.Value),
            Stack().Shortcut(chord, () => count += 100).Enabled(() => enabled.Value)));

        // Front-most first: the last sibling wins until it is disabled, and so on.
        ui.Window.KeyDown(Key.FromNamed(NamedKey.F1));
        Assert.AreEqual(100, count);
        enabled.Value = false;
        ui.Settle();
        ui.Window.KeyDown(Key.FromNamed(NamedKey.F1));
        Assert.AreEqual(110, count);
        visible.Value = false;
        ui.Settle();
        ui.Window.KeyDown(Key.FromNamed(NamedKey.F1));
        Assert.AreEqual(111, count);
        shown.Value = false;
        ui.Settle();
        Assert.IsFalse(ui.Window.KeyDown(Key.FromNamed(NamedKey.F1)), "The shortcut went with its node.");
        Assert.AreEqual(111, count);
    }

    [TestMethod]
    public void ShortcutsAreInactiveWhileTheWindowLacksFocus()
    {
        int count = 0;
        using var ui = Harness.Open(() => Column(Stack().Shortcut(new KeyChord('n', KeyModifiers.Primary), () => count++)));
        ui.Window.SetFocused(false);
        Assert.IsFalse(ui.Window.KeyDown('n', KeyModifiers.Control));
        ui.Window.SetFocused(true);
        Assert.IsTrue(ui.Window.KeyDown('n', KeyModifiers.Control));
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void AContainingScopeLimitsShortcutsToItself()
    {
        var log = new List<string>();
        StackLayout ok = Item();
        ColumnLayout dialog = Column(ok).FocusScope(contain: true).Shortcut(new KeyChord(Key.Escape), () => log.Add("dialog"));
        using var ui = Harness.Open(() => Stack(
            Stack().Shortcut(new KeyChord('s', KeyModifiers.Primary), () => log.Add("save")),
            dialog));

        ui.Window.KeyDown('s', KeyModifiers.Control);
        ok.Focus();
        Assert.IsFalse(ui.Window.KeyDown('s', KeyModifiers.Control), "The window's shortcut is off while the dialog holds focus.");
        ui.Window.KeyDown(Key.Escape);
        CollectionAssert.AreEqual(new[] { "save", "dialog" }, log);
    }

    [TestMethod]
    public void WhileATextTargetHasFocusOnlyShortcutsWithControlOrMetaMatch()
    {
        int plain = 0, command = 0;
        var field = new FakeTextField();
        using var ui = Harness.Open(() => Column(field)
            .Shortcut(new KeyChord('k'), () => plain++)
            .Shortcut(new KeyChord('k', KeyModifiers.Primary), () => command++));

        ui.Window.KeyDown('k');
        Assert.AreEqual(1, plain);
        field.Focus();
        Assert.IsFalse(ui.Window.KeyDown('k'), "Typing is never taken for a shortcut.");
        Assert.IsTrue(ui.Window.KeyDown('k', KeyModifiers.Control));
        Assert.AreEqual(1, plain);
        Assert.AreEqual(1, command);
    }

    [TestMethod]
    public void KeysAndChordsCompareAsValues()
    {
        Assert.AreEqual((Key)'a', Key.FromCodePoint('a'));
        Key lower = 'a', upper = 'A';
        Assert.IsFalse(lower == upper, "Equality is exact; shortcuts compare without case.");
        Assert.IsTrue(((Key)'a').EqualsIgnoringCase('A'));
        Assert.IsTrue(((Key)'é').EqualsIgnoringCase('É'));
        Assert.IsFalse(Key.Enter.EqualsIgnoringCase('a'));
        Assert.AreEqual(NamedKey.Character, Key.Space.Named);
        Assert.AreEqual(0x1F600, Key.FromCodePoint(0x1F600).CodePoint);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Key.FromCodePoint(0xD800));
        Assert.ThrowsExactly<ArgumentException>(() => Key.FromNamed(NamedKey.Character));
        Assert.AreEqual(new KeyChord('s', KeyModifiers.Primary | KeyModifiers.CapsLock), new KeyChord('s', KeyModifiers.Primary));
        Assert.AreNotEqual(new KeyChord('s'), KeyChord.Physical(KeyCode.KeyS));
    }

    [TestMethod]
    public void EscapeClosesAPanelWhileItsSearchFieldHasFocus()
    {
        var open = new Signal<bool>(true);
        int typedShortcut = 0;
        using var ui = UITest.Mount(() => Column(
            Show(() => open.Value, () => Column(TextField().TestId("search"))
                .Shortcut(new KeyChord(Key.Escape), () => open.Value = false)
                .Shortcut(new KeyChord(Key.FromCodePoint('f')), () => typedShortcut++))));

        ui.Type(ui.FindByTestId("search"), "f");
        Assert.AreEqual(0, typedShortcut, "a character key types into the field");
        ui.Press(Key.Escape);
        Assert.IsFalse(open.Value, "a named key the field does not use reaches the panel's shortcut");
    }
}
