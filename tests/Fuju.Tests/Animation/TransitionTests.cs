using Fuju.Animation;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Tests.Styling;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Animation;

/// <summary>Implicit transitions, the window's clock, and enter and exit animations, on the fake platform (16 ms frames).</summary>
[TestClass]
public sealed class TransitionTests
{
    private static readonly Color Black = Color.Rgb(0, 0, 0);
    private static readonly Color White = Color.Rgb(255, 255, 255);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static StackLayout FadingBox() => Stack().Width(50).Height(50).Background(Black)
        .Hover(s => s.Background(White))
        .Transition(StyleProperties.Background, Motion.Milliseconds(64));

    [TestMethod]
    public void AHoverStyleFadesInWithExactValuesFrameByFrame()
    {
        StackLayout box = FadingBox();
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);

        ui.Window.Move(center.X, center.Y);
        Assert.IsTrue(ui.Window.Frame()); // Starts the transition, still black.
        AssertColor(Black, QuadAt(ui, box).Background, "first frame");
        float[] expected = [0.25f, 0.5f, 0.75f];
        foreach (float step in expected)
        {
            Assert.IsTrue(ui.Window.Frame());
            AssertColor(new Color(step, step, step, 1), QuadAt(ui, box).Background, "after " + step);
        }

        Assert.IsTrue(ui.Window.Frame());
        Assert.AreEqual(White, QuadAt(ui, box).Background);
        Assert.IsFalse(ui.Window.FramePending, "no frame is asked for once it has ended");
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void AShadowTransitionsBetweenElevations()
    {
        StackLayout card = Stack().Width(60).Height(60).Background(White)
            .Elevation(FluentElevation.Layer)
            .Hover(s => s.Elevation(FluentElevation.Dialog))
            .Transition(StyleProperties.Shadow, Motion.Milliseconds(64));
        using var ui = Harness.Open(() => Stack(card).Padding(30), 200, 200);
        float startSigma = ui.Scene.Shadows.ToArray().Select(sh => sh.Sigma).DefaultIfEmpty(0).Max();
        ui.Window.Move(UITest.CenterOf(card));
        ui.Window.Frame(); // Starts the transition, from the layer's shadow.
        ui.Window.Frame();
        float quarter = ui.Scene.Shadows.ToArray().Select(sh => sh.Sigma).DefaultIfEmpty(0).Max();
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        float end = ui.Scene.Shadows.ToArray().Select(sh => sh.Sigma).DefaultIfEmpty(0).Max();
        Assert.IsGreaterThan(startSigma, quarter, "the blur grows from the layer's");
        Assert.IsLessThan(end, quarter, "towards the dialog's");
        Assert.IsFalse(ui.Host.Clock.IsRunning, "and ends");

        // A replayed frame of it equals a full repaint.
        var shadows = ui.Scene.Shadows.ToArray();
        ui.Host.InvalidatePaint();
        ui.Window.FrameAtSameTime();
        CollectionAssert.AreEqual(ui.Scene.Shadows.ToArray(), shadows);
    }

    [TestMethod]
    public void LeavingMidFadeReversesFromWhereItIs()
    {
        StackLayout box = FadingBox();
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        ui.Window.Frame();
        ui.Window.Frame();
        ui.Window.Frame(); // 0.5.

        ui.Window.Move(390, 290);

        // The fade advances to 0.75 at the start of the next frame; the reverse starts there, from 0.75.
        ui.Window.Frame();
        AssertColor(new Color(0.75f, 0.75f, 0.75f, 1), QuadAt(ui, box).Background, "no jump");
        ui.Window.Frame();
        AssertColor(new Color(0.5625f, 0.5625f, 0.5625f, 1), QuadAt(ui, box).Background, "a quarter of the way back over 64 ms");
        ui.Settle();
        Assert.AreEqual(Black, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void PropertiesWithoutATransitionChangeAtOnce()
    {
        StackLayout box = Stack().Width(50).Height(50).Background(Black).Border(1, Black)
            .Hover(s => s.Background(White).BorderColor(White))
            .Transition(StyleProperties.Background, Motion.Milliseconds(64));
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        ui.Window.Frame();
        ui.Window.Frame();
        Assert.AreEqual(White, QuadAt(ui, box).BorderColor);
        Assert.AreNotEqual(White, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void ReducedMotionMakesTransitionsJump()
    {
        StackLayout box = FadingBox();
        using var ui = Harness.Open(() => Stack(box));
        ui.Platform.Appearance = new Platform.SystemAppearance(IsDark: false, ReducesMotion: true);
        Assert.IsTrue(ui.Host.Clock.ReducesMotion);
        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(White, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void AThemeSwitchFollowsAppThemeTransitionInsteadOfNodeTransition()
    {
        StackLayout box = Stack().Width(50).Height(50).Background(FluentColors.ControlSolidFillColorDefault)
            .Transition(StyleProperties.Background, Motion.Milliseconds(64));
        using var ui = Harness.Open(() => Stack(box));

        // By default, theme switches use AppTheme.Transition (250 ms), not the node's 64 ms state transition.
        AppTheme.Mode = ThemeMode.Dark;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(64)));
        Assert.AreNotEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);
        ui.Settle();
        Assert.AreEqual(Dark(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);

        // When AppTheme.Transition is disabled, the node's own .Transition(...) still does not animate theme changes.
        AppTheme.Transition = default;
        AppTheme.Mode = ThemeMode.Light;
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(Light(FluentColors.ControlSolidFillColorDefault), QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void TransitionFramesAllocateNothing()
    {
        StackLayout box = Stack().Width(50).Height(50).Background(Black)
            .Hover(s => s.Background(White))
            .Transition(StyleProperties.Background, Motion.Milliseconds(1_000_000));
        using var ui = Harness.Open(() => Stack(box));
        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        for (int i = 0; i < 4; i++)
            ui.Window.Frame();

        long bytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                ui.Window.Frame();
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes);
        Assert.IsTrue(ui.Window.FramePending, "still running");
    }

    [TestMethod]
    public void OpacityAndInheritedForegroundFramesAllocateNothing()
    {
        // An opacity fade composites through a layer every frame; a foreground fade repaints the text inside.
        StackLayout faded = Stack(Text("Faded"), Stack().Width(10).Height(10).Background(Black)).Opacity(1)
            .Hover(s => s.Opacity(0.2f))
            .Transition(StyleProperties.Opacity, Motion.Milliseconds(1_000_000));
        ColumnLayout recoloured = Column(Text("One"), Text("Two")).Foreground(Black)
            .Hover(s => s.Foreground(White))
            .Transition(StyleProperties.Foreground, Motion.Milliseconds(1_000_000));
        using var ui = Harness.Open(() => Column(faded, recoloured));

        foreach (Node node in new Node[] { faded, recoloured })
        {
            Point center = UITest.CenterOf(node);
            ui.Window.Move(center.X, center.Y);
            for (int i = 0; i < 4; i++)
                ui.Window.Frame();

            long bytes = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++)
                    ui.Window.Frame();
                bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Assert.AreEqual(0, bytes, node == faded ? "opacity" : "foreground");
            Assert.IsTrue(ui.Window.FramePending, "still running");
            Assert.IsGreaterThan(0, ui.Host.PaintContext!.PaintedNodes);
        }

        Assert.AreEqual(1, ui.Scene.LayerComposites.Length, "the faded node is still mid-fade, in its layer");
    }

    [TestMethod]
    public void AnAnimatedPaintPropertyRepaintsAndALayoutPropertyLaysOutEachFrame()
    {
        Animated<float> opacity = null!, width = null!;
        StackLayout faded = null!;
        using var ui = Harness.Open(() =>
        {
            opacity = Animated.Create(1f);
            width = Animated.Create(10f);
            faded = Stack().Width(10).Height(10).Background(Black).Opacity(() => opacity.Value);
            return new Probe(faded, Stack().Width(() => width.Value).Height(10));
        });
        Assert.AreSame(ui.Host.Clock, opacity.Clock, "an animated value takes the clock of the window it is built in");

        long layouts = Probe.Layouts;
        opacity.AnimateTo(0, Motion.Milliseconds(64));
        ui.Settle();
        Assert.AreEqual(layouts, Probe.Layouts, "opacity only repaints");
        Assert.AreEqual(0, ui.Scene.Quads.Length, "fully transparent: nothing drawn");

        width.AnimateTo(50, Motion.Milliseconds(64));
        int frames = ui.Settle();
        Assert.AreEqual(frames - 1, Probe.Layouts - layouts, "a width lays out at every frame where it moved");
    }

    [TestMethod]
    public void AnExitingBranchStaysUntilItsExitEndsAndInputPassesIt()
    {
        var shown = new Signal<bool>(true);
        StackLayout leaving = null!;
        int clicks = 0;
        using var ui = Harness.Open(() => Stack(
            Stack().Width(100).Height(100).Clickable(() => clicks++),
            Show(() => shown.Value, () => leaving = Stack().Width(100).Height(100).Background(Black)
                .Exit(s => s.Opacity(0), FluentMotion.ControlFaster).Clickable(() => { }))));

        shown.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(leaving.IsMounted, "still there");
        Assert.IsTrue(leaving.IsExiting);
        Assert.AreEqual(1, ui.Scene.Quads.Length, "still painted");

        ui.Window.Click(50, 50);
        Assert.AreEqual(1, clicks, "the exiting node no longer takes input");

        ui.Settle();
        Assert.IsFalse(leaving.IsMounted, "removed once its exit has played");
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void AnEnteringItemStartsFromItsEnterValues()
    {
        var items = new StateList<int>([1]);
        using var ui = Harness.Open(() => Column(For(() => items, i => i, i => Stack().Width(10).Height(10).Background(Black)
            .Enter(s => s.Opacity(0), FluentMotion.ControlFaster))));
        Assert.AreEqual(1, ui.Scene.Quads.Length, "items there when the window opens do not enter");

        items.Add(2);
        ui.Window.Frame();
        Assert.AreEqual(1, ui.Scene.Quads.Length, "the new item starts fully transparent");
        ui.Window.Frame();
        Assert.AreEqual(2, ui.Scene.Quads.Length);
        // A single quad cannot overlap itself: it fades through its own alpha instead of a layer.
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "a fading item of one primitive needs no layer");
        Assert.IsLessThan(1f, ui.Scene.Quads[1].Background.A);
        Assert.IsGreaterThan(0f, ui.Scene.Quads[1].Background.A);
        ui.Settle();
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "at full opacity it draws directly");
        Assert.AreEqual(1f, ui.Scene.Quads[1].Background.A);
    }

    [TestMethod]
    public void AnExitingForItemKeepsItsPlaceUntilRemoved()
    {
        var items = new StateList<int>([1, 2, 3]);
        using var ui = Harness.Open(() => Column(For(() => items, i => i, i => Text(i.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));
        List<TextNode> texts = ui.All<TextNode>();
        float third = texts[2].Position.Y;

        items.RemoveAt(1);
        ui.Window.Frame();
        Assert.IsTrue(texts[1].IsExiting);
        Assert.AreEqual(third, texts[2].Position.Y, "the item after it has not moved up yet");

        ui.Settle();
        Assert.IsFalse(texts[1].IsMounted);
        Assert.AreEqual(texts[1 - 1].Size.Height, texts[2].Position.Y, "then it closes the gap");
    }

    [TestMethod]
    public void SpringAndMotionTokenTransitionsFollowThemeAndUnregisterOnUnmount()
    {
        var expanded = new Signal<bool>(false);
        var motionToken = MotionToken.Define(Motion.Milliseconds(64));

        // 1) Spring style transition reverses mid-flight preserving momentum.
        StackLayout springBox = Stack().Width(40).Height(40).Background(Black)
            .Hover(s => s.Background(White))
            .Transition(StyleProperties.Background, new Spring(400, 1));
        using (var ui = Harness.Open(() => Stack(springBox)))
        {
            Point center = UITest.CenterOf(springBox);
            ui.Window.Move(center.X, center.Y);
            ui.Window.Frame();
            ui.Window.Frame();
            ui.Window.Frame();
            float beforeReverse = QuadAt(ui, springBox).Background.R;
            Assert.IsGreaterThan(0f, beforeReverse);
            Assert.IsLessThan(1f, beforeReverse);

            // Reverse out of hover: velocity continues upward slightly on first step before returning to black.
            ui.Window.Move(350, 250);
            ui.Window.Frame();
            ui.Window.Frame();
            float rightAfterReverse = QuadAt(ui, springBox).Background.R;
            Assert.IsGreaterThan(beforeReverse, rightAfterReverse, "spring reversal carries forward velocity briefly");
            ui.Settle();
            Assert.AreEqual(Black, QuadAt(ui, springBox).Background);
        }

        // 2) MotionToken transition respects .Theme() override and unregisters when unmounted mid-transition.
        var showBranch = new Signal<bool>(true);
        StackLayout tokenBox = null!;
        using var ui2 = Harness.Open(() => Stack(
            Show(() => showBranch.Value, () => Stack(
                tokenBox = Stack().Width(40).Height(40)
                    .Background(() => expanded.Value ? White : Black)
                    .Transition(StyleProperties.Background, motionToken)))
            .Theme(t => t.With(b => b.Set(motionToken, Motion.Milliseconds(128))))));

        expanded.Value = true;
        ui2.Window.Frame(); // Start transition (at t=0).
        ui2.Window.Frame(TimeSpan.FromMilliseconds(64)); // Halfway of overridden 128ms motion.
        Assert.IsTrue(ui2.Host.Clock.IsRunning);
        float halfwayR = QuadAt(ui2, tokenBox).Background.R;
        Assert.IsLessThan(0.75f, halfwayR, "128ms override makes 64ms less than 75% done");
        Assert.IsGreaterThan(0.25f, halfwayR);

        // Unmounting mid-transition must stop and remove the animator from WindowHost.Clock.
        showBranch.Value = false;
        ui2.Window.Frame();
        Assert.IsFalse(ui2.Host.Clock.IsRunning, "unmount removes active style transition from WindowHost.Clock");
        Assert.IsFalse(ui2.Window.FramePending);
    }
}
