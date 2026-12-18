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

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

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
        Assert.AreEqual(0.5f, box.StyleDataOrNull!.Current.ScaleX, 1e-4f);

        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms.
        Assert.AreEqual(16f, box.StyleDataOrNull!.Current.Translation.Y, 1e-4f);
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, 1e-4f, "held during 48 ms delay");
        Assert.IsGreaterThan(0.5f, box.StyleDataOrNull!.Current.ScaleX, "scale uses ControlNormal with no delay");
        Assert.IsLessThan(1f, box.StyleDataOrNull!.Current.ScaleX);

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
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.ScaleX);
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

    [TestMethod]
    public void ADelayedSpringHoldsItsStartingValueUntilItStarts()
    {
        var spring = new Spring(400, 1);
        var track = new Track();
        track.StartSpring(System.Numerics.Vector4.Zero, System.Numerics.Vector4.One, spring);
        track.StartAt(TimeSpan.FromMilliseconds(48));
        Assert.IsTrue(track.Advance(TimeSpan.FromMilliseconds(16), reduceMotion: false));
        Assert.AreEqual(System.Numerics.Vector4.Zero, track.Value, "before its start a spring does not move backwards in time");

        var shown = new Signal<bool>(false);
        StackLayout box = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
            box = Stack().Width(40).Height(40).Background(Black)
                .Enter(s => s.Opacity(0).Translate(0, 32))
                .EnterTiming(StyleProperties.Opacity, spring, TimeSpan.FromMilliseconds(48)))));
        shown.Value = true;
        ui.Window.Frame(); // t = 0.
        ui.Window.Frame(); // t = 16 ms.
        Assert.AreEqual(0f, box.StyleDataOrNull!.Current.Opacity, "held during the delay");
        ui.Window.Frame();
        ui.Window.Frame(); // t = 48 ms: the spring starts.
        ui.Window.Frame(); // t = 64 ms.
        Assert.IsGreaterThan(0f, box.StyleDataOrNull!.Current.Opacity);
        Assert.IsLessThan(1f, box.StyleDataOrNull!.Current.Opacity);
        ui.Settle();
        Assert.AreEqual(1f, box.StyleDataOrNull!.Current.Opacity);
    }
}
