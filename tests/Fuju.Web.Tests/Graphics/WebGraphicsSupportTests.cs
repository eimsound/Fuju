using Fuju.Graphics;
using Fuju.Web.Graphics;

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
    }

    private static void AssertPrimitiveLayout(int expectedPrimitiveSize, int actualShaderStride)
    {
        Assert.AreEqual(expectedPrimitiveSize, actualShaderStride);
        Assert.AreEqual(0, actualShaderStride % 16);
    }
}
