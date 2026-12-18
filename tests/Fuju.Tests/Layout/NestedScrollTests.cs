using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class NestedScrollTests
{
    [TestMethod]
    public void OneMoveCanReachTwoEdgesAndPassOnlyTheRemainderOn()
    {
        var list = ScrollView(Stack().Height(380)).Height(180).ChainPan();
        var panel = ScrollView(Column(list, Stack().Height(440)).AlignItems(Align.Stretch)).Height(240).ChainPan();
        var page = ScrollView(Column(panel, Stack().Height(640)).AlignItems(Align.Stretch));
        using var ui = UITest.Mount(() => page, new Size(320, 320));
        list.ScrollTo(0, 30);
        panel.ScrollTo(0, 40);
        page.ScrollTo(0, 50);
        ui.RunUntilIdle();

        ui.Window.TouchDown(new Point(80, 30));
        ui.Window.TouchMove(new Point(80, 55));
        ui.Window.TouchMove(new Point(80, 130));
        ui.RunUntilIdle();
        Assert.AreEqual(0f, list.ScrollOffset.Y);
        Assert.AreEqual(0f, panel.ScrollOffset.Y);
        Assert.AreEqual(20f, page.ScrollOffset.Y);

        ui.Window.TouchMove(new Point(80, 110));
        ui.Window.TouchUp(new Point(80, 110));
        ui.RunUntilIdle();
        Assert.AreEqual(20f, list.ScrollOffset.Y, "the inner list has room again");
        Assert.AreEqual(20f, page.ScrollOffset.Y);
    }

    [TestMethod]
    public void ALazyListAccountsForMovesBeforeTheNextLayout()
    {
        int[] rows = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];
        ListNode list = null!;
        ScrollViewNode page = null!;
        using var ui = UITest.Mount(() => page = ScrollView(Column(
            list = List(() => rows, static i => i, static _ => Stack().Height(50)).Height(200).ChainPan(),
            Stack().Height(700)).AlignItems(Align.Stretch)), new Size(300, 320));
        list.ScrollTo(0, 45);
        page.ScrollTo(0, 60);
        ui.RunUntilIdle();

        ui.Window.TouchDown(new Point(60, 40));
        ui.Window.TouchMove(new Point(60, 60));
        ui.Window.TouchMove(new Point(60, 120));
        ui.Window.TouchMove(new Point(60, 105));
        ui.Window.TouchUp(new Point(60, 105));
        ui.RunUntilIdle();
        Assert.AreEqual(25f, page.ScrollOffset.Y, "35 pixels pass the top of the list");
        Assert.AreEqual(15f, list.ScrollOffset.Y, "reversing after the edge affects the list immediately");
    }

    [TestMethod]
    public void AChainedPanStopsAtTheNextScrollerThatDoesNotChain()
    {
        var list = ScrollView(Stack().Height(380)).Height(180).ChainPan();
        var panel = ScrollView(Column(list, Stack().Height(440)).AlignItems(Align.Stretch)).Height(240);
        var page = ScrollView(Column(panel, Stack().Height(640)).AlignItems(Align.Stretch));
        using var ui = UITest.Mount(() => page, new Size(320, 320));
        list.ScrollTo(0, 30);
        panel.ScrollTo(0, 40);
        page.ScrollTo(0, 50);
        ui.RunUntilIdle();
        ui.Window.TouchDown(new Point(80, 30));
        ui.Window.TouchMove(new Point(80, 130));
        Assert.AreEqual((0f, 0f, 50f), (list.ScrollOffset.Y, panel.ScrollOffset.Y, page.ScrollOffset.Y));
        ui.Window.TouchUp(new Point(80, 130));
        ui.RunAnimations();
        Assert.AreEqual(50f, page.ScrollOffset.Y);

        // From both edges the page is the one that can move, and it has the drag alone.
        ui.Window.TouchDown(new Point(80, 30));
        ui.Window.TouchMove(new Point(80, 60));
        ui.Window.TouchMove(new Point(80, 20));
        Assert.AreEqual((0f, 0f, 60f), (list.ScrollOffset.Y, panel.ScrollOffset.Y, page.ScrollOffset.Y));
        ui.Window.TouchUp(new Point(80, 20));
    }

    private sealed class Pull(float limit) : NestedScrollConnection
    {
        internal float Distance;
        internal Point Content;
        internal int Releases;
        internal int Settled;
        internal int Cancelled;
        internal int KineticMoves;
        internal Point Release;
        internal Point Spent;
        internal Point Left;

        public override Point OnPreFling(Point available)
        {
            Releases++;
            Release = available;
            Distance = 0;
            return default;
        }

        public override Point OnPostFling(Point consumed, Point available)
        {
            Settled++;
            Spent = consumed;
            Left = available;
            return available;
        }

        public override void OnCancel()
        {
            Cancelled++;
            Distance = 0;
        }

        public override Point OnPreScroll(Point available, NestedScrollSource source)
        {
            float step = Math.Clamp(available.Y, -Distance, 0);
            Distance += step;
            return new Point(0, step);
        }

        public override Point OnPostScroll(Point consumed, Point available, NestedScrollSource source)
        {
            Content = consumed;
            if (source == NestedScrollSource.Fling)
                KineticMoves++;
            float step = Math.Clamp(available.Y, 0, limit - Distance);
            Distance += step;
            return new Point(0, step);
        }
    }

    [TestMethod]
    public void PullsTakeTheRemainderInsideOutAndUnwindOutsideInBeforeScrolling()
    {
        var inner = new Pull(50);
        var outer = new Pull(80);
        var list = ScrollView(Stack().Height(600)).NestedScroll(inner);
        using var ui = UITest.Mount(() => Stack(list).AlignItems(Align.Stretch).NestedScroll(outer), new Size(300, 300));
        ui.Platform.TouchOverscroll = TouchOverscroll.Bounce;
        list.ScrollTo(0, 30);
        ui.Window.TouchDown(new Point(100, 60));
        ui.Window.TouchMove(new Point(100, 160));
        Assert.AreEqual(0f, list.ScrollOffset.Y);
        Assert.AreEqual(50f, inner.Distance);
        Assert.AreEqual(20f, outer.Distance);
        Assert.AreEqual(new Point(0, 30), inner.Content);
        Assert.AreEqual(new Point(0, 80), outer.Content);
        Assert.AreEqual(default, list.Overscroll, "the platform only gets the unused movement");

        ui.Window.TouchMove(new Point(100, 130));
        Assert.AreEqual(0f, outer.Distance);
        Assert.AreEqual(40f, inner.Distance);
        ui.Window.TouchMove(new Point(100, 70));
        Assert.AreEqual(0f, inner.Distance);
        Assert.AreEqual(20f, list.ScrollOffset.Y);
        Assert.AreEqual(new Point(0, -20), outer.Content, "do not count pre-scroll twice");
        ui.Window.TouchUp(new Point(100, 70));
    }

    [TestMethod]
    public void ASlowReleaseSettlesOnceAndCancellationNeverReleases()
    {
        var pull = new Pull(80);
        var list = ScrollView(Stack().Height(20)).NestedScroll(pull);
        using var ui = UITest.Mount(() => list, new Size(300, 300));
        ui.Window.TouchDown(new Point(60, 40));
        ui.Window.TouchMove(new Point(60, 80));
        Assert.AreEqual(40f, pull.Distance);
        ui.Window.TouchCancel(new Point(60, 80));
        Assert.AreEqual(0f, pull.Distance);
        Assert.AreEqual(1, pull.Cancelled);
        Assert.AreEqual(0, pull.Releases);
        Assert.AreEqual(0, pull.Settled);

        ui.Window.TouchDown(new Point(60, 40));
        ui.Window.TouchMove(new Point(60, 110));
        ui.Window.TouchUp(new Point(60, 110));
        Assert.AreEqual(1, pull.Releases);
        Assert.AreEqual(1, pull.Settled);
        Assert.AreEqual(default, pull.Release);
    }

    [TestMethod]
    public void OneFlingCanCarryThroughSeveralViewportsAndEndWithSpeedToSpare()
    {
        var pull = new Pull(0);
        var list = ScrollView(Stack().Height(300)).Height(200);
        var page = ScrollView(Column(list, Stack().Height(240)).AlignItems(Align.Stretch)).NestedScroll(pull);
        using var ui = UITest.Mount(() => page, new Size(300, 320));
        ui.Swipe(list, 12, -80, steps: 3);
        Assert.AreEqual(1, pull.Releases);
        Assert.AreEqual(0f, pull.Release.X);
        Assert.IsLessThan(0f, pull.Release.Y);
        Assert.AreEqual(0, pull.Settled);
        ui.RunAnimations();
        Assert.AreEqual(100f, list.ScrollOffset.Y);
        Assert.AreEqual(120f, page.ScrollOffset.Y);
        Assert.IsGreaterThan(0, pull.KineticMoves);
        Assert.AreEqual(1, pull.Settled);
        Assert.IsLessThan(0f, pull.Left.Y);
        Assert.IsLessThan(0f, pull.Spent.Y);
        Assert.AreEqual(pull.Release.Y, pull.Spent.Y + pull.Left.Y, 0.001f);
    }

    [TestMethod]
    public void InterruptingTheParentOrRemovingTheChildCancelsTheWholeGesture()
    {
        var pull = new Pull(50);
        var list = ScrollView(Stack().Height(320)).Height(200);
        var tail = Stack().Height(900);
        var column = Column(list, tail).AlignItems(Align.Stretch);
        var page = ScrollView(column).NestedScroll(pull);
        using var ui = UITest.Mount(() => page, new Size(300, 360));
        ui.Swipe(list, 0, -100, steps: 3);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
        float moved = page.ScrollOffset.Y;
        Assert.IsGreaterThan(0f, moved);
        ui.Window.TouchDown(new Point(80, 320));
        ui.Window.TouchUp(new Point(80, 320));
        ui.RunAnimations();
        Assert.AreEqual(moved, page.ScrollOffset.Y);
        Assert.AreEqual(1, pull.Cancelled);
        Assert.AreEqual(0, pull.Settled);

        page.ScrollTo(0, 0);
        list.ScrollTo(0, 0);
        ui.RunUntilIdle();
        ui.Window.TouchDown(new Point(100, 40));
        ui.Window.TouchMove(new Point(100, 80));
        Assert.AreEqual(40f, pull.Distance);
        column.Detach(list);
        column.ReplaceChildren([tail]);
        Assert.AreEqual(2, pull.Cancelled);
        Assert.AreEqual(0f, pull.Distance);
        ui.Window.TouchUp(new Point(100, 80));
        Assert.AreEqual(1, pull.Releases, "only the first drag was released");
    }

    private sealed class Horizontal : NestedScrollConnection
    {
        internal Point Delta;
        internal int Moves;

        public override Point OnPreScroll(Point available, NestedScrollSource source)
        {
            Moves++;
            Delta = available;
            return new Point(float.NaN, -200);
        }

        public override Point OnPostScroll(Point consumed, Point available, NestedScrollSource source) =>
            new(-available.X, 200);

        public override Point OnPreFling(Point available) => new(available.X * 2, float.PositiveInfinity);
    }

    [TestMethod]
    public void OppositeDirectionsSharePhysicalMotionAndOnlyTheOfferedAxis()
    {
        var observer = new Horizontal();
        var list = ScrollView(Stack().Width(600).Height(200), ScrollAxes.Horizontal)
            .Direction(LayoutDirection.RightToLeft).Width(200).Height(200).NestedScroll(observer);
        var page = ScrollView(Row(list, Stack().Width(500)), ScrollAxes.Horizontal);
        using var ui = UITest.Mount(() => page, new Size(300, 200));
        page.ScrollTo(90, 0);
        list.ScrollTo(380, 0);
        ui.RunUntilIdle();
        ui.Window.TouchDown(new Point(50, 80));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
        ui.Window.TouchMove(new Point(120, 90));
        ui.Window.TouchUp(new Point(120, 90));
        ui.RunAnimations();
        Assert.AreEqual(new Point(70, 0), observer.Delta);
        Assert.AreEqual(400f, list.ScrollOffset.X);
        Assert.AreEqual(40f, page.ScrollOffset.X);
        list.ScrollTo(210, 0);
        ui.RunUntilIdle();
        ui.Window.Scroll(new Point(90, 80), 10, 0);
        ui.RunAnimations();
        Assert.AreEqual(1, observer.Moves, "wheel and programmatic scroll stay outside the pan");
    }

    [TestMethod]
    public void NestedPanningAndCoastingAllocateNothingOnceWarm()
    {
        var list = ScrollView(Stack().Height(320)).Height(200);
        var page = ScrollView(Column(list, Stack().Height(900)).AlignItems(Align.Stretch)).NestedScroll(new Pull(0));
        using var ui = UITest.Mount(() => page, new Size(300, 360));

        void Cycle()
        {
            page.ScrollTo(0, 0);
            list.ScrollTo(0, 0);
            ui.RunUntilIdle();
            ui.Window.TouchDown(new Point(80, 170));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(32));
            ui.Window.TouchMove(new Point(80, 80));
            ui.Window.TouchUp(new Point(80, 80));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(96));
        }

        Allocations.AssertNone(2, _ => Cycle(), "a nested pan and its fling");
    }

    private sealed class RemoveOnRelease(Node container, Node child) : NestedScrollConnection
    {
        internal int Cancels;

        public override Point OnPreFling(Point available)
        {
            container.Detach(child);
            container.ReplaceChildren([]);
            return default;
        }

        public override void OnCancel() => Cancels++;
    }

    [TestMethod]
    public void RemovingTheViewportInAReleaseCallbackStopsDispatchAndForgetsThePath()
    {
        var list = ScrollView(Stack().Height(500));
        var container = Stack(list).AlignItems(Align.Stretch);
        var remove = new RemoveOnRelease(container, list);
        var inner = new Pull(0);
        list.NestedScroll(inner);
        container.NestedScroll(remove);
        using var ui = UITest.Mount(() => container, new Size(300, 300));
        ui.Swipe(list, 0, -50);
        Assert.AreEqual(1, remove.Cancels);
        Assert.AreEqual(1, inner.Cancelled);
        Assert.AreEqual(0, inner.Releases);
        Assert.AreEqual(0, inner.Settled);
        Assert.IsFalse(list.IsScrollAnimating);
    }

    [TestMethod]
    public void AHorizontalBoundaryDoesNotStopAVerticalFling()
    {
        var observer = new Pull(0);
        var list = ScrollView(Stack().Width(400).Height(1800), ScrollAxes.Both).NestedScroll(observer);
        using var ui = UITest.Mount(() => list, new Size(300, 300));
        ui.Swipe(list, -80, -120, steps: 4);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(48));
        Assert.AreEqual(100f, list.ScrollOffset.X);
        float first = list.ScrollOffset.Y;
        Assert.IsGreaterThan(120f, first);
        Assert.AreEqual(0, observer.Settled);
        ui.RunAnimations();
        Assert.IsGreaterThan(first, list.ScrollOffset.Y);
        Assert.AreEqual(1, observer.Settled);
        Assert.IsLessThan(0f, observer.Left.X);
        Assert.AreEqual(0f, observer.Left.Y);
    }

    private sealed class Bar(float room) : NestedScrollConnection
    {
        internal float Room = room;
        internal Point Consumed;
        internal Point Offered;
        internal int Wheels;

        public override Point OnPostScroll(Point consumed, Point available, NestedScrollSource source)
        {
            if (source != NestedScrollSource.Wheel)
                return default;
            Wheels++;
            Consumed = Consumed.Offset(consumed.X, consumed.Y);
            Offered = Offered.Offset(available.X, available.Y);
            float used = Math.Clamp(available.Y, 0, Room);
            Room -= used;
            return new Point(0, used);
        }
    }

    [TestMethod]
    public void AWheelsRemainderPassesOnAfterTheContentMovesAndIsUsedOnce()
    {
        var list = ScrollView(Stack().Height(380)).Height(180);
        var bar = new Bar(25);
        var header = Column(list).AlignItems(Align.Stretch).NestedScroll(bar);
        var page = ScrollView(Column(header, Stack().Height(640)).AlignItems(Align.Stretch));
        using var ui = UITest.Mount(() => page, new Size(320, 320));
        page.ScrollTo(0, 50);
        list.ScrollTo(0, 30);
        ui.RunUntilIdle();

        // A trackpad's delta passes the top of the list: the content takes 30 and the bar the 20 left, in the direction
        // a finger would have moved them. The page around them moves not at all.
        ui.Window.Scroll(new Point(80, 30), 0, -50);
        ui.RunUntilIdle();
        Assert.AreEqual(0f, list.ScrollOffset.Y);
        Assert.AreEqual(new Point(0, 30), bar.Consumed);
        Assert.AreEqual(new Point(0, 20), bar.Offered);
        Assert.AreEqual(50f, page.ScrollOffset.Y, "what the bar used is not used again");

        // At the edge the delta goes to the bar; an event it uses any of is its own, as one a container moves by is.
        ui.Window.Scroll(new Point(80, 30), 0, -15);
        ui.RunUntilIdle();
        Assert.AreEqual(0f, bar.Room);
        Assert.AreEqual(50f, page.ScrollOffset.Y);
        ui.Window.Scroll(new Point(80, 30), 0, -15);
        ui.RunUntilIdle();
        Assert.AreEqual(35f, page.ScrollOffset.Y, "an event the bar does not use goes on to the page");

        // A wheel notch glides; the distance it has left when it reaches the edge is offered once.
        bar.Room = 1000;
        bar.Offered = default;
        bar.Consumed = default;
        list.ScrollTo(0, 30);
        ui.RunUntilIdle();
        ui.Window.Scroll(new Point(80, 30), 0, -100, precise: false);
        ui.RunAnimations();
        Assert.AreEqual(0f, list.ScrollOffset.Y);
        Assert.AreEqual(70f, bar.Offered.Y, 0.01f);
        Assert.AreEqual(30f, bar.Consumed.Y, 0.01f, "each frame of the glide tells what the list moved, as a trackpad's delta does");
        Assert.AreEqual(35f, page.ScrollOffset.Y);

        // A latched trackpad gesture keeps its container at the edge; the rest reaches the bar.
        bar.Offered = default;
        list.ScrollTo(0, 10);
        ui.RunUntilIdle();
        ui.Window.Scroll(new ScrollEvent(new Point(80, 30), 0, 0) { IsPrecise = true, Phase = ScrollPhase.Began });
        ui.Window.Scroll(new ScrollEvent(new Point(80, 30), 0, -30) { IsPrecise = true, Phase = ScrollPhase.Changed });
        ui.Window.Scroll(new ScrollEvent(new Point(80, 30), 0, -30) { IsPrecise = true, Phase = ScrollPhase.Changed });
        ui.Window.Scroll(new ScrollEvent(new Point(80, 30), 0, 0) { IsPrecise = true, Phase = ScrollPhase.Ended });
        ui.RunUntilIdle();
        Assert.AreEqual(new Point(0, 50), bar.Offered);
        Assert.AreEqual(35f, page.ScrollOffset.Y);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AConnectionIsNotOfferedWhatALazyListCanStillScroll(bool precise)
    {
        ListNode list = ScrollDefaultTests.ListWithMisleadingEstimates();
        var bar = new Bar(1000);
        using var ui = UITest.Mount(() => list.NestedScroll(bar), new Size(300, 300));
        ScrollDefaultTests.ScrollToTheShortRows(ui, list);
        foreach (float delta in precise ? new[] { 200f, 250f } : [800f])
        {
            ui.Window.Scroll(new Point(60, 60), 0, delta, precise);
            ui.RunAnimations();
        }

        float moved = precise ? 450f : 800f;
        Assert.AreEqual(700f + moved, list.ScrollOffset.Y, 0.01f);
        Assert.AreEqual((0f, -moved), (bar.Offered.Y, MathF.Round(bar.Consumed.Y, 2)));

        // Every row above is measured: what passes the top is offered in the same event.
        ui.Window.Scroll(new Point(60, 60), 0, -(740f + moved), precise);
        ui.RunAnimations();
        Assert.AreEqual(0f, list.ScrollOffset.Y);
        Assert.AreEqual(40f, bar.Offered.Y, 0.01f);
    }
}
