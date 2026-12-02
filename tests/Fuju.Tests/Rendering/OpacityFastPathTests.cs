using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Styling;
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

    public TestContext TestContext { get; set; } = null!;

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
        Scene scene = ui.Scene;
        var flat = new Scene();
        ReadOnlySpan<ClipRect> clips = scene.Clips;
        for (int i = 1; i < clips.Length; i++)
            flat.AddClip(clips[i]);

        var dissolves = new Stack<int>();
        for (int i = 0; i < scene.OpCount; i++)
        {
            while (dissolves.Count > 0 && dissolves.Peek() == i)
            {
                dissolves.Pop();
                flat.PopLayer();
            }

            uint op = scene.OpAt(i);
            if (Scene.KindOf(op) == Scene.OpDissolve)
            {
                (int end, float opacity) = scene.RecordedDissolve(op);
                flat.PushLayer(new LayerOptions { Opacity = opacity });
                dissolves.Push(end);
                continue;
            }

            if ((op & Scene.CulledBit) != 0 && Scene.IsPrimitive(Scene.KindOf(op)))
                continue;
            switch (Scene.KindOf(op))
            {
                case (int)PrimitiveKind.Quad: flat.Add(scene.RecordedQuad(op)); break;
                case (int)PrimitiveKind.MonoSprite: flat.Add(scene.RecordedMonoSprite(op)); break;
                case (int)PrimitiveKind.Shadow: flat.Add(scene.RecordedShadow(op)); break;
                case (int)PrimitiveKind.Underline: flat.Add(scene.RecordedUnderline(op)); break;
                case (int)PrimitiveKind.PolySprite: flat.Add(scene.RecordedPolySprite(op)); break;
                case (int)PrimitiveKind.Path:
                {
                    PathFill path = scene.RecordedPath(op);
                    flat.Add(path, scene.PiecesOf(path), scene.VerticesOf(path));
                    break;
                }

                case Scene.OpLayerPush: flat.PushLayer(scene.RecordedLayer(op)); break;
                case Scene.OpLayerPop: flat.PopLayer(); break;
            }
        }

        while (dissolves.Count > 0)
        {
            dissolves.Pop();
            flat.PopLayer();
        }

        flat.Finish();
        if (expectDissolvedLayer)
        {
            Assert.IsGreaterThan(0, flat.LayerComposites.Length, what + ": reference must produce an offscreen composite");
            Assert.IsGreaterThan(1, flat.Layers.Length, what + ": reference must open an offscreen layer");
        }

        Image capture = ui.Renderer.Capture();
        byte[] reference = new byte[capture.Bytes.Length];
        ui.Renderer.RenderToPixels(flat, new PixelSize(capture.Width, capture.Height), ui.Renderer.LastClear, reference);
        AssertSamePixelsWithinTolerance(reference, capture.Bytes, capture.Width, tolerance, what);
    }

    private static void AssertSamePixelsWithinTolerance(byte[] expected, byte[] actual, int width, int tolerance, string what)
    {
        Assert.AreEqual(expected.Length, actual.Length, what + ": pixel buffer length mismatch");
        for (int i = 0; i < expected.Length; i++)
        {
            if (Math.Abs(expected[i] - actual[i]) > tolerance)
            {
                int pixel = i / 4;
                int channel = i % 4;
                int x = pixel % width;
                int y = pixel / width;
                Assert.Fail($"{what}: pixel ({x}, {y}) channel {channel} differed by more than {tolerance}: expected {expected[i]}, got {actual[i]}");
            }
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

    private static long Allocated(Action step)
    {
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                step();
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        return bytes;
    }

    // ---- Single-primitive fast path: no offscreen layer and <= 1/channel pixel equivalence ----

    [TestMethod]
    [DataRow(1f, 0.5f)]
    [DataRow(1.5f, 0.7f)]
    [DataRow(2f, 0.25f)]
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
    public void SingleQuadWithBaseAlphaAndBorderOnlyQuadDissolveWithoutLayer()
    {
        Color translucentFill = Color.Rgba(220, 40, 40, 180);
        using Harness fillUi = Harness.Open(
            () => Column(Stack().Width(40).Height(30).Background(translucentFill).CornerRadius(4).Opacity(0.5f))
                .Padding(10).Background(CanvasBack),
            width: 100, height: 80);

        AssertNoOffscreenLayer(fillUi, "translucent single quad");
        Assert.AreEqual(2, fillUi.Scene.Quads.Length);
        Assert.AreEqual(translucentFill.A * 0.5f, fillUi.Scene.Quads[1].Background.A, 1e-5f);
        AssertMatchesOffscreenLayer(fillUi, "translucent single quad", tolerance: 1);

        Color borderColor = Color.Rgba(220, 40, 40, 200);
        using Harness borderUi = Harness.Open(
            () => Column(Stack().Width(40).Height(30).Border(4, borderColor).CornerRadius(5).Opacity(0.45f))
                .Padding(10).Background(CanvasBack),
            width: 100, height: 80);

        AssertNoOffscreenLayer(borderUi, "border-only quad");
        Assert.AreEqual(2, borderUi.Scene.Quads.Length);
        Assert.AreEqual(0f, borderUi.Scene.Quads[1].Background.A, 1e-6f);
        Assert.AreEqual(borderColor.A * 0.45f, borderUi.Scene.Quads[1].BorderColor.A, 1e-5f);
        AssertMatchesOffscreenLayer(borderUi, "border-only quad", tolerance: 1);
    }

    [TestMethod]
    public void SingleTextGlyphAndNonOverlappingGlyphsDissolveAndMatchOffscreenLayer()
    {
        using Harness singleGlyph = Harness.Open(
            () => Column(Text("A").FontSize(20).Color(Red).Opacity(0.5f)).Padding(10).Background(CanvasBack),
            width: 100, height: 80, scale: 2);

        AssertNoOffscreenLayer(singleGlyph, "single glyph");
        Assert.AreEqual(1, singleGlyph.Scene.MonoSprites.Length);
        Assert.AreEqual(0.5f, singleGlyph.Scene.MonoSprites[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(singleGlyph, "single glyph", tolerance: 1);

        using Harness textRun = Harness.Open(
            () => Column(Text("Hello").FontSize(20).Color(Red).Opacity(0.4f)).Padding(10).Background(CanvasBack),
            width: 160, height: 80);

        AssertNoOffscreenLayer(textRun, "non-overlapping text run");
        Assert.AreEqual(5, textRun.Scene.MonoSprites.Length);
        AssertMatchesOffscreenLayer(textRun, "non-overlapping text run", tolerance: 1);
    }

    [TestMethod]
    public void SingleIconAndVectorPathFillAndStrokeDissolveAndMatchOffscreenLayer()
    {
        using Harness iconUi = Harness.Open(
            () => Column(Icon(Glyphs.Add).Width(20).Height(20).Color(Blue).Opacity(0.35f))
                .Padding(10).Background(CanvasBack),
            width: 100, height: 80, scale: 2);

        AssertNoOffscreenLayer(iconUi, "single icon");
        Assert.AreEqual(1, iconUi.Scene.PathFills.Length);
        Assert.AreEqual(0.35f, iconUi.Scene.PathFills[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(iconUi, "single icon", tolerance: 1);

        using Harness fillPathUi = Harness.Open(
            () => Column(new PaintNode(40, 40, c => c.FillPath(SquarePath, new Point(6, 6), 2, Red)).Opacity(0.6f))
                .Padding(8).Background(CanvasBack),
            width: 100, height: 80);

        AssertNoOffscreenLayer(fillPathUi, "single filled path");
        Assert.AreEqual(1, fillPathUi.Scene.PathFills.Length);
        Assert.AreEqual(0.6f, fillPathUi.Scene.PathFills[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(fillPathUi, "single filled path", tolerance: 1);

        using Harness strokePathUi = Harness.Open(
            () => Column(new PaintNode(48, 48, c => c.StrokePath(SquarePath, new Point(10, 10), 2, Green, 2f, StrokeJoin.Round, StrokeCap.Round)).Opacity(0.5f))
                .Padding(8).Background(CanvasBack),
            width: 100, height: 80);

        AssertNoOffscreenLayer(strokePathUi, "single stroked path");
        Assert.AreEqual(1, strokePathUi.Scene.PathFills.Length);
        Assert.AreEqual(0.5f, strokePathUi.Scene.PathFills[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(strokePathUi, "single stroked path", tolerance: 1);
    }

    [TestMethod]
    public void SingleImageAndColorGlyphPolySpriteDissolveAndMatchOffscreenLayer()
    {
        ImageSource img = ImageSource.FromBytes(FakeImageDecoder.Encode(16, 16, Color.Rgba(200, 60, 40, 200)), "opacity-color-img");
        using Harness imageUi = Harness.Open(
            () => Column(Image(img).Width(24).Height(24).CornerRadius(4).Opacity(0.5f)).Padding(8).Background(CanvasBack),
            width: 100, height: 80);
        imageUi.PumpUntil(() => imageUi.All<ImageNode>().TrueForAll(n => n.LoadState == ImageLoadState.Loaded));

        AssertNoOffscreenLayer(imageUi, "single colour image");
        Assert.AreEqual(1, imageUi.Scene.PolySprites.Length);
        Assert.AreEqual(0.5f, imageUi.Scene.PolySprites[0].Tint.A, 1e-6f);
        AssertMatchesOffscreenLayer(imageUi, "single colour image", tolerance: 1);

        ImageSource monoImg = ImageSource.FromBytes(FakeImageDecoder.Encode(16, 16, Color.White), "opacity-mono-img");
        using Harness monoImageUi = Harness.Open(
            () => Column(Image(monoImg).Monochrome().Width(24).Height(24).Opacity(0.55f)).Padding(8).Foreground(Green).Background(CanvasBack),
            width: 100, height: 80);
        monoImageUi.PumpUntil(() => monoImageUi.All<ImageNode>().TrueForAll(n => n.LoadState == ImageLoadState.Loaded));

        AssertNoOffscreenLayer(monoImageUi, "single monochrome image");
        Assert.AreEqual(1, monoImageUi.Scene.PolySprites.Length);
        Assert.AreEqual(0.55f, monoImageUi.Scene.PolySprites[0].Tint.A, 1e-6f);
        AssertMatchesOffscreenLayer(monoImageUi, "single monochrome image", tolerance: 1);

        using Harness emojiUi = Harness.Open(
            () => Column(Text("\U0001F600").FontSize(24).Opacity(0.45f)).Padding(10).Background(CanvasBack),
            width: 100, height: 80, scale: 2,
            configure: p => ((TestTextSystem)p.TextSystem).ColorGlyphs = true);

        AssertNoOffscreenLayer(emojiUi, "single colour glyph emoji");
        Assert.AreEqual(1, emojiUi.Scene.PolySprites.Length);
        Assert.AreEqual(0.45f, emojiUi.Scene.PolySprites[0].Tint.A, 1e-6f);
        AssertMatchesOffscreenLayer(emojiUi, "single colour glyph emoji", tolerance: 1);
    }

    [TestMethod]
    public void SingleDropAndInsetShadowDissolveAndMatchOffscreenLayer()
    {
        using Harness dropUi = Harness.Open(
            () => Column(Stack().Width(40).Height(30).Elevation(FluentElevation.Card).Opacity(0.5f))
                .Padding(16).Background(Color.Rgb(240, 240, 245)),
            width: 120, height: 100);

        AssertNoOffscreenLayer(dropUi, "single drop shadow");
        Assert.AreEqual(1, dropUi.Scene.Shadows.Length);
        AssertMatchesOffscreenLayer(dropUi, "single drop shadow", tolerance: 1);

        using Harness insetUi = Harness.Open(
            () => Column(new PaintNode(50, 40, static c =>
            {
                var shadow = new BoxShadow(0, 0, 4, 2, Color.Rgb(20, 20, 40), Inset: true);
                c.DrawShadow(new Rect(4, 4, 40, 30), new CornerRadii(5), in shadow);
            }).Opacity(0.5f))
                .Padding(10).Background(Color.Rgb(240, 240, 245)),
            width: 120, height: 100);

        AssertNoOffscreenLayer(insetUi, "single inset shadow");
        Assert.AreEqual(1, insetUi.Scene.Shadows.Length);
        Assert.AreEqual(0.5f, insetUi.Scene.Shadows[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(insetUi, "single inset shadow", tolerance: 1);
    }

    [TestMethod]
    public void SingleStraightAndWavyUnderlineDissolveAndMatchOffscreenLayer()
    {
        using Harness straightUi = Harness.Open(
            () => Column(new PaintNode(70, 30, c => c.DrawUnderline(4, 12, 56, 3, Red, wavy: false)).Opacity(0.55f))
                .Padding(8).Background(CanvasBack),
            width: 120, height: 80);

        AssertNoOffscreenLayer(straightUi, "single straight underline");
        Assert.AreEqual(1, straightUi.Scene.Underlines.Length);
        Assert.AreEqual(0.55f, straightUi.Scene.Underlines[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(straightUi, "single straight underline", tolerance: 1);

        using Harness wavyUi = Harness.Open(
            () => Column(new PaintNode(70, 30, c => c.DrawUnderline(4, 14, 54, 2, Blue, wavy: true)).Opacity(0.5f))
                .Padding(8).Background(CanvasBack),
            width: 120, height: 80);

        AssertNoOffscreenLayer(wavyUi, "single wavy underline");
        Assert.AreEqual(1, wavyUi.Scene.Underlines.Length);
        Assert.AreEqual(0.5f, wavyUi.Scene.Underlines[0].Color.A, 1e-6f);
        AssertMatchesOffscreenLayer(wavyUi, "single wavy underline", tolerance: 1);
    }

    [TestMethod]
    public void ClippedSinglePrimitiveDissolvesAndMatchesOffscreenLayer()
    {
        using Harness ui = Harness.Open(
            () => Column(Stack().Width(40).Height(30).Background(Red).CornerRadius(6).Clip().Opacity(0.5f))
                .Padding(10).Background(CanvasBack),
            width: 100, height: 80, scale: 2);

        AssertNoOffscreenLayer(ui, "clipped single quad");
        AssertMatchesOffscreenLayer(ui, "clipped single quad", tolerance: 1);
    }

    // ---- Safe fallback to offscreen layer (no alpha double-blending or compositing mismatch) ----

    [TestMethod]
    public void BackgroundWithOverlappingBorderFallsBackToOffscreenLayerWithoutBleedThrough()
    {
        Color fill = Color.Rgb(240, 0, 0);
        Color border = Color.Rgba(0, 0, 240, 128);
        using Harness ui = Harness.Open(
            () => Column(Stack().Width(40).Height(30).Background(fill).Border(4, border).Opacity(0.5f))
                .Padding(10).Background(Color.Black),
            width: 100, height: 80);

        AssertHasOffscreenLayer(ui, "background + overlapping border");
        Assert.AreEqual(1, ui.Scene.LayerComposites.Length);

        // Verify a naive unlayered quad with halved background & border alphas would bleed red into the border.
        Image actual = ui.Renderer.Capture();
        var wrongFlat = new Scene();
        wrongFlat.Add(new Quad { Bounds = new Rect(0, 0, 100, 80), Background = Color.Black });
        wrongFlat.Add(new Quad
        {
            Bounds = new Rect(10, 10, 40, 30),
            Background = fill.WithAlpha(fill.A * 0.5f),
            BorderColor = border.WithAlpha(border.A * 0.5f),
            BorderWidths = new Edges(4),
        });
        wrongFlat.Finish();
        byte[] wrongPixels = new byte[actual.Bytes.Length];
        ui.Renderer.RenderToPixels(wrongFlat, new PixelSize(actual.Width, actual.Height), ui.Renderer.LastClear, wrongPixels);

        int borderRedOffset = (12 * actual.Width + 12) * 4;
        int bleedDelta = Math.Abs(actual.Bytes[borderRedOffset] - wrongPixels[borderRedOffset]);
        Assert.IsGreaterThan(20, bleedDelta, "offscreen layer must avoid background bleed-through in overlapping border");
    }

    [TestMethod]
    public void BackgroundInsideBorderAndFocusVisualFallBackToOffscreenLayer()
    {
        using Harness insideBorderUi = Harness.Open(
            () => Column(
                Stack().Width(40).Height(30).Background(Red).Border(3, Color.Rgba(30, 60, 200, 128))
                    .Style(new Style().BackgroundInsideBorder()).Opacity(0.5f))
                .Padding(10),
            width: 100, height: 80);

        AssertHasOffscreenLayer(insideBorderUi, "BackgroundInsideBorder with background + border");

        using Harness focusUi = Harness.Open(
            () => Column(
                Stack().Width(40).Height(30).Background(Red).Focusable()
                    .FocusVisible(static s => s.FocusVisual()).Opacity(0.5f))
                .Padding(16),
            width: 100, height: 80);

        AssertNoOffscreenLayer(focusUi, "unfocused background box");
        focusUi.Window.Tab();
        focusUi.Settle();
        Assert.IsNotNull(focusUi.Host.FocusedNode, "focus must arrive on the focusable box");
        AssertHasOffscreenLayer(focusUi, "FocusVisible ring over background");
    }

    [TestMethod]
    public void OverlappingChildrenAndBackgroundWithChildFallBackToOffscreenLayer()
    {
        using Harness childrenUi = Harness.Open(
            () => Column(
                Stack(
                    Stack().Width(30).Height(30).Background(Red),
                    Stack().Width(20).Height(20).Background(Blue))
                    .Opacity(0.5f))
                .Padding(10).Background(Color.Black),
            width: 100, height: 80);

        AssertHasOffscreenLayer(childrenUi, "overlapping children");
        // At (15, 15) the opaque blue child (30, 60, 200) covers red before compositing over black at 0.5 -> (15, 30, 100).
        Image pixels = childrenUi.Renderer.Capture();
        int redAtOverlap = pixels.Bytes[(15 * pixels.Width + 15) * 4];
        Assert.AreEqual(15, redAtOverlap, 1, "back child must not bleed through opaque front child");

        using Harness bgChildUi = Harness.Open(
            () => Column(
                Stack(Stack().Width(16).Height(16).Background(Blue)).Padding(4).Background(Red).Opacity(0.5f))
                .Padding(10),
            width: 100, height: 80);

        AssertHasOffscreenLayer(bgChildUi, "background under child");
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

    // ---- Retained-paint replay and layout transitions ----

    [TestMethod]
    public void OpacityTransitionsMatchFullRepaintAndPreserveOriginalAlphaOnReturnToOne()
    {
        var opacity = new Signal<float>(1f);
        using Harness ui = Harness.Open(
            () => Column(
                Row(
                    Text("Keep").FontSize(16).Color(Blue),
                    Stack().Width(20).Height(20).Background(Red))
                    .Gap(20).Opacity(() => opacity.Value))
                .Padding(10).Background(CanvasBack),
            width: 200, height: 80);

        AssertNoOffscreenLayer(ui, "initial 1.0");
        Assert.AreEqual(1f, ui.Scene.Quads[1].Background.A, 1e-6f);

        float[] sequence = [0.5f, 0.2f, 1f, 0f, 0.4f, 0.6f, 1f];
        bool prevVisible = true;
        for (int i = 0; i < sequence.Length; i++)
        {
            float value = sequence[i];
            opacity.Value = value;
            ui.Settle();

            string label = $"opacity {value} (step {i})";
            AssertNoOffscreenLayer(ui, label);
            if (value > 0f && value < 1f)
            {
                if (prevVisible)
                    Assert.IsGreaterThan(0, ui.Host.PaintContext!.ReplayedNodes, label + ": children should replay");
                AssertMatchesOffscreenLayer(ui, label, tolerance: 1);
            }
            else if (value == 0f)
            {
                Assert.AreEqual(1, ui.Scene.Quads.Length, label + ": faded subtree draws nothing at 0 opacity");
                Assert.AreEqual(0, ui.Scene.MonoSprites.Length);
            }
            else
            {
                if (prevVisible)
                    Assert.IsGreaterThan(0, ui.Host.PaintContext!.ReplayedNodes, label + ": restored children replay");
                Assert.AreEqual(1f, ui.Scene.Quads[1].Background.A, 1e-6f, label + ": record kept original alpha");
            }

            AssertSameAsFullRepaint(ui, label);
            prevVisible = value > 0f;
        }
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
    public void ReplayedDissolvedChildInsideChangingParentAndScrollMatchesFullRepaint()
    {
        var parentOpacity = new Signal<float>(1f);
        using Harness nestedUi = Harness.Open(
            () => Column(
                Column(Stack().Width(24).Height(20).Background(Red).Opacity(0.5f))
                    .Padding(8).Opacity(() => parentOpacity.Value))
                .Padding(10).Background(CanvasBack),
            width: 120, height: 90);

        float[] parentValues = [0.6f, 0.3f, 1f];
        for (int i = 0; i < parentValues.Length; i++)
        {
            float p = parentValues[i];
            parentOpacity.Value = p;
            nestedUi.Settle();

            string label = $"parent opacity {p}";
            Assert.IsGreaterThan(0, nestedUi.Host.PaintContext!.ReplayedNodes, label + ": dissolved child replays");
            if (p < 1f)
                Assert.AreEqual(1, nestedUi.Scene.LayerComposites.Length, label + ": parent stays a layer due to inner dissolved child");
            else
                AssertNoOffscreenLayer(nestedUi, label);
            AssertMatchesOffscreenLayer(nestedUi, label, tolerance: 1);
            AssertSameAsFullRepaint(nestedUi, label);
        }

        var scroll = new RetainedPaintTests.ScrollBox();
        using Harness scrollUi = Harness.Open(
            () =>
            {
                scroll.Add(Column(
                    Stack().Width(40).Height(24).Background(Red).Opacity(0.5f),
                    Row(Icon(Glyphs.Add), Text("Ok").FontSize(14).Color(Blue)).Gap(12).Opacity(0.4f))
                    .Gap(10));
                return Column(Stack(scroll).Clip().Width(140).Height(90)).Padding(8).Background(CanvasBack);
            },
            width: 180, height: 120);

        float[] offsets = [0f, 180f, 16f, 0f];
        for (int i = 0; i < offsets.Length; i++)
        {
            scroll.Offset = offsets[i];
            scrollUi.Settle();

            string label = $"scroll offset {offsets[i]}";
            AssertNoOffscreenLayer(scrollUi, label);
            AssertMatchesOffscreenLayer(scrollUi, label, tolerance: 1, expectDissolvedLayer: offsets[i] < 180f);
            AssertSameAsFullRepaint(scrollUi, label);
        }
    }

    private static Quad FindBorderOnlyQuad(Scene scene)
    {
        foreach (Quad q in scene.Quads)
        {
            if (q.Background.A == 0f && q.BorderWidths != default)
                return q;
        }

        throw new AssertFailedException("Expected a border-only quad.");
    }

    [TestMethod]
    public void RightToLeftMirroredLayoutDissolvesAndMatchesFullRepaintAndOffscreenLayer()
    {
        using Harness ui = Harness.Open(
            () => Column(
                Row(
                    Icon(Glyphs.ChevronStart).Width(16).Height(16).Color(Red),
                    Text("Abc").FontSize(16).Color(Blue))
                    .Gap(20).Opacity(0.5f),
                Stack().Width(30).Height(20).Border(new Insets(4, 0, 0, 0), Green)
                    .CornerRadius(RelativeCornerRadii.Start(6)).Opacity(0.5f),
                Stack().Width(30).Height(20).Background(Red).Border(new Insets(4, 0, 0, 0), Blue).Opacity(0.5f))
                .Gap(8).Padding(10).Background(CanvasBack),
            width: 200, height: 140);

        Assert.AreEqual(1, ui.Scene.LayerComposites.Length, "LTR initial: only background+border needs an offscreen layer");
        Assert.IsLessThan(ui.Scene.MonoSprites[0].Bounds.X, ui.Scene.PathFills[0].Bounds.X, "LTR: icon precedes text");
        Quad ltrBorderOnly = FindBorderOnlyQuad(ui.Scene);
        Assert.AreEqual(new Edges(4, 0, 0, 0), ltrBorderOnly.BorderWidths);
        Assert.AreEqual(new CornerRadii(6, 0, 0, 6), ltrBorderOnly.CornerRadii);
        AssertMatchesOffscreenLayer(ui, "LTR initial", tolerance: 1);
        AssertSameAsFullRepaint(ui, "LTR initial");

        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.LayerComposites.Length, "RTL switch");
        Assert.IsGreaterThan(ui.Scene.MonoSprites[0].Bounds.X, ui.Scene.PathFills[0].Bounds.X, "RTL: icon mirrors right of text");
        Quad rtlBorderOnly = FindBorderOnlyQuad(ui.Scene);
        Assert.AreEqual(new Edges(0, 0, 4, 0), rtlBorderOnly.BorderWidths);
        Assert.AreEqual(new CornerRadii(0, 6, 6, 0), rtlBorderOnly.CornerRadii);
        AssertMatchesOffscreenLayer(ui, "RTL switch", tolerance: 1);
        AssertSameAsFullRepaint(ui, "RTL switch");

        ui.Host.Direction = LayoutDirection.LeftToRight;
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.LayerComposites.Length, "LTR restored");
        Assert.IsLessThan(ui.Scene.MonoSprites[0].Bounds.X, ui.Scene.PathFills[0].Bounds.X, "LTR restored: icon precedes text");
        Quad restoredBorderOnly = FindBorderOnlyQuad(ui.Scene);
        Assert.AreEqual(new Edges(4, 0, 0, 0), restoredBorderOnly.BorderWidths);
        Assert.AreEqual(new CornerRadii(6, 0, 0, 6), restoredBorderOnly.CornerRadii);
        AssertMatchesOffscreenLayer(ui, "LTR restored", tolerance: 1);
        AssertSameAsFullRepaint(ui, "LTR restored");
    }

    // ---- Zero allocations on steady frames ----

    [TestMethod]
    public void SteadyDissolvedOpacityFramesAllocateZeroBytes()
    {
        var opacity = new Signal<float>(0.5f);
        using Harness ui = Harness.Open(
            () => Column(
                Row(
                    Stack().Width(18).Height(18).Background(Red).CornerRadius(4),
                    Icon(Glyphs.Add).Width(16).Height(16).Color(Blue),
                    Text("Steady").FontSize(16).Color(Green),
                    new PaintNode(40, 24, static c => c.DrawUnderline(2, 10, 32, 2, Red, wavy: true)),
                    new PaintNode(30, 30, static c =>
                    {
                        var shadow = new BoxShadow(0, 2, 4, 0, Color.Rgb(10, 10, 30));
                        c.DrawShadow(new Rect(4, 4, 20, 16), new CornerRadii(3), in shadow);
                    }))
                    .Gap(16).Opacity(() => opacity.Value))
                .Padding(12).Background(CanvasBack),
            width: 320, height: 100);

        AssertNoOffscreenLayer(ui, "steady multi-primitive dissolved fade");
        int n = 0;
        long bytes = Allocated(() =>
        {
            opacity.Value = 0.2f + ((n++ % 7) * 0.1f);
            ui.Settle();
        });

        TestContext.WriteLine($"steady dissolved fade across all primitive kinds: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void SteadyAlternatingFastAndSlowPathFramesAllocateZeroBytes()
    {
        bool overlap = false;
        var node = new PaintNode(60, 40, c =>
        {
            c.FillRect(new Rect(4, 4, 24, 24), Red);
            if (overlap)
                c.FillRect(new Rect(14, 10, 24, 24), Blue);
        });

        using Harness ui = Harness.Open(
            () => Column(node.Opacity(0.5f)).Padding(10).Background(CanvasBack),
            width: 120, height: 80);

        long bytes = Allocated(() =>
        {
            overlap = !overlap;
            node.Repaint();
            ui.Settle();
        });

        TestContext.WriteLine($"steady fast/slow path alternating frames: {bytes} bytes");
        Assert.AreEqual(0, bytes);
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
