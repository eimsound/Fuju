using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class PointerEventTests
{
    [TestMethod]
    public void PressesBubbleFromTheNodeUnderThePointerWithLocalPositionsUntilHandled()
    {
        var log = new List<string>();
        StackLayout inner = Stack().Width(40).Height(40);
        StackLayout middle = Stack(inner).Padding(10).OnPointerPressed(e =>
        {
            log.Add($"middle {e.Position.X},{e.Position.Y} {e.Button} {e.ClickCount}");
            e.Handled = e.Button == PointerButton.Secondary;
        });
        inner.OnPointerPressed(e => log.Add($"inner {e.Position.X},{e.Position.Y} target={e.Target == inner}"));
        ColumnLayout outer = Column(middle).OnPointerPressed(_ => log.Add("outer"));
        using var ui = Harness.Open(() => outer);

        ui.Window.Down(new Point(15, 20));
        CollectionAssert.AreEqual(new[] { "inner 5,10 target=True", "middle 15,20 Primary 1", "outer" }, log);

        log.Clear();
        ui.Window.Up(new Point(15, 20));
        ui.Window.Down(new Point(15, 20), PointerButton.Secondary);
        CollectionAssert.AreEqual(new[] { "inner 5,10 target=True", "middle 15,20 Secondary 1" }, log, "handled: the outer node does not see it");
    }

    [TestMethod]
    public void MovesAndReleasesReachTheNodesUnderThePointer()
    {
        var log = new List<string>();
        StackLayout a = Stack().Width(40).Height(40).OnPointerMoved(e => log.Add($"move a {e.Position.X}")).OnPointerReleased(e => log.Add($"up a {e.Button}"));
        StackLayout b = Stack().Width(40).Height(40).OnPointerMoved(e => log.Add($"move b {e.Position.X}")).OnPointerReleased(e => log.Add($"up b {e.Button}"));
        using var ui = Harness.Open(() => Row(a, b));

        ui.Window.Move(10, 10);
        ui.Window.Down(new Point(10, 10));
        ui.Window.Move(50, 10);
        ui.Window.Up(new Point(50, 10));
        CollectionAssert.AreEqual(new[] { "move a 10", "move b 10", "up b Primary" }, log);
    }

    [TestMethod]
    public void ADoubleClickIsTheSecondPressTheSystemCountsAndGoesToTheNearestTaker()
    {
        int clicks = 0, inner = 0, outer = 0;
        StackLayout item = Stack().Width(40).Height(40).Clickable(() => clicks++).OnDoubleClick(() => inner++);
        using var ui = Harness.Open(() => Column(item).OnDoubleClick(() => outer++));

        ui.Window.Click(item);
        Assert.AreEqual(0, inner, "a single click is not a double click");
        Point centre = UITest.CenterOf(item);
        ui.Window.Down(centre, clickCount: 2);
        ui.Window.Up(centre, clickCount: 2);
        Assert.AreEqual(1, inner);
        Assert.AreEqual(0, outer, "only the nearest node that takes double clicks has it");
        Assert.AreEqual(2, clicks, "each press is still a click");

        ui.Window.Down(centre, clickCount: 3);
        ui.Window.Up(centre, clickCount: 3);
        Assert.AreEqual(1, inner, "a triple click's third press is not another double click");

        ui.Window.Down(centre, PointerButton.Secondary, clickCount: 2);
        Assert.AreEqual(1, inner, "only the primary button double-clicks");
    }

    [TestMethod]
    public void UITestDoubleClickDrivesOnDoubleClick()
    {
        int opened = 0;
        using var ui = UITest.Mount(() => Text("Document").OnDoubleClick(() => opened++).TestId("file"));
        ui.DoubleClick(ui.FindByTestId("file"));
        Assert.AreEqual(1, opened);
    }

    [TestMethod]
    public void DisabledNodesAndTheirInsidesGetNoPointerEvents()
    {
        int pressed = 0, doubled = 0, outer = 0;
        var enabled = new Signal<bool>(false);
        StackLayout item = Stack().Width(40).Height(40).OnPointerPressed(_ => pressed++).OnDoubleClick(() => doubled++);
        using var ui = Harness.Open(() => Column(Stack(item).Enabled(enabled)).OnPointerPressed(_ => outer++));

        Point centre = UITest.CenterOf(item);
        ui.Window.Down(centre, clickCount: 2);
        ui.Window.Up(centre, clickCount: 2);
        Assert.AreEqual(0, pressed);
        Assert.AreEqual(0, doubled);
        Assert.AreEqual(1, outer, "the enabled ancestor above the disabled one still sees it");

        enabled.Value = true;
        Reactive.Flush();
        ui.Window.Down(centre, clickCount: 2);
        Assert.AreEqual(1, pressed);
        Assert.AreEqual(1, doubled);
    }

    [TestMethod]
    public void RoutingAPointerEventAllocatesNothing()
    {
        int seen = 0;
        StackLayout item = Stack().Width(40).Height(40).OnPointerMoved(_ => seen++).OnPointerPressed(_ => seen++).OnPointerReleased(_ => seen++);
        using var ui = Harness.Open(() => Column(item));
        Point centre = UITest.CenterOf(item);
        for (int i = 0; i < 4; i++)
        {
            ui.Window.Move(centre);
            ui.Window.Down(centre);
            ui.Window.Up(centre);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 16; i++)
        {
            ui.Window.Move(new Point(centre.X + (i % 2), centre.Y));
            ui.Window.Down(centre);
            ui.Window.Up(centre);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.IsTrue(seen > 48);
    }
}

[TestClass]
public sealed class TextFieldShortcutTests
{
    [TestMethod]
    public void EscapeIsAShortcutWhileATextFieldHasFocus()
    {
        int closed = 0, typed = 0, saved = 0;
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField(""))
            .Shortcut(new KeyChord(Key.Escape), () => closed++)
            .Shortcut(new KeyChord('s'), () => typed++)
            .Shortcut(new KeyChord('s', KeyModifiers.Primary), () => saved++));
        ui.Window.Click(field);
        Assert.IsTrue(field.IsFocused);

        Assert.IsTrue(ui.Window.KeyDown(NamedKey.Escape));
        Assert.AreEqual(1, closed, "a named key the field does not use reaches the shortcuts");

        Assert.IsFalse(ui.Window.KeyDown('s'), "a character key is left to the platform, which types it");
        Assert.AreEqual(0, typed, "and is no shortcut while the field has focus");
        Assert.IsTrue(ui.Window.KeyDown('s', KeyModifiers.Control));
        Assert.AreEqual(1, saved, "a chord with Control or Meta is a shortcut, as before");
    }

    [TestMethod]
    public void KeysTheFieldUsesDoNotReachTheShortcuts()
    {
        int home = 0;
        TextEditorNode field = null!;
        using Harness ui = Harness.Open(() => Column(field = TextField("abc")).Shortcut(new KeyChord(Key.FromNamed(NamedKey.Home)), () => home++));
        ui.Window.Click(field);
        Assert.IsTrue(ui.Window.KeyDown(NamedKey.Home));
        Assert.AreEqual(0, home, "Home moves the caret in the field");
    }
}
