using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>Which of two nested scrollers of different axes a wheel's or a trackpad's event scrolls: that of the axis its angle is nearer.</summary>
[TestClass]
public sealed class ScrollGestureTests
{
    private static readonly (float Along, float Across)[] Noisy = [(8, -2), (12, 3), (12, -3), (9, 8)];

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static void Send(Harness ui, float dx, float dy, ScrollPhase phase = ScrollPhase.None, bool momentum = false)
    {
        ui.Window.Events.OnScroll(new ScrollEvent(new Point(150, 50), dx, dy) { IsPrecise = true, Phase = phase, IsMomentum = momentum });
        ui.Pump();
    }

    /// <summary>A scroller inside one of the other axis, each 100 from its start.</summary>
    private static (Harness Ui, ScrollViewNode Inner, ScrollViewNode Outer) Open(ScrollAxes inner, bool outerVertical, bool rightToLeft = false)
    {
        ScrollViewNode inside = null!, outside = null!;
        Harness ui = Harness.Open(() =>
        {
            inside = ScrollView(Box(inner == ScrollAxes.Vertical ? 300 : 900, inner == ScrollAxes.Horizontal ? 200 : 900), inner).Width(300).Height(200);
            Node content = outerVertical ? Column(inside, Box(300, 900)) : Row(inside, Box(900, 200));
            outside = ScrollView(content, outerVertical ? ScrollAxes.Vertical : ScrollAxes.Horizontal).Width(300).Height(200);
            return Stack(outside).Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight);
        }, width: 300, height: 200);
        inside.ScrollTo(inner == ScrollAxes.Vertical ? 0 : 100, inner == ScrollAxes.Horizontal ? 0 : 100);
        outside.ScrollTo(outerVertical ? 0 : 50, outerVertical ? 50 : 0);
        ui.Pump();
        return (ui, inside, outside);
    }

    [TestMethod]
    [DataRow(true, true, false)]
    [DataRow(true, true, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(false, true, true)]
    [DataRow(false, false, false)]
    public void AMovementAcrossTheInnerScrollerGoesToTheOuterOneWithItsNoise(bool outerVertical, bool phased, bool rightToLeft)
    {
        var (ui, inner, outer) = Open(outerVertical ? ScrollAxes.Horizontal : ScrollAxes.Vertical, outerVertical, rightToLeft);
        using (ui)
        {
            void Move(float along, float across, ScrollPhase phase, bool momentum = false) =>
                Send(ui, outerVertical ? across : along, outerVertical ? along : across, phased ? phase : ScrollPhase.None, phased && momentum);

            Point innerAt = inner.ScrollOffset, outerAt = outer.ScrollOffset;
            float sign = !outerVertical && rightToLeft ? -1 : 1;
            for (int way = 1; way >= -1; way -= 2)
            {
                for (int i = 0; i < Noisy.Length; i++)
                    Move(way * Noisy[i].Along, Noisy[i].Across, i == 0 ? ScrollPhase.Began : ScrollPhase.Changed);
                if (phased)
                    Move(0, 0, ScrollPhase.Ended);
                Move(way * 6, 2, ScrollPhase.Began, momentum: true);
                Move(way * 3, -2, ScrollPhase.Changed, momentum: true);
                if (phased)
                    Move(0, 0, ScrollPhase.Ended, momentum: true);
                float moved = way > 0 ? 50 * sign : 0;
                Assert.AreEqual(outerVertical ? outerAt.Offset(0, moved) : outerAt.Offset(moved, 0), outer.ScrollOffset);
                Assert.AreEqual(innerAt, inner.ScrollOffset, "the noise moves nothing");
            }

            // Along the inner one's axis it is the inner one's, and the noise across leaves the outer one still.
            Move(3, 10, ScrollPhase.Began);
            Move(-3, 12, ScrollPhase.Changed);
            float along = outerVertical && rightToLeft ? -22 : 22;
            Assert.AreEqual(outerVertical ? innerAt.Offset(along, 0) : innerAt.Offset(0, along), inner.ScrollOffset);
            Assert.AreEqual(outerAt, outer.ScrollOffset);
        }
    }

    [TestMethod]
    public void ADiagonalOfExactly45DegreesIsVertical()
    {
        var (ui, inner, outer) = Open(ScrollAxes.Horizontal, outerVertical: true);
        using (ui)
        {
            Send(ui, -8, 8);
            Assert.AreEqual((100f, 58f), (inner.ScrollOffset.X, outer.ScrollOffset.Y));
        }

        (ui, inner, outer) = Open(ScrollAxes.Vertical, outerVertical: false);
        using (ui)
        {
            Send(ui, 8, -8);
            Assert.AreEqual((92f, 50f), (inner.ScrollOffset.Y, outer.ScrollOffset.X));
        }
    }

    [TestMethod]
    public void AnEventAcrossALatchedScrollerStaysItsOwn()
    {
        var (ui, inner, outer) = Open(ScrollAxes.Horizontal, outerVertical: true);
        using (ui)
        {
            Send(ui, 2, 8, ScrollPhase.Began);
            Send(ui, 20, 4, ScrollPhase.Changed);
            Assert.AreEqual((100f, 62f), (inner.ScrollOffset.X, outer.ScrollOffset.Y), "the page has nobody around it: it takes its own part");
            Send(ui, 0, 1, ScrollPhase.Changed);
            Assert.AreEqual((100f, 63f), (inner.ScrollOffset.X, outer.ScrollOffset.Y));

            Send(ui, 8, 2, ScrollPhase.Began);
            Send(ui, 4, 20, ScrollPhase.Changed);
            Assert.AreEqual((108f, 63f), (inner.ScrollOffset.X, outer.ScrollOffset.Y), "across the inner one, when it has it, it is the page's axis and moves nothing");
        }
    }

    [TestMethod]
    public void AtItsEdgeAScrollerStillLeavesAGestureAlongItsAxisToTheOneAround()
    {
        var (ui, inner, outer) = Open(ScrollAxes.Horizontal, outerVertical: true);
        using (ui)
        {
            inner.ScrollTo(inner.MaxScrollOffset.X, 0);
            ui.Pump();
            Send(ui, 10, 4, ScrollPhase.Began);
            Send(ui, -3, 6, ScrollPhase.Changed);
            Assert.AreEqual((inner.MaxScrollOffset.X, 60f), (inner.ScrollOffset.X, outer.ScrollOffset.Y));
        }
    }

    [TestMethod]
    public void AScrollerOfBothAxesKeepsADiagonalWhole()
    {
        var (ui, inner, outer) = Open(ScrollAxes.Both, outerVertical: true);
        using (ui)
        {
            Send(ui, 4, 10, ScrollPhase.Began);
            Send(ui, 10, 5, ScrollPhase.Changed);
            Send(ui, 0, 0, ScrollPhase.Ended);
            Send(ui, 3, 7);
            Assert.AreEqual(new Point(117, 122), inner.ScrollOffset);
            Assert.AreEqual(50, outer.ScrollOffset.Y);
        }
    }
}
