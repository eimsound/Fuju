using System.Numerics;
using Fuju.Apple.Metal;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// GPU execution of custom MSL shaders and multi-pass 2D layer effect chains on <see cref="MetalRenderer"/>:
/// uniform layout, capability querying, safe compilation-error isolation, custom backdrop and procedural passes,
/// multi-pass chains, clear backdrops, pooled-target valid-rect clamping, and built-in blur fallbacks.
/// </summary>
[TestClass]
public sealed unsafe class MetalEffectTests
{
    private static readonly EffectShader SampleOffsetTintShader = new(
        EffectShader.CurrentContract,
        [],
        """
        float4 fuju_effect(EffectInput input) {
            float2 offset = fuju_param(0).xy;
            float4 tint = fuju_param(1);
            float4 tex = fuju_input0(input.position + offset);
            return float4(tex.rgb * tint.rgb, tex.a * tint.a);
        }
        """u8,
        []);

    private static readonly EffectShader ProceduralGreenShader = new(
        EffectShader.CurrentContract,
        [],
        """
        float4 fuju_effect(EffectInput input) {
            float2 p = clamp((input.position - input.bounds.xy) / max(input.bounds.zw, float2(1.0f)), float2(0.0f), float2(1.0f));
            float4 c = mix(fuju_param(0), fuju_param(1), p.x);
            return float4(c.rgb * c.a, c.a);
        }
        """u8,
        []);

    private static readonly EffectShader CompositeOverShader = new(
        EffectShader.CurrentContract,
        [],
        """
        float4 fuju_effect(EffectInput input) {
            float4 back = fuju_input0(input.position) * fuju_param(0);
            float4 front = fuju_input1(input.position);
            return front + back * (1.0f - front.a);
        }
        """u8,
        []);

    private static readonly EffectShader SyntaxErrorShader = new(
        EffectShader.CurrentContract,
        [],
        "float4 fuju_effect(EffectInput input) { return broken_symbol + ; }"u8,
        []);

    private static readonly EffectShader MissingEntryShader = new(
        EffectShader.CurrentContract,
        [],
        "float helper_only(float x) { return x; }"u8,
        []);

    private static readonly EffectShader WrongContractShader = new(
        EffectShader.CurrentContract + 99,
        [],
        "float4 fuju_effect(EffectInput input) { return float4(1.0f); }"u8,
        []);

    private static readonly EffectShader EmptyMslShader = new(EffectShader.CurrentContract, [], [], []);

    private static (byte R, byte G, byte B, byte A) RenderAndSample(MetalRenderer renderer, Scene scene, int width, int height, Color clear, int x, int y)
    {
        byte[] pixels = new byte[width * height * 4];
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(width, height), clear, pixels);
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    [TestMethod]
    public void EffectUniformStructSizeMatchesShaderContract()
    {
        Assert.AreEqual(1232, sizeof(EffectUniforms));
    }

    [TestMethod]
    public void SupportsEffectValidatesMslWithoutThrowingOrBreakingRenderer()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        Assert.IsTrue(renderer.SupportsEffect(SampleOffsetTintShader), renderer.Context.LastEffectError);
        Assert.IsTrue(renderer.SupportsEffect(ProceduralGreenShader), renderer.Context.LastEffectError);
        Assert.IsTrue(renderer.SupportsEffect(CompositeOverShader), renderer.Context.LastEffectError);
        Assert.IsFalse(renderer.SupportsEffect(SyntaxErrorShader));
        Assert.IsFalse(renderer.SupportsEffect(MissingEntryShader));
        Assert.IsFalse(renderer.SupportsEffect(WrongContractShader));
        Assert.IsFalse(renderer.SupportsEffect(EmptyMslShader));

        // Repeat query returns cached false without error.
        Assert.IsFalse(renderer.SupportsEffect(SyntaxErrorShader));

        // Renderer remains healthy and draws a solid green quad.
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 32, 32), Background = new Color(0, 1, 0, 1) });
        (byte r, byte g, byte b, byte a) = RenderAndSample(renderer, scene, 32, 32, Color.Black, 16, 16);
        Assert.AreEqual(0, r);
        Assert.AreEqual(255, g);
        Assert.AreEqual(0, b);
        Assert.AreEqual(255, a);
    }

    [TestMethod]
    public void CustomBackdropShaderSamplesWithOffsetAndTint()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 40, 64), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(40, 0, 40, 64), Background = new Color(0, 0, 1, 1) });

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

        byte[] pixels = new byte[80 * 64 * 4];
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(80, 64), Color.Black, pixels);
        int si = (32 * 80 + 25) * 4;
        Assert.IsTrue(pixels[si] < 5 && pixels[si + 2] > 250, $"expected shifted blue, got ({pixels[si]},{pixels[si + 1]},{pixels[si + 2]},{pixels[si + 3]})");

        int oi = (32 * 80 + 4) * 4;
        Assert.AreEqual(255, pixels[oi]);
        Assert.AreEqual(0, pixels[oi + 2]);
    }

    [TestMethod]
    public void ProceduralShaderWithEmptyContentRendersInsideRoundedBounds()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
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

        byte[] pixels = new byte[64 * 64 * 4];
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(64, 64), Color.White, pixels);
        int ci = (32 * 64 + 32) * 4;
        Assert.AreEqual(0, pixels[ci]);
        Assert.AreEqual(255, pixels[ci + 1]);
        Assert.AreEqual(0, pixels[ci + 2]);

        Assert.AreEqual(255, pixels[0]);
        Assert.AreEqual(255, pixels[1]);
        Assert.AreEqual(255, pixels[2]);
    }

    [TestMethod]
    public void MultiPassDownsampleBlurAndContentCompositeWorkTogether()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 64, 96), Background = new Color(1, 0, 0, 1) });
        scene.Add(new Quad { Bounds = new Rect(64, 0, 64, 96), Background = new Color(0, 0, 1, 1) });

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
        scene.Add(new Quad { Bounds = new Rect(84, 32, 20, 20), Background = new Color(0, 1, 0, 1) });
        scene.PopLayer();

        byte[] pixels = new byte[128 * 96 * 4];
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(128, 96), Color.Black, pixels);

        int si = (48 * 128 + 64) * 4;
        Assert.IsTrue(pixels[si] is > 30 and < 110 && pixels[si + 2] is > 30 and < 110,
            $"expected darkened blurred seam, got ({pixels[si]},{pixels[si + 1]},{pixels[si + 2]})");

        int bi = (42 * 128 + 94) * 4;
        Assert.IsTrue(pixels[bi + 1] > 240 && pixels[bi] < 10);

        int oi = (4 * 128 + 4) * 4;
        Assert.AreEqual(255, pixels[oi]);
        Assert.AreEqual(0, pixels[oi + 2]);
    }

    [TestMethod]
    public void PooledTargetReuseClampsStrictlyToValidRectangle()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();

        var big = new Scene();
        big.Add(new Quad { Bounds = new Rect(0, 0, 128, 128), Background = new Color(1, 0, 1, 1) });
        uint blur = big.AddLayerEffect([EffectPass.Blur(4, EffectSource.Backdrop)]);
        big.PushLayer(new LayerOptions { Opacity = 1, Effect = blur, HasShape = true, Shape = new ClipRect { Bounds = new Rect(10, 10, 100, 100) } });
        big.PopLayer();
        big.Finish();
        renderer.RenderToPixels(big, new PixelSize(128, 128), Color.Black, new byte[128 * 128 * 4]);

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

        (byte r, byte g, byte b, _) = RenderAndSample(renderer, small, 48, 48, Color.Black, 24, 24);
        Assert.AreEqual(0, r);
        Assert.IsTrue(g is > 119 and < 137 && b is > 119 and < 137);
    }

    [TestMethod]
    public void InvalidShaderWithBlurFallsBackToBuiltInBlur()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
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
            Shape = new ClipRect { Bounds = new Rect(16, 16, 32, 32) },
        });
        scene.PopLayer();

        (byte r, _, byte b, _) = RenderAndSample(renderer, scene, 64, 64, Color.Black, 32, 32);
        Assert.IsTrue(r > 60 && b > 60, $"expected fallback blur across seam, got ({r},{b})");
    }
}
