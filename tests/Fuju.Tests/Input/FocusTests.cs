using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class FocusTests
{
    private static readonly Color Normal = Color.Rgb(10, 10, 10);
    private static readonly Color Focus = Color.Rgb(40, 40, 40);
    private static readonly Color Ring = Color.Rgb(0, 0, 200);

    private static StackLayout Item(float size = 20) => Stack().Width(size).Height(size).Focusable();

    private static List<Node> TabOrder(Harness ui)
    {
        ui.Host.Input.BuildOrder(ui.Root);
        var order = new List<Node>(ui.Host.Input.Order);
        ui.Host.Input.Order.Clear();
        return order;
    }

    [TestMethod]
    public void APressFocusesTheNearestFocusableNodeAndAPressElsewhereClearsFocus()
    {
        TextNode label = Text("label");
        StackLayout button = Stack(label).Padding(10).Clickable(() => { });
        using var ui = Harness.Open(() => Column(button, Stack().Width(50).Height(50)));

        ui.Window.Click(label);
        Assert.AreSame(button, ui.Host.FocusedNode, "The clickable ancestor of the pressed text takes focus.");
        Assert.IsTrue(button.IsFocused);

        ui.Window.Click(300, 250);
        Assert.IsNull(ui.Host.FocusedNode, "Pressing something that cannot take focus clears it.");
        Assert.IsFalse(button.IsFocused);
    }

    [TestMethod]
    public void TabVisitsFocusableNodesInTreeOrderAndWraps()
    {
        StackLayout a = Item(), b = Item(), c = Item();
        using var ui = Harness.Open(() => Column(a, Row(Text("not focusable"), b), c));

        Assert.IsTrue(ui.Window.Tab());
        Assert.AreSame(a, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreSame(b, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreSame(c, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreSame(a, ui.Host.FocusedNode, "Tab wraps at the end.");

        ui.Window.Tab(backward: true);
        Assert.AreSame(c, ui.Host.FocusedNode, "Shift+Tab goes back, wrapping at the start.");
        ui.Window.Tab(backward: true);
        Assert.AreSame(b, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void TabDoesNothingWithControlAltOrMetaAndIsUnhandledWithNothingFocusable()
    {
        StackLayout a = Item();
        using (var ui = Harness.Open(() => Column(a)))
        {
            Assert.IsFalse(ui.Window.Press(Key.Tab, KeyModifiers.Control));
            Assert.IsNull(ui.Host.FocusedNode);
        }

        using (var empty = Harness.Open(() => Column(Text("nothing to focus"))))
            Assert.IsFalse(empty.Window.Tab(), "With nothing to focus, Tab is left to the platform.");
    }

    [TestMethod]
    public void FocusOrderSortsWithinAScopeAndKeepsTreeOrderForTies()
    {
        StackLayout a = Item(), b = Item().FocusOrder(-1), c = Item(), d = Item().FocusOrder(2);
        using var ui = Harness.Open(() => Column(a, b, c, d));
        CollectionAssert.AreEqual(new Node[] { b, a, c, d }, TabOrder(ui));
    }

    [TestMethod]
    public void AScopeIsOneStopInItsParentsOrderAndItsContentsFollowAsABlock()
    {
        StackLayout a = Item(), inner1 = Item().FocusOrder(1), inner2 = Item(), b = Item();
        ColumnLayout sidebar = Column(inner1, inner2).FocusScope().FocusOrder(5);
        using var ui = Harness.Open(() => Row(sidebar, Column(a, b)));

        // The sidebar comes first in the tree but sorts after its siblings; inside it, its own order applies.
        CollectionAssert.AreEqual(new Node[] { a, b, inner2, inner1 }, TabOrder(ui));

        ui.Window.Tab();
        ui.Window.Tab();
        ui.Window.Tab();
        Assert.AreSame(inner2, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreSame(inner1, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreSame(a, ui.Host.FocusedNode, "A group scope does not hold Tab.");
    }

    [TestMethod]
    public void AFocusableScopeIsVisitedBeforeItsContents()
    {
        StackLayout inner = Item();
        StackLayout list = Stack(inner).Focusable().FocusScope();
        using var ui = Harness.Open(() => Column(Item(), list));
        List<Node> order = TabOrder(ui);
        Assert.HasCount(3, order);
        Assert.AreSame(list, order[1]);
        Assert.AreSame(inner, order[2]);
    }

    [TestMethod]
    public void AContainingScopeKeepsTabInside()
    {
        StackLayout outside = Item(), first = Item(), second = Item();
        ColumnLayout dialog = Column(first, second).FocusScope(contain: true);
        using var ui = Harness.Open(() => Column(outside, dialog));

        Assert.IsTrue(first.Focus());
        ui.Window.Tab();
        Assert.AreSame(second, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreSame(first, ui.Host.FocusedNode, "Tab wraps inside the dialog.");
        ui.Window.Tab(backward: true);
        Assert.AreSame(second, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void HiddenAndDisabledNodesAreSkippedAndCannotTakeFocus()
    {
        StackLayout a = Item(), hidden = Item().Visible(false), disabled = Item().Enabled(false), insideDisabled = Item(), b = Item();
        using var ui = Harness.Open(() => Column(a, hidden, disabled, Stack(insideDisabled).Enabled(false), Stack(Item()).Visible(false), b));

        CollectionAssert.AreEqual(new Node[] { a, b }, TabOrder(ui));
        Assert.IsFalse(hidden.Focus());
        Assert.IsFalse(disabled.Focus());
        Assert.IsFalse(insideDisabled.Focus(), "Disabled is inherited.");
        Assert.IsNull(ui.Host.FocusedNode);
    }

    [TestMethod]
    public void ProgrammaticFocusNeedsAFocusableMountedNode()
    {
        StackLayout plain = Stack().Width(10).Height(10);
        StackLayout notFocusable = Stack().Width(10).Height(10).Clickable(() => { }).Focusable(false);
        StackLayout detached = Item();
        StackLayout item = Item();
        using var ui = Harness.Open(() => Column(plain, notFocusable, item));

        Assert.IsFalse(plain.Focus());
        Assert.IsFalse(notFocusable.Focus(), ".Focusable(false) overrides the clickable default.");
        Assert.IsFalse(detached.Focus());
        Assert.IsTrue(item.Focus());
        Assert.AreSame(item, ui.Host.FocusedNode);
        Assert.IsTrue(item.Focus(), "Focusing the focused node again succeeds.");
        Assert.IsTrue(ui.Host.MoveFocus());
        Assert.AreSame(item, ui.Host.FocusedNode, "The only stop wraps to itself.");
    }

    [TestMethod]
    public void RemovingTheFocusedSubtreeReturnsFocusToWhatHadItBefore()
    {
        var dialogOpen = new Signal<bool>(false);
        StackLayout opener = Item();
        StackLayout ok = null!;
        using var ui = Harness.Open(() => Column(opener, Show(() => dialogOpen.Value, () => Column(ok = Item()).FocusScope(contain: true))));

        opener.Focus();
        dialogOpen.Value = true;
        ui.Settle();
        Assert.IsTrue(ok.Focus());

        dialogOpen.Value = false;
        ui.Settle();
        Assert.AreSame(opener, ui.Host.FocusedNode, "Closing the dialog gives focus back to the opener.");
    }

    [TestMethod]
    public void RemovingTheFocusedNodeMovesFocusToAFocusableAncestorFirst()
    {
        var shown = new Signal<bool>(true);
        StackLayout other = Item(), child = null!, list = null!;
        using var ui = Harness.Open(() => Column(other, list = Stack(Show(() => shown.Value, () => child = Item())).Focusable()));

        other.Focus();
        child.Focus();
        shown.Value = false;
        ui.Settle();
        Assert.AreSame(list, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void HidingOrDisablingTheFocusedNodeMovesFocusAway()
    {
        var visible = new Signal<bool>(true);
        var enabled = new Signal<bool>(true);
        StackLayout first = Item(), second = null!, third = null!;
        using var ui = Harness.Open(() => Column(first, second = Item().Visible(() => visible.Value), third = Item().Enabled(() => enabled.Value)));

        first.Focus();
        second.Focus();
        visible.Value = false;
        ui.Settle();
        Assert.AreSame(first, ui.Host.FocusedNode, "Hidden: back to the previous focus.");

        third.Focus();
        enabled.Value = false;
        ui.Settle();
        Assert.AreSame(first, ui.Host.FocusedNode, "Disabled: the most recent node that can still take focus.");

        Assert.IsFalse(third.Focus(), "A disabled node cannot take focus back.");
    }

    [TestMethod]
    public void WhenNothingElseCanTakeFocusItIsCleared()
    {
        var visible = new Signal<bool>(true);
        StackLayout only = null!;
        using var ui = Harness.Open(() => Column(only = Item().Visible(() => visible.Value)));
        only.Focus();
        visible.Value = false;
        ui.Settle();
        Assert.IsNull(ui.Host.FocusedNode);
    }

    [TestMethod]
    public void FocusChangedHandlersRunOnGainAndLoss()
    {
        var log = new List<string>();
        StackLayout a = Item().OnFocusChanged(f => log.Add("a" + (f ? "+" : "-")));
        StackLayout b = Item().OnFocusChanged(f => log.Add("b" + (f ? "+" : "-")));
        using var ui = Harness.Open(() => Column(a, b));

        a.Focus();
        b.Focus();
        ui.Window.Click(300, 250);
        CollectionAssert.AreEqual(new[] { "a+", "a-", "b+", "b-" }, log);
    }

    [TestMethod]
    public void TheFocusedStyleShowsWhileFocusedAndOnlyWhileTheWindowHasFocus()
    {
        StackLayout box = Item(50).Background(Normal).Focused(s => s.Background(Focus));
        using var ui = Harness.Open(() => Stack(box));

        box.Focus();
        ui.Settle();
        Assert.AreEqual(Focus, ui.Scene.Quads[0].Background);

        ui.Window.SetFocused(false);
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background, "No focus style in a background window.");
        Assert.AreSame(box, ui.Host.FocusedNode, "The window keeps its focused node.");
        Assert.IsFalse(ui.Host.IsFocused);

        ui.Window.SetFocused(true);
        ui.Settle();
        Assert.AreEqual(Focus, ui.Scene.Quads[0].Background);
    }

    [TestMethod]
    public void TheFocusVisibleStyleShowsForKeyboardFocusButNotForAPress()
    {
        StackLayout box = Item(50).Background(Normal).FocusVisible(s => s.Ring(Ring, 2, 1)).Clickable(() => { });
        using var ui = Harness.Open(() => Stack(box));
        int quads = ui.Scene.Quads.Length;

        ui.Window.Click(box);
        ui.Settle();
        Assert.AreSame(box, ui.Host.FocusedNode);
        Assert.AreEqual(quads, ui.Scene.Quads.Length, "No ring after a press.");

        ui.Window.Tab(); // The only stop: focus stays, now by keyboard.
        ui.Settle();
        Assert.AreEqual(quads + 1, ui.Scene.Quads.Length);
        Quad ring = ui.Scene.Quads[^1];
        Assert.AreEqual(Ring, ring.BorderColor);
        Assert.AreEqual(new Rect(-3, -3, 56, 56), ring.Bounds, "Outside the node by offset plus width.");
        Assert.AreEqual(0, ring.Background.A);

        box.Focus(); // Programmatic focus after keyboard use stays visible.
        ui.Settle();
        Assert.AreEqual(quads + 1, ui.Scene.Quads.Length);
    }

    [TestMethod]
    public void TheButtonShowsARingForKeyboardFocus()
    {
        using var ui = Harness.Open(() => Column(Button("OK", () => { })));
        StackLayout button = ui.One<StackLayout>();
        int quads = ui.Scene.Quads.Length;
        Assert.IsFalse(button.IsFocusVisible);

        ui.Window.Tab();
        ui.Settle();
        Assert.AreSame(button, ui.Host.FocusedNode);
        Assert.IsTrue(button.IsFocusVisible);
        Assert.IsGreaterThan(quads, ui.Scene.Quads.Length, "focus ring adds border quads");
        Quad ring = ui.Scene.Quads.ToArray().Skip(quads).First(q => q.BorderColor.A > 0 && q.Background.A == 0);
        Assert.IsGreaterThan(button.Size.Width, ring.Bounds.Width);
        Assert.IsGreaterThan(button.Size.Height, ring.Bounds.Height);
        Assert.IsGreaterThan(0f, ring.CornerRadii.TopLeft, "The ring follows the button's rounded corners.");
    }
}
