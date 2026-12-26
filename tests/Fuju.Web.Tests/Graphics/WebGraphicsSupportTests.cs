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
    }

    [TestMethod]
    public void WebGpuEffectWrapperFollowsShaderContractV1()
    {
        const string body = "fn fuju_effect(input: EffectInput) -> vec4<f32> { return fuju_input0(input.position) * fuju_param(0); }";
        string text = Encoding.UTF8.GetString(WebGpuEffectCache.WrapSource(Encoding.UTF8.GetBytes(body)));
        StringAssert.Contains(text, body);
        StringAssert.Contains(text, "struct FujuEffectUniforms");
        StringAssert.Contains(text, "struct EffectInput");
        StringAssert.Contains(text, "fn fuju_input0(pt: vec2<f32>) -> vec4<f32>");
        StringAssert.Contains(text, "fn fuju_input1(pt: vec2<f32>) -> vec4<f32>");
        StringAssert.Contains(text, "fn fuju_param(index: u32) -> vec4<f32>");
        StringAssert.Contains(text, "fn fuju_effect_vertex(");
        StringAssert.Contains(text, "fn fuju_effect_fragment(");
        StringAssert.Contains(text, "fuju_effect(input)");
    }

    [TestMethod]
    public void AsyncEffectValidationFailureMarksShaderUnsupportedAndNotifiesOnce()
    {
        int notifications = 0;
        var cache = new WebGpuEffectCache { ValidationFailed = () => notifications++ };

        var asyncEntry = new WebGpuEffectCache.ShaderEntry { Cache = cache, Supported = true };
        cache.MarkValidationFailed(asyncEntry, "WGSL error: bad identifier");
        Assert.IsTrue(asyncEntry.Failed);
        Assert.IsFalse(asyncEntry.Supported);
        Assert.AreEqual("WGSL error: bad identifier", cache.LastError);
        Assert.AreEqual(1, notifications);

        // Subsequent failure reports on the same entry do not fire duplicate repaints.
        cache.MarkValidationFailed(asyncEntry, "duplicate");
        Assert.AreEqual(1, notifications);

        // Synchronous failure before Supported became true needs no extra repaint.
        var syncEntry = new WebGpuEffectCache.ShaderEntry { Cache = cache };
        cache.MarkValidationFailed(syncEntry, "sync failure");
        Assert.IsTrue(syncEntry.Failed);
        Assert.AreEqual(1, notifications);

        // Disposed entries from a previous device never notify.
        var disposedEntry = new WebGpuEffectCache.ShaderEntry { Cache = cache, Supported = true, Disposed = true };
        cache.MarkValidationFailed(disposedEntry, "stale device error");
        Assert.AreEqual("sync failure", cache.LastError);
        Assert.AreEqual(1, notifications);
    }

    private static void AssertPrimitiveLayout(int expectedPrimitiveSize, int actualShaderStride)
    {
        Assert.AreEqual(expectedPrimitiveSize, actualShaderStride);
        Assert.AreEqual(0, actualShaderStride % 16);
    }
}
