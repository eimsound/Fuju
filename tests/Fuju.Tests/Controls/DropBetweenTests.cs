using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Where a drop between the children of a container goes, and what scrolls on the way.</summary>
[TestClass]
public sealed class DropBetweenTests
{
    private static readonly DataFormat Card = DataFormat.Custom("test.card");

    private static Node Box(string name, float width, float height) =>
        Text(name).Width(width).Height(height).DragSource(() => new DragContent().Add(Card, () => name));

    private static IPlatformDragSource Lift(Harness ui, Node node)
    {
        Point at = UITest.CenterOf(node);
        ui.Window.Move(at);
        ui.Window.Down(at);
        ui.Window.Move(new Point(at.X + ui.Window.DragThreshold + 4, at.Y));
        Finish(ui);
        IPlatformDragSource drag = ui.Window.ActiveDrag!;
        ui.Window.DragEnter(new TestDragData(drag), at, drag.AllowedEffects);
        return drag;
    }

    [TestMethod]
    public void ADropGoesBetweenTheNearestChildrenOfAColumnAndOfAWrap()
    {
        List<(string Name, int Index)> drops = [];
        DropBetweenNode column = null!, wall = null!;
        Node card = null!;
        void Take(DropBetweenEventArgs e) => drops.Add(((string)e.Drop.Data.GetLocal(Card)!, e.Index));
        using Harness ui = Harness.Open(
            () => Row(
                column = DropBetween(Column(card = Box("A", 100, 40), For(() => new[] { "B", "C" }, x => x, x => Box(x, 100, 40))).Gap(10), Card, Take,
                    e => e.Index != 1),
                wall = DropBetween(Wrap(Box("1", 40, 40), Box("2", 40, 40), Box("3", 40, 40)).Gap(10).Width(100), Card, Take)).Gap(20),
            width: 400, height: 300);
        Finish(ui);

        Point In(Node node, float x, float y) => node.PointToWindow(new Point(x, y));
        IPlatformDragSource drag = Lift(ui, card);
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(In(column, 50, 45), drag.AllowedEffects), "refused at that place");
        Assert.AreEqual(default, column.Line);
        Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(In(column, 50, 94), drag.AllowedEffects));
        Assert.AreEqual(new Rect(0, 94, 100, 2), column.Line, "in the middle of the gap");

        // From one container to another; the third box is on the wrap's second line.
        Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(In(wall, 52, 20), drag.AllowedEffects));
        Assert.AreEqual(default, column.Line, "the drag left it");
        Assert.AreEqual(new Rect(44, 0, 2, 40), wall.Line);
        Point end = In(wall, 90, 70);
        ui.Window.DragOver(end, drag.AllowedEffects);
        ui.Window.EndDrag(ui.Window.DropAt(end, drag.AllowedEffects));
        CollectionAssert.AreEqual(new[] { ("A", 3) }, drops);
        Assert.AreEqual(default, wall.Line);
    }

    [TestMethod]
    public void ADragFromOneListGoesBetweenTheItemsOfAnotherWhichScrolls()
    {
        int index = -1;
        ListViewNode<int, int> target = null!;
        Node card = null!;
        using Harness ui = Harness.Open(
            () => Row(
                card = Box("A", 100, 40),
                DropBetween(target = ListView(() => Enumerable.Range(0, 50), x => x, x => Text($"{x}")), Card, e => index = e.Index).Width(150))
                .AlignItems(Align.Stretch),
            width: 400, height: 240);
        Finish(ui);

        IPlatformDragSource drag = Lift(ui, card);
        var low = new Point(150, 238);
        Assert.AreEqual(DragEffects.Move, ui.Window.DragOver(low, drag.AllowedEffects));
        Tick(ui, 60);
        int first = target.Items.FirstVisibleIndex;
        Assert.IsGreaterThan(5, first, "held near the end, it scrolls");
        ui.Window.DragOver(new Point(150, 120), drag.AllowedEffects);
        Tick(ui, 2);
        ui.Window.EndDrag(ui.Window.DropAt(new Point(150, 120), drag.AllowedEffects));
        Assert.IsTrue(index > first && index <= target.Items.LastVisibleIndex, "an index among all the items: " + index);
    }
}
