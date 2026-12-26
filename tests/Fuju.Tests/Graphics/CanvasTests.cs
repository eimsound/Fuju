using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class CanvasTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void OnlyStateReadByTheCallbackRepaintsTheCanvas()
    {
        var value = new Signal<float>(10);
        var other = new Signal<int>(0);
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() => Column(
            canvas = Canvas(c => c.FillRect(new Rect(0, 0, value.Value, 10), Red)).Width(100).Height(20),
            Text(() => $"{other.Value}")));
        int runs = canvas.PaintCount;

        Assert.IsFalse(ui.Window.Frame(), "idle");
        Assert.AreEqual(runs, canvas.PaintCount, "an idle window does not run the callback");

        value.Value = 40;
        ui.Settle();
        Assert.AreEqual(runs + 1, canvas.PaintCount);
        Assert.AreEqual(40, ui.Scene.Quads[0].Bounds.Width);

        runs = canvas.PaintCount;
        other.Value = 1;
        ui.Settle();
        Assert.IsGreaterThanOrEqualTo(1, ui.Host.PaintContext!.ReplayedNodes, "the canvas replays");
        Assert.AreEqual(runs, canvas.PaintCount, "state the callback did not read does not run it");
    }

    [TestMethod]
    public void ASubtreeThemeAndTheForegroundReachTheCanvas()
    {
        var dark = new Signal<bool>(false);
        Color foreground = default;
        using var ui = Harness.Open(() => Column(
            Stack(Canvas(c =>
            {
                foreground = c.Foreground;
                c.FillRect(new Rect(0, 0, 10, 10), c.Resolve(FluentColors.LayerFillColorDefault));
            }).Width(20).Height(20)).Theme(() => dark.Value ? ThemeVariant.Dark : ThemeVariant.Light)));
        AssertColor(Light(FluentColors.TextFillColorPrimary), foreground);

        dark.Value = true;
        ui.Settle();
        AssertColor(Dark(FluentColors.LayerFillColorDefault), ui.Scene.Quads[0].Background);
        AssertColor(Dark(FluentColors.TextFillColorPrimary), foreground);
    }

    [TestMethod]
    public void TheTrackingEndsWhenTheCanvasLeavesTheWindow()
    {
        var shown = new Signal<bool>(true);
        var value = new Signal<int>(0);
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => canvas = Canvas(c => _ = value.Value).Width(10).Height(10))));
        CanvasNode first = canvas;
        Assert.AreEqual(1, first.TrackedReads, "the callback's read is tracked");
        shown.Value = false;
        ui.Settle();
        Assert.AreEqual(0, first.TrackedReads, "nothing is left subscribed");
        int runs = first.PaintCount;
        value.Value = 1;
        Assert.IsFalse(ui.Window.Frame(), "a change of what it read asks for nothing");
        Assert.AreEqual(runs, first.PaintCount);
    }
}
