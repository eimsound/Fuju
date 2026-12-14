using Fuju.Apple.Metal;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// Custom MSL shaders on <see cref="MetalRenderer"/>: the uniform layout, which shaders the renderer accepts, and a renderer
/// that keeps working after it refuses one.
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
        Assert.IsFalse(renderer.SupportsEffect(SyntaxErrorShader));
        Assert.IsFalse(renderer.SupportsEffect(MissingEntryShader));
        Assert.IsFalse(renderer.SupportsEffect(WrongContractShader));
        Assert.IsFalse(renderer.SupportsEffect(EmptyMslShader));

        // Repeat query returns cached false without error.
        Assert.IsFalse(renderer.SupportsEffect(SyntaxErrorShader));

        // A shader first asked for after the failures still compiles, and a frame still renders.
        Assert.IsTrue(renderer.SupportsEffect(CompositeOverShader), renderer.Context.LastEffectError);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 32, 32), Background = new Color(0, 1, 0, 1) });
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(32, 32), Color.Black, new byte[32 * 32 * 4]);
    }
}
