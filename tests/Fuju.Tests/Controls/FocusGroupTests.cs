using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class FocusGroupTests
{
    private static string Focused(Harness ui) => Find<TextNode>(ui.Host.FocusedNode!).Content;

    [TestMethod]
    public void TheKeysFollowTheTreeAsItemsComeAndGo()
    {
        var items = new StateList<string> { "a", "c", "d" };
        var selected = new Signal<string>("c");
        var disabled = new Signal<string>("");
        var group = new FocusGroup { Orientation = Orientation.Vertical, Wraps = true, SelectsOnMove = true };
        using Harness ui = Harness.Open(() => Column(
            Button("Before", () => { }),
            Column(For(() => items, k => k, k => group.Add(Stack(Text(k)).Selectable(() => selected.Value == k, () => selected.Value = k).Enabled(() => disabled.Value != k)))),
            Button("After", () => { })));
        items.Insert(1, "b");
        Finish(ui);
        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreEqual("c", Focused(ui), "Tab enters at the selected item");
        PressKey(ui, NamedKey.ArrowUp);
        Assert.AreEqual("b", Focused(ui), "the item added last is where it is in the list");
        Assert.AreEqual("b", selected.Value);
        PressKey(ui, NamedKey.End);
        Assert.AreEqual("d", Focused(ui));
        PressKey(ui, NamedKey.ArrowDown);
        Assert.AreEqual("a", Focused(ui), "wraps");
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreEqual("a", Focused(ui), "the other axis is the page's");
        disabled.Value = "b";
        PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Control);
        Assert.AreEqual("c", Focused(ui), "skips the disabled one");
        Assert.AreEqual("a", selected.Value, "Control only moves");
        ui.Window.Tab();
        Assert.AreEqual("After", Focused(ui), "one stop");

        items.Remove("a");
        Finish(ui);
        ui.Window.Tab(backward: true);
        Assert.AreEqual("c", Focused(ui), "the selected item is gone: Tab enters at the first enabled one");
    }

    [TestMethod]
    public void AToolbarMovesFocusOnlyMirroredAndIsEnteredWhereItWasLeft()
    {
        var group = new FocusGroup { Orientation = Orientation.Horizontal };
        int clicks = 0;
        Node Tool(string name, int section = 0) => group.Add(Button(name, () => clicks++), section: section);
        using Harness ui = Harness.Open(() => Column(
            Row(Tool("Cut"), Tool("Copy"), Tool("Paste"), Tool("Help", section: 1)),
            Button("After", () => { })).Direction(LayoutDirection.RightToLeft));
        ui.Window.Tab();
        Assert.AreEqual("Cut", Focused(ui));
        PressKey(ui, NamedKey.ArrowLeft);
        Assert.AreEqual("Copy", Focused(ui));
        ui.Window.Tab();
        Assert.AreEqual("Help", Focused(ui), "another section is another stop");
        PressKey(ui, NamedKey.Home);
        Assert.AreEqual("Help", Focused(ui), "Home stays in the section");
        ui.Window.Tab();
        Assert.AreEqual("After", Focused(ui));
        ui.Window.Tab(backward: true);
        ui.Window.Tab(backward: true);
        Assert.AreEqual("Copy", Focused(ui));
        PressKey(ui, NamedKey.End);
        Assert.AreEqual("Paste", Focused(ui));
        PressKey(ui, NamedKey.ArrowLeft);
        Assert.AreEqual("Help", Focused(ui), "the arrows go on into the next section");
        Assert.AreEqual(0, clicks);
    }
}
