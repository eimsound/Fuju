using System.Text;
using Fuju.Graphics;
using Fuju.Web.Graphics;
using Fuju.Web.Graphics.WebGpu;

namespace Fuju.Web.Tests.Graphics;

[TestClass]
public sealed class WebGraphicsSupportTests
{
    [TestMethod]
    public unsafe void ShaderStridesAndUniformLayoutsMatchCorePrimitivesAndWgslAlignment()
    {
        AssertPrimitiveLayout(sizeof(Quad), Shaders.QuadStride);
        AssertPrimitiveLayout(sizeof(MonoSprite), Shaders.MonoSpriteStride);
        AssertPrimitiveLayout(sizeof(ClipRect), Shaders.ClipStride);
        AssertPrimitiveLayout(sizeof(ShadowPrimitive), Shaders.ShadowStride);
        AssertPrimitiveLayout(sizeof(Underline), Shaders.UnderlineStride);
        AssertPrimitiveLayout(sizeof(PolySprite), Shaders.PolySpriteStride);
        AssertPrimitiveLayout(sizeof(LayerComposite), Shaders.CompositeStride);
        AssertPrimitiveLayout(sizeof(PathFill), Shaders.PathStride);
        Assert.AreEqual(1232, sizeof(EffectUniforms));
        Assert.AreEqual(0, sizeof(EffectUniforms) % 16);
    }

    [TestMethod]
    public void WebGpuEffectWrapperFollowsShaderContractV1()
    {
        byte[] wrapped = WebGpuEffectCache.WrapSource("fn fuju_effect(input: EffectInput) -> vec4<f32> { return fuju_input0(input.position) * fuju_param(0); }"u8);
        string text = Encoding.UTF8.GetString(wrapped);
        StringAssert.Contains(text, "struct FujuEffectUniforms");
        StringAssert.Contains(text, "struct EffectInput");
        StringAssert.Contains(text, "layer_meta: vec4<f32>");
        StringAssert.Contains(text, "fn fuju_input0(pt: vec2<f32>) -> vec4<f32>");
        StringAssert.Contains(text, "fn fuju_input1(pt: vec2<f32>) -> vec4<f32>");
        StringAssert.Contains(text, "fn fuju_param(index: u32) -> vec4<f32>");
        StringAssert.Contains(text, "fn fuju_effect_vertex(");
        StringAssert.Contains(text, "fn fuju_effect_fragment(");
        StringAssert.Contains(text, "var color = fuju_effect(input);");
    }

    [TestMethod]
    public void AsyncEffectValidationFailureMarksShaderUnsupportedAndNotifiesOnce()
    {
        int notifications = 0;
        var cache = new WebGpuEffectCache { ValidationFailed = () => notifications++ };

        WebGpuEffectCache.ShaderEntry asyncEntry = cache.RegisterPendingForTest(1, supported: true);
        Assert.IsTrue(cache.IsSupported(1));
        cache.MarkValidationFailed(asyncEntry, "WGSL error: bad identifier");
        Assert.IsFalse(cache.IsSupported(1));
        Assert.IsTrue(asyncEntry.Failed);
        Assert.IsFalse(asyncEntry.Supported);
        Assert.AreEqual("WGSL error: bad identifier", cache.LastError);
        Assert.AreEqual(1, notifications);

        // Subsequent failure reports on the same entry do not fire duplicate repaints.
        cache.MarkValidationFailed(asyncEntry, "duplicate");
        Assert.AreEqual(1, notifications);

        // Synchronous failure before Supported became true needs no extra repaint.
        WebGpuEffectCache.ShaderEntry syncEntry = cache.RegisterPendingForTest(2, supported: false);
        cache.MarkValidationFailed(syncEntry, "sync failure");
        Assert.IsFalse(cache.IsSupported(2));
        Assert.AreEqual(1, notifications);

        // Disposed entries from a previous device never notify.
        WebGpuEffectCache.ShaderEntry disposedEntry = cache.RegisterPendingForTest(3, supported: true);
        disposedEntry.Disposed = true;
        cache.MarkValidationFailed(disposedEntry, "stale device error");
        Assert.AreEqual(1, notifications);
    }

    private static void AssertPrimitiveLayout(int expectedPrimitiveSize, int actualShaderStride)
    {
        Assert.AreEqual(expectedPrimitiveSize, actualShaderStride);
        Assert.AreEqual(0, actualShaderStride % 16);
    }
}
