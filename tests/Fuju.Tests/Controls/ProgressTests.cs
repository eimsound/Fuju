using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class ProgressTests
{
    private sealed class Model : Observable
    {
        public double Value { get => Get(ref field); set => Set(ref field, value); }

        public ProgressStatus Status { get => Get(ref field); set => Set(ref field, value); }
    }

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static List<Quad> Bars(Harness ui) => ui.Scene.Quads.ToArray().Where(q => q.Bounds.Height > 1).ToList();

    /// <summary>The bars drawn: an indeterminate bar keeps invisible lanes where a bar is not, so that its frames keep one shape.</summary>
    private static List<Quad> Shown(Harness ui) => Bars(ui).Where(q => q.Background.A > 0).ToList();

    /// <summary>Whether a moving bar is <paramref name="width"/> wide: an indeterminate bar is drawn at subpixel positions,
    /// so its width is a fraction of the track in floating point (0.6 × 200 is 120.000008), not a whole pixel.</summary>
    private static bool Wide(Quad q, float width) => MathF.Abs(q.Bounds.Width - width) < 0.01f;

    [TestMethod]
    public void ADeterminateBarIsThreePixelsOverAOnePixelTrackAndSlidesToANewValue()
    {
        var model = new Model { Value = 25 };
        ProgressBarNode bar = null!;
        using var ui = Harness.Open(() => Column(bar = ProgressBar(() => model.Value).Width(200)).Padding(10));
        Assert.AreEqual(200, bar.Size.Width);
        Quad indicator = Bars(ui).Single();
        Assert.AreEqual(50, indicator.Bounds.Width, 0.01f);
        Quad track = ui.Scene.Quads.ToArray().Single(q => q.Bounds.Height < indicator.Bounds.Height);
        Assert.AreEqual(bar.Size.Width, track.Bounds.Width, 0.01f);
        Assert.AreNotEqual(track.Background, indicator.Background);

        model.Value = 75;
        Step(ui, 4);
        float partway = bar.ShownFraction;
        Assert.IsTrue(partway is > 0.25f and < 0.75f);
        SettleComparing(ui, "slide");
        Assert.AreEqual(0.75f, bar.ShownFraction);
        Assert.AreEqual(150, Bars(ui).Single().Bounds.Width);
    }

    [TestMethod]
    public void PausedAndErrorRecolourTheBar()
    {
        var model = new Model { Value = 50 };
        using var ui = Harness.Open(() => Column(ProgressBar(() => model.Value, showPaused: () => model.Status == ProgressStatus.Paused, showError: () => model.Status == ProgressStatus.Error).Width(200)));
        model.Status = ProgressStatus.Paused;
        Finish(ui);
        AssertColor(Light(FluentColors.SystemFillColorCaution), Bars(ui).Single().Background);
        model.Status = ProgressStatus.Error;
        Finish(ui);
        AssertColor(Light(FluentColors.SystemFillColorCritical), Bars(ui).Single().Background);
    }

    [TestMethod]
    public void AnIndeterminateBarSweepsTwoBarsInATwoSecondLoopMirrored()
    {
        ProgressBarNode bar = null!;
        using var ui = Harness.Open(() => Column(bar = ProgressBar().Width(200)).Padding(10).Direction(LayoutDirection.RightToLeft), 400, 300, 1, 8192, settle: false);
        Step(ui, 40); // 640 ms: bar 1 is on its way, bar 2 has not started.
        List<Quad> bars = Shown(ui);
        Assert.AreEqual(1, bars.Count, "the 60 % bar waits off the start edge until 0.75 s");
        Quad first = bars.Single(q => Wide(q, 80));
        float trackStart = Origin(bar).X;
        float trackEnd = trackStart + bar.Size.Width;
        Assert.IsGreaterThan(trackStart, first.Bounds.X);
        Assert.IsLessThan(trackEnd, first.Bounds.Right);
        Step(ui, 10);
        Quad advanced = Shown(ui).Single(q => Wide(q, 80));
        Assert.IsLessThan(first.Bounds.X, advanced.Bounds.X, "mirrored: bar 1 sweeps from the right toward the left");
        Step(ui, 25); // 1.2 s.

        // The 60 % bar, coming in from the start edge (the right), enters square at the start edge and rounded on its leading edge.
        Quad second = Shown(ui).Single(q => !Wide(q, 80));
        Assert.IsGreaterThanOrEqualTo(trackEnd, second.Bounds.Right, "the second bar enters from the start edge");
        Assert.AreEqual(0, second.CornerRadii.TopRight);
        Assert.IsGreaterThan(0f, second.CornerRadii.TopLeft);
        Assert.IsTrue(ui.Window.FramePending, "the loop keeps going");
        AssertSameAsFullRepaint(ui, "a loop frame");
        Assert.AreEqual(0, Allocations(() => Step(ui, 30)), "loop frames allocate nothing");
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
    [DataRow(1f, 32f)]
    [DataRow(2f, 32f)]
    [DataRow(2f, 200f)]
    public void AnIndeterminateRingStrokesItsArcAndLoopsWithoutAllocating(float scale, float size)
    {
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(ring = ProgressRing().Width(size).Height(size)).Padding(10), 400, 300, scale, 8192, settle: false);
        Assert.AreEqual(new Size(size, size), ring.Size);
        Step(ui, 20);
        Assert.AreEqual(1, ui.Scene.PathFills.Length);
        PathFill arc = ui.Scene.PathFills[0];
        Assert.IsLessThanOrEqualTo(MathF.Ceiling(2 * (0.4375f + 0.09375f / 2) * size * scale) + 1, Ink(ui).Width, "inside the ring's outer edge, 31 of 32");
        AssertColor(Light(FluentColors.AccentFillColorDefault), arc.Color);

        // The arc's bounds cover the whole ring wherever the arc is, so that each frame writes one path in place.
        Rect ink = Ink(ui);
        Step(ui, 7);
        Assert.AreEqual(arc.Bounds, ui.Scene.PathFills[0].Bounds);
        Assert.AreNotEqual(ink, Ink(ui), "the arc turned inside it");
        AssertSameAsFullRepaint(ui, "a ring frame");

        // One cycle (2 s, 125 frames) grows the arrays the arc is made in to their largest and calls every site once
        // (under Native AOT an interface call site allocates its cache on first use): the steady state starts after it.
        // The next cycle is measured.
        Step(ui, 125);
        Assert.AreEqual(0, Allocations(() => Step(ui, 125), warmups: 0), "a whole cycle of an indeterminate ring allocates nothing");
        AssertSameAsFullRepaint(ui, "a ring frame later");
    }

    [TestMethod]
    public void TheRingsArcCoversWhatItsPathStrokedWithRoundCapsDoes()
    {
        // The arc, an outline of the stroke filled, covers the pixels the same arc as a path stroked with round caps covers.
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(ring = ProgressRing(() => 30)), scale: 2);
        Assert.AreEqual(1, ui.Scene.PathFills.Length);
        float radius = 0.4425f * 32, stroke = 0.083f * 32;
        VectorPath path = new PathBuilder().AddArc(default, radius, -90, 0.3f * 360).ToPath();
        Point centre = new(ring.Position.X + 16, ring.Position.Y + 16);
        using var reference = Harness.Open(() => new Fuju.Tests.Graphics.PrimitivePaintTests.Canvas(64, 64, c =>
            c.StrokePath(path, centre, 1, Color.Black, stroke, StrokeJoin.Round, StrokeCap.Round)), scale: 2);
        Rect expected = Ink(reference), ink = Ink(ui);
        Assert.AreEqual(expected.X, ink.X, 1);
        Assert.AreEqual(expected.Y, ink.Y, 1);
        Assert.AreEqual(expected.Right, ink.Right, 1);
        Assert.AreEqual(expected.Bottom, ink.Bottom, 1);
    }

    /// <summary>What the triangles of a scene's first path cover, in device pixels.</summary>
    private static Rect Ink(Harness ui) => ScenePaths.Ink(ui.Scene, 0);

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
    public void InHighContrastTheRingHasATrack()
    {
        AppTheme.Mode = ThemeMode.HighContrast;
        using var ui = Harness.Open(() => Column(ProgressRing(() => 50)));
        Assert.HasCount(2, ui.Scene.PathFills.ToArray());
        AssertColor(ui.Host.Theme.HighContrastColors.ButtonFace, ui.Scene.PathFills[0].Color);
    }
}
