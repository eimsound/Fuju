using Fuju.Graphics;
using Fuju.Wgpu;
using Fuju.Linux.Tests.Support;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>Renderer behaviour other than pixel values: allocation, buffer growth, argument checks.</summary>
/// <remarks>Rendering to a window's swap chain is covered in <c>Win32/WindowRenderingTests.cs</c>, which needs the interactive session.</remarks>
[TestClass]
public sealed class RendererBehaviourTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Black = new(0, 0, 0, 1);

    internal static Scene BuildDemoLikeScene(TextureId texture)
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

    internal static TextureId CreateMask(WgpuRenderer renderer)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Alpha8);
        byte[] pixels = new byte[64];
        pixels.AsSpan().Fill(200);
        renderer.UpdateTexture(texture, 0, 0, 8, 8, pixels);
        return texture;
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void RenderToPixelsAndTextureUpdatesAllocateNothingAfterWarmUp(string adapter)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);
        TextureId texture = CreateMask(renderer);
        Scene scene = BuildDemoLikeScene(texture);
        byte[] pixels = new byte[200 * 100 * 4];
        byte[] update = new byte[16];

        for (int i = 0; i < 5; i++)
        {
            renderer.UpdateTexture(texture, 2, 2, 4, 4, update);
            renderer.RenderToPixels(scene, new PixelSize(200, 100), Black, pixels);
        }

        const int frames = 50;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < frames; i++)
        {
            renderer.UpdateTexture(texture, 2, 2, 4, 4, update);
            renderer.RenderToPixels(scene, new PixelSize(200, 100), Black, pixels);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine("Managed bytes allocated by " + frames + " texture updates and calls to RenderToPixels after warm-up: " + allocated);
        Assert.AreEqual(0L, allocated);
    }

    /// <summary>A scene that changes every frame: bordered and rounded quads, a rounded clip, a quad moving under it.</summary>
    internal static void BuildChangingScene(Scene scene, int frame, float s)
    {
        scene.Clear();
        scene.Add(new Quad { Bounds = new Rect(16 * s, 16 * s, 368 * s, 268 * s), Background = new Color(0.97f, 0.97f, 0.98f, 1), CornerRadii = new CornerRadii(12 * s) });
        for (int i = 0; i < 6; i++)
        {
            scene.Add(new Quad
            {
                Bounds = new Rect((32 + i * 56) * s, 40 * s, 48 * s, 48 * s),
                Background = new Color(0.2f + i * 0.1f, 0.4f, 0.9f - i * 0.1f, 1),
                BorderColor = new Color(0.1f, 0.1f, 0.2f, 1),
                BorderWidths = new Edges(1 * s),
                CornerRadii = new CornerRadii(8 * s),
            });
        }
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(32 * s, 120 * s, 336 * s, 120 * s), CornerRadii = new CornerRadii(16 * s) });
        float x = (frame % 240) * 1.5f;
        scene.Add(new Quad { Bounds = new Rect((32 + x) * s, 110 * s, 120 * s, 140 * s), Background = new Color(1, 0.5f, 0.1f, 0.8f), Clip = clip });
        scene.Add(new Quad { Bounds = new Rect(140 * s, 250 * s, 120 * s, 28 * s), Background = new Color(0.1f, 0.5f, 0.3f, 1), CornerRadii = new CornerRadii(6 * s) });
        scene.Finish();
    }

    [TestMethod]
    public void BuildingAndRenderingAChangingSceneAllocatesNothingAfterWarmUp()
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Vulkan);
        Scene scene = new();
        byte[] pixels = new byte[400 * 300 * 4];
        // A full cycle of the animation: the scene's bounds tree reaches its largest size at some positions only.
        for (int i = 0; i < 240; i++)
        {
            BuildChangingScene(scene, i, 1);
            renderer.RenderToPixels(scene, new PixelSize(400, 300), Black, pixels);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 30; i < 270; i++)
            BuildChangingScene(scene, i, 1);
        long building = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 30; i < 270; i++)
        {
            BuildChangingScene(scene, i, 1);
            renderer.RenderToPixels(scene, new PixelSize(400, 300), Black, pixels);
        }
        long total = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine("Managed bytes over 240 frames: building the scene " + building + ", building and rendering " + total);
        Assert.AreEqual(0L, building, "building the scene");
        Assert.AreEqual(0L, total, "building and rendering");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void EveryPrimitiveKindAndMipmapRegenerationAllocateNothingAfterWarmUp(string adapter)
    {
        // Shadows, underlines, colour sprites (one of them mipmapped and updated every frame, so its levels are rebuilt
        // every frame) and a layer, besides the quads and sprites of the demo-like scene.
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);
        TextureId mask = CreateMask(renderer);
        TextureId image = renderer.CreateTexture(new PixelSize(64, 64), TextureFormat.Rgba8Premultiplied, mipmapped: true);
        byte[] texels = new byte[64 * 64 * 4];
        texels.AsSpan().Fill(200);
        Scene scene = new();
        scene.Add(new ShadowPrimitive { Bounds = new Rect(20, 20, 60, 30), ShapeBounds = new Rect(20, 24, 60, 30), Sigma = 4, Color = new Color(0, 0, 0, 0.3f), CornerRadii = new CornerRadii(4), ShapeRadii = new CornerRadii(4) });
        scene.Add(Prim.Quad(20, 20, 60, 30, new Color(1, 1, 1, 1)));
        scene.Add(new Underline { Wavy = 1, Bounds = new Rect(20, 60, 60, 6), Thickness = 1, Amplitude = 1.5f, Wavelength = 6, Color = new Color(1, 0, 0, 1) });
        scene.Add(new PolySprite { Texture = image, Bounds = new Rect(100, 10, 16, 16), Source = new Rect(0, 0, 64, 64), Tint = new Color(1, 1, 1, 1) });
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(Prim.Sprite(mask, new Rect(130, 10, 8, 8), new Rect(0, 0, 8, 8), new Color(0, 0, 1, 1)));
        scene.PopLayer();
        scene.Finish();
        byte[] pixels = new byte[200 * 100 * 4];

        for (int i = 0; i < 5; i++)
        {
            renderer.UpdateTexture(image, 0, 0, 64, 64, texels);
            renderer.RenderToPixels(scene, new PixelSize(200, 100), Black, pixels);
        }

        const int frames = 30;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < frames; i++)
        {
            renderer.UpdateTexture(image, 0, 0, 64, 64, texels);
            renderer.RenderToPixels(scene, new PixelSize(200, 100), Black, pixels);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine(adapter + ": managed bytes over " + frames + " frames of every kind with a mipmap rebuild each: " + allocated);
        Assert.AreEqual(0L, allocated);
        renderer.DestroyTexture(image);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void BuffersGrowForLargeScenesAndAreReusedForSmallOnes(string adapter)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);

        Scene small = new();
        small.Add(Prim.Quad(1, 1, 2, 2, new Color(0, 0, 1, 1)));
        OffscreenRenderer.Render(renderer, small, 4, 4, Black);
        int initialCapacity = renderer.QuadCapacity;
        Assert.IsTrue(initialCapacity > 0 && initialCapacity < 10_000, "a small first allocation");

        // 10,000 one-pixel quads in a 100x100 grid: well beyond the initial buffer size.
        Scene large = new();
        for (int y = 0; y < 100; y++)
        {
            for (int x = 0; x < 100; x++)
                large.Add(Prim.Quad(x, y, 1, 1, new Color(x / 99f, y / 99f, 0, 1)));
        }
        Image image = OffscreenRenderer.Render(renderer, large, 100, 100, Black);
        image.AssertPixel(0, 0, new Rgba(0, 0, 0, 255));
        image.AssertPixel(99, 0, new Rgba(255, 0, 0, 255));
        image.AssertPixel(0, 99, new Rgba(0, 255, 0, 255));
        image.AssertPixel(50, 50, new Rgba(129, 129, 0, 255), 1);
        image.AssertPixel(99, 99, new Rgba(255, 255, 0, 255));
        Assert.AreEqual(16384, renderer.QuadCapacity, "grown to the next power of two");
        nint grown = renderer.QuadArrayHandle;

        for (int i = 0; i < 4; i++)
        {
            small.Clear();
            small.Add(Prim.Quad(1, 1, 2, 2, new Color(0, 0, 1, 1)));
            Image again = OffscreenRenderer.Render(renderer, small, 4, 4, Black);
            again.AssertPixel(1, 1, new Rgba(0, 0, 255, 255));
            again.AssertPixel(3, 3, new Rgba(0, 0, 0, 255));
        }
        Assert.AreEqual(grown, renderer.QuadArrayHandle, "the grown buffer is reused, not shrunk");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void ManyTextureUpdatesBeforeAFrameKeepTheirOrder(string adapter)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);
        const int size = 2048; // 4 MiB per full update.
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Alpha8);
        byte[] pixels = new byte[size * size];
        for (int i = 1; i <= 5; i++)
        {
            pixels.AsSpan().Fill((byte)(i * 40));
            renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
        }

        Scene scene = new();
        scene.Add(Prim.Sprite(texture, new Rect(0, 0, 4, 4), new Rect(1000, 1000, 4, 4), new Color(1, 1, 1, 1)));
        Image image = OffscreenRenderer.Render(renderer, scene, 4, 4, new Color(0, 0, 0, 0));
        image.AssertPixel(2, 2, new Rgba(200, 200, 200, 200), what: "the last update wins");
        renderer.DestroyTexture(texture);
    }

    [TestMethod]
    public void TheOffscreenTargetFollowsTheRequestedSize()
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Vulkan);
        Scene scene = new();
        scene.Add(Prim.Quad(0, 0, 3, 2, new Color(1, 0, 0, 1)));
        foreach ((int w, int h) in new[] { (3, 2), (17, 5), (1, 1), (3, 2) })
        {
            Image image = OffscreenRenderer.Render(renderer, scene, w, h, Black);
            image.AssertPixel(0, 0, new Rgba(255, 0, 0, 255), what: w + "x" + h);
            image.AssertPixel(w - 1, h - 1, w > 3 || h > 2 ? new Rgba(0, 0, 0, 255) : new Rgba(255, 0, 0, 255), what: w + "x" + h + " last pixel");
        }
    }

    [TestMethod]
    public void ArgumentsAndStateAreChecked()
    {
        WgpuRenderer renderer = WgpuRenderer.CreateOffscreen();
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

    [TestMethod]
    public void TheContextsUseTheRequestedBackEndsAndDataPaths()
    {
        WgpuContext vulkan = OffscreenRenderer.ContextFor(OffscreenRenderer.Vulkan);
        WgpuContext gl = OffscreenRenderer.ContextFor(OffscreenRenderer.Gl);
        WgpuContext texels = OffscreenRenderer.ContextFor(OffscreenRenderer.GlTexels);
        TestContext.WriteLine("Vulkan: " + vulkan.AdapterDescription + ", max texture " + vulkan.MaxTextureSize);
        TestContext.WriteLine("GL: " + gl.AdapterDescription + ", max texture " + gl.MaxTextureSize);
        Assert.AreEqual(WgpuBackend.Vulkan, vulkan.Backend);
        Assert.AreEqual(WgpuBackend.Gl, gl.Backend);
        Assert.IsFalse(vulkan.UsesTexelData);
        Assert.IsFalse(gl.UsesTexelData, "Mesa's desktop GL has storage buffers in the vertex stage");
        Assert.IsTrue(texels.UsesTexelData);
        Assert.IsTrue(vulkan.MaxTextureSize >= 8192);
        Assert.IsTrue(gl.MaxTextureSize >= 2048);
    }

    [TestMethod]
    public void TheDefaultContextPrefersVulkan()
    {
        WgpuRenderer renderer = WgpuRenderer.CreateOffscreen();
        Assert.AreEqual(WgpuBackend.Vulkan, renderer.Context.Backend);
        renderer.Dispose();
    }
}
