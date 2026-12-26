using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class ListTests
{
    /// <summary>A vertical list filling a 200 by 200 window, over the given items, each <paramref name="height"/> high.</summary>
    private static (Harness Ui, ListNode<int, int> List) Open(StateList<int> items, Func<int, float>? height = null)
    {
        ListNode<int, int> list = null!;
        Func<int, float> h = height ?? (static _ => 20);
        Harness ui = Harness.Open(
            () =>
            {
                list = List(() => items, i => i, i => Stack().Height(h(i)));
                return Column(list.Grow()).AlignItems(Align.Stretch);
            },
            width: 200, height: 200);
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
    public void ScrollingWithinMaterialisedRowsAllocatesNothing()
    {
        var (ui, list) = Open(Range(100));
        using (ui)
        {
            ui.Window.Scroll(50, 50, 0, 5);
            ui.Settle();
            Allocations.AssertNone(2, i =>
            {
                ui.Window.Scroll(50, 50, 0, i == 0 ? 10 : -10);
                ui.Settle();
            }, "scrolling within materialised rows");
            Assert.AreEqual(5, list.ScrollOffset.Y);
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
        }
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
    public void AListAtItsVeryTopShowsItemsInsertedBeforeTheFirst()
    {
        StateList<int> items = Range(1000);
        var (ui, list) = Open(items);
        using (ui)
        {
            ui.Settle();
            for (int k = 0; k < 3; k++)
                items.Insert(0, 10000 + k);
            ui.Settle();
            Assert.AreEqual(0, list.FirstVisibleIndex, "At the top the list stays there: what was inserted shows.");
            Assert.AreEqual(0, list.ScrollOffset.Y);

            // A list that loads earlier items keeps what is in view instead.
            list.KeepsItemsInViewAtStart = true;
            Node first = NodeAt(list, 0);
            items.Insert(0, 20000);
            ui.Settle();
            Assert.AreEqual(1, list.FirstVisibleIndex);
            Assert.AreEqual(0, first.Position.Y);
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
            Assert.AreSame(item101, NodeAt(list, 100));

            items.RemoveRange(0, 200);
            items.Add(1000);
            ui.Settle();
            Assert.AreEqual(0, list.FirstVisibleIndex, "After losing the entire viewport, resume at the first surviving row.");
            Assert.AreEqual(0, list.IndexOf(201));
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
    [DataRow(ScrollAlignment.Start, 0f)]
    [DataRow(ScrollAlignment.Center, 100f)]
    [DataRow(ScrollAlignment.End, 200f)]
    public void APlaceInsideAnItemNotCreatedYetIsWhereAskedInTheFirstFrame(ScrollAlignment alignment, float expected)
    {
        // Item 500 is five viewports long, which nothing measured before it tells.
        var (ui, list) = Open(Range(1000), i => i == 500 ? 1000 : i % 3 == 0 ? 60 : 15);
        using (ui)
        {
            Assert.IsFalse(Indices(list).Contains(500));
            list.ScrollToItem(500, alignment, 0.3f);
            Assert.IsTrue(ui.Window.Frame());
            Assert.AreEqual(expected, Y(list, 500) + 300);
            ui.Settle();
            Assert.AreEqual(expected, Y(list, 500) + 300, "Nothing is corrected afterwards.");

            ui.Window.Scroll(50, 50, 0, 30);
            ui.Settle();
            Assert.AreEqual(expected - 30, Y(list, 500) + 300, "The place does not hold the list.");
            list.ScrollToItem(500, ScrollAlignment.End);
            ui.Settle();
            Assert.AreEqual(-800, Y(list, 500), "A whole item is aligned as before.");
        }
    }

    [TestMethod]
    public void APlaceInsideAnItemIsMeasuredFromTheItemsStartEdge()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Row(list = List(() => Range(1000), i => i, i => Stack().Width(i == 500 ? 1000 : 30), Orientation.Horizontal).Grow()).AlignItems(Align.Stretch), width: 200, height: 50);
        list.ScrollToItem(500, ScrollAlignment.Start, 0.3f);
        ui.Window.Frame();
        Assert.AreEqual(0, NodeAt(list, 500).Bounds.X + 300);

        list.ScrollToItem(0);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        list.ScrollToItem(500, ScrollAlignment.Start, 0.3f);
        ui.Window.Frame();
        Assert.AreEqual(200, NodeAt(list, 500).Bounds.Right - 300, "Mirrored, both edges are the right ones.");
    }

    [TestMethod]
    public void APlaceNearAnEndOfTheListStopsWhereTheContentDoes()
    {
        var (ui, list) = Open(Range(1000), i => i is 0 or 999 ? 500 : 20);
        using (ui)
        {
            list.ScrollToItem(999, ScrollAlignment.Start, 0.9f);
            ui.Window.Frame();
            Assert.AreEqual(-300, Y(list, 999), "The last item's end stays at the viewport's.");
            list.ScrollToItem(0, ScrollAlignment.End, 0.1f);
            ui.Window.Frame();
            Assert.AreEqual(0, Y(list, 0), "The first item's start stays at the viewport's.");
        }
    }

    [TestMethod]
    public void TheNearestPlaceInsideAnItemScrollsOnlyWhenItIsOutOfView()
    {
        var (ui, list) = Open(Range(1000), i => i % 100 == 0 ? 1000 : 20);
        using (ui)
        {
            float Place(int index, float position)
            {
                list.ScrollToItem(index, ScrollAlignment.Nearest, position);
                ui.Settle();
                return Y(list, index) + (position * 1000);
            }

            list.ScrollToItem(500, ScrollAlignment.Center, 0.5f);
            ui.Settle();
            Assert.AreEqual(150, Place(500, 0.55f), 0.001f, "In view, though the item is longer than the viewport: nothing moves.");
            Assert.AreEqual(200, Place(500, 0.8f), 0.001f, "Below: brought to the end.");
            Assert.AreEqual(0, Place(500, 0.2f), 0.001f, "Above: brought to the start.");
            Assert.AreEqual(200, Place(700, 0.6f), 0.001f, "Not created, below.");
            Assert.AreEqual(0, Place(300, 0.4f), 0.001f, "Not created, above.");

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => list.ScrollToItem(500, ScrollAlignment.Start, 1.1f));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => list.ScrollToItem(500, ScrollAlignment.Start, float.NaN));
            Assert.ThrowsExactly<ArgumentException>(() => list.ScrollToItem(5000, ScrollAlignment.Start, 0.5f));
        }
    }

    [TestMethod]
    [DataRow(0.3f, 0.5f, 0)]
    [DataRow(0.3f, float.NaN, 0)]
    [DataRow(float.NaN, 0.5f, 0)]
    [DataRow(float.NaN, float.NaN, 500)] // Whole items only: the earlier one stands.
    public void WhatIsInViewReplacesAPlaceAskedForInTheSameFrame(float earlier, float later, int first)
    {
        var (ui, list) = Open(Range(1000), i => i == 500 ? 1000 : 20);
        using (ui)
        {
            Ask(500, ScrollAlignment.Start, earlier);
            Ask(2, ScrollAlignment.Nearest, later);
            ui.Window.Frame();
            Assert.AreEqual(first, list.FirstVisibleIndex);
        }

        void Ask(int index, ScrollAlignment alignment, float position)
        {
            if (float.IsNaN(position))
                list.ScrollToItem(index, alignment);
            else
                list.ScrollToItem(index, alignment, position);
        }
    }

    [TestMethod]
    public void WhatIsScrolledInTheFrameAPlaceIsAskedForCountsFromThePlace()
    {
        const float delta = 30;
        var (ui, list) = Open(Range(1000), i => i == 500 ? 1000 : 20);
        using (ui)
        {
            list.ScrollToItem(300);
            ui.Settle();
            list.ScrollToItem(500, ScrollAlignment.Start, 0.3f);
            ui.Window.Scroll(50, 50, 0, delta);
            ui.Window.Frame();
            Assert.AreEqual(-300 - delta, Y(list, 500));

            list.ScrollToItem(999, ScrollAlignment.Start, 0.9f);
            list.ScrollBy(0, -30);
            ui.Window.Frame();
            Assert.AreEqual(210, Y(list, 999), "Back from the end, where the list stopped short of the place.");

            list.ScrollToItem(500);
            ui.Window.Scroll(50, 50, 0, delta);
            ui.Window.Frame();
            Assert.AreEqual(0, Y(list, 500), "A whole item is where it was asked for, whatever is scrolled in that frame.");
        }
    }

    [TestMethod]
    [DataRow(0f, -30f, true)]
    [DataRow(0f, -30f, false)]
    [DataRow(20f, -30f, false)]
    [DataRow(1e6f, 30f, true)]
    [DataRow(1e6f, 30f, false)]
    public void TheEdgeAPlaceLeavesNeitherStopsNorDrawsWhatIsScrolledInTheSameFrame(float offset, float delta, bool precise)
    {
        var (ui, list) = Open(Range(1000), i => i == 500 ? 1000 : 20);
        using (ui)
        {
            list.ScrollTo(0, offset);
            ui.Settle();
            list.ScrollToItem(500, ScrollAlignment.Start, 0.3f);
            ui.Window.Scroll(new Point(50, 50), 0, delta, precise: precise);
            ui.Settle();
            Assert.AreEqual(-300 - delta, Y(list, 500), 0.01f);

            if (!precise)
            {
                list.ScrollTo(0, offset);
                ui.Settle();
                list.ScrollToItem(500, ScrollAlignment.Start, 0.3f);
                list.ScrollBy(0, delta, animate: true);
                ui.Settle();
                Assert.AreEqual(-300 - delta, Y(list, 500), 0.01f, "Animated, by a call.");
            }
        }
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(20f)]
    public void AnAnimatedScrollToAnOffsetReplacesAPlaceAskedForInTheSameFrame(float offset)
    {
        var (ui, list) = Open(Range(1000), i => i == 500 ? 1000 : 20);
        using (ui)
        {
            list.ScrollTo(0, offset);
            ui.Settle();
            list.ScrollToItem(500, ScrollAlignment.Start, 0.3f);
            list.ScrollTo(0, 0, animate: true);
            ui.Window.Frame();
            Assert.AreEqual(-offset, Y(list, 0), "It glides from where the list was last shown.");
            ui.Settle();
            Assert.AreEqual(0, Y(list, 0));
        }
    }

    [TestMethod]
    public void APlaceAtTheEdgeTheListIsAtLeavesTheWheelToThePageAround()
    {
        ListNode<int, int> list = null!;
        ScrollViewNode page = null!;
        using var ui = Harness.Open(() =>
        {
            list = List(() => Range(100), i => i, i => Stack().Height(20)).Height(100);
            return page = ScrollView(Column(list, Stack().Height(500)).AlignItems(Align.Stretch));
        }, width: 200, height: 200);
        list.ScrollTo(0, 1e6f);
        ui.Settle();
        list.ScrollToItem(99, ScrollAlignment.Center, 0.5f);
        ui.Window.Scroll(50, 50, 0, 30);
        ui.Settle();
        Assert.AreEqual(30, page.ScrollOffset.Y);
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
