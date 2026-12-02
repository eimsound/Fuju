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

    private static List<Quad> Bars(Harness ui) => ui.Scene.Quads.ToArray().Where(q => q.Bounds.Height == 3).ToList();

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
        Assert.AreEqual(new Size(200, 3), bar.Size);
        Quad indicator = Bars(ui).Single();
        Assert.AreEqual(new Rect(10, 10, 50, 3), indicator.Bounds);
        AssertColor(Light(FluentColors.AccentFillColorDefault), indicator.Background);
        Quad track = ui.Scene.Quads.ToArray().Single(q => q.Bounds.Height == 1);
        AssertColor(Light(FluentColors.ControlStrongStrokeColorDefault), track.Background);

        model.Value = 75;
        Step(ui, 4);
        float partway = bar.ShownFraction;
        Assert.IsTrue(partway is > 0.25f and < 0.75f);
        int frames = SettleComparing(ui, "slide");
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
        float sweep = Easing.CubicBezier(0.4f, 0, 0.6f, 1).Evaluate(0.64f / 1.5f);
        Assert.AreEqual(Origin(bar).X + 200 - ((-0.4f + (1.6f * sweep)) * 200) - 80, first.Bounds.X, 1.5f, "mirrored: bar 1 sweeps from the right");
        Step(ui, 35); // 1.2 s.

        // The 60 % bar, coming in from the start edge (the right), is cut a little beyond the track, square there.
        Quad second = Shown(ui).Single(q => !Wide(q, 80));
        Assert.AreEqual(Origin(bar).X + 200 + 3, second.Bounds.Right, 0.01f, "the 60 % bar");
        Assert.AreEqual(0, second.CornerRadii.TopRight);
        Assert.AreEqual(1.5f, second.CornerRadii.TopLeft);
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
    public void TheIndeterminateRingFollowsWinUIsTimeline()
    {
        (float start, float sweep) = ProgressRingNode.Indeterminate(0);
        Assert.AreEqual((0f, 0f), (start, sweep));
        (start, sweep) = ProgressRingNode.Indeterminate(0.5f);
        Assert.AreEqual(1.25f + 0f, start, 1e-4f, "450 degrees, the tail at the start");
        Assert.AreEqual(0.5f, sweep, 1e-4f, "half the circle");
        (start, sweep) = ProgressRingNode.Indeterminate(0.999f);
        Assert.AreEqual(0, sweep, 1e-2f, "the tail has caught up");
    }

    [TestMethod]
    [DataRow(1f, 32f)]
    [DataRow(2f, 32f)]
    [DataRow(2f, 200f)]
    public void AnIndeterminateRingStrokesItsArcAndLoopsWithoutAllocatingOrGrowingTheAtlas(float scale, float size)
    {
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(ring = ProgressRing().Width(size).Height(size)).Padding(10), 400, 300, scale, 8192, settle: false);
        Assert.AreEqual(new Size(size, size), ring.Size);
        Step(ui, 20);
        MonoSprite arc = ui.Scene.MonoSprites.ToArray().Single();
        Assert.IsLessThanOrEqualTo(MathF.Ceiling(2 * (0.4375f + 0.09375f / 2) * size * scale) + 1, Ink(ui, arc).Width, "inside the ring's outer edge, 31 of 32");
        AssertColor(Light(FluentColors.AccentFillColorDefault), arc.Color);

        // The arc's mask covers the whole ring wherever the arc is, so that each frame writes one sprite in place (its slot
        // redrawn, which Ink reads as it is now).
        Rect ink = Ink(ui, arc);
        Step(ui, 7);
        Assert.AreEqual(arc.Bounds, ui.Scene.MonoSprites[0].Bounds);
        Assert.AreEqual(arc.Source, ui.Scene.MonoSprites[0].Source);
        Assert.AreNotEqual(ink, Ink(ui, ui.Scene.MonoSprites[0]), "the arc turned inside it");
        AssertSameAsFullRepaint(ui, "a ring frame");

        // One cycle (2 s, 125 frames) grows the arc's atlas slot to its largest and calls every site once (under Native
        // AOT an interface call site allocates its cache on first use): the steady state starts after it. The next
        // cycle is measured.
        Step(ui, 125);
        Fuju.Graphics.AtlasAllocator atlas = ui.Host.Atlas!.Allocator;
        (long Bytes, int Pages, int Slots) before = (atlas.Bytes, atlas.PageCount, atlas.LiveSlots);
        Assert.AreEqual(0, Allocations(() => Step(ui, 125), warmups: 0), "a whole cycle of an indeterminate ring allocates nothing");
        Assert.AreEqual(before, (atlas.Bytes, atlas.PageCount, atlas.LiveSlots), "and keeps the same atlas space");
        AssertSameAsFullRepaint(ui, "a ring frame later");
    }

    [TestMethod]
    public void TheRingsArcCoversWhatItsPathStrokedWithRoundCapsDoes()
    {
        // The arc, an outline of the stroke filled, covers the pixels the same arc as a path stroked with round caps covers.
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(ring = ProgressRing(() => 30)), scale: 2);
        MonoSprite arc = ui.Scene.MonoSprites.ToArray().Single();
        float radius = 0.4425f * 32, stroke = 0.083f * 32;
        VectorPath path = new PathBuilder().AddArc(default, radius, -90, 0.3f * 360).ToPath();
        Point centre = new(ring.Position.X + 16, ring.Position.Y + 16);
        using var reference = Harness.Open(() => new Fuju.Tests.Graphics.PrimitivePaintTests.Canvas(64, 64, c =>
            c.StrokePath(path, centre, 1, Color.Black, stroke, StrokeJoin.Round, StrokeCap.Round)), scale: 2);
        Rect expected = Ink(reference, reference.Scene.MonoSprites[0]), ink = Ink(ui, arc);
        Assert.AreEqual(expected.X, ink.X, 1);
        Assert.AreEqual(expected.Y, ink.Y, 1);
        Assert.AreEqual(expected.Right, ink.Right, 1);
        Assert.AreEqual(expected.Bottom, ink.Bottom, 1);
    }

    /// <summary>Where a monochrome sprite's mask has any coverage, in device pixels.</summary>
    private static Rect Ink(Harness ui, MonoSprite sprite)
    {
        TextureContents texture = ui.Renderer.GetTexture(sprite.Texture);
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int y = 0; y < (int)sprite.Source.Height; y++)
        {
            for (int x = 0; x < (int)sprite.Source.Width; x++)
            {
                if (texture.Pixels[(((int)sprite.Source.Y + y) * texture.Size.Width) + (int)sprite.Source.X + x] == 0)
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        }

        return right < left ? default : new Rect(sprite.Bounds.X + left, sprite.Bounds.Y + top, right - left, bottom - top);
    }

    [TestMethod]
    public void ADeterminateRingSweepsUpLinearlyAndJumpsDown()
    {
        var model = new Model { Value = 0 };
        ProgressRingNode ring = null!;
        using var ui = Harness.Open(() => Column(ring = ProgressRing(() => model.Value)));
        model.Value = 50;
        int frames = Finish(ui);
        Assert.IsTrue(frames is >= 62 and <= 66, "2 s per ring: half a ring is a second: " + frames);
        Assert.AreEqual(0.5f, ring.Arc.Sweep);
        model.Value = 10;
        Finish(ui);
        Assert.AreEqual(0.1f, ring.Arc.Sweep, 1e-5f);
    }

    [TestMethod]
    public void InHighContrastTheRingHasATrack()
    {
        AppTheme.Mode = ThemeMode.HighContrast;
        using var ui = Harness.Open(() => Column(ProgressRing(() => 50)));
        Assert.HasCount(2, ui.Scene.MonoSprites.ToArray());
        AssertColor(ui.Host.Theme.HighContrastColors.ButtonFace, ui.Scene.MonoSprites[0].Color);
    }
}
