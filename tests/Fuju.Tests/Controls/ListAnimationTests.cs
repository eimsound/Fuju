using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Enter and exit animations of the lazy list's items.</summary>
[TestClass]
public sealed class ListAnimationTests
{
    private static Node Item(int i) => Stack().Height(40).Background(Color.Rgb(200, 0, 0))
        .Enter(s => s.Opacity(0))
        .Exit(s => s.Opacity(0));

    private static (Fakes.Harness Ui, ListNode<int, int> List, StateList<int> Items) Open()
    {
        var items = new StateList<int>();
        for (int i = 0; i < 100; i++)
            items.Add(i);
        ListNode<int, int> list = null!;
        Fakes.Harness ui = Fakes.Harness.Open(() => Column(list = List(() => items, i => i, Item).Height(200)).AlignItems(Align.Stretch), width: 200, height: 300);
        return (ui, list, items);
    }

    [TestMethod]
    public void AnInsertedItemEntersAndItemsScrolledIntoViewDoNot()
    {
        var (ui, list, items) = Open();
        using (ui)
        {
            Assert.AreEqual(1, list.Materialized.First().Node.PeekStyle().Opacity, "the first items do not enter");
            items.Insert(1, 1000);
            Assert.IsTrue(ui.Window.Frame());
            Node inserted = list.Materialized.Single(m => m.Index == 1).Node;
            Assert.IsTrue(inserted.StyleDataOrNull!.Current.Opacity < 1, "the inserted item starts from its enter style");
            Finish(ui);
            Assert.AreEqual(1, inserted.StyleDataOrNull!.Current.Opacity);

            ui.Window.Scroll(new Point(50, 50), 0, 400);
            Assert.IsTrue(ui.Window.Frame());
            foreach ((int _, Node node) in list.Materialized)
                Assert.AreEqual(1, node.StyleDataOrNull!.Current.Opacity, "scrolled in without an entrance");
        }
    }

    [TestMethod]
    public void ARemovedItemExitsWhereItWasThenGoes()
    {
        var (ui, list, items) = Open();
        using (ui)
        {
            Node removed = list.Materialized.Single(m => m.Index == 2).Node;
            Point at = removed.Position;
            items.RemoveAt(2);
            Assert.IsTrue(ui.Window.Frame());
            Assert.AreEqual(1, list.ExitingCount);
            Assert.IsTrue(removed.IsExiting);
            Assert.AreEqual(at, removed.Position, "it stays where it was");
            Assert.AreSame(list, removed.Parent);
            Finish(ui);
            Assert.AreEqual(0, list.ExitingCount);
            Assert.IsNull(removed.Parent, "removed once its exit ended");
            Assert.AreNotSame(removed, list.Materialized.Single(m => m.Index == 2).Node, "the next item took its index");
        }
    }

    [TestMethod]
    public void ARowRemovedFromAListViewFadesOutWhileTheOthersCloseUp()
    {
        var items = new StateList<int>(Enumerable.Range(0, 10));
        ListViewNode<int, int> list = null!;
        using Fakes.Harness ui = Fakes.Harness.Open(() => Column((list = ListView(() => items, i => i, i => Text("row"))).Height(200)).AlignItems(Align.Stretch), width: 200, height: 300);
        Node removed = list.Items.Materialized.Single(m => m.Index == 1).Node;
        items.RemoveAt(1);
        Step(ui, 3);
        Assert.IsTrue(removed.IsExiting);
        Assert.IsLessThan(1, removed.StyleDataOrNull!.Current.Opacity);
        Finish(ui);
        Assert.IsNull(removed.Parent);

        list.ItemMotion(null);
        items.RemoveAt(1);
        ui.Window.Frame();
        Assert.AreEqual(0, list.Items.ExitingCount);
    }
}
