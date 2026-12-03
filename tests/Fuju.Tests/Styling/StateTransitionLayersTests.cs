using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>
/// Transitions declared inside <c>.Focused(...)</c>, <c>.FocusVisible(...)</c> and <c>.DragOver(...)</c> layers
/// (direct modifiers, shared styles, variant styles, and followers) alongside <c>Disabled</c>, <c>Pressed</c>,
/// <c>Hover</c> and base resting transitions.
/// </summary>
[TestClass]
public sealed class StateTransitionLayersTests
{
    private static readonly Color Black = Color.Rgb(0, 0, 0);
    private static readonly Color White = Color.Rgb(255, 255, 255);
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 255, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color Gray = Color.Rgb(128, 128, 128);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Snapshot(
        Quad[] quads,
        MonoSprite[] sprites,
        PolySprite[] colorSprites,
        ShadowPrimitive[] shadows,
        Underline[] underlines,
        LayerComposite[] composites,
        Rect[] clips,
        CornerRadii[] clipRadii,
        Batch[] batches,
        LayerInfo[] layers)
    {
        public static Snapshot Of(Scene scene)
        {
            var clips = new Rect[scene.Clips.Length];
            var radii = new CornerRadii[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = scene.Clips[i].Bounds;
                radii[i] = scene.Clips[i].CornerRadii;
            }

            return new(
                scene.Quads.ToArray(),
                scene.MonoSprites.ToArray(),
                scene.PolySprites.ToArray(),
                scene.Shadows.ToArray(),
                scene.Underlines.ToArray(),
                scene.LayerComposites.ToArray(),
                clips,
                radii,
                scene.Batches.ToArray(),
                scene.Layers.ToArray());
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

        private Batch[] Batches() => batches;

        private LayerInfo[] Layers() => layers;
    }

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        PaintContext paint = ui.Host.PaintContext!;
        Snapshot retained = Snapshot.Of(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": reference frame");
        Assert.AreEqual(0, paint.ReplayedNodes, what + ": reference frame repaints all nodes");
        Snapshot.Of(ui.Scene).AssertSameAs(retained, what);
    }

    private static void AssertStepSequence(Harness ui, Node node, Color start, Color target, float[] expectedSteps, string what)
    {
        Assert.IsTrue(ui.Window.Frame(), what + ": start frame");
        AssertColor(start, QuadAt(ui, node).Background, what + ": start frame keeps starting colour");
        for (int i = 0; i < expectedSteps.Length; i++)
        {
            Assert.IsTrue(ui.Window.Frame(), what + ": frame " + (i + 1));
            float t = expectedSteps[i];
            var expected = new Color(
                start.R + (target.R - start.R) * t,
                start.G + (target.G - start.G) * t,
                start.B + (target.B - start.B) * t,
                start.A + (target.A - start.A) * t);
            AssertColor(expected, QuadAt(ui, node).Background, what + ": step " + t);
            if (i == 0)
                AssertSameAsFullRepaint(ui, what + ": mid-transition");
        }

        Assert.IsTrue(ui.Window.Frame(), what + ": final frame");
        AssertColor(target, QuadAt(ui, node).Background, what + ": reached target");
        Assert.IsFalse(ui.Window.FramePending, what + ": idle after completion");
        Assert.IsFalse(ui.Host.Clock.IsRunning, what + ": clock stopped");
        AssertSameAsFullRepaint(ui, what + ": settled");
    }

    [TestMethod]
    public void FocusVisibleLayerTransitionAnimatesColorsAndFocusVisualRing()
    {
        StackLayout box = Stack().Width(50).Height(50).Background(Black).Focusable()
            .Transition(StyleProperties.Background, Motion.Milliseconds(32))
            .FocusVisible(s => s.Background(White).Transition(StyleProperties.Background, Motion.Milliseconds(64)));
        StackLayout before = Button("Before", () => { });
        using (var ui = Harness.Open(() => Column(before, box)))
        {
            // Pointer click gives Focused (not FocusVisible): stays Black.
            ui.Window.Click(UITest.CenterOf(box));
            ui.Settle();
            Assert.IsTrue(box.IsFocused);
            Assert.IsFalse(box.IsFocusVisible);
            Assert.AreEqual(Black, QuadAt(ui, box).Background);

            // Tabbing from Before onto box activates FocusVisible and runs its 64 ms transition.
            ui.Window.Tab();
            Assert.IsTrue(before.IsFocused);
            ui.Window.Tab();
            Assert.IsTrue(box.IsFocusVisible);
            AssertStepSequence(ui, box, Black, White, [0.25f, 0.5f, 0.75f], "focus-visible gain");
            Assert.AreEqual(White, box.ResolvedColors.Background);

            // Tabbing away leaves FocusVisible and runs the 32 ms resting transition.
            ui.Window.Tab();
            Assert.IsFalse(box.IsFocusVisible);
            AssertStepSequence(ui, box, White, Black, [0.5f], "focus-visible loss");
        }

        // FocusVisual ring fades in via FocusVisible's Ring transition and fades out via resting Ring transition.
        StackLayout ringBox = Stack().Width(50).Height(50).Background(Black).Focusable()
            .Transition(StyleProperties.Ring, Motion.Milliseconds(32))
            .FocusVisible(s => s.FocusVisual().Transition(StyleProperties.Ring, Motion.Milliseconds(64)));
        StackLayout first = Stack().Width(20).Height(20).Background(Black).Focusable();
        using (var ui = Harness.Open(() => Column(first, ringBox)))
        {
            int baseQuads = ui.Scene.Quads.Length;
            Assert.AreEqual(2, baseQuads);

            ui.Window.Tab();
            ui.Window.Tab();
            Assert.IsTrue(ringBox.IsFocusVisible);

            Color outerEnd = Light(FluentColors.FocusStrokeColorOuter);
            Color innerEnd = Light(FluentColors.FocusStrokeColorInner);

            Assert.IsTrue(ui.Window.Frame()); // t = 0: starts from transparent.
            Assert.IsFalse(ringBox.StyleData.Current.HasRing);
            Assert.AreEqual(baseQuads, ui.Scene.Quads.Length, "no ring quads at t = 0");

            Assert.IsTrue(ui.Window.Frame()); // t = 16 ms: 25% ring.
            Assert.IsTrue(ringBox.StyleData.Current.HasRing);
            AssertColor(new Color(outerEnd.R, outerEnd.G, outerEnd.B, outerEnd.A * 0.25f), ringBox.StyleData.Current.Ring.Outer, "ring outer 25%");
            AssertColor(new Color(innerEnd.R, innerEnd.G, innerEnd.B, innerEnd.A * 0.25f), ringBox.StyleData.Current.Ring.Inner, "ring inner 25%");
            Assert.AreEqual(baseQuads + 2, ui.Scene.Quads.Length, "ring outer and inner bands drawn");
            AssertSameAsFullRepaint(ui, "focus-visible ring fade in");

            ui.Settle();
            Assert.IsTrue(ringBox.StyleData.Current.HasRing);
            AssertColor(outerEnd, ringBox.StyleData.Current.Ring.Outer);
            AssertColor(innerEnd, ringBox.StyleData.Current.Ring.Inner);

            // Leaving FocusVisible fades the ring out over 32 ms instead of snapping invisible on frame 0.
            ui.Window.Tab();
            Assert.IsFalse(ringBox.IsFocusVisible);

            Assert.IsTrue(ui.Window.Frame()); // t = 0: still full ring.
            Assert.IsTrue(ringBox.StyleData.Current.HasRing);
            AssertColor(outerEnd, ringBox.StyleData.Current.Ring.Outer, "fade-out start keeps outer");
            Assert.AreEqual(baseQuads + 2, ui.Scene.Quads.Length);
            AssertSameAsFullRepaint(ui, "focus-visible ring fade out start");

            Assert.IsTrue(ui.Window.Frame()); // t = 16 ms: 50% ring still drawn.
            Assert.IsTrue(ringBox.StyleData.Current.HasRing, "ring stays visible during fade-out");
            AssertColor(new Color(outerEnd.R, outerEnd.G, outerEnd.B, outerEnd.A * 0.5f), ringBox.StyleData.Current.Ring.Outer, "ring outer 50%");
            AssertColor(new Color(innerEnd.R, innerEnd.G, innerEnd.B, innerEnd.A * 0.5f), ringBox.StyleData.Current.Ring.Inner, "ring inner 50%");
            Assert.AreEqual(baseQuads + 2, ui.Scene.Quads.Length);
            AssertSameAsFullRepaint(ui, "focus-visible ring fade out mid");

            Assert.IsTrue(ui.Window.Frame()); // t = 32 ms: ring gone.
            Assert.IsFalse(ringBox.StyleData.Current.HasRing);
            Assert.IsFalse(ringBox.StyleData.IsAnimating);
            Assert.AreEqual(baseQuads, ui.Scene.Quads.Length);
            AssertSameAsFullRepaint(ui, "focus-visible ring fade out end");
        }
    }

    [TestMethod]
    public void SharedStyleAndFollowersHonorStateLayerTransitionsAndAllocateNothing()
    {
        Style shared = new Style()
            .Background(Black)
            .Transition(StyleProperties.Background, Motion.Milliseconds(32))
            .Focused(s => s.Background(Blue).Transition(StyleProperties.Background, Motion.Milliseconds(64)))
            .FocusVisible(s => s.Background(Green).Transition(StyleProperties.Background, Motion.Milliseconds(64)))
            .DragOver(s => s.Background(Red).Transition(StyleProperties.Background, Motion.Milliseconds(64)));

        // Applying shared style and adding a non-transition DragOver override must preserve shared DragOver transition.
        StackLayout primary = Stack().Width(80).Height(50).Style(shared)
            .Focusable().DropTarget(DragEffects.Copy, DataFormat.Files);
        StackLayout follower = Stack().Width(80).Height(50).Style(shared).InteractionStateFrom(primary);
        StackLayout customizedDrag = Stack().Width(80).Height(50).Style(shared)
            .DropTarget(DragEffects.Copy, DataFormat.Files)
            .DragOver(s => s.Border(1, White));

        Assert.IsTrue(shared.IsFrozen);
        Assert.AreSame(primary.InteractionState!.Focused, follower.InteractionState!.Focused);
        Assert.AreSame(primary.InteractionState!.FocusVisible, follower.InteractionState!.FocusVisible);
        Assert.AreSame(primary.InteractionState!.DragOver, follower.InteractionState!.DragOver);

        StackLayout first = Button("First", () => { });
        using var ui = Harness.Open(() => Column(first, primary, follower, customizedDrag));

        // FocusVisible drives both primary and follower smoothly.
        ui.Window.Tab();
        ui.Window.Tab();
        Assert.IsTrue(primary.IsFocusVisible);
        Assert.IsTrue(ui.Window.Frame()); // Start frame.
        AssertColor(Black, QuadAt(ui, primary).Background);
        AssertColor(Black, QuadAt(ui, follower).Background);
        Assert.IsTrue(ui.Window.Frame()); // 16 ms = 25% of 64 ms.
        AssertColor(new Color(0, 0.25f, 0, 1), QuadAt(ui, primary).Background, "shared FocusVisible primary");
        AssertColor(new Color(0, 0.25f, 0, 1), QuadAt(ui, follower).Background, "shared FocusVisible follower");
        ui.Settle();
        Assert.AreEqual(Green, primary.ResolvedColors.Background);
        Assert.AreEqual(Green, follower.ResolvedColors.Background);

        // Pointer focus switches from FocusVisible to Focused.
        ui.Window.Click(UITest.CenterOf(primary));
        ui.Settle();
        Assert.AreEqual(Blue, primary.ResolvedColors.Background);
        Assert.AreEqual(Blue, follower.ResolvedColors.Background);

        // DragOver on primary drives both primary and follower smoothly, and customizedDrag keeps shared DragOver transition.
        Point pc = UITest.CenterOf(primary);
        ui.Window.DragEnter(TestDragData.FromFiles("/a"), pc.X, pc.Y);
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame()); // 25% from Blue to Red.
        AssertColor(new Color(0.25f, 0, 0.75f, 1), QuadAt(ui, primary).Background, "shared DragOver primary");
        AssertColor(new Color(0.25f, 0, 0.75f, 1), QuadAt(ui, follower).Background, "shared DragOver follower");
        ui.Settle();
        Assert.AreEqual(Red, primary.ResolvedColors.Background);
        Assert.AreEqual(Red, follower.ResolvedColors.Background);

        Point cc = UITest.CenterOf(customizedDrag);
        ui.Window.DragOver(cc.X, cc.Y);
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame()); // 25% from Black to Red.
        AssertColor(new Color(0.25f, 0, 0, 1), QuadAt(ui, customizedDrag).Background, "shared DragOver keeps transition after .DragOver(...)");
        Assert.AreEqual(White, QuadAt(ui, customizedDrag).BorderColor);
        ui.Settle();

        // Steady-state zero allocations: warm all focus and drag-over transitions, then measure.
        ui.Window.DragOver(pc.X, pc.Y);
        ui.Settle();
        ui.Window.DragOver(390, 290);
        ui.Settle();
        ui.Window.Click(pc.X, pc.Y);
        ui.Settle();
        ui.Window.Tab();
        ui.Settle();
        ui.Window.Tab();
        ui.Settle();
        ui.Host.Input.ClearFocus();
        ui.Settle();

        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 4; i++)
            {
                ui.Window.Click(pc.X, pc.Y);
                ui.Settle();
                ui.Window.Tab();
                ui.Settle();
                ui.Window.Tab();
                ui.Settle();
                ui.Window.DragOver(pc.X, pc.Y);
                ui.Settle();
                ui.Window.DragOver(390, 290);
                ui.Settle();
                ui.Host.Input.ClearFocus();
                ui.Settle();
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        ui.Window.DragLeave();
        Assert.AreEqual(0, bytes, "steady-state state-layer transitions must not allocate");
    }

    [TestMethod]
    public void VariantStyleStateLayerTransitionsAnimateAcrossStateChangesSwapsAndPrecedence()
    {
        Style off = new Style()
            .Background(Black)
            .Focused(s => s.Background(Blue).Transition(StyleProperties.Background, Motion.Milliseconds(64)))
            .FocusVisible(s => s.Background(Green).Transition(StyleProperties.Background, Motion.Milliseconds(96)))
            .DragOver(s => s.Background(Red).Transition(StyleProperties.Background, Motion.Milliseconds(128)));
        Style on = new Style()
            .Background(Gray)
            .Focused(s => s.Background(Color.Rgb(0, 128, 255)).Transition(StyleProperties.Background, Motion.Milliseconds(64)))
            .FocusVisible(s => s.Background(Color.Rgb(128, 255, 0)).Transition(StyleProperties.Background, Motion.Milliseconds(96)))
            .DragOver(s => s.Background(Color.Rgb(255, 128, 0)).Transition(StyleProperties.Background, Motion.Milliseconds(64)));

        var flag = new Signal<bool>(false);
        StackLayout box = null!;
        StackLayout before = null!;
        using var ui = Harness.Open(() => Column(
            before = Button("Before", () => { }),
            box = Stack().Width(80).Height(50)
                .Style(() => flag.Value ? on : off)
                .Hover(s => s.Background(White).Transition(StyleProperties.Background, Motion.Milliseconds(32)))
                .Focusable()
                .DropTarget(DragEffects.Copy, DataFormat.Files)));

        // 1. Variant's Focused layer animates over 64 ms.
        Assert.IsTrue(box.Focus());
        AssertStepSequence(ui, box, Black, Blue, [0.25f, 0.5f, 0.75f], "variant focused");

        // 2. While Hovered (own 32 ms) AND FocusVisible (variant 96 ms), higher-precedence FocusVisible wins.
        Point c = UITest.CenterOf(box);
        ui.Window.Move(c.X, c.Y);
        ui.Settle();
        ui.Window.Tab();
        ui.Settle();
        ui.Window.Tab();
        Assert.IsTrue(box.IsFocusVisible);
        Assert.IsTrue(ui.Window.Frame()); // t = 0 (starts from Hover White)
        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms
        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms: would finish if own Hover 32 ms beat variant FocusVisible 96 ms.
        Assert.IsTrue(box.StyleData.IsAnimating, "variant FocusVisible 96 ms wins over own Hover 32 ms");
        AssertColor(new Color(2f / 3f, 1, 2f / 3f, 1), QuadAt(ui, box).Background);
        ui.Settle();
        Assert.AreEqual(Green, QuadAt(ui, box).Background);

        // 3. While Hovered + FocusVisible + DragOver (variant 128 ms), variant DragOver wins.
        ui.Window.DragEnter(TestDragData.FromFiles("/a"), c.X, c.Y);
        Assert.IsTrue(ui.Window.Frame()); // t = 0
        Assert.IsTrue(ui.Window.Frame()); // t = 16 ms
        Assert.IsTrue(ui.Window.Frame()); // t = 32 ms
        Assert.IsTrue(ui.Window.Frame()); // t = 48 ms
        Assert.IsTrue(ui.Window.Frame()); // t = 64 ms: 50% of 128 ms (would be done under Hover 32 or Focused 64).
        Assert.IsTrue(box.StyleData.IsAnimating, "variant DragOver 128 ms wins over own Hover and variant FocusVisible");
        AssertColor(new Color(0.5f, 0.5f, 0, 1), QuadAt(ui, box).Background);
        ui.Settle();
        Assert.AreEqual(Red, QuadAt(ui, box).Background);

        // 4. Swapping variant while DragOver is active animates using the new variant's DragOver transition.
        flag.Value = true;
        AssertStepSequence(ui, box, Red, Color.Rgb(255, 128, 0), [0.25f, 0.5f, 0.75f], "variant swap during DragOver");
        ui.Window.DragLeave();
    }
}
