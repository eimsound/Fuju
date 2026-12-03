using Fuju.Animation;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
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

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms.
        Assert.AreEqual(16f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f, "held during 48 ms delay");
        Assert.IsGreaterThan(0.5f, box.StyleDataOrNull!.Current.Scale, "scale uses ControlNormal with no delay");
        Assert.IsLessThan(1f, box.StyleDataOrNull!.Current.Scale);

        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms.
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 48 ms: delay ends.
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 64 ms: 16 ms into 32 ms fade.
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.Opacity, 1e-4f);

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
    public void ExitTimingTimesAndDelaysExitPropertiesUntilTheLongestEnds()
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

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms
        Assert.AreEqual(16f, leaving.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f, "held during 96 ms exit delay");
        Assert.IsLessThan(1f, leaving.StyleDataOrNull!.Current.Scale, "scale uses default ControlFaster");
        Assert.IsGreaterThan(0.5f, leaving.StyleDataOrNull!.Current.Scale);

        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms
        Assert.AreEqual(32f, leaving.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);

        for (int i = 0; i < 4; i++)
            Assert.IsTrue(ui.Window.Frame()); // t = 96 ms
        Assert.AreEqual(0.5f, leaving.StyleDataOrNull!.Current.Scale, 1e-4f);
        Assert.AreEqual(1f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(leaving.IsExiting, "stays exiting while delayed opacity waits");
        Assert.IsTrue(leaving.IsMounted);

        Assert.IsTrue(ui.Window.Frame()); // t = 112 ms: halfway through 32 ms fade.
        Assert.AreEqual(0.5f, leaving.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(leaving.IsExiting);

        Assert.IsTrue(ui.Window.Frame()); // t = 128 ms: opacity reaches 0 and node is removed.
        Assert.IsFalse(leaving.IsMounted);
        Assert.IsFalse(leaving.IsExiting);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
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
}
