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

    private static readonly Color Black = new(0, 0, 0, 1);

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

    [TestMethod]
    public void RenderToPixelsAndTextureUpdatesAllocateNothingAfterWarmUp()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        TextureId texture = CreateMask(renderer);
        Scene scene = BuildDemoLikeScene(texture);
        byte[] pixels = new byte[200 * 100 * 4];
        byte[] update = new byte[16];

        for (int i = 0; i < 5; i++)
        {
            renderer.UpdateTexture(texture, 2, 2, 4, 4, update);
            renderer.RenderToPixels(scene, new PixelSize(200, 100), Black, pixels);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
        {
            renderer.UpdateTexture(texture, 2, 2, 4, 4, update);
            renderer.RenderToPixels(scene, new PixelSize(200, 100), Black, pixels);
        }
        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void BuffersGrowForLargeScenesAndAreReusedForSmallOnes()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();

        // 10,000 one-pixel quads in a 100x100 grid: well beyond the initial buffer size.
        Scene large = new();
        for (int y = 0; y < 100; y++)
        {
            for (int x = 0; x < 100; x++)
                large.Add(Prim.Quad(x, y, 1, 1, new Color(x / 99f, y / 99f, 0, 1)));
        }
        Image image = OffscreenRenderer.Render(large, 100, 100, Black, renderer);
        image.AssertPixel(0, 0, new Rgba(0, 0, 0, 255));
        image.AssertPixel(99, 0, new Rgba(255, 0, 0, 255));
        image.AssertPixel(0, 99, new Rgba(0, 255, 0, 255));
        image.AssertPixel(50, 50, new Rgba(129, 129, 0, 255), 1);

        Scene small = new();
        small.Add(Prim.Quad(1, 1, 2, 2, new Color(0, 0, 1, 1)));
        for (int i = 0; i < 4; i++)
        {
            Image again = OffscreenRenderer.Render(small, 4, 4, Black, renderer);
            again.AssertPixel(1, 1, new Rgba(0, 0, 255, 255));
            again.AssertPixel(3, 3, new Rgba(0, 0, 0, 255));
            small.Clear();
            small.Add(Prim.Quad(1, 1, 2, 2, new Color(0, 0, 1, 1)));
        }
    }

    [TestMethod]
    public void LargeTextureUpdatesAreSubmittedEarlyAndKeepTheirOrder()
    {
        using MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        const int size = 2048; // 4 MiB per full update; five of them pass the 16 MiB staging limit.
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Alpha8);
        byte[] pixels = new byte[size * size];
        for (int i = 1; i <= 5; i++)
        {
            pixels.AsSpan().Fill((byte)(i * 40));
            renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
        }

        Scene scene = new();
        scene.Add(Prim.Sprite(texture, new Rect(0, 0, 4, 4), new Rect(1000, 1000, 4, 4), new Color(1, 1, 1, 1)));
        Image image = OffscreenRenderer.Render(scene, 4, 4, new Color(0, 0, 0, 0), renderer);
        image.AssertPixel(2, 2, new Rgba(200, 200, 200, 200), what: "the last update wins");
        renderer.DestroyTexture(texture);
    }

    [TestMethod]
    public void RenderOnALayerHandlesAnEmptySurface()
    {
        nint layer = CreateDetachedLayer();
        using MetalRenderer renderer = MetalRenderer.ForLayer(layer);
        Scene scene = new();
        scene.Finish();
        renderer.Render(scene, Black); // No size yet: nothing happens.
        renderer.Resize(new PixelSize(0, 0));
        renderer.Render(scene, Black);
        renderer.Resize(new PixelSize(16, 16));
        renderer.Render(scene, Black);
        Assert.AreEqual(new PixelSize(16, 16), renderer.Size);
    }

    [TestMethod]
    public void ArgumentsAndStateAreChecked()
    {
        MetalRenderer renderer = MetalRenderer.CreateOffscreen();
        Scene scene = new();
        scene.Finish();

        Assert.ThrowsExactly<InvalidOperationException>(() => renderer.Render(scene, Black));
        Assert.ThrowsExactly<ArgumentException>(() => renderer.RenderToPixels(scene, new PixelSize(4, 4), Black, new byte[63]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.RenderToPixels(scene, new PixelSize(0, 4), Black, new byte[64]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.Resize(new PixelSize(-1, 4)));
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateTexture(new TextureId(77), 0, 0, 1, 1, new byte[1]));

        renderer.Dispose();
        renderer.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => renderer.RenderToPixels(scene, new PixelSize(4, 4), Black, new byte[64]));
        Assert.ThrowsExactly<ObjectDisposedException>(() => renderer.CreateTexture(new PixelSize(1, 1), TextureFormat.Alpha8));
    }
}
