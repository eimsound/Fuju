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
    public void AGlideTakesFiveMillisecondsPerPixelBetweenFiftyAndAThousand()
    {
        Assert.AreEqual(TimeSpan.FromMilliseconds(50), Scroller.SmoothScrollDuration(4));
        Assert.AreEqual(TimeSpan.FromMilliseconds(500), Scroller.SmoothScrollDuration(100));
        Assert.AreEqual(TimeSpan.FromMilliseconds(1000), Scroller.SmoothScrollDuration(-900));

        var (ui, scroll) = Open();
        using (ui)
        {
            scroll.ScrollTo(0, 100, animate: true);
            int frames = Finish(ui);
            Assert.AreEqual(100, scroll.ScrollOffset.Y, 0.01f);
            Assert.IsTrue(frames is >= 31 and <= 34, "500 ms at 16 ms per frame: " + frames);
        }
    }

    [TestMethod]
    public void AGlideToAnEdgeEndsExactlyOnIt()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            scroll.ScrollTo(0, 333.3f);
            scroll.ScrollTo(0, 0, animate: true);
            Finish(ui);
            Assert.AreEqual(0f, scroll.ScrollOffset.Y, "exactly 0");

            scroll.ScrollTo(0, 1e6f, animate: true);
            Finish(ui);
            Assert.AreEqual(scroll.ContentSize.Height - scroll.ViewportSize.Height, scroll.ScrollOffset.Y, "exactly the end");
        }

        ListNode<int, int> list = null!;
        using var listUi = Harness.Open(() => Column(list = List(() => Enumerable.Range(0, 1000), i => i, i => Stack().Height(40)).Height(200)).AlignItems(Align.Stretch), width: 200, height: 300);
        list.ScrollTo(0, 777.7f);
        Step(listUi, 3);
        list.ScrollTo(0, 0, animate: true);
        Finish(listUi);
        Assert.AreEqual(0f, list.ScrollOffset.Y, "a lazy list too");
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
    public void ALazyListGlidesByDeltas()
    {
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(() => Column(list = List(() => Enumerable.Range(0, 1000), i => i, i => Stack().Height(40)).Height(200)).AlignItems(Align.Stretch), width: 200, height: 300);
        ui.Window.Scroll(50, 50, 0, 120, precise: false);
        Step(ui, 2);
        Assert.IsTrue(list.ScrollOffset.Y is > 0 and < 120);
        Finish(ui);
        Assert.AreEqual(120, list.ScrollOffset.Y, 0.01f);
        Assert.AreEqual(3, list.FirstVisibleIndex);
    }

    [TestMethod]
    public void GlidingFramesAllocateNothing()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            void Round()
            {
                ui.Window.Scroll(100, 100, 0, 150, precise: false);
                Finish(ui);
                ui.Window.Scroll(100, 100, 0, -150, precise: false);
                Finish(ui);
            }

            Assert.AreEqual(0, Allocations(Round));
        }
    }

    [TestMethod]
    public void PlatformWheelProfilesDifferAndMatchConventions()
    {
        int MeasureFrames(ScrollProfile profile, float delta, out float peakAtSecondActiveFrame)
        {
            ScrollViewNode scroll = null!;
            using var ui = Harness.Open(() =>
            {
                var column = new ColumnLayout();
                for (int i = 0; i < 40; i++)
                    column.Add(Stack().Height(50));
                scroll = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
                return Column(scroll).AlignItems(Align.Stretch);
            }, width: 300, height: 400, configure: p => p.WheelScrollProfile = profile);

            ui.Window.Scroll(100, 100, 0, delta, precise: false);
            Step(ui, 2); // Frame 1 anchors start, frame 2 steps 16 ms.
            peakAtSecondActiveFrame = scroll.ScrollOffset.Y;
            float previous = peakAtSecondActiveFrame;
            int frames = 2;
            while (scroll.IsScrollAnimating && frames < 120)
            {
                Step(ui, 1);
                frames++;
                Assert.IsGreaterThanOrEqualTo(previous - 0.001f, scroll.ScrollOffset.Y, "wheel glide must be monotonic without reversal");
                Assert.IsLessThanOrEqualTo(delta + 0.01f, scroll.ScrollOffset.Y, "wheel glide must not overshoot target");
                previous = scroll.ScrollOffset.Y;
            }

            Assert.AreEqual(delta, scroll.ScrollOffset.Y, 0.01f);
            Assert.IsFalse(scroll.IsScrollAnimating);
            return frames;
        }

        int macFrames = MeasureFrames(ScrollProfile.MacOS, 100f, out _);
        int linuxFrames = MeasureFrames(ScrollProfile.Linux, 100f, out _);
        int winFrames = MeasureFrames(ScrollProfile.Windows, 100f, out _);

        Assert.IsLessThan(linuxFrames, macFrames, $"macOS ({macFrames}) should settle crisper than Linux ({linuxFrames})");
        Assert.IsLessThan(winFrames, linuxFrames, $"Linux ({linuxFrames}) should settle faster than Windows ({winFrames})");
        Assert.IsTrue(winFrames <= 16, $"Windows single notch should stay responsive (~220 ms): {winFrames} frames");

        // Rapid accumulated notches shorten duration via inverse-delta scaling instead of stretching to 1 second.
        ScrollViewNode fastScroll = null!;
        using var fastUi = Harness.Open(() =>
        {
            var column = new ColumnLayout();
            for (int i = 0; i < 40; i++)
                column.Add(Stack().Height(50));
            fastScroll = ScrollView(column.AlignItems(Align.Stretch)).Height(200);
            return Column(fastScroll).AlignItems(Align.Stretch);
        }, width: 300, height: 400, configure: p => p.WheelScrollProfile = ScrollProfile.Windows);

        for (int i = 0; i < 6; i++)
            fastUi.Window.Scroll(100, 100, 0, 100f, precise: false);
        int fastFrames = Finish(fastUi);
        Assert.AreEqual(600f, fastScroll.ScrollOffset.Y, 0.01f);
        Assert.IsTrue(fastFrames <= 14, $"inverse-delta scaling must keep 600 px flick crisp (~150 ms): {fastFrames}");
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


    private static Quad ThumbQuad(Harness ui, ScrollBar bar)
    {
        Point origin = Origin(bar);
        float s = ui.Host.Scale;
        foreach (Quad quad in ui.Scene.Quads)
        {
            Rect b = quad.Bounds;
            if (b.X >= origin.X * s && b.Right <= (origin.X + bar.Size.Width) * s && b.Y > origin.Y * s && b.Width <= 6 * s + 0.01f)
                return quad;
        }

        throw new AssertFailedException("No thumb drawn.");
    }

    [TestMethod]
    public void TheIndicatorShowsWhenTheContentMovesAndFadesTwoSecondsLaterWithoutFramesInBetween()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            Assert.AreEqual(0, bar.Visibility, "hidden until something happens");
            Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.Bounds.X > 280), "nothing drawn");

            scroll.ScrollTo(0, 50);
            Finish(ui);
            Assert.IsTrue(bar.IsIndicatorShown);
            Assert.AreEqual(1, bar.Visibility);
            Quad thumb = ThumbQuad(ui, bar);
            Assert.AreEqual(2, thumb.Bounds.Width, "the collapsed indicator is a 2 px line");
            Assert.AreEqual(287 + 12 - 3, thumb.Bounds.Right, "3 px in from the bar's outer edge");
            AssertColor(Theme.Light.Get(FluentColors.ControlStrongFillColorDefault), thumb.Background);

            // Waiting asks for no frame.
            Assert.IsFalse(ui.Window.FramePending);
            Assert.AreEqual(1, ui.Host.Delays.SleeperCount);
            Assert.IsNotNull(ui.Window.DelayedFrameAt, "one delayed frame asked for");

            ui.Window.Wait(TimeSpan.FromMilliseconds(1990));
            Assert.IsTrue(bar.IsIndicatorShown, "still shown before two seconds");
            int rendered = ui.Host.RenderedFrames;
            ui.Window.Wait(TimeSpan.FromMilliseconds(20));
            int frames = ui.Host.RenderedFrames - rendered;
            AssertSameAsFullRepaint(ui, "faded out");
            Assert.IsFalse(bar.IsIndicatorShown);
            Assert.AreEqual(0, bar.Visibility);
            Assert.IsTrue(frames is >= 5 and <= 8, "an 83 ms fade: " + frames);
        }
    }

    [TestMethod]
    public void MovingThePointerOverTheContainerShowsTheIndicatorAndRestingOnTheBarExpandsIt()
    {
        var (ui, scroll) = Open();
        using (ui)
        {
            ScrollBar bar = scroll.VerticalBar!;
            ui.Window.Move(100, 100);
            Finish(ui);
            Assert.IsTrue(bar.IsIndicatorShown);

            Point onBar = UITest.CenterOf(bar);
            ui.Window.Move(onBar.X, onBar.Y);
            Finish(ui);
            Assert.IsFalse(bar.IsExpanded, "not before 400 ms");
            ui.Window.Wait(TimeSpan.FromMilliseconds(400));
            SettleComparing(ui, "expand");
            Assert.IsTrue(bar.IsExpanded);
            Assert.AreEqual((1f, 1f), bar.Expansion);
            Quad thumb = ThumbQuad(ui, bar);
            Assert.AreEqual(6, thumb.Bounds.Width, "the expanded thumb is 6 px");
            Assert.AreEqual(287 + 12 - 3, thumb.Bounds.Right);

            // The pointer resting on the bar keeps it: no wait runs, nothing hides.
            ui.Window.Wait(TimeSpan.FromSeconds(5));
            Assert.IsTrue(bar.IsIndicatorShown);

            ui.Window.Move(100, 100);
            Finish(ui);
            ui.Window.Wait(TimeSpan.FromMilliseconds(500));
            SettleComparing(ui, "contract");
            Assert.IsFalse(bar.IsExpanded);
            Assert.AreEqual(2, ThumbQuad(ui, bar).Bounds.Width);
        }
    }

    [TestMethod]
    public void TheIndicatorIsMirroredAndScaled()
    {
        var (ui, scroll) = Open(scale: 1.5f);
        using (ui)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
            scroll.ScrollTo(0, 50);
            Finish(ui);
            ScrollBar bar = scroll.VerticalBar!;
            Assert.AreEqual(1, bar.Position.X);
            Quad thumb = ThumbQuad(ui, bar);
            Assert.AreEqual(MathF.Floor(((1 + 3) * 1.5f) + 0.5f), thumb.Bounds.X, "3 px in from the left, outer, edge");
            Assert.AreEqual(3, thumb.Bounds.Width, "2 px at scale 1.5");
        }
    }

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

    [TestMethod]
    public void TheBarsColoursComeFromThemeTokensInDarkAndHighContrast()
    {
        AppTheme.Mode = ThemeMode.Dark;
        var (ui, scroll) = Open();
        using (ui)
        {
            scroll.ScrollTo(0, 50);
            Finish(ui);
            AssertColor(Theme.Dark.Get(FluentColors.ControlStrongFillColorDefault), ThumbQuad(ui, scroll.VerticalBar!).Background);
            AppTheme.Mode = ThemeMode.HighContrast;
            Finish(ui);
            AssertColor(ui.Host.Theme.HighContrastColors.ButtonText, ThumbQuad(ui, scroll.VerticalBar!).Background);
        }
    }
}
