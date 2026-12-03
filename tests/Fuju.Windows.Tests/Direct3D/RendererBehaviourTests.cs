using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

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

    internal static TextureId CreateMask(D3D11Renderer renderer)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Alpha8);
        byte[] pixels = new byte[64];
        pixels.AsSpan().Fill(200);
        renderer.UpdateTexture(texture, 0, 0, 8, 8, pixels);
        return texture;
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Hardware)]
    [DataRow(OffscreenRenderer.Warp)]
    public void RenderToPixelsAndTextureUpdatesAllocateNothingAfterWarmUp(string adapter)
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(adapter);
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
}
