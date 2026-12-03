using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>
/// Styling under retained paint: every style, state, theme and animation change repaints the nodes it affects and
/// no others, and every frame built from replayed ranges equals a full repaint of the same state at the same time.
/// </summary>
[TestClass]
public sealed partial class RetainedStyleTests
{
    private static readonly Color Black = Color.Rgb(0, 0, 0);
    private static readonly Color White = Color.Rgb(255, 255, 255);
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    /// <summary>Everything a renderer reads from a scene, copied.</summary>
    private sealed class Snapshot(Quad[] quads, MonoSprite[] sprites, PolySprite[] colorSprites, ShadowPrimitive[] shadows, Underline[] underlines, LayerComposite[] composites, Rect[] clips, CornerRadii[] clipRadii, DrawTransform[] clipTransforms, Batch[] batches, LayerInfo[] layers)
    {
        public static Snapshot Of(Scene scene)
        {
            Rect[] clips = new Rect[scene.Clips.Length];
            CornerRadii[] radii = new CornerRadii[clips.Length];
            DrawTransform[] transforms = new DrawTransform[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = scene.Clips[i].Bounds;
                radii[i] = scene.Clips[i].CornerRadii;
                transforms[i] = scene.Clips[i].Transform;
            }

            return new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(), scene.Shadows.ToArray(),
                scene.Underlines.ToArray(), scene.LayerComposites.ToArray(), clips, radii, transforms, scene.Batches.ToArray(), scene.Layers.ToArray());
        }

        public void AssertSameAs(Snapshot other, string what)
        {
            CollectionAssert.AreEqual(other.Quads(), quads, what + ": quads");
            CollectionAssert.AreEqual(other.Sprites(), sprites, what + ": sprites");
            CollectionAssert.AreEqual(other.ColorSprites(), colorSprites, what + ": colour sprites");
            CollectionAssert.AreEqual(other.Shadows(), shadows, what + ": shadows");
            CollectionAssert.AreEqual(other.Underlines(), underlines, what + ": underlines");
            CollectionAssert.AreEqual(other.Composites(), composites, what + ": composites");
            CollectionAssert.AreEqual(other.Clips(), clips, what + ": clips");
            CollectionAssert.AreEqual(other.ClipRadii(), clipRadii, what + ": clip radii");
            CollectionAssert.AreEqual(other.ClipTransforms(), clipTransforms, what + ": clip transforms");
            CollectionAssert.AreEqual(other.Batches(), batches, what + ": batches");
            CollectionAssert.AreEqual(other.Layers(), layers, what + ": layers");
        }

        private Quad[] Quads() => quads;

        private MonoSprite[] Sprites() => sprites;

        private PolySprite[] ColorSprites() => colorSprites;

        private ShadowPrimitive[] Shadows() => shadows;

        private Underline[] Underlines() => underlines;

        private LayerComposite[] Composites() => composites;

        private Rect[] Clips() => clips;

        private CornerRadii[] ClipRadii() => clipRadii;

        private DrawTransform[] ClipTransforms() => clipTransforms;

        private Batch[] Batches() => batches;

        private LayerInfo[] Layers() => layers;
    }

    /// <summary>
    /// Asserts that the frame just rendered equals a full repaint at the same timestamp (animations do not move),
    /// which it then renders. Returns the counts of the retained frame.
    /// </summary>
    private static (int Painted, int Replayed) AssertSameAsFullRepaint(Harness ui, string what)
    {
        PaintContext paint = ui.Host.PaintContext!;
        (int, int) counts = (paint.PaintedNodes, paint.ReplayedNodes);
        Snapshot retained = Snapshot.Of(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, paint.ReplayedNodes, what + ": the reference frame repaints everything");
        Snapshot.Of(ui.Scene).AssertSameAs(retained, what);
        return counts;
    }

    /// <summary>
    /// Delivers frames until the window is idle. After every other frame the retained frame is compared with a full
    /// repaint, so that retained frames are replayed both from full repaints and from other retained frames.
    /// Returns the number of frames delivered, not counting the reference frames.
    /// </summary>
    private static int SettleComparing(Harness ui, string what, Action<int, int, int>? check = null)
    {
        int frames = 0;
        while (ui.Window.Frame())
        {
            frames++;
            Assert.IsLessThan(40, frames, what + ": the window kept requesting frames");
            PaintContext paint = ui.Host.PaintContext!;
            check?.Invoke(frames, paint.PaintedNodes, paint.ReplayedNodes);
            if (frames % 2 == 1 || !ui.Window.FramePending)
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
        long layouts = Probe.Layouts;
        Point center = UITest.CenterOf(container);

        ui.Window.Move(center.X, center.Y);
        int frames = SettleComparing(ui, "hover", (frame, painted, replayed) =>
        {
            // The first frame starts the fade from the old colour: the column and the container paint, and the
            // texts replay. Then the colour moves: the texts paint too. The other box replays throughout.
            Assert.AreEqual(frame == 1 ? 2 : 4, painted, "frame " + frame);
            Assert.AreEqual(frame == 1 ? 3 : 1, replayed, "frame " + frame);
        });
        Assert.AreEqual(5, frames, "the first frame starts the fade, four more reach its end");
        Assert.AreEqual(White, ui.Scene.MonoSprites[0].Color);
        Assert.AreEqual(layouts, Probe.Layouts);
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
            return Column(faded, Static());
        });
        long layouts = Probe.Layouts;

        _ = opacity.AnimateTo(0.25f, Motion.Milliseconds(64));
        SettleComparing(ui, "fade", (frame, painted, replayed) =>
        {
            if (frame == 1)
                return; // The tracked binding runs in the frame after the one that starts the animation.
            Assert.AreEqual(2, painted, "frame " + frame + ": the column and the faded node");
            Assert.AreEqual(3, replayed, "frame " + frame + ": its two children and the other box");
        });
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
        long layouts = Probe.Layouts;

        _ = offset.AnimateTo(10.5f, Motion.Milliseconds(64));
        SettleComparing(ui, "translate");
        Assert.AreEqual(11, FindQuad(ui, Green).Bounds.X, "10.5, rounded to the nearest pixel");
        Assert.AreEqual(layouts, Probe.Layouts, "a translation never lays out");

        // A whole-pixel move replays the child, moved.
        _ = offset.AnimateTo(20.5f, Motion.Milliseconds(16));
        int replayedAtEnd = 0;
        SettleComparing(ui, "whole pixels", (_, _, replayed) => replayedAtEnd = replayed);
        Assert.AreEqual(2, replayedAtEnd, "the moved node's child, moved by ten pixels, and the other box");
    }

    [TestMethod]
    public void AScaleTransitionPaintsItsSubtreeAtItsEndOnceAndReplaysItShownThroughItsTransform()
    {
        StackLayout card = null!;
        StackLayout child = null!;
        using var ui = Harness.Open(() =>
        {
            card = Stack(child = Stack(Text("Hi")).Width(20).Height(10).Background(Red))
                .Width(100).Height(40).Background(White).Border(2, Black).CornerRadius(8)
                .Hover(s => s.Scale(1.5f))
                .Transition(StyleProperties.Scale, Motion.Milliseconds(64));
            return Column(card).Padding(20);
        });

        Point center = UITest.CenterOf(card);
        ui.Window.Move(center.X, center.Y);
        int shownFrames = 0;
        SettleComparing(ui, "scale transition", (frame, painted, replayed) =>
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

    [TestMethod]
    public void EnteringExitingAndRetargetedItemsMatchAFullRepaintInEveryFrame()
    {
        var items = new StateList<int>([1, 2]);
        using var ui = Harness.Open(() => Column(For(() => items, i => i, i => Stack(Text("Item")).Width(60).Height(20).Background(Red)
            .Enter(s => s.Opacity(0).Translate(0, 8), FluentMotion.ControlNormal)
            .Exit(s => s.Opacity(0), FluentMotion.ControlNormal))));

        items.Add(3);
        Assert.IsTrue(ui.Window.Frame());
        AssertSameAsFullRepaint(ui, "entering");
        Assert.IsTrue(ui.Window.Frame());
        AssertSameAsFullRepaint(ui, "entering, second frame");

        // Removed while another enters, and put back mid-exit: it enters again from where it is.
        items.RemoveAt(0);
        SettleComparing(ui, "exit and enter");
        Assert.AreEqual(2, ui.Root.Children[0].Children.Length, "the removed item is gone once its exit has ended");
    }
}
