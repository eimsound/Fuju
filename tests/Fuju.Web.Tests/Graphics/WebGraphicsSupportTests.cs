using System.Runtime.InteropServices;
using Fuju.Graphics;
using Fuju.Platform;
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

        Assert.AreEqual(32, sizeof(Shaders.Uniforms));
        Assert.AreEqual(48, sizeof(Shaders.CompositeUniforms));
        Assert.AreEqual(48 + Shaders.MaxBlurTaps * 16, sizeof(Shaders.BlurUniforms));
        Assert.AreEqual(64, sizeof(Shaders.YuvUniforms));
    }

    private static void AssertPrimitiveLayout(int expectedPrimitiveSize, int actualShaderStride)
    {
        Assert.AreEqual(expectedPrimitiveSize, actualShaderStride);
        Assert.AreEqual(0, actualShaderStride % 16);
    }

    [TestMethod]
    public unsafe void BlurTapsNormalizeAndBackdropComputesReductionFactors()
    {
        foreach (float sigma in new[] { 2f, 8f, 12f, 24f, 40f })
        {
            Shaders.BlurUniforms uniforms = default;
            uint count = Shaders.BlurTaps(sigma, ref uniforms);
            Assert.IsGreaterThan(0u, count);
            Assert.IsLessThanOrEqualTo((uint)Shaders.MaxBlurTaps, count);

            float sum = uniforms.Taps[1];
            for (int i = 1; i < count; i++)
            {
                Assert.IsGreaterThan(0f, uniforms.Taps[i * 4], $"offset > 0 at tap {i}");
                sum += 2f * uniforms.Taps[i * 4 + 1];
            }
            Assert.AreEqual(1f, sum, 1e-4f, $"normalized Gaussian weights at sigma={sigma}");
        }

        var composite = new LayerComposite { Bounds = new Rect(10, 10, 40, 20), BackdropSigma = 6f };
        var pass = new WebPixelRect(0, 0, 100, 100);
        Assert.IsTrue(LayerPlan.Backdrop(in composite, new Rect(0, 0, 100, 100), pass, out WebPixelRect extent, out int f1, out float r1));
        Assert.AreEqual(1, f1);
        Assert.AreEqual(6f, r1);
        Assert.IsFalse(extent.IsEmpty);

        Assert.IsTrue(LayerPlan.Backdrop(composite with { BackdropSigma = 12f }, new Rect(0, 0, 100, 100), pass, out _, out int f2, out float r2));
        Assert.AreEqual(2, f2);
        Assert.IsTrue(r2 < 12f && r2 > 0f);

        Assert.IsTrue(LayerPlan.Backdrop(composite with { BackdropSigma = 24f }, new Rect(0, 0, 100, 100), pass, out _, out int f4, out _));
        Assert.AreEqual(4, f4);

        Assert.IsTrue(LayerPlan.Backdrop(composite with { BackdropSigma = 40f }, new Rect(0, 0, 100, 100), pass, out _, out int f8, out _));
        Assert.AreEqual(8, f8);

        Assert.IsFalse(LayerPlan.Backdrop(in composite, new Rect(80, 80, 10, 10), pass, out _, out _, out _), "outside clip produces empty backdrop region");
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

    [TestMethod]
    public void TextureTableGrowsValidatesBoundsAndReusesFreedIds()
    {
        var table = new TextureTable();
        int initialCapacity = table.Capacity;
        var ids = new List<int>();
        for (int i = 0; i < initialCapacity + 4; i++)
            ids.Add(table.Add(new PixelSize(16, 8), TextureFormat.Rgba8, maxTextureSize: 2048, mipmapped: true));
        Assert.IsGreaterThan(initialCapacity, table.Capacity);
        Assert.AreEqual(5, table.At(ids[0]).Levels, "16x8 mip levels = 16,8,4,2,1");

        int video = table.Add(new PixelSize(640, 360), TextureFormat.Rgba8Premultiplied, maxTextureSize: 2048, isVideo: true);
        int external = table.Add(new PixelSize(1280, 720), TextureFormat.Rgba8Premultiplied, maxTextureSize: 2048, isExternal: true);
        Assert.IsTrue(table.At(video).IsVideo);
        Assert.IsTrue(table.At(external).IsExternal);

        table.Remove(new TextureId((uint)video));
        Assert.IsFalse(table.IsLive((uint)video));
        Assert.ThrowsExactly<ArgumentException>(() => table.Get(new TextureId((uint)video)));
        int reused = table.Add(new PixelSize(4, 4), TextureFormat.Alpha8, maxTextureSize: 2048);
        Assert.AreEqual(video, reused);

        ref TextureInfo info = ref table.At(reused);
        Assert.AreEqual(0, TextureTable.CheckUpdate(in info, 0, 0, 0, 0, 0));
        Assert.AreEqual(4, TextureTable.CheckUpdate(in info, 0, 0, 4, 4, 16));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TextureTable.CheckUpdate(in table.At(reused), 3, 0, 2, 1, 2));
        Assert.ThrowsExactly<ArgumentException>(() => TextureTable.CheckUpdate(in table.At(reused), 0, 0, 4, 4, 15));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TextureTable.CheckReadback(new PixelSize(0, 4), 2048, 16));
        Assert.ThrowsExactly<ArgumentException>(() => TextureTable.CheckReadback(new PixelSize(4, 4), 2048, 63));
        Assert.ThrowsExactly<InvalidOperationException>(() => TextureTable.CheckRange(new Batch(PrimitiveKind.Quad, 5, 2, default), count: 6));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => table.Add(new PixelSize(4096, 16), TextureFormat.Rgba8, maxTextureSize: 2048));
    }

    [TestMethod]
    public void BrowserExternalImageDescriptorAndPopupPositionerMathWorkTogether()
    {
        var descriptor = new ExternalTextureDescriptor(
            ExternalTextureKind.BrowserExternalImage,
            handle: 42,
            width: 320,
            height: 240,
            pixelFormat: ExternalTexturePixelFormat.Rgba8Premultiplied);
        Assert.IsTrue(descriptor.IsValid);
        Assert.AreEqual(ExternalTextureKind.BrowserExternalImage, descriptor.Kind);

        var request = new PopupRequest(
            Anchor: new Rect(100, 50, 80, 30),
            Size: new Size(120, 90),
            Side: PopupSide.Below,
            Alignment: PopupAlignment.Leading)
        {
            Margin = 8,
            Opaque = false,
        };
        PopupPlacement placed = PopupPositioner.Place(
            request,
            anchor: new Rect(110, 70, 80, 30),
            workArea: new Rect(0, 0, 800, 600),
            unitsPerLogicalPixel: 1f);
        Assert.AreEqual(PopupSide.Below, placed.Side);
        Assert.AreEqual(new Rect(110, 100, 120, 90), placed.Bounds);
    }
}
