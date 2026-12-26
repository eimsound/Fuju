using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Graphics.FrameTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>Style changes repaint affected nodes and replay unchanged subtrees.</summary>
[TestClass]
public sealed partial class RetainedStyleTests
{
    private static readonly Color Black = Color.Rgb(0, 0, 0);
    private static readonly Color White = Color.Rgb(255, 255, 255);
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static int StepFrames(Harness ui, string what, Action<int, int, int> check, bool compareRepaint = false)
    {
        int frames = 0;
        while (ui.Window.Frame())
        {
            frames++;
            Assert.IsLessThan(40, frames, what + ": the window kept requesting frames");
            PaintContext paint = ui.Host.PaintContext!;
            check(frames, paint.PaintedNodes, paint.ReplayedNodes);
            if (compareRepaint && (frames % 2 == 1 || !ui.Window.FramePending))
                AssertSameAsFullRepaint(ui, what + ", frame " + frames);
        }

        Assert.IsGreaterThan(0, frames, what + ": the change asked for no frame");
        return frames;
    }

    private static StackLayout Static() => Stack().Width(30).Height(20).Background(Red);

    [TestMethod]
    public void AContainersHoverRecoloursTheTextInsideItInEveryFrameOfItsFade()
    {
        TextNode first = Text("Aa"), second = Text("Bb");
        ColumnLayout container = Column(first, second).Foreground(Black)
            .Hover(s => s.Foreground(White))
            .Transition(StyleProperties.Foreground, Motion.Milliseconds(64));
        StackLayout other = Static();
        using var ui = Harness.Open(() => Column(container, other));
        Point center = UITest.CenterOf(container);

        ui.Window.Move(center.X, center.Y);
        int frames = StepFrames(ui, "hover", (frame, painted, replayed) =>
        {
            // The first frame starts the fade from the old colour: the column and the container paint, and the
            // texts replay. Then the colour moves: the texts paint too. The other box replays throughout.
            Assert.AreEqual(frame == 1 ? 2 : 4, painted, "frame " + frame);
            Assert.AreEqual(frame == 1 ? 3 : 1, replayed, "frame " + frame);
        });
        Assert.AreEqual(5, frames, "the first frame starts the fade, four more reach its end");
        Assert.AreEqual(White, ui.Scene.MonoSprites[0].Color);
    }

    [TestMethod]
    public void AnOpacityAnimationRepaintsOnlyTheNodeAndReplaysItsChildrenInsideItsLayer()
    {
        Animated<float> opacity = null!;
        StackLayout faded = null!;
        using var ui = Harness.Open(() =>
        {
            opacity = Animated.Create(1f);
            faded = Stack(Text("A"), Stack().Width(10).Height(10).Background(Red)).Opacity(() => opacity.Value);
            return new Probe(faded, Static());
        });
        long layouts = Probe.Layouts;

        _ = opacity.AnimateTo(0.25f, Motion.Milliseconds(64));
        StepFrames(ui, "fade", (frame, painted, replayed) =>
        {
            if (frame == 1)
                return; // The tracked binding runs in the frame after the one that starts the animation.
            Assert.AreEqual(2, painted, "frame " + frame + ": the column and the faded node");
            Assert.AreEqual(3, replayed, "frame " + frame + ": its two children and the other box");
        }, compareRepaint: true);
        Assert.AreEqual(1, ui.Scene.LayerComposites.Length);
        Assert.AreEqual(0.25f, ui.Scene.LayerComposites[0].Opacity, 1e-6f);
        Assert.AreEqual(layouts, Probe.Layouts, "opacity never lays out");
    }

    [TestMethod]
    public void AFractionalTranslationRepaintsTheSubtreeAndAWholePixelOneReplaysItMoved()
    {
        Animated<float> offset = null!;
        StackLayout moving = null!;
        using var ui = Harness.Open(() =>
        {
            offset = Animated.Create(0f);
            moving = Stack(Stack().Width(10).Height(10).Background(Green)).Translate(() => new Point(offset.Value, 0));
            return Column(moving, Static());
        });

        _ = offset.AnimateTo(10.5f, Motion.Milliseconds(64));
        ui.Settle();
        Assert.AreEqual(11, FindQuad(ui, Green).Bounds.X, "10.5, rounded to the nearest pixel");

        // A whole-pixel move replays the child, moved.
        _ = offset.AnimateTo(20.5f, Motion.Milliseconds(16));
        ui.Settle();
        Assert.AreEqual(21, FindQuad(ui, Green).Bounds.X);
        Assert.AreEqual(2, ui.Host.PaintContext!.ReplayedNodes, "the moved node's child, moved by ten pixels, and the other box");
    }

    [TestMethod]
    public void AScaleTransitionPaintsItsSubtreeAtItsEndOnceAndReplaysItShownThroughItsTransform()
    {
        StackLayout card = null!;
        using var ui = Harness.Open(() =>
        {
            card = Stack(Stack(Text("Hi")).Width(20).Height(10).Background(Red))
                .Width(100).Height(40).Background(White).Border(2, Black).CornerRadius(8)
                .Hover(s => s.Scale(1.5f))
                .Transition(StyleProperties.Scale, Motion.Milliseconds(64));
            return Column(card).Padding(20);
        });

        Point center = UITest.CenterOf(card);
        ui.Window.Move(center.X, center.Y);
        int shownFrames = 0;
        StepFrames(ui, "scale transition", (frame, painted, replayed) =>
        {
            // The first frame paints the subtree at the end scale; the others replay it and only move the transform.
            if (frame > 1)
            {
                Assert.IsGreaterThanOrEqualTo(1, replayed, "frame " + frame + ": the child replays under the transform");
                Assert.AreEqual(2, painted, "frame " + frame + ": only the transformed card paints, and the column holding it");
            }

            Quad white = FindQuad(ui, White);
            if (!ui.Scene.Clips[(int)white.Clip].Transform.IsIdentity)
                shownFrames++;
        });

        Assert.IsGreaterThan(0, shownFrames, "frames in between show the card through a transform");

        // Settled: painted at its scale, about the centre (70, 40), with no transform left.
        Quad quad = FindQuad(ui, White);
        Assert.IsTrue(ui.Scene.Clips[(int)quad.Clip].Transform.IsIdentity);
        Assert.AreEqual(new Rect(-5, 10, 150, 60), quad.Bounds);
        Assert.AreEqual(new CornerRadii(12), quad.CornerRadii);
    }

    private static Quad FindQuad(Harness ui, Color background)
    {
        foreach (Quad quad in ui.Scene.Quads)
        {
            if (quad.Background == background)
                return quad;
        }

        throw new AssertFailedException("No quad with that background.");
    }
}
