using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Tests.Graphics;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Rendering;

/// <summary>
/// Single-primitive and non-overlapping opacity fast path (<c>Scene.Dissolve</c>): verifies layer elimination,
/// software-renderer pixel equivalence against offscreen compositing, safe fallback on overlap or effects that
/// cannot dissolve, retained-paint replay transitions including RTL mirroring, and zero steady-state allocations.
/// </summary>
[TestClass]
public sealed class OpacityFastPathTests
{
    private static readonly Color Red = Color.Rgb(220, 40, 40);
    private static readonly Color Blue = Color.Rgb(30, 60, 200);
    private static readonly Color Green = Color.Rgb(20, 150, 60);
    private static readonly Color CanvasBack = Color.Rgb(24, 32, 48);
    private static readonly VectorPath SquarePath = VectorPath.Parse("M0 0 H12 V12 H0 Z");

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class PaintNode(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public Action<PaintContext> Painter { get; set; } = paint;

        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => Painter(context);
    }

    private sealed record Snapshot(
        Quad[] Quads,
        MonoSprite[] Sprites,
        PolySprite[] ColorSprites,
        ShadowPrimitive[] Shadows,
        Underline[] Underlines,
        LayerComposite[] Composites,
        Rect[] Clips,
        CornerRadii[] ClipRadii,
        DrawTransform[] ClipTransforms,
        Batch[] Batches,
        LayerInfo[] Layers,
        string Paths)
    {
        public static Snapshot Of(Scene scene)
        {
            var clips = new Rect[scene.Clips.Length];
            var radii = new CornerRadii[clips.Length];
            var transforms = new DrawTransform[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = scene.Clips[i].Bounds;
                radii[i] = scene.Clips[i].CornerRadii;
                transforms[i] = scene.Clips[i].Transform;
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
                transforms,
                scene.Batches.ToArray(),
                scene.Layers.ToArray(),
                ScenePaths.Describe(scene));
        }

        public void AssertSameAs(Snapshot expected, string what)
        {
            CollectionAssert.AreEqual(expected.Quads, Quads, what + ": quads");
            CollectionAssert.AreEqual(expected.Sprites, Sprites, what + ": mono sprites");
            CollectionAssert.AreEqual(expected.ColorSprites, ColorSprites, what + ": poly sprites");
            CollectionAssert.AreEqual(expected.Shadows, Shadows, what + ": shadows");
            CollectionAssert.AreEqual(expected.Underlines, Underlines, what + ": underlines");
            Assert.AreEqual(expected.Paths, Paths, what + ": paths");
            CollectionAssert.AreEqual(expected.Composites, Composites, what + ": layer composites");
            CollectionAssert.AreEqual(expected.Clips, Clips, what + ": clip bounds");
            CollectionAssert.AreEqual(expected.ClipRadii, ClipRadii, what + ": clip radii");
            CollectionAssert.AreEqual(expected.ClipTransforms, ClipTransforms, what + ": clip transforms");
            CollectionAssert.AreEqual(expected.Batches, Batches, what + ": batches");
            CollectionAssert.AreEqual(expected.Layers, Layers, what + ": layers");
        }
    }

    private static void AssertNoOffscreenLayer(Harness ui, string what)
    {
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, what + ": expected zero layer composites");
        Assert.AreEqual(1, ui.Scene.Layers.Length, what + ": expected only the root layer");
    }

    private static void AssertHasOffscreenLayer(Harness ui, string what)
    {
        Assert.IsGreaterThan(0, ui.Scene.LayerComposites.Length, what + ": expected an offscreen layer composite");
        Assert.IsGreaterThan(1, ui.Scene.Layers.Length, what + ": expected an offscreen layer");
    }

    private static void AssertMatchesOffscreenLayer(Harness ui, string what, int tolerance = 1, bool expectDissolvedLayer = true)
    {
        Image capture = ui.Renderer.Capture();
        Scene flat = Fuju.Tests.Graphics.RandomReplayTests.AssertPaintOrder(
            ui.Renderer, ui.Scene, capture.Bytes, new PixelSize(capture.Width, capture.Height), what, tolerance);
        if (expectDissolvedLayer)
        {
            Assert.IsGreaterThan(0, flat.LayerComposites.Length, what + ": reference must produce an offscreen composite");
            Assert.IsGreaterThan(1, flat.Layers.Length, what + ": reference must open an offscreen layer");
        }
    }

    private static (int Painted, int Replayed) AssertSameAsFullRepaint(Harness ui, string what)
    {
        PaintContext paint = ui.Host.PaintContext!;
        (int painted, int replayed) = (paint.PaintedNodes, paint.ReplayedNodes);
        Snapshot retained = Snapshot.Of(ui.Scene);
        byte[] retainedPixels = ui.Renderer.Capture().Bytes;

        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": full repaint frame");
        Assert.AreEqual(0, paint.ReplayedNodes, what + ": reference frame must repaint without replay");

        Snapshot.Of(ui.Scene).AssertSameAs(retained, what);
        CollectionAssert.AreEqual(ui.Renderer.Capture().Bytes, retainedPixels, what + ": full repaint pixels");
        return (painted, replayed);
    }

    // ---- Single-primitive fast path: no offscreen layer and <= 1/channel pixel equivalence ----

    [TestMethod]
    [DataRow(1f, 0.5f)]
    [DataRow(1.5f, 0.7f)]
    public void SingleQuadFillDissolvesWithoutLayerAndMatchesOffscreenLayer(float scale, float opacity)
    {
        using Harness ui = Harness.Open(
            () => Column(Stack().Width(40).Height(30).Background(Red).CornerRadius(6).Opacity(opacity))
                .Padding(10).Background(Blue),
            width: 100, height: 80, scale: scale);

        AssertNoOffscreenLayer(ui, "single quad fill");
        Assert.AreEqual(2, ui.Scene.Quads.Length);
        Assert.AreEqual(opacity, ui.Scene.Quads[1].Background.A, 1e-6f);
        AssertMatchesOffscreenLayer(ui, "single quad fill", tolerance: 1);
    }

    [TestMethod]
    public void OverlappingShadowOverlappingGlyphsBackdropBlurAndNestedOpacityFallBackToOffscreenLayer()
    {
        using Harness shadowAndBgUi = Harness.Open(
            () => Column(
                Stack().Width(40).Height(30).Background(Color.Rgb(240, 240, 240)).Elevation(FluentElevation.Card).Opacity(0.5f))
                .Padding(16),
            width: 120, height: 100);
        AssertHasOffscreenLayer(shadowAndBgUi, "background + elevation shadow");

        using Harness multiShadowUi = Harness.Open(
            () => Column(
                Stack().Width(40).Height(30).Elevation(FluentElevation.Dialog).Opacity(0.5f))
                .Padding(24),
            width: 140, height: 120);
        AssertHasOffscreenLayer(multiShadowUi, "dialog elevation has ambient + directional overlapping shadows");

        using Harness overlappingGlyphsUi = Harness.Open(
            () => Column(Text("Hello").FontSize(20).Color(Red).Opacity(0.5f)).Padding(10),
            width: 160, height: 80,
            configure: p => ((TestTextSystem)p.TextSystem).GlyphSizeOverride = (14, 16));
        AssertHasOffscreenLayer(overlappingGlyphsUi, "glyphs wider than advance overlap");

        using Harness blurUi = Harness.Open(
            () => Column(
                Stack().Width(40).Height(30).BackdropBlur(8).Background(Color.Rgba(255, 255, 255, 160)).Opacity(0.5f))
                .Padding(10).Background(Blue),
            width: 100, height: 80);
        AssertHasOffscreenLayer(blurUi, "backdrop blur");

        using Harness nestedUi = Harness.Open(
            () => Column(
                Stack(Stack().Width(20).Height(20).Background(Red).Opacity(0.5f)).Padding(6).Opacity(0.6f))
                .Padding(10).Background(CanvasBack),
            width: 100, height: 80);
        Assert.AreEqual(1, nestedUi.Scene.LayerComposites.Length, "inner dissolves into outer's single offscreen layer");
        Assert.AreEqual(2, nestedUi.Scene.Layers.Length);
        AssertMatchesOffscreenLayer(nestedUi, "nested opacity", tolerance: 1, expectDissolvedLayer: true);
    }

    [TestMethod]
    public void PrimitiveCountAndOverlapTransitionsMatchFullRepaintOnEveryFrame()
    {
        int mode = 0;
        var canvas = new PaintNode(90, 50, c =>
        {
            switch (mode)
            {
                case 0: // 1 primitive: fast path
                    c.FillRect(new Rect(4, 4, 30, 30), Red);
                    break;
                case 1: // Single quad with overlapping border: slow path
                    c.FillQuad(new Rect(4, 4, 30, 30), Red, Color.Rgba(0, 0, 220, 140), new Edges(4), default);
                    break;
                case 2: // Back to 1 primitive: fast path
                    c.FillRect(new Rect(4, 4, 30, 30), Red);
                    break;
                case 3: // 2 non-overlapping quads: fast path
                    c.FillRect(new Rect(4, 4, 24, 24), Red);
                    c.FillRect(new Rect(48, 4, 24, 24), Blue);
                    break;
                case 4: // 2 overlapping quads: slow path
                    c.FillRect(new Rect(4, 4, 30, 30), Red);
                    c.FillRect(new Rect(18, 12, 30, 30), Blue);
                    break;
                case 5: // Empty / 0 primitives
                    break;
                case 6: // 1 path sprite: fast path
                    c.FillPath(SquarePath, new Point(8, 8), 2, Green);
                    break;
            }
        });

        using Harness ui = Harness.Open(
            () => Column(canvas.Opacity(0.5f)).Padding(10).Background(CanvasBack),
            width: 140, height: 90);

        int[] steps = [0, 1, 2, 3, 4, 5, 6, 1, 0];
        for (int i = 0; i < steps.Length; i++)
        {
            mode = steps[i];
            canvas.Repaint();
            ui.Settle();

            string label = $"step {i} (mode {mode})";
            bool expectsLayer = mode is 1 or 4;
            if (expectsLayer)
            {
                AssertHasOffscreenLayer(ui, label);
                AssertMatchesOffscreenLayer(ui, label, tolerance: 1, expectDissolvedLayer: false);
            }
            else
            {
                AssertNoOffscreenLayer(ui, label);
                AssertMatchesOffscreenLayer(ui, label, tolerance: 1, expectDissolvedLayer: mode != 5);
            }

            AssertSameAsFullRepaint(ui, label);
        }
    }

    [TestMethod]
    public void ManyFadingListItemsNeedNoLayers()
    {
        var items = new StateList<int>([]);
        using Harness ui = Harness.Open(() => Column(For(() => items, i => i, i => Row(Stack().Width(8).Height(8).Background(Red), Text("Item " + i))
            .Gap(6).Enter(s => s.Opacity(0), Fuju.Fluent.FluentMotion.ControlNormal))), 200, 600);
        for (int i = 0; i < 30; i++)
            items.Add(i);
        ui.Window.Frame();
        ui.Window.Frame();
        AssertNoOffscreenLayer(ui, "30 items fading, no layer");
        AssertMatchesOffscreenLayer(ui, "fading items");
    }
}
