using Fuju.Tests.Fakes;
using Fuju.Theming;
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
            Finish(ui);

        var shown = new Signal<bool>(true);
        using var ui2 = Harness.Open(() => Column(ProgressRing().Visible(shown)), 400, 300, 1, 8192, settle: false);
        Step(ui2, 5);
        shown.Value = false;
        Finish(ui2);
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

    [TestMethod]
    public void TheRangeAndWhetherItIsKnownCanChange()
    {
        var total = new Signal<double>(0);
        ProgressBarNode bar = null!;
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(
            bar = ProgressBar(() => 5).Indeterminate(() => total.Value == 0).Range(() => 0, () => total.Value),
            ring = ProgressRing(() => 5).Indeterminate(() => total.Value == 0).Range(() => 0, () => total.Value)), 400, 300, 1, 8192, settle: false);
        Step(ui, 3);
        Assert.IsTrue(bar.IsIndeterminate && ring.IsIndeterminate);
        Assert.IsTrue(ui.Window.FramePending, "they move");

        total.Value = 10;
        Finish(ui);
        Assert.IsFalse(bar.IsIndeterminate || ring.IsIndeterminate);
        Assert.AreEqual(0.5f, bar.ShownFraction);
        Assert.AreEqual(0.5f, ring.Arc.Sweep);

        total.Value = 20;
        Finish(ui);
        Assert.AreEqual(0.25f, bar.ShownFraction);
        Assert.AreEqual(5d, bar.Value);
    }

    [TestMethod]
    public void ABadgeTakesANewNumberSeverityAndLargestNumber()
    {
        InfoBadgeNode badge = null!;
        using var ui = Harness.Open(() => Column(badge = InfoBadge(120)));
        Assert.AreEqual("99+", ((TextNode)badge.Children[0]).Content);
        badge.MaximumValue = 999;
        Assert.AreEqual("120", ((TextNode)badge.Children[0]).Content);
        badge.Value = -1;
        badge.Severity = InfoBadgeSeverity.Critical;
        ui.Settle();
        Assert.IsFalse(badge.IsVisible);
        Assert.AreEqual(Theme.Light.Get(InfoBadgeStyles.CriticalBackground), badge.ResolvedColors.Background);
    }
}
