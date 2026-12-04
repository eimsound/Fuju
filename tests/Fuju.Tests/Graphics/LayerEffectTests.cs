using System.Numerics;
using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Core 2D layer effect chain behaviour: reach propagation across passes, input validation, replay and content
/// identity hashing, zero per-frame allocations, software fallback rendering, and animation velocity reporting.
/// </summary>
[TestClass]
public sealed class LayerEffectTests
{
    private static readonly EffectShader SampleShader = new(
        EffectShader.CurrentContract,
        "fn fuju_effect(input: EffectInput) -> vec4<f32> { return fuju_input0(input.position) + fuju_param(0); }"u8,
        [], []);

    private static readonly EffectShader ProceduralShader = new(
        EffectShader.CurrentContract,
        "fn fuju_effect(input: EffectInput) -> vec4<f32> { return fuju_param(0); }"u8,
        [], []);

    [TestMethod]
    public void SingleBlurReachMatchesGaussianMargin()
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect([EffectPass.Blur(6, EffectSource.Backdrop)]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(20, 20, 80, 60) },
        });
        scene.PopLayer();
        scene.Finish();

        Assert.AreEqual(1, scene.LayerEffects.Length);
        ref readonly LayerEffectData data = ref scene.LayerEffects[0];
        Assert.IsTrue(data.ReadsBackdrop);
        Assert.IsFalse(data.HasCustomShader);
        Assert.AreEqual(LayerComposite.ComputeBlurReach(6), data.BackdropReach);
        Assert.AreEqual(data.BackdropReach, scene.LayerComposites[0].BackdropReach);
    }

    [TestMethod]
    public void CustomShaderReachEqualsSampleReach()
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect([EffectPass.Shader(SampleShader, input0: EffectSource.Backdrop, sampleReach: 12)]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(20, 20, 80, 60) },
        });
        scene.PopLayer();
        scene.Finish();

        ref readonly LayerEffectData data = ref scene.LayerEffects[0];
        Assert.IsTrue(data.ReadsBackdrop);
        Assert.IsTrue(data.HasCustomShader);
        Assert.AreEqual(12f, data.BackdropReach);
        Assert.AreEqual(12f, scene.LayerComposites[0].BackdropReach);
    }

    [TestMethod]
    public void MultiPassReachPropagatesBackwardsAcrossChain()
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect(
            [
                EffectPass.Blur(4, EffectSource.Backdrop),
                EffectPass.Shader(SampleShader, paramCount: 1, input0: EffectSource.Previous, sampleReach: 10),
            ],
            [Vector4.Zero]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(30, 30, 100, 80) },
        });
        scene.PopLayer();
        scene.Finish();

        ref readonly LayerEffectData data = ref scene.LayerEffects[0];
        ReadOnlySpan<SceneEffectPass> passes = scene.EffectPasses.Slice(data.PassStart, data.PassCount);
        Assert.AreEqual(2, passes.Length);
        Assert.AreEqual(10f, passes[0].OutputMargin);
        Assert.AreEqual(LayerComposite.ComputeBlurReach(4) + 10f, data.BackdropReach);
    }

    [TestMethod]
    public void ZeroBlurReadsBackdropWithZeroReach()
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect([EffectPass.Blur(0, EffectSource.Backdrop)]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(10, 10, 40, 40) },
        });
        scene.PopLayer();
        scene.Finish();

        ref readonly LayerEffectData data = ref scene.LayerEffects[0];
        Assert.IsTrue(data.ReadsBackdrop);
        Assert.AreEqual(0f, data.BackdropReach);
        Assert.AreEqual(1, scene.LayerComposites.Length);
    }

    [TestMethod]
    public void ProceduralShaderWithEmptyContentEmitsComposite()
    {
        var scene = new Scene();
        uint effect = scene.AddLayerEffect([EffectPass.Shader(ProceduralShader, paramCount: 1)], [Vector4.One]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(10, 10, 40, 40), CornerRadii = new CornerRadii(6) },
        });
        scene.PopLayer();
        scene.Finish();

        Assert.AreEqual(1, scene.LayerComposites.Length);
        Assert.IsFalse(scene.LayerEffects[0].ReadsBackdrop);
        Assert.IsTrue(scene.LayerEffects[0].HasCustomShader);
        Assert.AreNotEqual(0u, scene.LayerComposites[0].Flags & LayerComposite.ShapeFlag);
    }

    [TestMethod]
    public void InvalidEffectDefinitionsThrowAndLeaveSceneClean()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new EffectShader(0, [], [], []));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Blur(-1, EffectSource.Backdrop));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Blur(float.NaN, EffectSource.Backdrop));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Blur(float.PositiveInfinity, EffectSource.Backdrop));
        Assert.ThrowsExactly<ArgumentException>(() => EffectPass.Blur(4, EffectSource.None));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Shader(SampleShader, paramOffset: -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Shader(SampleShader, paramCount: EffectPass.MaxParameters + 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Shader(SampleShader, sampleReach: -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Shader(SampleShader, sampleReach: float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectPass.Shader(SampleShader, scaleDivisor: 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EffectSource.Pass(EffectPass.MaxPasses));

        var scene = new Scene();
        Assert.ThrowsExactly<ArgumentException>(() => scene.AddLayerEffect([]));
        EffectPass[] tooMany = new EffectPass[EffectPass.MaxPasses + 1];
        for (int i = 0; i < tooMany.Length; i++)
            tooMany[i] = EffectPass.Blur(2, EffectSource.Backdrop);
        Assert.ThrowsExactly<ArgumentException>(() => scene.AddLayerEffect(tooMany));
        Assert.ThrowsExactly<ArgumentException>(() => scene.AddLayerEffect([EffectPass.Shader(SampleShader, input0: EffectSource.Previous)]));
        Assert.ThrowsExactly<ArgumentException>(() => scene.AddLayerEffect([EffectPass.Shader(SampleShader, input0: EffectSource.Pass(1)), EffectPass.Shader(ProceduralShader)]));
        Assert.ThrowsExactly<ArgumentException>(() => scene.AddLayerEffect([EffectPass.Composite(EffectSource.Content, EffectSource.Backdrop), EffectPass.Blur(2, EffectSource.Backdrop)]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => scene.AddLayerEffect([EffectPass.Shader(SampleShader, paramCount: 2)], [Vector4.Zero]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => scene.AddLayerEffect([EffectPass.Blur(2, EffectSource.Backdrop)], logicalScale: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => scene.AddLayerEffect([EffectPass.Blur(2, EffectSource.Backdrop)], logicalScale: float.NaN));

        // Failed AddLayerEffect calls must leave scene state untouched.
        Assert.AreEqual(0, scene.LayerEffects.Length);
        uint ok = scene.AddLayerEffect([EffectPass.Blur(2, EffectSource.Backdrop)]);
        Assert.AreEqual(1u, ok);
        scene.Finish();
    }

    [TestMethod]
    public void ReplayedEffectPreservesIdAndParameterChangesCauseDamage()
    {
        var effectCanvas = new EffectOverlayNode(new Vector4(0.1f, 0.2f, 0.3f, 1)) { BoundsSize = new Size(80, 40) };
        StackLayout sibling = Stack().Width(20).Height(20).Background(Color.Rgb(255, 0, 0));
        StackLayout root = Stack(
                Row(
                    Stack(
                        Stack().Width(120).Height(80).Background(Color.Rgb(200, 200, 200)),
                        effectCanvas),
                    sibling))
            .Width(200).Height(120);

        using var ui = Harness.Open(() => root);
        ui.Settle();
        Scene first = ui.Scene;
        Assert.AreEqual(1, first.LayerComposites.Length);
        ulong firstId = PrimitiveIds.Of(in first.LayerComposites[0], first);

        var damage = new DamageTracker();
        var surface = new PixelSize(200, 120);
        Assert.AreEqual(DamageKind.Full, damage.Compute(first, surface, Color.White));

        // Repainting only the far sibling must replay the effect node cleanly with the exact same content id.
        sibling.BackgroundColor = Color.Rgb(0, 0, 255);
        ui.Settle();
        Scene replayed = ui.Scene;
        Assert.AreEqual(1, replayed.LayerComposites.Length);
        ulong replayedId = PrimitiveIds.Of(in replayed.LayerComposites[0], replayed);
        Assert.AreEqual(firstId, replayedId);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(replayed, surface, Color.White));

        // Changing a parameter of the effect node changes its PrimitiveIds hash and produces partial damage.
        effectCanvas.Param = new Vector4(0.9f, 0.2f, 0.3f, 1);
        ui.Settle();
        Scene updated = ui.Scene;
        Assert.AreEqual(1, updated.LayerComposites.Length);
        ulong updatedId = PrimitiveIds.Of(in updated.LayerComposites[0], updated);
        Assert.AreNotEqual(firstId, updatedId);
        Assert.AreEqual(DamageKind.Partial, damage.Compute(updated, surface, Color.White));
        bool coversEffect = false;
        foreach (PixelRect rect in damage.Rects)
            coversEffect |= rect.Intersects(new PixelRect(0, 0, 80, 40));
        Assert.IsTrue(coversEffect);
    }

    [TestMethod]
    public void WarmFrameWithEffectChainAllocatesNothing()
    {
        var scene = new Scene();
        var renderer = new SoftwareRenderer();
        var surface = new PixelSize(128, 96);
        renderer.Resize(surface);
        EffectPass[] passes = [EffectPass.Blur(4, EffectSource.Backdrop)];
        Vector4[] emptyParams = [];

        void Frame(float offset)
        {
            scene.Clear();
            scene.Add(new Quad { Bounds = new Rect(0, 0, 64 + offset, 96), Background = Color.Rgb(220, 40, 40) });
            scene.Add(new Quad { Bounds = new Rect(64 + offset, 0, 64 - offset, 96), Background = Color.Rgb(40, 40, 220) });
            uint effect = scene.AddLayerEffect(passes, emptyParams);
            scene.PushLayer(new LayerOptions
            {
                Opacity = 1,
                Effect = effect,
                HasShape = true,
                Shape = new ClipRect { Bounds = new Rect(20, 16, 88, 64), CornerRadii = new CornerRadii(6) },
            });
            scene.Add(new Quad { Bounds = new Rect(20, 16, 88, 64), Background = new Color(1, 1, 1, 0.25f) });
            scene.PopLayer();
            scene.Finish();
            renderer.Render(scene, Color.White);
        }

        // Warm up buffers, pooled targets, and interface dispatch caches before measuring.
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 8; i++)
                Frame(i % 2);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (pass == 1)
                Assert.AreEqual(0, allocated);
        }
    }

    [TestMethod]
    public void SoftwareRendererBlursBackdropAndContentAndFallsBackGracefully()
    {
        using var software = new SoftwareRenderer();
        Assert.IsFalse(software.SupportsEffect(SampleShader));
        var context = new PaintContext(null!, renderer: software);
        Assert.IsFalse(context.Supports(SampleShader));

        byte[] pixels = new byte[64 * 64 * 4];
        static (byte R, byte G, byte B, byte A) At(byte[] buf, int x, int y)
        {
            int i = (y * 64 + x) * 4;
            return (buf[i], buf[i + 1], buf[i + 2], buf[i + 3]);
        }

        // 1. Backdrop blur softens sharp split edge at x=32.
        var backdropScene = new Scene();
        backdropScene.Add(new Quad { Bounds = new Rect(0, 0, 32, 64), Background = Color.Rgb(255, 0, 0) });
        backdropScene.Add(new Quad { Bounds = new Rect(32, 0, 32, 64), Background = Color.Rgb(0, 0, 255) });
        uint blurBackdrop = backdropScene.AddLayerEffect([EffectPass.Blur(4, EffectSource.Backdrop)]);
        backdropScene.PushLayer(new LayerOptions { Opacity = 1, Effect = blurBackdrop, HasShape = true, Shape = new ClipRect { Bounds = new Rect(12, 12, 40, 40) } });
        backdropScene.PopLayer();
        backdropScene.Finish();
        software.RenderToPixels(backdropScene, new PixelSize(64, 64), Color.Black, pixels);
        var seam = At(pixels, 32, 32);
        Assert.IsGreaterThan((byte)50, seam.R);
        Assert.IsGreaterThan((byte)50, seam.B);

        // 2. Content blur spreads sharp red square [24..40, 24..40] outside its box within [16..48, 16..48].
        var contentScene = new Scene();
        uint blurContent = contentScene.AddLayerEffect([EffectPass.Blur(4, EffectSource.Content)]);
        contentScene.PushLayer(new LayerOptions { Opacity = 1, Effect = blurContent, HasShape = true, Shape = new ClipRect { Bounds = new Rect(16, 16, 32, 32) } });
        contentScene.Add(new Quad { Bounds = new Rect(24, 24, 16, 16), Background = Color.Rgb(255, 0, 0) });
        contentScene.PopLayer();
        contentScene.Finish();
        software.RenderToPixels(contentScene, new PixelSize(64, 64), Color.Black, pixels);
        var glow = At(pixels, 20, 32);
        Assert.IsGreaterThan((byte)20, glow.R);

        // 3. Custom shader fallback WITH Blur(5, Backdrop) still falls back to built-in backdrop blur.
        var customWithBlur = new Scene();
        customWithBlur.Add(new Quad { Bounds = new Rect(0, 0, 32, 64), Background = Color.Rgb(255, 0, 0) });
        customWithBlur.Add(new Quad { Bounds = new Rect(32, 0, 32, 64), Background = Color.Rgb(0, 0, 255) });
        uint blurPlusCustom = customWithBlur.AddLayerEffect(
        [
            EffectPass.Blur(5, EffectSource.Backdrop),
            EffectPass.Shader(SampleShader, input0: EffectSource.Previous),
        ]);
        customWithBlur.PushLayer(new LayerOptions { Opacity = 1, Effect = blurPlusCustom, HasShape = true, Shape = new ClipRect { Bounds = new Rect(12, 12, 40, 40) } });
        customWithBlur.PopLayer();
        customWithBlur.Finish();
        software.RenderToPixels(customWithBlur, new PixelSize(64, 64), Color.Black, pixels);
        var fallbackSeam = At(pixels, 32, 32);
        Assert.IsGreaterThan((byte)50, fallbackSeam.R);
        Assert.IsGreaterThan((byte)50, fallbackSeam.B);

        // 4. Custom shader fallback WITHOUT Blur renders content directly over clear backdrop.
        var customNoBlur = new Scene();
        customNoBlur.Add(new Quad { Bounds = new Rect(0, 0, 64, 64), Background = Color.Rgb(0, 128, 0) });
        uint customOnly = customNoBlur.AddLayerEffect([EffectPass.Shader(ProceduralShader, paramCount: 1)], [Vector4.One]);
        customNoBlur.PushLayer(new LayerOptions { Opacity = 1, Effect = customOnly, HasShape = true, Shape = new ClipRect { Bounds = new Rect(16, 16, 32, 32) } });
        customNoBlur.Add(new Quad { Bounds = new Rect(28, 28, 8, 8), Background = Color.Rgb(255, 255, 255) });
        customNoBlur.PopLayer();
        customNoBlur.Finish();
        software.RenderToPixels(customNoBlur, new PixelSize(64, 64), Color.Black, pixels);
        var untouched = At(pixels, 20, 20);
        Assert.AreEqual(128, untouched.G);
        var contentCenter = At(pixels, 32, 32);
        Assert.AreEqual(255, contentCenter.R);
    }

    [TestMethod]
    public void AnimatedAndTrackExposeVelocityCleanly()
    {
        var clock = new AnimationClock();
        Animated<float> value = Animated.Create(0f, clock);
        Assert.AreEqual(Vector4.Zero, value.Velocity);

        _ = value.AnimateTo(100f, Spring.Default);
        clock.Advance(TimeSpan.FromMilliseconds(0));
        clock.Advance(TimeSpan.FromMilliseconds(20));
        Assert.IsTrue(value.IsRunning);
        float forwardVelocity = value.Velocity.X;
        Assert.IsGreaterThan(0f, forwardVelocity);

        // Mid-flight retargeting preserves non-zero velocity across the transition.
        _ = value.AnimateTo(0f, Spring.Default);
        Assert.AreEqual(forwardVelocity, value.Velocity.X);

        clock.Advance(TimeSpan.FromMilliseconds(40));
        // Stop zeroes velocity immediately.
        value.Stop();
        Assert.IsFalse(value.IsRunning);
        Assert.AreEqual(Vector4.Zero, value.Velocity);

        // Settling a spring clears velocity when it completes.
        _ = value.AnimateTo(50f, Spring.Default);
        clock.Advance(TimeSpan.FromMilliseconds(50));
        clock.Advance(TimeSpan.FromMilliseconds(70));
        Assert.IsGreaterThan(0f, value.Velocity.X);
        clock.Advance(TimeSpan.FromMilliseconds(3000));
        Assert.IsFalse(value.IsRunning);
        Assert.AreEqual(Vector4.Zero, value.Velocity);

        // Tweens and SnapTo keep velocity zero.
        _ = value.AnimateTo(200f, Motion.Milliseconds(100));
        clock.Advance(TimeSpan.FromMilliseconds(3010));
        clock.Advance(TimeSpan.FromMilliseconds(3040));
        Assert.AreEqual(Vector4.Zero, value.Velocity);
        value.SnapTo(10f);
        Assert.AreEqual(Vector4.Zero, value.Velocity);
    }

    private sealed class EffectOverlayNode(Vector4 param) : Node
    {
        private Vector4 _param = param;

        public Vector4 Param
        {
            get => _param;
            set
            {
                _param = value;
                InvalidatePaint();
            }
        }

        public Size BoundsSize { get; init; }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(BoundsSize);

        protected override void PaintContent(PaintContext context)
        {
            Span<Vector4> p = [_param];
            context.PushLayer(new Rect(0, 0, Size.Width, Size.Height), new CornerRadii(8),
                EffectPass.Shader(SampleShader, paramCount: 1, input0: EffectSource.Backdrop, sampleReach: 4), p);
            context.PopLayer();
        }
    }

    [TestMethod]
    public void OnEffectSupportChangedRepaintsSettledWindowWithFallback()
    {
        var probeRenderer = new ToggleEffectRenderer();
        var probe = new SupportProbeNode(SampleShader);
        using var ui = Harness.Open(new TestOptions { CreateRenderer = () => probeRenderer }, () => probe);

        Assert.AreEqual(1, probe.PaintCount);
        Assert.IsTrue(probe.LastSupported);
        Assert.AreEqual(0, ui.Settle(), "settled window requests no further frames");

        probeRenderer.AllowEffect = false;
        ui.Window.Events.OnEffectSupportChanged();
        Assert.AreEqual(1, ui.Settle(), "async validation failure schedules one full repaint frame");
        Assert.AreEqual(2, probe.PaintCount);
        Assert.IsFalse(probe.LastSupported);
    }

    private sealed class SupportProbeNode(EffectShader shader) : Node
    {
        public int PaintCount { get; private set; }
        public bool LastSupported { get; private set; }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(40, 40));

        protected override void PaintContent(PaintContext context)
        {
            PaintCount++;
            LastSupported = context.Supports(shader);
            context.FillRect(new Rect(0, 0, Size.Width, Size.Height), LastSupported ? Color.Rgb(0, 200, 0) : Color.Rgb(200, 0, 0));
        }
    }

    private sealed class ToggleEffectRenderer : IRenderer
    {
        private readonly SoftwareRenderer _inner = new();

        public bool AllowEffect { get; set; } = true;
        public int MaxTextureSize => _inner.MaxTextureSize;
        public bool SupportsEffect(EffectShader shader) => AllowEffect;
        public void Resize(PixelSize size) => _inner.Resize(size);
        public void Render(Scene scene, Color clear) => _inner.Render(scene, clear);
        public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) => _inner.RenderToPixels(scene, size, clear, rgba);
        public TextureId CreateTexture(PixelSize size, TextureFormat format) => _inner.CreateTexture(size, format);
        public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) => _inner.UpdateTexture(texture, x, y, width, height, pixels);
        public void DestroyTexture(TextureId texture) => _inner.DestroyTexture(texture);
        public void Dispose() => _inner.Dispose();
    }
}
