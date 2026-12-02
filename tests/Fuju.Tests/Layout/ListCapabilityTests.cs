using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// The lazy list's general capabilities that the table and the tree are built on: the fixed-extent path, the visible
/// range, scrolling across the axis (horizontal virtualisation) and keeping the anchor when items above change.
/// </summary>
[TestClass]
public sealed class ListCapabilityTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    private static StateList<int> Range(int count)
    {
        var items = new StateList<int>();
        for (int i = 0; i < count; i++)
            items.Add(i);
        return items;
    }

    private static Node NodeAt(ListNode list, int index) => list.Materialized.Single(m => m.Index == index).Node;

    private static int[] Indices(ListNode list) => list.Materialized.Select(m => m.Index).ToArray();

    // ---- Fixed extent ----

    [TestMethod]
    public void AFixedExtentSizesEveryItemAndMakesJumpsExact()
    {
        var items = Range(100_000);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(i % 2 == 0 ? 10 : 50)).ItemExtent(20)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);

        Assert.AreEqual(20, NodeAt(list, 0).Size.Height, "The item's own height gives way to the fixed extent.");
        Assert.AreEqual(20, NodeAt(list, 1).Size.Height);
        Assert.AreEqual(2_000_000, list.ContentSize.Height, "The content is exact before anything is measured.");

        list.ScrollTo(0, 1_234_570);
        ui.Settle();
        Assert.AreEqual(61_728, list.FirstVisibleIndex);
        Assert.AreEqual(-10, NodeAt(list, 61_728).Position.Y);
        Assert.AreEqual(1_234_570, list.ScrollOffset.Y);
        Assert.AreEqual(61_738, list.LastVisibleIndex);
    }

    [TestMethod]
    public void TurningTheFixedExtentOffMeasuresItemsAgain()
    {
        var items = Range(100);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(30)).ItemExtent(20)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        Assert.AreEqual(2000, list.ContentSize.Height);

        list.FixedItemExtent = float.NaN;
        ui.Settle();
        Assert.AreEqual(30, NodeAt(list, 0).Size.Height);
        Assert.AreEqual(3000, list.ContentSize.Height, "Every item measured so far is 30, so the estimate is 30.");
    }

    [TestMethod]
    public void AFixedExtentKeepsTheAnchorWhenItemsAreInsertedAbove()
    {
        var items = Range(1000);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack()).ItemExtent(20)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        list.ScrollTo(0, 5010);
        ui.Settle();
        Node anchor = NodeAt(list, 250);
        Assert.AreEqual(-10, anchor.Position.Y);

        items.Insert(10, -1);
        items.Insert(0, -2);
        ui.Settle();
        Assert.AreEqual(-10, anchor.Position.Y, "The visible content did not move.");
        Assert.AreEqual(252, list.FirstVisibleIndex);
    }

    // ---- Visible range ----

    [TestMethod]
    public void TheVisibleRangeIsReportedAndTracked()
    {
        var items = Range(1000);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(20))).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        Assert.AreEqual(0, list.FirstVisibleIndex);
        Assert.AreEqual(9, list.LastVisibleIndex, "Items 0 to 9 fill the 200 px viewport exactly.");

        int seen = -2;
        var scope = new Scope();
        scope.Run(() => Effect.Start(() => seen = list.LastVisibleIndex));
        list.ScrollBy(0, 5);
        ui.Settle();
        Assert.AreEqual(10, list.LastVisibleIndex, "Item 10 now shows its first 5 px.");
        Assert.AreEqual(10, seen);
        scope.Dispose();

        items.Clear();
        ui.Settle();
        Assert.AreEqual(-1, list.LastVisibleIndex);
    }

    // ---- Anchoring ----

    [TestMethod]
    public void AnItemAboveTheViewportThatChangesHeightMovesNothingVisible()
    {
        var items = Range(1000);
        var tall = new Signal<int>(-1);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(() => tall.Value == i ? 80 : 20))).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        list.ScrollTo(0, 1010);
        ui.Settle();
        Node visible = NodeAt(list, 52);
        float y = visible.Position.Y;
        Assert.IsTrue(list.Materialized.Any(m => m.Index == 47), "Item 47 is in the overscan above.");

        tall.Value = 47;
        ui.Settle();
        Assert.AreEqual(y, visible.Position.Y, "Growing an item above the viewport leaves the visible content in place.");
        Assert.AreEqual(80, NodeAt(list, 47).Size.Height);

        tall.Value = 52;
        ui.Settle();
        Assert.AreEqual(y, visible.Position.Y, "The anchor itself grows downwards.");
    }

    // ---- Scrolling across ----

    [TestMethod]
    public void AListScrollsAcrossOverItsCrossExtent()
    {
        var items = Range(100);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(20)).ScrollsAcross(500)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        Assert.AreEqual(ScrollAxes.Both, list.Axes);
        Assert.IsNotNull(list.HorizontalBar);
        Assert.AreEqual(new Size(500, 2000), list.ContentSize);
        Assert.AreEqual(500, NodeAt(list, 0).Size.Width, "An ordinary item is as wide as the content.");

        ui.Window.Scroll(50, 50, 120, 0);
        ui.Settle();
        Assert.AreEqual(new Point(120, 0), list.ScrollOffset);
        Assert.AreEqual(-120, NodeAt(list, 0).Position.X);

        ui.Window.Scroll(50, 50, 1000, 0);
        ui.Settle();
        Assert.AreEqual(300, list.ScrollOffset.X, "Clamped to the content.");
        list.ScrollTo(0, 100);
        ui.Settle();
        Assert.AreEqual(new Point(0, 100), list.ScrollOffset);
    }

    [TestMethod]
    public void ScrollingAcrossIsMirroredInRightToLeftLayout()
    {
        var items = Range(100);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(20)).ScrollsAcross(500)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(-300, NodeAt(list, 0).Position.X, "At offset zero the content's right edge shows.");

        ui.Window.Scroll(50, 50, -100, 0);
        ui.Settle();
        Assert.AreEqual(100, list.ScrollOffset.X, "A leftward delta moves forward in right-to-left layout.");
        Assert.AreEqual(-200, NodeAt(list, 0).Position.X);
    }

    [TestMethod]
    public void AFollowerIsToldTheVisiblePartAndKeepsTheViewportWidth()
    {
        var items = Range(100);
        ListNode<int, int> list = null!;
        var followers = new List<Follower>();
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i =>
            {
                var f = new Follower();
                followers.Add(f);
                return f;
            }).ScrollsAcross(1000)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        Follower first = (Follower)NodeAt(list, 0);
        Assert.AreEqual(200, first.Size.Width, "A follower is measured with the viewport's width.");
        Assert.AreEqual(0, first.Position.X);
        Assert.AreEqual((0f, 200f), first.Window);

        int layouts = first.Layouts;
        list.ScrollBy(250, 0);
        ui.Settle();
        Assert.AreEqual((250f, 200f), first.Window);
        Assert.AreEqual(0, first.Position.X, "A follower is not moved; it places its own content.");
        Assert.AreEqual(layouts, first.Layouts, "Told only: it did not ask to be laid out again.");
    }

    [TestMethod]
    public void HorizontalScrollingWithinTheMaterialisedRangeAllocatesNothing()
    {
        var items = Range(1000);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, i => i, i => Stack().Height(20)).ItemExtent(20).ScrollsAcross(600)).Grow()).AlignItems(Align.Stretch),
            width: 200, height: 200);
        for (int i = 0; i < 3; i++)
        {
            ui.Window.Scroll(50, 50, 10, 0);
            ui.Settle();
            ui.Window.Scroll(50, 50, -10, 0);
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
        {
            ui.Window.Scroll(50, 50, 10, 0);
            ui.Settle();
            ui.Window.Scroll(50, 50, -10, 0);
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>A node that follows the cross axis, recording what it is told.</summary>
    private sealed class Follower : Node, ICrossScrollFollower
    {
        public (float Offset, float Viewport) Window;
        public int Layouts;

        public void OnCrossWindow(float offset, float viewport) => Window = (offset, viewport);

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            Layouts++;
            return new Size(constraints.MaxWidth, 20);
        }
    }
}
