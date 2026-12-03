using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ProgressTests
{
    private sealed class Model : Observable
    {
        public double Value { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestMethod]
    public void APausedIndeterminateBarComesToRestAndAHiddenRingStopsAndResumes()
    {
        using (var ui = Harness.Open(() => Column(ProgressBar(showPaused: () => true).Width(200)), 400, 300, 1, 8192, settle: false))
        {
            Finish(ui);
            Assert.IsFalse(ui.Window.FramePending, "the paused bar slides in, then rests");
        }

        var shown = new Signal<bool>(true);
        ProgressRingNode ring = null!;
        using var ui2 = Harness.Open(() => Column(ring = ProgressRing().Visible(shown)), 400, 300, 1, 8192, settle: false);
        Step(ui2, 5);
        shown.Value = false;
        Finish(ui2);
        Assert.IsFalse(ui2.Window.FramePending, "hidden: no frames");
        shown.Value = true;
        Step(ui2, 3);
        Assert.IsTrue(ui2.Window.FramePending, "shown again: the loop runs");
    }

    [TestMethod]
    public void ADeterminateRingSweepsUpLinearlyAndJumpsDown()
    {
        var model = new Model { Value = 0 };
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(ring = ProgressRing(() => model.Value)));
        model.Value = 50;
        Step(ui, 10);
        Assert.IsTrue(ui.Host.Clock.IsRunning);
        Assert.IsTrue(ring.Arc.Sweep is > 0f and < 0.5f, "sweeps smoothly upward: " + ring.Arc.Sweep);
        Finish(ui);
        Assert.AreEqual(0.5f, ring.Arc.Sweep);

        model.Value = 10;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsFalse(ui.Host.Clock.IsRunning, "jumping down updates immediately without starting a sweep");
        Assert.AreEqual(0.1f, ring.Arc.Sweep, 1e-5f);
    }
}
