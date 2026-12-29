using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class OverflowRowTests
{
    private sealed record Item(string Id, float Width, int Order = 0, bool Separator = false);

    private readonly Dictionary<string, Node> _nodes = [];

    private OverflowRowNode<Item> Row(Func<IEnumerable<Item>> items, OverflowEdge edge = OverflowEdge.End, Node? leading = null) =>
        OverflowRow(items, item => item.Id, item => _nodes[item.Id] = Stack().Width(item.Width).Height(10),
            _ => Stack().Width(20).Height(10), edge, leading, item => item.Order, item => item.Separator);

    private static string Hidden(OverflowRowNode<Item> row) => string.Join(" ", row.GetOverflowedItems().Select(item => item.Id));

    private float X(string id) => _nodes[id].BoundsInWindow.X;

    [TestMethod]
    public void ItemsLeaveFromTheEndTheButtonCountsAndTheyComeBackWithTheirNodes()
    {
        Item[] items = [new("a", 40), new("b", 40), new("c", 40)];
        OverflowRowNode<Item> row = null!;
        var width = new Signal<float>(140);
        using var ui = Harness.Open(() => Stack(Stack(row = Row(() => items).Gap(10)).Width(() => width.Value).AlignItems(Align.Stretch)), 400, 100);
        Assert.AreEqual("", Hidden(row));
        Assert.IsFalse(row.OverflowButton.IsVisible);
        Node c = _nodes["c"];

        width.Value = 139;
        ui.Pump();
        Assert.AreEqual("c", Hidden(row));
        Assert.IsTrue(row.OverflowButton.IsVisible);
        Assert.AreEqual(row.BoundsInWindow.Right - 20, row.OverflowButton.BoundsInWindow.X, "The button is at the row's end.");

        width.Value = 119; // a, b and the button take 120.
        ui.Pump();
        Assert.AreEqual("b c", Hidden(row));

        width.Value = 140;
        ui.Pump();
        Assert.AreEqual("", Hidden(row));
        Assert.AreSame(c, _nodes["c"]);
        Assert.IsTrue(c.IsEffectivelyVisible);
        Assert.AreEqual(X("a") + 100, X("c"));
    }

    [TestMethod]
    public void AChangeInsideAHiddenItemOrInTheSourceDecidesAgain()
    {
        var items = new StateList<Item> { new("a", 40), new("b", 100) };
        OverflowRowNode<Item> row = null!;
        int seen = -1;
        using var ui = Harness.Open(() =>
        {
            row = Row(() => items);
            Effect.Start(() => seen = row.OverflowedCount);
            return Stack(Stack(row).Width(100));
        }, 400, 100);
        Assert.AreEqual("b", Hidden(row));
        Assert.AreEqual(1, seen);

        _nodes["b"].FixedWidth = 60;
        ui.Pump();
        Assert.AreEqual("", Hidden(row));
        Assert.AreEqual(0, seen);

        items.Insert(0, new Item("first", 30));
        ui.Pump();
        Assert.AreEqual("b", Hidden(row));

        _nodes["first"].IsVisible = false; // The application's own visibility: no space, and not overflowed.
        ui.Pump();
        Assert.AreEqual("", Hidden(row));
    }

    [TestMethod]
    public void ItemsWithAnOrderLeaveFirstTogetherAndTheLastOrderLeavesLast()
    {
        Item[] items = [new("keep", 40, int.MaxValue), new("x", 40, 1), new("a", 40), new("y", 40, 1), new("b", 40)];
        OverflowRowNode<Item> row = null!;
        var width = new Signal<float>(199);
        using var ui = Harness.Open(() => Stack(Stack(row = Row(() => items)).Width(() => width.Value)), 400, 100);
        Assert.AreEqual("x y", Hidden(row));

        width.Value = 139;
        ui.Pump();
        Assert.AreEqual("x y b", Hidden(row));
        width.Value = 60;
        ui.Pump();
        Assert.AreEqual("x a y b", Hidden(row));
    }

    [TestMethod]
    public void ASeparatorIsShownOnlyWhileItSeparates()
    {
        Item[] items = [new("a", 40), new("1", 10, 0, true), new("b", 40, 1), new("2", 10, 0, true), new("c", 40)];
        OverflowRowNode<Item> row = null!;
        var width = new Signal<float>(140);
        using var ui = Harness.Open(() => Stack(Stack(row = Row(() => items)).Width(() => width.Value)), 400, 100);
        Assert.IsTrue(_nodes["2"].IsEffectivelyVisible);

        width.Value = 139;
        ui.Pump();
        Assert.AreEqual("b", Hidden(row));
        Assert.IsTrue(_nodes["1"].IsEffectivelyVisible);
        Assert.IsFalse(_nodes["2"].IsEffectivelyVisible, "One separator between a and c.");

        width.Value = 100;
        ui.Pump();
        Assert.AreEqual("b c", Hidden(row));
        Assert.IsFalse(_nodes["1"].IsEffectivelyVisible, "None beside the button.");
    }

    [TestMethod]
    public void ItemsLeaveFromTheStartTheLastStaysNarrowerAndTheRowIsMirrored()
    {
        Item[] items = [new("a", 40), new("b", 40), new("c", 200)];
        OverflowRowNode<Item> row = null!;
        using var ui = Harness.Open(() => Stack(Stack(row = Row(() => items, OverflowEdge.Start).KeepLastItem(true)).Width(100))
            .Direction(LayoutDirection.RightToLeft), 400, 100);
        Assert.AreEqual("a b", Hidden(row));
        Rect button = row.OverflowButton.BoundsInWindow, last = _nodes["c"].BoundsInWindow;
        Assert.AreEqual(80, last.Width);
        Assert.AreEqual(row.BoundsInWindow.Right, button.Right);
        Assert.AreEqual(button.X, last.Right);
    }

    [TestMethod]
    public void AnItemsOrderFollowsState()
    {
        Item[] items = [new("a", 40), new("b", 40), new("c", 40)];
        var kept = new Signal<string>("a");
        OverflowRowNode<Item> row = null!;
        using var ui = Harness.Open(() => Stack(Stack(row = OverflowRow(() => items, item => item.Id, item => Stack().Width(item.Width).Height(10),
            _ => Stack().Width(20).Height(10), overflowOrder: item => item.Id == kept.Value ? int.MaxValue : 0)).Width(100)), 400, 100);
        Assert.AreEqual("c", Hidden(row));
        kept.Value = "c";
        ui.Pump();
        Assert.AreEqual("b", Hidden(row));
    }
}
