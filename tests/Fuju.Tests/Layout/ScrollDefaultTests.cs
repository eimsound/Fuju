using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>
/// What scrolling does for an application that asks for nothing: a slanting movement over one scroller, and a finger
/// that drags a scroller past its edge inside another. Nested scroll connections and a chained pan change it only where
/// they are attached.
/// </summary>
[TestClass]
public sealed class ScrollDefaultTests
{
    private static readonly int[] s_rows = [.. Enumerable.Range(0, 30)];

    private static void Slant(UITest ui, float dx, float dy, bool phased)
    {
        for (int i = 0; i < 8; i++)
        {
            ui.Window.Scroll(new ScrollEvent(new Point(60, 60), dx, dy)
            {
                IsPrecise = true,
                Phase = !phased ? ScrollPhase.None : i == 0 ? ScrollPhase.Began : ScrollPhase.Changed,
            });
            ui.RunUntilIdle();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASlantingMovementOverALoneScrollerMovesItByItsOwnPart(bool phased)
    {
        ScrollViewNode page = ScrollView(Stack().Height(2000));
        using (var ui = UITest.Mount(() => page, new Size(300, 300)))
        {
            Slant(ui, 10, 6, phased);
            Assert.AreEqual(48f, page.ScrollOffset.Y);
        }

        ListNode list = List(() => s_rows, static i => i, static _ => Stack().Height(50));
        using (var ui = UITest.Mount(() => list, new Size(300, 300)))
        {
            Slant(ui, 10, 6, phased);
            Assert.AreEqual(48f, list.ScrollOffset.Y, 0.01f);
        }

        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            ScrollViewNode strip = ScrollView(Stack().Width(2000).Height(300), ScrollAxes.Horizontal).Direction(direction);
            using var ui = UITest.Mount(() => strip, new Size(300, 300));
            Slant(ui, direction == LayoutDirection.RightToLeft ? -6 : 6, 10, phased);
            Assert.AreEqual(48f, strip.ScrollOffset.X);
        }
    }

    [TestMethod]
    public void AScrollerWithNobodyAroundItToTakeTheOtherPartKeepsItsOwn()
    {
        // Around the list: a scroller of its own axis, and one of the other axis whose content fits.
        ScrollViewNode list = ScrollView(Stack().Height(900)).Height(200);
        ScrollViewNode fits = ScrollView(Row(list.Width(300)), ScrollAxes.Horizontal);
        using var ui = UITest.Mount(() => ScrollView(Column(fits, Stack().Height(900)).AlignItems(Align.Stretch)), new Size(300, 300));
        Slant(ui, 10, 6, phased: true);
        Assert.AreEqual(48f, list.ScrollOffset.Y);
    }

    // Three tall rows, a hundred short ones and a last one of 1000: past the tall rows the estimates say the end is 12 away.
    internal static ListNode ListWithMisleadingEstimates()
    {
        int[] rows = [.. Enumerable.Range(0, 104)];
        ListNode list = List(() => rows, static i => i, static i => Stack().Height(i < 3 ? 300 : i < 103 ? 3 : 1000));
        list.OverscanExtent = 0;
        return list;
    }

    /// <summary>Scrolls to 700 in steps that lay out every row on the way, so that offsets are exact.</summary>
    internal static void ScrollToTheShortRows(UITest ui, ListNode list)
    {
        for (int i = 0; i < 7; i++)
        {
            list.ScrollBy(0, 100);
            ui.RunUntilIdle();
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AWheelMovesALazyListTheWholeWayWhereItsEstimatesFallShort(bool precise)
    {
        ListNode list = ListWithMisleadingEstimates();
        using var ui = UITest.Mount(() => list, new Size(300, 300));
        ScrollToTheShortRows(ui, list);
        foreach (float delta in precise ? new[] { 200f, 250f } : [800f])
        {
            ui.Window.Scroll(new Point(60, 60), 0, delta, precise);
            ui.RunAnimations();
        }

        Assert.AreEqual(precise ? 1150f : 1500f, list.ScrollOffset.Y, 0.01f);
    }

    [TestMethod]
    public void AWheelsGlideEndsWhereItsDistanceTakesItAndNotAtAnEdgeOnlyTheEstimatesHave()
    {
        // The rows out of view count as 10 high until they are measured: the content would end after 300.
        ListNode list = List(() => s_rows, static i => i, static i => Stack().Height(i < 25 ? 10 : 400)).Overscan(0);
        using var ui = UITest.Mount(() => list, new Size(300, 200));
        ui.Window.Scroll(new Point(60, 60), 0, 250, precise: false);
        ui.RunAnimations();
        Assert.AreEqual(0f, list.ViewportStartOf(25)!.Value, 0.01f);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnAnimatedScrollDuringAWheelsGlideEndsWhereItWasAskedTo(bool lazy)
    {
        (Scroller scroller, _) = Nest(lazy);
        using var ui = UITest.Mount(() => scroller, new Size(300, 200));
        scroller.ScrollTo(0, 400);
        ui.RunUntilIdle();

        ui.Window.Scroll(new Point(60, 60), 0, -160, precise: false);
        scroller.ScrollTo(0, 200, animate: true);
        ui.RunAnimations();
        Assert.AreEqual(200, scroller.ScrollOffset.Y, 0.01f);

        ui.Window.Scroll(new Point(60, 60), 0, 100, precise: false);
        scroller.ScrollBy(0, 50, animate: true);
        ui.RunAnimations();
        Assert.AreEqual(350, scroller.ScrollOffset.Y, 0.01f, "Amounts add up with what a notch has still to go.");

        scroller.ScrollBy(0, 100);
        scroller.ScrollTo(0, 0, animate: true);
        ui.RunAnimations();
        Assert.AreEqual(0, scroller.ScrollOffset.Y, 0.01f, "What was scrolled in the same frame counts.");
    }

    [TestMethod]
    public void AnAnimatedScrollToTheEndOfALazyListReachesItWhereverItIs()
    {
        ListNode list = List(() => s_rows, static i => i, static i => Stack().Height(i < 25 ? 10 : 400));
        using var ui = UITest.Mount(() => list, new Size(300, 200));
        list.ScrollTo(0, float.PositiveInfinity, animate: true);
        ui.RunAnimations();
        Assert.AreEqual(29, list.LastVisibleIndex);
        Assert.AreEqual(list.MaxScrollOffset.Y, list.ScrollOffset.Y);
        Assert.AreEqual(-200, list.ViewportStartOf(29)!.Value);
    }

    private static (Scroller List, ScrollViewNode Page) Nest(bool lazy)
    {
        Scroller list = lazy
            ? List(() => s_rows, static i => i, static _ => Stack().Height(50)).Height(200)
            : ScrollView(Stack().Height(1500)).Height(200);
        return (list, ScrollView(Column(list, Stack().Height(900)).AlignItems(Align.Stretch)));
    }

    [TestMethod]
    [DataRow(TouchOverscroll.None, false)]
    [DataRow(TouchOverscroll.Bounce, false)]
    [DataRow(TouchOverscroll.Stretch, false)]
    [DataRow(TouchOverscroll.None, true)]
    [DataRow(TouchOverscroll.Bounce, true)]
    public void TheScrollerAFingerDragsKeepsTheDragAndItsFlingAtItsEdge(TouchOverscroll overscroll, bool lazy)
    {
        var (list, page) = Nest(lazy);
        using var ui = UITest.Mount(() => page, new Size(300, 320));
        ui.Platform.TouchOverscroll = overscroll;
        list.ScrollTo(0, 30);
        page.ScrollTo(0, 100);
        ui.RunUntilIdle();

        ui.Window.TouchDown(new Point(60, 20));
        for (int y = 30; y <= 90; y += 10)
        {
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));
            ui.Window.TouchMove(new Point(60, y));
            ui.RunUntilIdle();
        }

        Assert.AreEqual((0f, 100f), (list.ScrollOffset.Y, page.ScrollOffset.Y), "the page keeps still at the list's edge");
        Assert.AreEqual(overscroll != TouchOverscroll.None, list.Overscroll.Y < 0, "the list shows the pull where the platform does");
        Assert.AreEqual(0f, page.Overscroll.Y);
        ui.Window.TouchUp(new Point(60, 90));
        ui.RunAnimations();
        Assert.AreEqual((0f, 100f), (list.ScrollOffset.Y, page.ScrollOffset.Y), "and its fling stays in it");
        Assert.AreEqual(0f, list.Overscroll.Y, "sprung back");
    }

    [TestMethod]
    public void ADragThatStartsAtAScrollersEdgeIsTheOneAroundItsToItsEnd()
    {
        var (list, page) = Nest(lazy: false);
        using var ui = UITest.Mount(() => page, new Size(300, 320));
        page.ScrollTo(0, 100);
        ui.RunUntilIdle();
        ui.Window.TouchDown(new Point(60, 20));
        ui.Window.TouchMove(new Point(60, 50));
        Assert.AreEqual((0f, 70f), (list.ScrollOffset.Y, page.ScrollOffset.Y));
        ui.Window.TouchMove(new Point(60, 10));
        Assert.AreEqual((0f, 110f), (list.ScrollOffset.Y, page.ScrollOffset.Y), "turning back, the page still has it");
        ui.Window.TouchUp(new Point(60, 10));
    }
}
