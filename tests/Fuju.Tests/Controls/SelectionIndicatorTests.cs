using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SelectionIndicatorTests
{
    private const float RowHeight = 40;

    private static Node Item(string key, Signal<string?> selected) =>
        Stack(Text(key)).Height(RowHeight).Selectable(() => selected.Value == key, () => selected.Value = key);

    private static List<Quad> Bars(Harness ui)
    {
        Color accent = ui.Host.PaintEnvironment.Theme.Get(NavigationViewStyles.SelectionIndicator);
        var bars = new List<Quad>();
        foreach (Quad q in ui.Scene.Quads)
        {
            if (q.Background == accent)
                bars.Add(q);
        }

        return bars;
    }

    private static Rect Bar(Harness ui)
    {
        List<Quad> bars = Bars(ui);
        Assert.HasCount(1, bars);
        return bars[0].Bounds;
    }

    [TestMethod]
    public void TheBarStretchesToTheNextItemOfAnApplicationsOwnListAndSettlesOnIt()
    {
        var selected = new Signal<string?>("a");
        var items = new StateList<string> { "a", "b", "c", "d" };
        using Harness ui = Harness.Open(() => SelectionIndicator(Column(For(() => items, k => k, k => Item(k, selected))).AlignItems(Align.Stretch)));
        Assert.AreEqual(new Rect(0, 12, 3, 16), Bar(ui));

        selected.Value = "c";
        Step(ui, 5);
        Rect moving = Bar(ui);
        Assert.IsGreaterThan(16, moving.Height, "the end ahead moves before the one behind");
        Assert.IsGreaterThan(12, moving.Y);
        Finish(ui);
        Assert.AreEqual(new Rect(0, 92, 3, 16), Bar(ui));

        items.Insert(0, "first");
        ui.Window.Frame();
        Assert.AreEqual(132, Bar(ui).Y, "the bar goes with its item, without a slide, when the list around it changes");

        selected.Value = null;
        Finish(ui);
        Assert.IsEmpty(Bars(ui));
        selected.Value = "a";
        ui.Window.Frame();
        ui.Window.Frame();
        Assert.AreEqual(new Rect(0, 52, 3, 16), Bar(ui), "after nothing was selected it appears in place");
    }

    [TestMethod]
    public void AlongARowTheBarLiesUnderTheItemAndUnderReducedMotionItJumps()
    {
        var selected = new Signal<string?>("a");
        using Harness ui = Harness.Open(() => SelectionIndicator(Row(Item("a", selected).Width(60), Item("b", selected).Width(100)), Orientation.Horizontal)
            .Direction(LayoutDirection.RightToLeft));
        Assert.AreEqual(new Rect(362, 37, 16, 3), Bar(ui), "the first item is at the right");
        ui.Host.Clock.ReducesMotion = true;
        selected.Value = "b";
        ui.Window.Frame();
        Assert.AreEqual(new Rect(282, 37, 16, 3), Bar(ui));
    }

    [TestMethod]
    public void InALazyListTheBarGoesWithARecycledItemAndComesInFromTheEdgeItLeftBy()
    {
        var selected = new Signal<string?>("1");
        ListNode<int, int> list = null!;
        using Harness ui = Harness.Open(() => SelectionIndicator(
            list = List(() => Enumerable.Range(0, 500), i => i, i => Item(i.ToString(), selected))), height: 200);
        Assert.AreEqual(52, Bar(ui).Y);

        list.ScrollTo(0, 60);
        Finish(ui);
        Assert.IsLessThanOrEqualTo(8, Bar(ui).Bottom, "it scrolls with its row");

        list.ScrollTo(0, 4000);
        Finish(ui);
        Assert.IsNull(list.MaterializedNode(1));
        Assert.IsEmpty(Bars(ui));

        list.ScrollTo(0, 0);
        ui.Window.Frame();
        Assert.AreEqual(52, Bar(ui).Y, "the row built again shows the bar in place");

        list.ScrollTo(0, 4000);
        Finish(ui);
        selected.Value = "102";
        Step(ui, 4);
        Rect entering = Bar(ui);
        Assert.IsLessThan(80 + 12, entering.Y, "it comes from the edge the selected row was scrolled past");
        Assert.IsGreaterThanOrEqualTo(-16, entering.Y);
        Finish(ui);
        Assert.AreEqual(80 + 12, Bar(ui).Y);

        selected.Value = "300";
        Finish(ui);
        Assert.IsEmpty(Bars(ui), "the selected row is not there");
        list.ScrollToIndex(300);
        Step(ui, 1);
        Assert.AreEqual(12, Bar(ui).Y, "it appears in place once the row is scrolled to");
    }

    [TestMethod]
    public void BetweenTwoScrollingContainersTheBarCrossesFromTheEdgeOfTheOneItLeaves()
    {
        var selected = new Signal<string?>("0");
        ScrollViewNode upper = null!;
        using Harness ui = Harness.Open(() => SelectionIndicator(Column(
            upper = ScrollView(Column(For(() => Enumerable.Range(0, 20), i => i, i => Item(i.ToString(), selected))).AlignItems(Align.Stretch)).Height(120),
            Stack().Height(40),
            ScrollView(Column(Item("x", selected), Item("y", selected)).AlignItems(Align.Stretch)).Height(80)).AlignItems(Align.Stretch)));
        upper.ScrollTo(0, 400);
        Finish(ui);
        selected.Value = "y";
        Step(ui, 6);
        Rect crossing = Bar(ui);
        Assert.IsGreaterThanOrEqualTo(0, crossing.Y, "it leaves by the edge its item was scrolled past, not from where the item is");
        Assert.IsGreaterThan(120, crossing.Bottom, "it shows between the two");
        Finish(ui);
        Assert.AreEqual(160 + 40 + 12, Bar(ui).Y);
    }

    [TestMethod]
    public void ScrollingUnderTheBarAllocatesNothing()
    {
        var selected = new Signal<string?>("3");
        ScrollViewNode view = null!;
        using Harness ui = Harness.Open(() => SelectionIndicator(
            view = ScrollView(Column(For(() => Enumerable.Range(0, 20), i => i, i => Item(i.ToString(), selected))))), height: 200);
        Allocations.AssertNone(16, i =>
        {
            view.ScrollTo(0, 10 + (i < 8 ? i : 15 - i));
            ui.Window.Frame();
        }, "frames that scroll the selected item");
    }

    [TestMethod]
    public void ANavigationViewsBarIsAtTheStartEdgeInRightToLeftLayout()
    {
        var selected = new Signal<string?>("home");
        using Harness ui = Harness.Open(() => NavigationView(() => selected.Value, k => selected.Value = k,
            [NavigationViewItem("home", "Home"), NavigationViewItem("music", "Music")], () => Text("Page"), paneMode: NavigationPaneMode.Left)
            .Direction(LayoutDirection.RightToLeft), width: 1100, height: 400);
        Assert.AreEqual(1100 - 4 - 3, Bar(ui).X);
    }

    [TestMethod]
    public void ANavigationViewsBarGoesWithARowThatScrollsAwayAndIsOnItWhenItComesBack()
    {
        var selected = new Signal<string?>("2");
        NavigationEntry[] items = [.. Enumerable.Range(0, 1000).Select(i => NavigationViewItem(i.ToString(), "Item " + i))];
        NavigationViewNode view = null!;
        using Harness ui = Harness.Open(() => view = NavigationView(() => selected.Value, k => selected.Value = k, items, () => Text("Page"),
            paneMode: NavigationPaneMode.Left), width: 1100, height: 400);
        Rect at = Bar(ui);
        view.BringItemIntoView("900");
        Finish(ui);
        Assert.IsEmpty(Bars(ui));
        view.BringItemIntoView("0");
        Finish(ui);
        Assert.AreEqual(at, Bar(ui));
    }
}
