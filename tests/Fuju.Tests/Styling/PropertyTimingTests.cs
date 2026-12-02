using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>
/// Per-property entrance and exit timings (<c>.EnterTiming(...)</c>, <c>.ExitTiming(...)</c>) and pay-for-play
/// storage when they are not used.
/// </summary>
[TestClass]
public sealed class PropertyTimingTests
{
    private static readonly Color Black = Color.Rgb(0, 0, 0);
    private static readonly Color White = Color.Rgb(255, 255, 255);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static (Quad[] Quads, LayerComposite[] Composites, Batch[] Batches, LayerInfo[] Layers) Snapshot(Scene scene) =>
        (scene.Quads.ToArray(), scene.LayerComposites.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        var retained = Snapshot(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        var full = Snapshot(ui.Scene);
        CollectionAssert.AreEqual(full.Quads, retained.Quads, what + ": quads");
        CollectionAssert.AreEqual(full.Composites, retained.Composites, what + ": composites");
        CollectionAssert.AreEqual(full.Batches, retained.Batches, what + ": batches");
        CollectionAssert.AreEqual(full.Layers, retained.Layers, what + ": layers");
    }

    [TestMethod]
    public void DefaultStylesAndNodesWithoutTimingModifiersHaveNoTimingTableAndAllocateNothing()
    {
        var shown = new Signal<bool>(true);
        StackLayout plain = Stack().Width(40).Height(40);
        StackLayout button = null!;
        StackLayout transitionBox = null!;
        StackLayout enterExit = null!;
        using var ui = Harness.Open(() => Column(
            plain,
            button = Button("Click", () => { }),
            transitionBox = Stack().Width(40).Height(40).Background(Black)
                .Hover(s => s.Background(White))
                .Transition(StyleProperties.Background, Motion.Milliseconds(64)),
            Show(() => shown.Value, () => enterExit = Stack().Width(40).Height(40).Background(Black)
                .Enter(s => s.Opacity(0), FluentMotion.ControlFaster)
                .Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));

        Assert.IsNull(plain.StyleDataOrNull);
        Assert.IsNull(button.StyleDataOrNull!.EnterTimings);
        Assert.IsNull(button.StyleDataOrNull!.ExitTimings);
        Assert.IsNull(transitionBox.StyleDataOrNull!.EnterTimings);
        Assert.IsNull(transitionBox.StyleDataOrNull!.ExitTimings);
        Assert.IsNull(enterExit.StyleDataOrNull!.EnterTimings);
        Assert.IsNull(enterExit.StyleDataOrNull!.ExitTimings);

        // Exercise normal Enter/Exit without timing tables.
        shown.Value = false;
        ui.Settle();
        Assert.IsFalse(enterExit.IsMounted);
        shown.Value = true;
        ui.Settle();
        Assert.IsNull(enterExit.StyleDataOrNull!.EnterTimings);
        Assert.IsNull(enterExit.StyleDataOrNull!.ExitTimings);

        // Warm the button's transitions, then verify steady hover transitions allocate nothing.
        Point center = UITest.CenterOf(button);
        Point outside = new(390, 290);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        ui.Window.Move(outside.X, outside.Y);
        ui.Settle();

        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10; i++)
            {
                ui.Window.Move(center.X, center.Y);
                ui.Settle();
                ui.Window.Move(outside.X, outside.Y);
                ui.Settle();
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void EnterTimingTimesAndDelaysSelectedPropertiesWhileOthersFallBackToEnterSpec()
    {
        var shown = new Signal<bool>(false);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            box = Stack().Width(40).Height(40).Background(Black)
                .Enter(s => s.Opacity(0).Translate(0, 32).Scale(0.5f), FluentMotion.ControlNormal)
                .EnterTiming(StyleProperties.Opacity, Motion.Milliseconds(32), TimeSpan.FromMilliseconds(48))
                .EnterTiming(StyleProperties.Translation, Motion.Milliseconds(32)))));

        shown.Value = true;
        Assert.IsTrue(ui.Window.Frame()); // t = 0: start values shown.
        Assert.IsNotNull(box.StyleDataOrNull!.EnterTimings);
        Assert.IsNull(box.StyleDataOrNull!.ExitTimings);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.AreEqual(32f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Scale, 1e-4f);
        AssertSameAsFullRepaint(ui, "enter frame 1");

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms.
        Assert.AreEqual(16f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f, "held during 48 ms delay");
        Assert.IsGreaterThan(0.5f, box.StyleDataOrNull!.Current.Scale, "scale uses ControlNormal with no delay");
        Assert.IsLessThan(1f, box.StyleDataOrNull!.Current.Scale);
        AssertSameAsFullRepaint(ui, "enter frame 2");

        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms.
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 48 ms: delay ends.
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 64 ms: 16 ms into 32 ms fade.
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);
        AssertSameAsFullRepaint(ui, "enter frame 5");

        Assert.IsTrue(ui.Window.Frame()); // t = 80 ms: opacity done, scale still running.
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(box.StyleDataOrNull!.IsAnimating);

        ui.Settle();
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Opacity);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Translation.Y);
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Scale);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void LaterEnterTimingCallsWinForOverlappingProperties()
    {
        var shown = new Signal<bool>(false);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            box = Stack().Width(40).Height(40).Background(Black)
                .Enter(s => s.Translate(0, 40).Scale(0.5f), FluentMotion.ControlNormal)
                .EnterTiming(StyleProperties.Transform, Motion.Milliseconds(64), TimeSpan.FromMilliseconds(32))
                .EnterTiming(StyleProperties.Translation, Motion.Milliseconds(32)))));

        shown.Value = true;
        Assert.IsTrue(ui.Window.Frame()); // t = 0
        Assert.AreEqual(40f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Scale, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms
        Assert.AreEqual(20f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f, "later Translation timing overrides Transform");
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Scale, 1e-4f, "Scale keeps Transform's 32 ms delay");

        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Scale, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 48 ms
        Assert.IsTrue(ui.Window.Frame()); // t = 64 ms: 32 ms into Scale's 64 ms tween.
        Assert.AreEqual(0.75f, box.StyleDataOrNull!.Current.Scale, 1e-4f);

        ui.Settle();
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Scale);
        Assert.IsFalse(box.StyleDataOrNull!.IsAnimating);
    }

    [TestMethod]
    public void ExitTimingTimesAndDelaysExitPropertiesUntilTheLongestEndsAndMatchesFullRepaint()
    {
        var shown = new Signal<bool>(true);
        StackLayout leaving = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            leaving = Stack().Width(40).Height(40).Background(Black)
                .Exit(s => s.Opacity(0).Translate(0, 32).Scale(0.5f), FluentMotion.ControlFaster)
                .ExitTiming(StyleProperties.Translation, Motion.Milliseconds(32))
                .ExitTiming(StyleProperties.Opacity, Motion.Milliseconds(32), TimeSpan.FromMilliseconds(96)))));

        Assert.IsNotNull(leaving.StyleDataOrNull!.ExitTimings);
        Assert.IsNull(leaving.StyleDataOrNull!.EnterTimings);

        shown.Value = false;
        Assert.IsTrue(ui.Window.Frame()); // t = 0
        Assert.IsTrue(leaving.IsExiting);
        Assert.IsTrue(leaving.IsMounted);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.AreEqual(0f, leaving.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        AssertSameAsFullRepaint(ui, "exit frame 1");

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms
        Assert.AreEqual(16f, leaving.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f, "held during 96 ms exit delay");
        Assert.IsLessThan(1f, leaving.StyleDataOrNull!.Current.Scale, "scale uses default ControlFaster");
        Assert.IsGreaterThan(0.5f, leaving.StyleDataOrNull!.Current.Scale);
        AssertSameAsFullRepaint(ui, "exit frame 2");

        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms
        Assert.AreEqual(32f, leaving.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);

        for (int i = 0; i < 4; i++)
            Assert.IsTrue(ui.Window.Frame()); // t = 96 ms
        Assert.AreEqual(0.5f, leaving.StyleDataOrNull!.Current.Scale, 1e-4f);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(leaving.IsExiting, "stays exiting while delayed opacity waits");
        Assert.IsTrue(leaving.IsMounted);
        AssertSameAsFullRepaint(ui, "exit at 96 ms");

        Assert.IsTrue(ui.Window.Frame()); // t = 112 ms: halfway through 32 ms fade.
        Assert.AreEqual(0.5f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(leaving.IsExiting);
        AssertSameAsFullRepaint(ui, "exit at 112 ms");

        Assert.IsTrue(ui.Window.Frame()); // t = 128 ms: opacity reaches 0 and node is removed.
        Assert.IsFalse(leaving.IsMounted);
        Assert.IsFalse(leaving.IsExiting);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        AssertSameAsFullRepaint(ui, "after exit removed");
    }

    [TestMethod]
    public void EnterTimingBeforeEnterWorksAndMirroredCornerRadiiMatchFullRepaint()
    {
        var shown = new Signal<bool>(false);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            box = Stack().Width(40).Height(40).Background(Black)
                .CornerRadius(RelativeCornerRadii.Start(4))
                .EnterTiming(StyleProperties.CornerRadii, Motion.Milliseconds(32), TimeSpan.FromMilliseconds(32))
                .Enter(s => s.CornerRadius(RelativeCornerRadii.Start(12)))))
            .Direction(LayoutDirection.RightToLeft));

        shown.Value = true;
        Assert.IsTrue(ui.Window.Frame()); // t = 0
        Assert.AreEqual(new CornerRadii(0, 12, 12, 0), QuadAt(ui, box).CornerRadii);
        AssertSameAsFullRepaint(ui, "rtl enter frame 1");

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms
        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms
        Assert.AreEqual(new CornerRadii(0, 12, 12, 0), QuadAt(ui, box).CornerRadii);

        Assert.IsTrue(ui.Window.Frame()); // t = 48 ms: halfway from 12 to 4.
        Assert.AreEqual(new CornerRadii(0, 8, 8, 0), QuadAt(ui, box).CornerRadii);
        AssertSameAsFullRepaint(ui, "rtl enter frame 4");

        ui.Settle();
        Assert.AreEqual(new CornerRadii(0, 4, 4, 0), QuadAt(ui, box).CornerRadii);
    }

    [TestMethod]
    public void EnterTimingAndExitTimingJumpUnderReducedMotion()
    {
        var shown = new Signal<bool>(false);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            box = Stack().Width(40).Height(40).Background(Black)
                .Enter(s => s.Opacity(0).Translate(0, 20))
                .EnterTiming(StyleProperties.Opacity, Motion.Milliseconds(200), TimeSpan.FromMilliseconds(100))
                .Exit(s => s.Opacity(0))
                .ExitTiming(StyleProperties.Opacity, Motion.Milliseconds(200), TimeSpan.FromMilliseconds(100)))));
        ui.Platform.Appearance = new SystemAppearance(IsDark: false, ReducesMotion: true);
        Assert.IsTrue(ui.Host.Clock.ReducesMotion);

        shown.Value = true;
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Opacity);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Translation.Y);

        shown.Value = false;
        Assert.AreEqual(1, ui.Settle());
        Assert.IsFalse(box.IsMounted);
        Assert.IsFalse(box.IsExiting);
    }

    [TestMethod]
    public void EnterTimingDoesNotAffectSubsequentStateTransitions()
    {
        var shown = new Signal<bool>(false);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            box = Stack().Width(50).Height(50).Background(Black).Opacity(1)
                .Hover(s => s.Opacity(0.5f))
                .Transition(StyleProperties.Opacity, Motion.Milliseconds(32))
                .Enter(s => s.Opacity(0))
                .EnterTiming(StyleProperties.Opacity, Motion.Milliseconds(64), TimeSpan.FromMilliseconds(64)))));

        shown.Value = true;
        ui.Settle();
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Opacity);

        Point center = UITest.CenterOf(box);
        ui.Window.Move(center.X, center.Y);
        Assert.IsTrue(ui.Window.Frame()); // t = 0: starts hover transition.
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms: uses Transition (32 ms, no delay).
        Assert.AreEqual(0.75f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void EnterTimingAndExitTimingFramesAllocateNothing()
    {
        var shown = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            Stack().Width(50).Height(50).Background(Black)
                .Enter(s => s.Opacity(0).Translate(0, 30))
                .EnterTiming(StyleProperties.Opacity, Motion.Milliseconds(1_000_000), TimeSpan.FromMilliseconds(64))
                .Exit(s => s.Opacity(0).Translate(0, 30))
                .ExitTiming(StyleProperties.Opacity, Motion.Milliseconds(1_000_000), TimeSpan.FromMilliseconds(64)))));

        // Enter: cross the 64 ms delay into active interpolation to warm both branches, then measure.
        shown.Value = true;
        for (int i = 0; i < 6; i++)
            Assert.IsTrue(ui.Window.Frame());

        long enterBytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                ui.Window.Frame();
            enterBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, enterBytes, "enter timing frames");
        Assert.IsTrue(ui.Window.FramePending);

        // Exit: cross the 64 ms delay into active interpolation to warm both branches, then measure.
        shown.Value = false;
        for (int i = 0; i < 6; i++)
            Assert.IsTrue(ui.Window.Frame());

        long exitBytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                ui.Window.Frame();
            exitBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, exitBytes, "exit timing frames");
        Assert.IsTrue(ui.Window.FramePending);
    }
}
