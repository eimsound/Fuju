using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Custom WGSL shaders on <see cref="WgpuRenderer"/>: which shaders the renderer accepts, and a renderer that keeps
/// working after it refuses one.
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
    [DataRow(OffscreenRenderer.GlTexels)]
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

        // A shader first asked for after the failures still compiles, and a frame still renders.
        Assert.IsTrue(renderer.SupportsEffect(CompositeOverShader), renderer.Context.LastEffectError);
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 32, 32), Background = new Color(0, 1, 0, 1) });
        scene.Finish();
        renderer.RenderToPixels(scene, new PixelSize(32, 32), Color.Black, new byte[32 * 32 * 4]);
    }
}
