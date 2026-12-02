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
    public void TheCallbackDrawsInTheContentBoxWithTheThemeInEffect()
    {
        Size seen = default;
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() => Column(canvas = Canvas(c =>
        {
            seen = c.Size;
            c.FillRect(new Rect(0, 0, 10, 5), c.Resolve(FluentColors.AccentFillColorDefault));
        }).Width(100).Height(50).Padding(4)));

        Assert.AreEqual(new Size(92, 42), seen, "the content box, inside the padding");
        Quad quad = ui.Scene.Quads[0];
        Assert.AreEqual(new Rect(4, 4, 10, 5), quad.Bounds, "drawn from the content box's corner");
        AssertColor(Light(FluentColors.AccentFillColorDefault), quad.Background);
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
    public void SwitchingTheThemeRepaintsTheCanvasWithTheNewTokensWithoutRebuilding()
    {
        CanvasNode canvas = null!;
        int built = 0;
        using var ui = Harness.Open(() =>
        {
            built++;
            return Column(canvas = Canvas(c => c.DrawLine(new Point(0, 5), new Point(80, 5), c.Resolve(FluentColors.TextFillColorPrimary), 2)).Width(100).Height(20));
        });
        AssertColor(Light(FluentColors.TextFillColorPrimary), ui.Scene.Quads[0].Background);

        AppTheme.Mode = ThemeMode.Dark;
        Settle(ui);
        AssertColor(Dark(FluentColors.TextFillColorPrimary), ui.Scene.Quads[0].Background);
        Assert.AreEqual(1, built);
        AssertSameAsFullRepaint(ui, "after the theme switch");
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
    public void FromStartMirrorsInRightToLeftLayoutAndTextIsShaped()
    {
        CanvasNode canvas = null!;
        Size measured = default;
        using var ui = Harness.Open(() => Column(canvas = Canvas(c =>
        {
            c.FillRect(new Rect(c.FromStart(0) - (c.IsRightToLeft ? 10 : 0), 0, 10, 10), Red);
            measured = c.DrawText("Hi", new Point(0, 12), c.Foreground);
        }).Width(100).Height(40)).Direction(LayoutDirection.RightToLeft));

        Assert.AreEqual(UITest.BoundsOf(canvas).X + 90, ui.Scene.Quads[0].Bounds.X, "the start edge is on the right");
        Assert.IsTrue(measured.Width > 0 && measured.Height > 0);
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length, "one sprite per glyph");
        AssertSameAsFullRepaint(ui, "right to left");
    }

    [TestMethod]
    public void StrokesAndPathsDrawAsPathsAndReplayAsTheyWere()
    {
        var points = new Signal<int>(3);
        using var ui = Harness.Open(() => Column(Canvas(c =>
        {
            Span<Point> line = stackalloc Point[8];
            for (int i = 0; i < points.Value; i++)
                line[i] = new Point(i * 20, i % 2 * 30);
            c.StrokePolyline(line[..points.Value], c.Resolve(FluentColors.AccentFillColorDefault), 2);
            c.FillCircle(new Point(50, 20), 4, Red);
            PathBuilder area = c.NewPath().MoveTo(0, 40).LineTo(40, 20).LineTo(80, 40).Close();
            c.FillPath(area, c.Resolve(FluentColors.AccentFillColorSecondary));
        }).Width(100).Height(50), Text("x")));
        Assert.AreEqual(3, ui.Scene.PathFills.Length, "the polyline, the circle and the area");
        Assert.AreEqual(1, ui.Scene.MonoSprites.Length, "the text");

        points.Value = 5;
        Settle(ui);
        AssertSameAsFullRepaint(ui, "after the series grew");
    }

    [TestMethod]
    public void ABuilderFromElsewhereIsRefused()
    {
        var foreign = new PathBuilder().MoveTo(0, 0).LineTo(10, 10);
        Exception? error = null;
        using var ui = Harness.Open(() => Column(Canvas(c =>
        {
            try
            {
                c.StrokePath(foreign, Red, 1);
            }
            catch (ArgumentException e)
            {
                error = e;
            }
        }).Width(20).Height(20)));
        Assert.IsNotNull(error);
    }

    [TestMethod]
    public void AFrameThatRunsTheCallbackAgainAllocatesNothingOnceWarm()
    {
        var value = new Signal<float>(0);
        using var ui = Harness.Open(() => Column(Canvas(c =>
        {
            Span<Point> line = stackalloc Point[4];
            for (int i = 0; i < line.Length; i++)
                line[i] = new Point(i * 20, (i + value.Value) % 3 * 10);
            c.StrokePolyline(line, c.Resolve(FluentColors.AccentFillColorDefault), 2);
            c.DrawLine(new Point(0, 45), new Point(100, 45), c.Resolve(FluentColors.ControlStrokeColorDefault));
            c.DrawText("Axis", new Point(0, 30), c.Foreground);
        }).Width(100).Height(50)));

        // Warm every call site: each of the three shapes the series takes, twice.
        for (int i = 0; i < 6; i++)
        {
            value.Value = i % 3;
            Settle(ui);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 6; i++)
        {
            value.Value = i % 3;
            Settle(ui);
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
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
