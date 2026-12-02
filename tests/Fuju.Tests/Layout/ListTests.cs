using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class ListTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    /// <summary>A vertical list filling a 200 by 200 window, over the given items, each <paramref name="height"/> high.</summary>
    private static (Harness Ui, ListNode<int, int> List) Open(StateList<int> items, Func<int, float>? height = null, Func<ListNode<int, int>, Node>? wrap = null, float width = 200)
    {
        ListNode<int, int> list = null!;
        Func<int, float> h = height ?? (static _ => 20);
        Harness ui = Harness.Open(
            () =>
            {
                list = List(() => items, i => i, i => Stack().Height(h(i)));
                return wrap is null ? Column(list.Grow()).AlignItems(Align.Stretch) : wrap(list);
            },
            width: width, height: 200);
        return (ui, list);
    }

    private static StateList<int> Range(int count)
    {
        var items = new StateList<int>();
        for (int i = 0; i < count; i++)
            items.Add(i);
        return items;
    }

    private static int[] Indices(ListNode list) => list.Materialized.Select(m => m.Index).ToArray();

    private static int[] Expected(int first, int last) => Enumerable.Range(first, last - first + 1).ToArray();

    private static Node NodeAt(ListNode list, int index) => list.Materialized.Single(m => m.Index == index).Node;

    private static float Y(ListNode list, int index) => NodeAt(list, index).Position.Y;

    [TestMethod]
    public void OnlyTheItemsInOrNearTheViewportAreCreated()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            // 200 of viewport and 120 of overscan: items starting before 320.
            CollectionAssert.AreEqual(Expected(0, 15), Indices(list));
            Assert.AreEqual(16, list.LastCreated);
            Assert.AreEqual(0, Y(list, 0));
            Assert.AreEqual(300, Y(list, 15));
            Assert.AreEqual(new Size(200, 200), list.ViewportSize);
            Assert.AreEqual(new Size(200, 20000), list.ContentSize, "Every item measured so far is 20, so the estimate is exact.");
            Assert.AreEqual(1000, list.Count);
        }
    }

    [TestMethod]
    public void ScrollingMaterialisesAheadAndDestroysBehind()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            ui.Window.Scroll(50, 50, 0, 100);
            ui.Settle();
            CollectionAssert.AreEqual(Expected(0, 20), Indices(list));
            Assert.AreEqual(0, Y(list, 5));
            Assert.AreEqual(5, list.FirstVisibleIndex);
            Assert.AreEqual(100, list.ScrollOffset.Y);

            ui.Window.Scroll(50, 50, 0, 4900);
            ui.Settle();
            CollectionAssert.AreEqual(Expected(244, 265), Indices(list), "120 of overscan above and below.");
            Assert.AreEqual(0, Y(list, 250));
            Assert.AreEqual(-120, Y(list, 244));
            Assert.AreEqual(21, list.LastDestroyed);
            Assert.AreEqual(5000, list.ScrollOffset.Y);
        }
    }

    [TestMethod]
    public void HitTestingFindsTheScrolledItem()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            ui.Window.Scroll(50, 50, 0, 1010);
            ui.Settle();
            Assert.AreSame(NodeAt(list, 51), ui.Host.HitTest(new Point(50, 15)), "1010 + 15 is in item 51.");
        }
    }

    [TestMethod]
    public void MeasuringNewItemsNeverMovesVisibleContentInEitherDirection()
    {
        // Heights vary, so every estimate is wrong for some item.
        var (ui, list) = Open(Range(1000), i => i % 3 == 0 ? 60 : 15);
        using (ui)
        {
            list.ScrollToItem(500);
            ui.Settle();
            Assert.AreEqual(0, Y(list, 500));

            // Upwards into items never measured, then downwards past where it started.
            for (int step = 0; step < 120; step++)
            {
                float delta = step < 40 ? -17 : 13;
                Dictionary<int, float> visible = list.Materialized
                    .Where(m => m.Node.Position.Y + m.Node.Size.Height > 0 && m.Node.Position.Y < 200)
                    .ToDictionary(m => m.Index, m => m.Node.Position.Y);
                ui.Window.Scroll(50, 50, 0, delta);
                ui.Settle();
                foreach ((int index, float y) in visible)
                    Assert.AreEqual(y - delta, Y(list, index), 0.001f, "Everything visible moves by exactly the delta.");
            }

            // Items 0, 3, 6, ... are 60 high and the rest 15: the 500 items above item 500 total 15015.
            Assert.AreEqual(15015 + (80 * 13) - (40 * 17), list.ScrollOffset.Y, 15015 * 0.05f, "The offset is an estimate from the few items measured, within a few percent.");
        }
    }

    [TestMethod]
    public void ItemsAreLaidOutBackToBackWithGaps()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Range(50), i => i, i => Stack().Height(10 + i)).Gap(4).Grow()).AlignItems(Align.Stretch), width: 100, height: 200);
        foreach ((int index, Node node) in list.Materialized.Skip(1))
        {
            Node previous = NodeAt(list, index - 1);
            Assert.AreEqual(previous.Position.Y + previous.Size.Height + 4, node.Position.Y);
        }

        Assert.AreEqual(100, NodeAt(list, 0).Size.Width, "Items stretch across the list by default.");
    }

    [TestMethod]
    public void InsertingAndRemovingAboveTheViewportKeepsTheVisibleContent()
    {
        StateList<int> items = Range(1000);
        var (ui, list) = Open(items);
        using (ui)
        {
            list.ScrollToItem(100);
            ui.Settle();
            ui.Window.Scroll(50, 50, 0, 7);
            ui.Settle();
            Node item100 = NodeAt(list, 100);
            Assert.AreEqual(-7, item100.Position.Y);

            for (int k = 0; k < 5; k++)
                items.Insert(0, 10000 + k);
            ui.Settle();
            Assert.AreEqual(105, list.IndexOf(100));
            Assert.AreSame(item100, NodeAt(list, 105), "The item kept its node.");
            Assert.AreEqual(-7, item100.Position.Y, "Five items above did not move it.");
            Assert.AreEqual(105, list.FirstVisibleIndex);

            items.RemoveAt(50);
            items.RemoveAt(50);
            ui.Settle();
            Assert.AreSame(item100, NodeAt(list, 103));
            Assert.AreEqual(-7, item100.Position.Y);

            items.Move(0, items.Count - 1);
            ui.Settle();
            Assert.AreEqual(-7, item100.Position.Y);
        }
    }

    [TestMethod]
    public void RemovingTheAnchorKeepsTheNextItemInPlace()
    {
        StateList<int> items = Range(1000);
        var (ui, list) = Open(items);
        using (ui)
        {
            list.ScrollToItem(100);
            ui.Settle();
            Node item101 = NodeAt(list, 101);
            Assert.AreEqual(20, item101.Position.Y);
            items.Remove(100);
            ui.Settle();
            Assert.AreEqual(20, item101.Position.Y, "The first surviving item after the anchor keeps its place.");
            Assert.IsFalse(list.Materialized.Any(m => m.Node == null));
        }
    }

    [TestMethod]
    public void InsertingInsideTheViewportShowsTheNewItemAndMovesWhatFollows()
    {
        StateList<int> items = Range(100);
        var (ui, list) = Open(items);
        using (ui)
        {
            Node item3 = NodeAt(list, 3);
            items.Insert(2, 500);
            ui.Settle();
            Assert.AreEqual(40, Y(list, 2));
            Assert.AreSame(item3, NodeAt(list, 4));
            Assert.AreEqual(80, item3.Position.Y);
            Assert.AreEqual(1, list.LastCreated);
        }
    }

    [TestMethod]
    public void MovedItemsKeepTheirNodesAndAppearInIndexOrder()
    {
        StateList<int> items = Range(10);
        var (ui, list) = Open(items);
        using (ui)
        {
            Node first = NodeAt(list, 0);
            items.Move(0, 5);
            ui.Settle();
            Assert.AreSame(first, NodeAt(list, 5));
            Assert.AreEqual(100, first.Position.Y);
            Node[] children = list.Children.ToArray().Where(c => c is not ScrollBar).ToArray();
            CollectionAssert.AreEqual(list.Materialized.Select(m => m.Node).ToArray(), children, "Children follow index order, for painting and Tab.");
        }
    }

    [TestMethod]
    public void ItemsThatLeaveTheRangeAreDestroyedWithTheirState()
    {
        var created = new List<Node>();
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Range(1000), i => i, i =>
        {
            StackLayout node = Stack().Height(20);
            if (i == 0)
                created.Add(node);
            return node;
        }).Grow()).AlignItems(Align.Stretch), width: 200, height: 200);

        Node firstNode = created[0];
        list.ScrollToItem(500);
        ui.Settle();
        Assert.IsFalse(firstNode.IsMounted);
        list.ScrollToItem(0);
        ui.Settle();
        Assert.HasCount(2, created, "Coming back creates the item again.");
        Assert.AreNotSame(firstNode, created[1]);
    }

    [TestMethod]
    public void TheFocusedItemStaysMaterialisedUntilFocusLeavesIt()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Range(1000), i => i, i => Stack().Height(20).Clickable(() => { })).Grow()).AlignItems(Align.Stretch), width: 200, height: 200);
        Node item2 = NodeAt(list, 2);
        Assert.IsTrue(item2.Focus());

        list.ScrollToItem(500);
        ui.Settle();
        Assert.IsTrue(item2.IsMounted);
        Assert.IsTrue(item2.IsFocused);
        Assert.AreEqual(-(498 * 20), item2.Position.Y, "Kept at its estimated position, outside the viewport.");
        CollectionAssert.Contains(Indices(list), 2);

        NodeAt(list, 500).Focus();
        ui.Window.Scroll(50, 50, 0, 1);
        ui.Settle();
        Assert.IsFalse(item2.IsMounted, "Once focus left it, it went like any other.");
    }

    [TestMethod]
    public void RemovingTheFocusedItemMovesFocusToTheList()
    {
        StateList<int> items = Range(100);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => items, i => i, i => Stack().Height(20).Clickable(() => { })).Grow()).AlignItems(Align.Stretch), width: 200, height: 200);
        NodeAt(list, 3).Focus();
        items.Remove(3);
        ui.Settle();
        Assert.IsTrue(list.IsFocused);
    }

    [TestMethod]
    public void TabVisitsTheMaterialisedItemsInOrder()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Range(1000), i => i, i => Stack().Height(20).Clickable(() => { })).Grow()).AlignItems(Align.Stretch), width: 200, height: 200);
        ui.Window.Tab();
        Assert.IsTrue(list.IsFocused);
        ui.Window.Tab();
        Assert.IsTrue(NodeAt(list, 0).IsFocused);
        ui.Window.Tab();
        Assert.IsTrue(NodeAt(list, 1).IsFocused);
    }

    [TestMethod]
    public void KeysScrollTheList()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            list.Focus();
            ui.Window.KeyDown(NamedKey.End);
            ui.Settle();
            Assert.AreEqual(180, Y(list, 999), "The last item ends at the viewport's end.");
            Assert.IsFalse(ui.Window.KeyDown(NamedKey.ArrowDown), "Nothing more to scroll.");
            Assert.AreEqual(19800, list.ScrollOffset.Y);
            Assert.AreEqual(list.MaxScrollOffset.Y, list.ScrollOffset.Y);

            ui.Window.KeyDown(NamedKey.Home);
            ui.Settle();
            Assert.AreEqual(0, Y(list, 0));
            Assert.AreEqual(0, list.ScrollOffset.Y);

            ui.Window.KeyDown(NamedKey.PageDown);
            ui.Settle();
            Assert.AreEqual(175, list.ScrollOffset.Y);
            ui.Window.KeyDown(NamedKey.ArrowUp);
            ui.Settle();
            Assert.AreEqual(135, list.ScrollOffset.Y);
        }
    }

    [TestMethod]
    public void ScrollToItemAlignsAsAsked()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            list.ScrollToItem(300, ScrollAlignment.End);
            ui.Settle();
            Assert.AreEqual(180, Y(list, 300));
            list.ScrollToItem(300, ScrollAlignment.Center);
            ui.Settle();
            Assert.AreEqual(90, Y(list, 300));
            list.ScrollToItem(302, ScrollAlignment.Nearest);
            ui.Settle();
            Assert.AreEqual(130, Y(list, 302), "Already visible: nothing moves.");
            list.ScrollToItem(250, ScrollAlignment.Nearest);
            ui.Settle();
            Assert.AreEqual(0, Y(list, 250), "Above: brought to the start.");
            list.ScrollToItem(400, ScrollAlignment.Nearest);
            ui.Settle();
            Assert.AreEqual(180, Y(list, 400), "Below: brought to the end.");
            list.ScrollToItem(0);
            ui.Settle();
            Assert.AreEqual(0, Y(list, 0));
            Assert.ThrowsExactly<ArgumentException>(() => list.ScrollToItem(5000));
        }
    }

    [TestMethod]
    public void ScrollIntoViewRevealsADescendantOfAnItem()
    {
        StackLayout inner = null!;
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Range(100), i => i, i =>
        {
            ColumnLayout item = Column(Stack().Height(30), Stack().Height(10)).AlignItems(Align.Stretch);
            if (i == 40)
                inner = (StackLayout)item.Children[1];
            return item;
        }).Grow()).AlignItems(Align.Stretch), width: 200, height: 200);

        list.ScrollToItem(40);
        ui.Settle();
        list.ScrollToItem(0);
        ui.Settle();
        list.ScrollToItem(40);
        ui.Settle();
        list.ScrollIntoView(inner, ScrollAlignment.Start);
        ui.Settle();
        Assert.AreEqual(0, UITest.CenterOf(inner).Y - 5, "The item's second part is at the top.");
    }

    [TestMethod]
    public void DraggingTheThumbJumpsByTheEstimates()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            list.ScrollTo(0, 10000);
            ui.Settle();
            Assert.AreEqual(500, list.FirstVisibleIndex);
            Assert.AreEqual(0, Y(list, 500));
        }
    }

    [TestMethod]
    public void AHorizontalListFlowsFromTheStartEdge()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Row(list = List(() => Range(100), i => i, i => Stack().Width(30), Orientation.Horizontal).Grow()).AlignItems(Align.Stretch), width: 200, height: 50);
        Assert.AreEqual(30, NodeAt(list, 1).Position.X);
        Assert.AreEqual(50, NodeAt(list, 1).Size.Height);

        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(170, NodeAt(list, 0).Position.X);
        Assert.AreEqual(140, NodeAt(list, 1).Position.X);

        ui.Window.Scroll(10, 10, -60, 0); // Left, which is forwards in mirrored layout.
        ui.Settle();
        Assert.AreEqual(2, list.FirstVisibleIndex);
        Assert.AreEqual(170, NodeAt(list, 2).Position.X);
        Assert.AreEqual(0, list.VerticalBar is null ? 0 : 1);
        Assert.IsNotNull(list.HorizontalBar);
    }

    [TestMethod]
    public void AVerticalListAlignsItemsFromTheStartEdgeInMirroredLayout()
    {
        int clicked = -1;
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column(list = List(() => Range(100), i => i, i => Stack().Width(50).Height(20).Clickable(() => clicked = i)).AlignItems(Align.Start).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(150, NodeAt(list, 0).Position.X);

        ui.Window.Scroll(100, 100, 0, 45);
        ui.Settle();
        Assert.AreSame(NodeAt(list, 2), ui.Host.HitTest(new Point(160, 0)));
        Assert.IsInstanceOfType<ListNode>(ui.Host.HitTest(new Point(40, 0)), "Nothing on the left but the list.");
        ui.Window.Click(175, 10);
        Assert.AreEqual(2, clicked);

        Assert.IsTrue(NodeAt(list, 2).IsFocused, "The press focused the item.");
        ui.Window.Tab();
        Assert.IsTrue(NodeAt(list, 3).IsFocused, "Tab order is index order, below it on screen.");
        ui.Window.Tab(backward: true);
        ui.Window.Tab(backward: true);
        Assert.IsTrue(NodeAt(list, 1).IsFocused, "Item 1 is materialised in the overscan above the viewport.");
    }

    [TestMethod]
    public void AListWithAnUnboundedCrossAxisTakesItsWidestItem()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Row(Column(list = List(() => Range(100), i => i, i => Stack().Width(10 + i).Height(20)).AlignItems(Align.Start).Grow())), width: 400, height: 200);
        Assert.AreEqual(25, list.Size.Width, "Items 0..15 are materialised; 15 is the widest.");
        ui.Window.Scroll(5, 5, 0, 200);
        ui.Settle();
        Assert.AreEqual(35, list.Size.Width, "It grows as wider items come in, laying out its parent.");
    }

    [TestMethod]
    public void AShortListMaterialisesEverythingAndDoesNotScroll()
    {
        var (ui, list) = Open(Range(5));
        using (ui)
        {
            CollectionAssert.AreEqual(Expected(0, 4), Indices(list));
            Assert.AreEqual(new Size(200, 100), list.ContentSize);
            Assert.IsFalse(list.VerticalBar!.IsVisible);
            ui.Window.Scroll(50, 50, 0, 50);
            ui.Settle();
            Assert.AreEqual(0, Y(list, 0));
        }
    }

    [TestMethod]
    public void AnEmptyListAndItsFirstItems()
    {
        var items = new StateList<int>();
        var (ui, list) = Open(items);
        using (ui)
        {
            Assert.AreEqual(0, list.MaterializedCount);
            items.Add(1);
            items.Add(2);
            ui.Settle();
            CollectionAssert.AreEqual(new[] { 0, 1 }, Indices(list));
            items.Clear();
            ui.Settle();
            Assert.AreEqual(0, list.MaterializedCount);
        }
    }

    [TestMethod]
    public void AFilteredSourceIsTracked()
    {
        var filter = new Signal<int>(1);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Range(100).Where(i => i % filter.Value == 0), i => i, i => Stack().Height(20)).Grow()).AlignItems(Align.Stretch), width: 200, height: 200);
        Assert.AreEqual(100, list.Count);
        filter.Value = 10;
        ui.Settle();
        Assert.AreEqual(10, list.Count);
        CollectionAssert.AreEqual(Expected(0, 9), Indices(list));
        Assert.AreEqual(20, Y(list, 1));
    }

    [TestMethod]
    public void ScrollingDoesNotLayOutTheListsAncestors()
    {
        CountingStack parent = null!;
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => parent = new CountingStack(list = List(() => Range(1000), i => i, i => Stack().Height(20))), width: 200, height: 200);
        int arranges = parent.Arranges;
        for (int i = 0; i < 10; i++)
        {
            ui.Window.Scroll(50, 50, 0, 33);
            ui.Settle();
        }

        Assert.AreEqual(arranges, parent.Arranges);
        Assert.AreEqual(330, list.ScrollOffset.Y);
    }

    [TestMethod]
    public void AListWithAnUnboundedAxisThrows()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Harness.Open(() => Column(List(() => Range(10), i => i, i => Stack().Height(20)))));
    }

    [TestMethod]
    public void DuplicateKeysThrow()
    {
        var items = new StateList<int> { 1, 1 };
        Assert.ThrowsExactly<InvalidOperationException>(() => List(() => items, i => i, i => Stack()));
    }

    [TestMethod]
    public void ScrollingWithinTheMaterialisedRangeAllocatesNothing()
    {
        var (ui, list) = Open(Range(1000));
        using (ui)
        {
            // Between offsets 5 and 15 items 0..16 are materialised (16 starts before 320) and 17 is not,
            // so moving between them creates and destroys nothing: the frame only moves items.
            ui.Window.Scroll(50, 50, 0, 5);
            ui.Settle();
            for (int pass = 0; pass < 3; pass++)
            {
                ui.Window.Scroll(50, 50, 0, 10);
                ui.Settle();
                ui.Window.Scroll(50, 50, 0, -10);
                ui.Settle();
            }

            CollectionAssert.AreEqual(Expected(0, 16), Indices(list));
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++)
            {
                ui.Window.Scroll(50, 50, 0, 10);
                ui.Settle();
                ui.Window.Scroll(50, 50, 0, -10);
                ui.Settle();
            }

            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, list.LastCreated);
            Assert.AreEqual(0, list.LastDestroyed);
            Assert.AreEqual(5, list.ScrollOffset.Y);
            Assert.AreEqual(0, bytes, "100 scroll frames that create no item allocate nothing.");
        }
    }

    [TestMethod]
    public void ReevaluatingAStateListSourceAllocatesNothing()
    {
        // The source is copied by index, as before the IReadOnlyList<T> test was replaced (it kept that interface's
        // type data for every list and array type): no enumerator is allocated per update.
        var items = Range(100);
        var tick = new Signal<int>(0);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column((list = List(() => { _ = tick.Value; return items; }, i => i, i => Stack().Height(20))).Grow())
            .AlignItems(Align.Stretch), width: 200, height: 200);
        for (int i = 0; i < 3; i++)
        {
            tick.Value++;
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
        {
            tick.Value++;
            ui.Settle();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0, list.LastCreated);
        Assert.AreEqual(0, bytes, "Re-evaluating an unchanged StateList allocates nothing.");
    }

    /// <summary>A stack that counts how often it is arranged.</summary>
    private sealed class CountingStack : Fuju.Layout
    {
        public CountingStack(Node child) => AddChild(child);

        public int Arranges { get; private set; }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Arranges++;
            Size size = children[0].Measure(Constraints.Tight(constraints.Max));
            children[0].Place(0, 0);
            return size;
        }
    }
}
