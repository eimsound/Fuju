using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Input;

/// <summary>A node kept alive only to play its exit animation is out of reach of Tab and of shortcuts.</summary>
[TestClass]
public sealed class ExitingInputTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static StackLayout Item() => Stack().Width(20).Height(20).Focusable();

    private static List<Node> TabOrder(Harness ui)
    {
        ui.Host.Input.BuildOrder(ui.Root);
        var order = new List<Node>(ui.Host.Input.Order);
        ui.Host.Input.Order.Clear();
        return order;
    }

    [TestMethod]
    public void TabSkipsAnExitingNode()
    {
        var shown = new Signal<bool>(true);
        StackLayout a = Item(), c = Item();
        StackLayout leaving = null!;
        using var ui = Harness.Open(() => Column(a, Show(() => shown.Value, () => leaving = Item()
            .Exit(s => s.Opacity(0), FluentMotion.ControlFaster)), c));
        CollectionAssert.AreEqual(new Node[] { a, leaving, c }, TabOrder(ui));

        shown.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(leaving.IsExiting);
        CollectionAssert.AreEqual(new Node[] { a, c }, TabOrder(ui));

        a.Focus();
        ui.Window.Tab();
        Assert.AreSame(c, ui.Host.FocusedNode, "Tab passes the exiting node.");
    }

    [TestMethod]
    public void TabSkipsTheFocusableDescendantsOfAnExitingNode()
    {
        var shown = new Signal<bool>(true);
        StackLayout a = Item(), inner = Item(), c = Item();
        StackLayout leaving = null!;
        using var ui = Harness.Open(() => Column(a, Show(() => shown.Value, () => leaving = Stack(inner)
            .Exit(s => s.Opacity(0), FluentMotion.ControlFaster)), c));
        CollectionAssert.AreEqual(new Node[] { a, inner, c }, TabOrder(ui));

        shown.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(leaving.IsExiting);
        CollectionAssert.AreEqual(new Node[] { a, c }, TabOrder(ui));
    }

    [TestMethod]
    public void AShortcutOnAnExitingNodeOrInsideOneDoesNotFire()
    {
        var shown = new Signal<bool>(true);
        int own = 0, nested = 0;
        StackLayout leaving = null!;
        using var ui = Harness.Open(() => Column(Item(), Show(() => shown.Value, () => leaving = Stack(
                Stack().Shortcut(new KeyChord('n', KeyModifiers.Control), () => nested++))
            .Shortcut(new KeyChord('o', KeyModifiers.Control), () => own++)
            .Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));
        Assert.IsTrue(ui.Window.KeyDown('o', KeyModifiers.Control));
        Assert.IsTrue(ui.Window.KeyDown('n', KeyModifiers.Control));

        shown.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(leaving.IsExiting);
        Assert.IsFalse(ui.Window.KeyDown('o', KeyModifiers.Control), "the exiting node's own shortcut");
        Assert.IsFalse(ui.Window.KeyDown('n', KeyModifiers.Control), "a shortcut inside the exiting node");
        Assert.AreEqual(1, own);
        Assert.AreEqual(1, nested);
    }
}
