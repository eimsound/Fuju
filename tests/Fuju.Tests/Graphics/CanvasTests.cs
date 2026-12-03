using Fuju.Graphics;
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

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        Quad[] quads = ui.Scene.Quads.ToArray();
        MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray();
        string paths = ScenePaths.Describe(ui.Scene);
        Batch[] batches = ui.Scene.Batches.ToArray();
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        CollectionAssert.AreEqual(ui.Scene.Quads.ToArray(), quads, what + ": quads");
        CollectionAssert.AreEqual(ui.Scene.MonoSprites.ToArray(), sprites, what + ": sprites");
        Assert.AreEqual(paths, ScenePaths.Describe(ui.Scene), what + ": paths");
        CollectionAssert.AreEqual(ui.Scene.Batches.ToArray(), batches, what + ": batches");
    }

    private static void Settle(Harness ui)
    {
        int frames = 0;
        while (ui.Window.Frame())
            Assert.IsLessThan(20, ++frames, "the window kept requesting frames");
    }

    [TestMethod]
    public void TrackedStateTheCallbackReadsRepaintsItAndNothingElseAndReplaysEqualAFullRepaint()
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
        Settle(ui);
        Assert.AreEqual(runs + 1, canvas.PaintCount);
        Assert.AreEqual(40, ui.Scene.Quads[0].Bounds.Width);
        AssertSameAsFullRepaint(ui, "after a tracked change");

        runs = canvas.PaintCount;
        other.Value = 1;
        Settle(ui);
        Assert.IsGreaterThanOrEqualTo(1, ui.Host.PaintContext!.ReplayedNodes, "the canvas replays");
        Assert.AreEqual(runs, canvas.PaintCount, "state the callback did not read does not run it");
        AssertSameAsFullRepaint(ui, "after an unrelated change");
    }

    [TestMethod]
    public void InvalidateRunsTheCallbackForDataThatIsNotTracked()
    {
        float width = 10;
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() => Column(canvas = Canvas(c => c.FillRect(new Rect(0, 0, width, 10), Red)).Width(100).Height(20)));
        width = 30;
        Assert.IsFalse(ui.Window.Frame(), "nothing told the canvas");
        canvas.Invalidate();
        Settle(ui);
        Assert.AreEqual(30, ui.Scene.Quads[0].Bounds.Width);
        AssertSameAsFullRepaint(ui, "after Invalidate");
    }

    [TestMethod]
    public void ASubtreeThemeAndTheForegroundReachTheCanvas()
    {
        var dark = new Signal<bool>(false);
        CanvasNode canvas = null!;
        Color foreground = default;
        using var ui = Harness.Open(() => Column(
            Stack(canvas = Canvas(c =>
            {
                foreground = c.Foreground;
                c.FillRect(new Rect(0, 0, 10, 10), c.Resolve(FluentColors.LayerFillColorDefault));
            }).Width(20).Height(20)).Theme(() => dark.Value ? ThemeVariant.Dark : ThemeVariant.Light)));
        AssertColor(Light(FluentColors.TextFillColorPrimary), foreground);

        dark.Value = true;
        Settle(ui);
        AssertColor(Dark(FluentColors.LayerFillColorDefault), ui.Scene.Quads[0].Background);
        AssertColor(Dark(FluentColors.TextFillColorPrimary), foreground);
        AssertSameAsFullRepaint(ui, "after the subtree's theme changed");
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
        Settle(ui);
        Assert.AreEqual(0, first.TrackedReads, "nothing is left subscribed");
        int runs = first.PaintCount;
        value.Value = 1;
        Assert.IsFalse(ui.Window.Frame(), "a change of what it read asks for nothing");
        Assert.AreEqual(runs, first.PaintCount);
    }
}
