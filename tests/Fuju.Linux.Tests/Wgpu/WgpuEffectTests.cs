using System.Numerics;
using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// GPU execution of custom WGSL shaders and multi-pass 2D layer effect chains on <see cref="WgpuRenderer"/>:
/// capability querying, safe validation-error isolation, custom backdrop and procedural passes, multi-pass chains,
/// clear backdrops, pooled-target valid-rect clamping, and built-in blur fallbacks.
/// </summary>
[TestClass]
public sealed class WgpuEffectTests
{
    private static readonly EffectShader SampleOffsetTintShader = new(
        EffectShader.CurrentContract,
        """
        fn fuju_effect(input: EffectInput) -> vec4<f32> {
            let offset = fuju_param(0).xy;
            let tint = fuju_param(1);
            let tex = fuju_input0(input.position + offset);
            return vec4<f32>(tex.rgb * tint.rgb, tex.a * tint.a);
        }
        """u8,
        [], []);

    private static readonly EffectShader ProceduralGreenShader = new(
        EffectShader.CurrentContract,
        """
        fn fuju_effect(input: EffectInput) -> vec4<f32> {
            let p = clamp((input.position - input.bounds.xy) / max(input.bounds.zw, vec2<f32>(1.0)), vec2<f32>(0.0), vec2<f32>(1.0));
            let c = mix(fuju_param(0), fuju_param(1), p.x);
            return vec4<f32>(c.rgb * c.a, c.a);
        }
        """u8,
        [], []);

    private static readonly EffectShader CompositeOverShader = new(
        EffectShader.CurrentContract,
        """
        fn fuju_effect(input: EffectInput) -> vec4<f32> {
            let back = fuju_input0(input.position) * fuju_param(0);
            let front = fuju_input1(input.position);
            return front + back * (1.0 - front.a);
        }
        """u8,
        [], []);

    private static readonly EffectShader SyntaxErrorShader = new(
        EffectShader.CurrentContract,
        "fn fuju_effect(input: EffectInput) -> vec4<f32> { return broken_symbol + ; }"u8,
        [], []);

    private static readonly EffectShader MissingEntryShader = new(
        EffectShader.CurrentContract,
        "fn helper_only(x: f32) -> f32 { return x; }"u8,
        [], []);

    private static readonly EffectShader WrongContractShader = new(
        EffectShader.CurrentContract + 99,
        "fn fuju_effect(input: EffectInput) -> vec4<f32> { return vec4<f32>(1.0); }"u8,
        [], []);

    private static readonly EffectShader EmptyWgslShader = new(EffectShader.CurrentContract, [], [], []);

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void SupportsEffectValidatesWgslWithoutPoisoningDevice(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        Assert.IsTrue(renderer.SupportsEffect(SampleOffsetTintShader), renderer.Context.LastEffectError);
        Assert.IsTrue(renderer.SupportsEffect(ProceduralGreenShader), renderer.Context.LastEffectError);
        Assert.IsFalse(renderer.SupportsEffect(SyntaxErrorShader));
        Assert.IsFalse(renderer.SupportsEffect(MissingEntryShader));
        Assert.IsFalse(renderer.SupportsEffect(WrongContractShader));
        Assert.IsFalse(renderer.SupportsEffect(EmptyWgslShader));

        // Repeat query returns cached false without error.
        Assert.IsFalse(renderer.SupportsEffect(SyntaxErrorShader));

        // Device remains healthy and renders a solid green quad.
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 32, 32), Background = new Color(0, 1, 0, 1) });
        Image img = OffscreenRenderer.Render(renderer, scene, 32, 32, Color.Black);
        Rgba center = img[16, 16];
        Assert.AreEqual(0, center.R);
        Assert.AreEqual(255, center.G);
        Assert.AreEqual(0, center.B);
        Assert.AreEqual(255, center.A);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void CustomBackdropShaderSamplesWithOffsetAndTint(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 40, 64), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(40, 0, 40, 64), Background = new Color(0, 0, 1, 1) });

        // Layer [16..64, 12..52] reads backdrop shifted +20 px horizontally -> x=25 samples x=45 (blue right half).
        uint effect = scene.AddLayerEffect(
            [EffectPass.Shader(SampleOffsetTintShader, paramCount: 2, input0: EffectSource.Backdrop, sampleReach: 24)],
            [new Vector4(20, 0, 0, 0), new Vector4(1, 1, 1, 1)]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(16, 12, 48, 40) },
        });
        scene.PopLayer();

        Image img = OffscreenRenderer.Render(renderer, scene, 80, 64, Color.Black);
        Rgba shifted = img[25, 32];
        Assert.IsLessThan(5, shifted.R, $"expected blue shifted backdrop, got {shifted}");
        Assert.IsGreaterThan(250, shifted.B, $"expected blue shifted backdrop, got {shifted}");

        Rgba outside = img[4, 32];
        Assert.AreEqual(255, outside.R);
        Assert.AreEqual(0, outside.B);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void ProceduralShaderWithEmptyContentRendersInsideRoundedBounds(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 64, 64), Background = Color.White });

        uint effect = scene.AddLayerEffect(
            [EffectPass.Shader(ProceduralGreenShader, paramCount: 2)],
            [new Vector4(0, 1, 0, 1), new Vector4(0, 1, 0, 1)]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(0, 0, 64, 64), CornerRadii = new CornerRadii(12) },
        });
        scene.PopLayer();

        Image img = OffscreenRenderer.Render(renderer, scene, 64, 64, Color.White);
        Rgba center = img[32, 32];
        Assert.AreEqual(0, center.R);
        Assert.AreEqual(255, center.G);
        Assert.AreEqual(0, center.B);

        // Top-left corner pixel at (0, 0) lies outside radius-12 rounded rect and must stay white.
        Rgba corner = img[0, 0];
        Assert.AreEqual(255, corner.R);
        Assert.AreEqual(255, corner.G);
        Assert.AreEqual(255, corner.B);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void MultiPassDownsampleBlurAndContentCompositeWorkTogether(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 64, 96), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(64, 0, 64, 96), Background = new Color(0, 0, 1, 1) });

        // Parameters: p[0]=(0,0,0,0), p[1]=(0.5,0.5,0.5,1) for Pass 0 darken; p[2]=(1,1,1,1) for Pass 2.
        Vector4[] parameters =
        [
            new(0, 0, 0, 0),
            new(0.5f, 0.5f, 0.5f, 1),
            new(1, 1, 1, 1),
        ];
        uint effect = scene.AddLayerEffect(
            [
                EffectPass.Shader(SampleOffsetTintShader, paramOffset: 0, paramCount: 2, input0: EffectSource.Backdrop, scaleDivisor: 2),
                EffectPass.Blur(4, EffectSource.Previous),
                EffectPass.Shader(CompositeOverShader, paramOffset: 2, paramCount: 1, input0: EffectSource.Previous, input1: EffectSource.Content),
            ],
            parameters);

        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(16, 16, 96, 64), CornerRadii = new CornerRadii(8) },
        });
        // Solid green badge in the center of the layer content.
        scene.Add(new Quad { Bounds = new Rect(84, 32, 20, 20), Background = new Color(0, 1, 0, 1) });
        scene.PopLayer();

        Image img = OffscreenRenderer.Render(renderer, scene, 128, 96, Color.Black);

        // At the darkened & blurred red/blue seam (x=64, y=48), both R and B are blended and halved (~64 each).
        Rgba seam = img[64, 48];
        Assert.IsGreaterThan(30, seam.R, $"expected blurred darkened red channel at seam, got {seam}");
        Assert.IsLessThan(110, seam.R, $"expected darkened red channel at seam, got {seam}");
        Assert.IsGreaterThan(30, seam.B, $"expected blurred darkened blue channel at seam, got {seam}");
        Assert.IsLessThan(110, seam.B, $"expected darkened blue channel at seam, got {seam}");

        // Inside the green content square at (94, 42), content dominates cleanly.
        Rgba badge = img[94, 42];
        Assert.IsGreaterThan(240, badge.G, $"expected green layer content, got {badge}");
        Assert.IsLessThan(10, badge.R);

        // Outside the layer stays unblurred red.
        Assert.AreEqual(255, img[4, 4].R);
        Assert.AreEqual(0, img[4, 4].B);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void ClearBackdropBlurZeroPreservesSharpBackdrop(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 32, 64), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(32, 0, 32, 64), Background = new Color(0, 0, 1, 1) });

        uint effect = scene.AddLayerEffect([EffectPass.Blur(0, EffectSource.Backdrop)]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(16, 8, 32, 48) },
        });
        scene.PopLayer();

        Image img = OffscreenRenderer.Render(renderer, scene, 64, 64, Color.Black);
        Rgba leftSeam = img[30, 32];
        Rgba rightSeam = img[34, 32];
        Assert.IsGreaterThan(250, leftSeam.R, $"expected unblurred red at x=30, got {leftSeam}");
        Assert.IsLessThan(5, leftSeam.B);
        Assert.IsGreaterThan(250, rightSeam.B, $"expected unblurred blue at x=34, got {rightSeam}");
        Assert.IsLessThan(5, rightSeam.R);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    public void PooledTargetReuseClampsStrictlyToValidRectangle(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);

        // Frame 1: saturate pooled targets with bright magenta on a 128x128 surface.
        var big = new Scene();
        big.Add(new Quad { Bounds = new Rect(0, 0, 128, 128), Background = new Color(1, 0, 1, 1) });
        uint blur = big.AddLayerEffect([EffectPass.Blur(4, EffectSource.Backdrop)]);
        big.PushLayer(new LayerOptions { Opacity = 1, Effect = blur, HasShape = true, Shape = new ClipRect { Bounds = new Rect(10, 10, 100, 100) } });
        big.PopLayer();
        _ = OffscreenRenderer.Render(renderer, big, 128, 128, Color.Black);

        // Frame 2: smaller 48x48 dark teal scene (< 64 granularity); shader samples far past valid edge (+100 px).
        var small = new Scene();
        small.Add(new Quad { Bounds = new Rect(0, 0, 48, 48), Background = new Color(0, 0.5f, 0.5f, 1) });
        uint effect = small.AddLayerEffect(
            [EffectPass.Shader(SampleOffsetTintShader, paramCount: 2, input0: EffectSource.Backdrop)],
            [new Vector4(100, 100, 0, 0), new Vector4(1, 1, 1, 1)]);
        small.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(8, 8, 32, 32) },
        });
        small.PopLayer();

        Image img = OffscreenRenderer.Render(renderer, small, 48, 48, Color.Black);
        Rgba p = img[24, 24];
        Assert.AreEqual(0, p.R, $"expected zero magenta leakage from pooled target, got {p}");
        Assert.IsGreaterThan(119, p.G, $"expected teal green channel, got {p}");
        Assert.IsLessThan(137, p.G, $"expected teal green channel, got {p}");
        Assert.IsGreaterThan(119, p.B, $"expected teal blue channel, got {p}");
        Assert.IsLessThan(137, p.B, $"expected teal blue channel, got {p}");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    public void InvalidShaderWithBlurFallsBackToBuiltInBlur(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 32, 64), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(32, 0, 32, 64), Background = new Color(0, 0, 1, 1) });

        uint effect = scene.AddLayerEffect(
        [
            EffectPass.Blur(6, EffectSource.Backdrop),
            EffectPass.Shader(SyntaxErrorShader, input0: EffectSource.Previous),
        ]);
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            Effect = effect,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(12, 8, 40, 48) },
        });
        scene.PopLayer();

        Image img = OffscreenRenderer.Render(renderer, scene, 64, 64, Color.Black);
        Rgba seam = img[32, 32];
        Assert.IsGreaterThan(80, seam.R, $"expected built-in blur fallback red channel at seam, got {seam}");
        Assert.IsGreaterThan(80, seam.B, $"expected built-in blur fallback blue channel at seam, got {seam}");
    }
}
