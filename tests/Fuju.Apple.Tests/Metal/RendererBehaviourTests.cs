using Fuju.Apple.Interop;
using Fuju.Apple.Metal;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>Renderer behaviour other than pixel values: allocation, buffer growth, argument checks.</summary>
[TestClass]
public sealed class RendererBehaviourTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>A <c>CAMetalLayer</c> that is not in any window. It still vends drawables.</summary>
    private static nint CreateDetachedLayer()
    {
        LibSystem.LoadFramework(Libraries.QuartzCore);
        return Msg.Id(ObjC.Class("CAMetalLayer"u8), ObjC.Sel("layer"u8));
    }

    private static Scene BuildDemoLikeScene(TextureId texture)
    {
        Scene scene = new();
        for (int i = 0; i < 20; i++)
        {
            scene.Add(Prim.Bordered(10 + i * 9, 10, 8, 30, new Color(0.9f, 0.9f, 0.95f, 1), new Color(0.2f, 0.3f, 0.8f, 1),
                new Edges(1), new CornerRadii(3)));
        }
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(20, 50, 100, 40), CornerRadii = new CornerRadii(8) });
        scene.Add(Prim.Quad(0, 45, 200, 50, new Color(1, 0.5f, 0, 0.8f), clip));
        for (int i = 0; i < 10; i++)
            scene.Add(Prim.Sprite(texture, new Rect(30 + i * 10, 60, 8, 8), new Rect(0, 0, 8, 8), new Color(0, 0, 0, 1), clip));
        scene.Add(Prim.Rounded(150, 60, 30, 30, new Color(0.1f, 0.7f, 0.3f, 1), new CornerRadii(15)));
        scene.Finish();
        return scene;
    }

    private static TextureId CreateMask(MetalRenderer renderer)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Alpha8);
        byte[] pixels = new byte[64];
        pixels.AsSpan().Fill(200);
        renderer.UpdateTexture(texture, 0, 0, 8, 8, pixels);
        return texture;
    }

    [TestMethod]
    public void RenderToALayerAllocatesNothingAfterWarmUp()
    {
        nint layer = CreateDetachedLayer();
        using MetalRenderer renderer = MetalRenderer.ForLayer(layer);
        renderer.Resize(new PixelSize(200, 100));
        TextureId texture = CreateMask(renderer);
        Scene scene = BuildDemoLikeScene(texture);
        Color clear = new(0.1f, 0.1f, 0.12f, 1);

        for (int i = 0; i < 10; i++)
            renderer.Render(scene, clear);

        const int frames = 300;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < frames; i++)
            renderer.Render(scene, clear);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        TestContext.WriteLine("Managed bytes allocated by " + frames + " calls to Render after warm-up: " + allocated);
        Assert.AreEqual(0L, allocated);
    }
}
