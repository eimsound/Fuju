using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Smooth wheel and programmatic scrolling, and the Windows 11 scroll bars that fade and expand.</summary>
[TestClass]
public sealed class ScrollPolishTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    /// <summary>Ten rows 50 high in a vertical scroll 200 high: 300 px of travel.</summary>
    private static (Harness Ui, ScrollViewNode Scroll) Open(float scale = 1)
    {
        ScrollViewNode scroll = null!;
        Harness ui = Harness.Open(() =>
        {
            var column = new ColumnLayout();
            for (int i = 0; i < 10; i++)
                column.Add(Stack().Height(50));
            scroll = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
            return Column(scroll).AlignItems(Align.Stretch);
        }, width: 300, height: 400, scale: scale);
        return (ui, scroll);
    }

    // ---- Smooth scrolling ----

    [TestMethod]
    public void AWheelNotchGlidesToItsTargetOverFramesAndNotchesAddUp()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            ui.Window.Scroll(100, 100, 0, 60, precise: false);
            Assert.AreEqual(0, scroll.ScrollOffset.Y, "nothing moves before the next frame");
            Assert.IsTrue(scroll.IsScrollAnimating);
            Step(ui, 3);
            float partway = scroll.ScrollOffset.Y;
            Assert.IsTrue(partway is > 0 and < 60, "partway: " + partway);

            ui.Window.Scroll(100, 100, 0, 60, precise: false);
            Finish(ui);
            Assert.AreEqual(120, scroll.ScrollOffset.Y, 0.01f, "the second notch retargets the glide");
            Assert.IsFalse(scroll.IsScrollAnimating);
        }
    }

    [TestMethod]
    public void AGlideStopsAtTheEdgeAndTheNextNotchGoesToTheOuterContainer()
    {
        ScrollViewNode outer = null!, inner = null!;
        using var ui = Harness.Open(() =>
        {
            var column = new ColumnLayout();
            for (int i = 0; i < 10; i++)
                column.Add(Stack().Height(50));
            inner = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
            outer = ScrollView(Column(inner, Stack().Height(600)).AlignItems(Align.Stretch)).Height(300);
            return Column(outer).AlignItems(Align.Stretch);
        }, width: 300, height: 400);

        ui.Window.Scroll(100, 100, 0, 1000, precise: false);
        Finish(ui);
        Assert.AreEqual(300, inner.ScrollOffset.Y, "clamped at the end");
        Assert.AreEqual(0, outer.ScrollOffset.Y);
        ui.Window.Scroll(100, 100, 0, 50, precise: false);
        Finish(ui);
        Assert.AreEqual(50, outer.ScrollOffset.Y, 0.01f, "at the edge the notch bubbles");
    }

    [TestMethod]
    public void UnderReducedMotionAndForDirectScrollsTheOffsetJumps()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            ui.Host.Clock.ReducesMotion = true;
            ui.Window.Scroll(100, 100, 0, 60, precise: false);
            Assert.AreEqual(60, scroll.ScrollOffset.Y);
            ui.Host.Clock.ReducesMotion = false;

            scroll.ScrollTo(0, 200, animate: true);
            Step(ui, 2);
            scroll.ScrollTo(0, 10); // A direct scroll ends the glide.
            Finish(ui);
            Assert.AreEqual(10, scroll.ScrollOffset.Y);
        }
    }

    [TestMethod]
    public void ConsecutiveWheelNotchesMaintainVelocityAndReversalStopsOldMomentum()
    {
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(() =>
        {
            var column = new ColumnLayout();
            for (int i = 0; i < 30; i++)
                column.Add(Stack().Height(50));
            scroll = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
            return Column(scroll).AlignItems(Align.Stretch);
        }, width: 300, height: 400, configure: p => p.WheelScrollProfile = ScrollProfile.Windows);

        scroll.ScrollTo(0, 200);
        Finish(ui);

        // First notch launches without an infinite-slope initial snap (> 40% jump on the first active frame).
        ui.Window.Scroll(100, 100, 0, 100f, precise: false);
        Step(ui, 2); // Frame 1 anchors start, frame 2 steps 16 ms.
        float firstStep = scroll.ScrollOffset.Y - 200f;
        Assert.IsTrue(firstStep is > 5f and < 30f, "smooth non-snapping launch on first 16 ms step: " + firstStep);

        // Mid-glide notch retargets immediately on the very next frame (no zero-delta anchor stall).
        Step(ui, 2);
        float beforeRetarget = scroll.ScrollOffset.Y;
        ui.Window.Scroll(100, 100, 0, 100f, precise: false);
        Step(ui, 1);
        float afterRetarget = scroll.ScrollOffset.Y;
        Assert.IsGreaterThan(beforeRetarget + 1f, afterRetarget, "retargeted glide must advance on the very next frame");

        // Reversing wheel direction mid-glide drops leftover downward travel and reverses at once.
        ui.Window.Scroll(100, 100, 0, -40f, precise: false);
        Step(ui, 1);
        Assert.IsLessThan(afterRetarget, scroll.ScrollOffset.Y, "direction reversal must immediately scroll upward");
        Finish(ui);
        Assert.AreEqual(afterRetarget - 40f, scroll.ScrollOffset.Y, 0.05f, "old downward momentum was cancelled");
    }

    // ---- Scroll bars ----

    [TestMethod]
    public void PressingAnArrowScrollsALineAndRepeatsWhileHeld()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Point o = Origin(bar);
            float x = o.X + 6, y = o.Y + bar.Size.Height - 6; // The down arrow.
            ui.Window.Move(x, y);
            ui.Window.Down(x, y);
            Assert.AreEqual(16, scroll.ScrollOffset.Y, "one line at the press");
            ui.Window.Wait(TimeSpan.FromMilliseconds(300));
            Assert.AreEqual(16, scroll.ScrollOffset.Y, "not before 500 ms");

            // Then every 50 ms, counted from the frames that run them (the bar's expansion at 400 ms runs frames, and
            // each moves the fake clock on by 16 ms).
            ui.Window.Wait(TimeSpan.FromMilliseconds(500));
            float held = scroll.ScrollOffset.Y;
            Assert.IsTrue(held is >= 96 and <= 160, "then every 50 ms: " + held);
            ui.Window.Up(x, y);
            ui.Window.Wait(TimeSpan.FromMilliseconds(500));
            Assert.AreEqual(held, scroll.ScrollOffset.Y, "until released");
        }
    }
}
