using Fuju.Graphics;
using Fuju.Web.Graphics;
using WebPixelRect = Fuju.Web.Graphics.PixelRect;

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

    [TestMethod]
    public void LayerPlanAndPixelRectIntersectClipsAndParentBounds()
    {
        WebPixelRect covered = WebPixelRect.Cover(new Rect(10.2f, 20.8f, 5.1f, 3.3f));
        Assert.AreEqual(10, covered.X);
        Assert.AreEqual(20, covered.Y);
        Assert.AreEqual(6, covered.Width);
        Assert.AreEqual(5, covered.Height);
        Assert.IsTrue(covered.Intersect(new WebPixelRect(30, 30, 5, 5)).IsEmpty);
        WebPixelRect inflated = covered.Inflate(2);
        Assert.AreEqual((8, 18, 10, 9), (inflated.X, inflated.Y, inflated.Width, inflated.Height));

        var scene = new Scene();
        scene.PushLayer(new LayerOptions
        {
            Opacity = 0.5f,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(10, 20, 60, 40) },
        });
        scene.Add(new Quad { Bounds = new Rect(0, 10, 50, 50), Background = Color.Rgb(255, 0, 0) });
        scene.PopLayer();
        scene.Finish();

        var plan = new LayerPlan();
        plan.Plan(scene, new PixelSize(100, 100));
        Assert.AreEqual((0, 0, 100, 100), (plan.Rects[0].X, plan.Rects[0].Y, plan.Rects[0].Width, plan.Rects[0].Height));
        Assert.AreEqual((10, 20, 40, 40), (plan.Rects[1].X, plan.Rects[1].Y, plan.Rects[1].Width, plan.Rects[1].Height));
    }
}
