using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// Arbitrary path clipping (<see cref="LayerMask"/> + <see cref="LayerComposite.PathMaskFlag"/>) on
/// <see cref="D3D11Renderer"/>: diamond clip, even-odd hole, nested path clips, offscreen masks and steady-state
/// zero allocations.
/// </summary>
[TestClass]
public sealed class D3D11PathClipTests
{
    private static void AddDiamondClip(Scene scene, float x, float y, float w, float h, Action drawInside, bool evenOddHole = false)
    {
        var bounds = new Rect(x, y, w, h);
        float cx = w * 0.5f, cy = h * 0.5f;
        Point[] verts;
        PathPiece[] pieces;
        if (evenOddHole)
        {
            float x1 = w * 0.25f, x2 = w * 0.75f, y1 = h * 0.25f, y2 = h * 0.75f;
            verts =
            [
                new(0, 0), new(w, 0), new(w, h),
                new(0, 0), new(w, h), new(0, h),
                new(x1, y1), new(x2, y1), new(x2, y2),
                new(x1, y1), new(x2, y2), new(x1, y2),
            ];
            pieces = [new PathPiece { VertexCount = 12, Flags = PathPiece.EvenOddFlag, Alpha = 1f }];
        }
        else
        {
            verts =
            [
                new(cx, 0), new(w, cy), new(cx, h),
                new(cx, 0), new(cx, h), new(0, cy),
            ];
            pieces = [new PathPiece { VertexCount = 6, Flags = 0, Alpha = 1f }];
        }

        uint mask = scene.AddLayerMask(bounds, pieces, verts);
        scene.PushLayer(new LayerOptions { Opacity = 1f, Mask = mask });
        drawInside();
        scene.PopLayer();
    }

    private static (byte R, byte G, byte B, byte A) Sample(byte[] pixels, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void DiamondPathClipEvenOddHoleAndNestedPathClipsRenderCorrectly(string adapter)
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(adapter);
        byte[] pixels = new byte[64 * 64 * 4];

        var diamond = new Scene();
        AddDiamondClip(diamond, 16, 16, 32, 32, () =>
            diamond.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0))));
        diamond.Finish();
        renderer.RenderToPixels(diamond, new PixelSize(64, 64), Color.Black, pixels);
        Assert.IsGreaterThan(240, Sample(pixels, 64, 32, 32).R);
        Assert.AreEqual((byte)0, Sample(pixels, 64, 18, 18).R);

        var hole = new Scene();
        AddDiamondClip(hole, 8, 8, 48, 48, () =>
            hole.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(0, 220, 0))), evenOddHole: true);
        hole.Finish();
        renderer.RenderToPixels(hole, new PixelSize(64, 64), Color.Black, pixels);
        Assert.IsGreaterThan(200, Sample(pixels, 64, 14, 14).G);
        Assert.AreEqual((byte)0, Sample(pixels, 64, 32, 32).G);

        var nested = new Scene();
        AddDiamondClip(nested, 8, 16, 32, 32, () =>
            AddDiamondClip(nested, 24, 16, 32, 32, () =>
                nested.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0)))));
        nested.Finish();
        renderer.RenderToPixels(nested, new PixelSize(64, 64), Color.Black, pixels);
        Assert.IsGreaterThan(240, Sample(pixels, 64, 32, 32).R);
        Assert.AreEqual((byte)0, Sample(pixels, 64, 18, 32).R);
        Assert.AreEqual((byte)0, Sample(pixels, 64, 46, 32).R);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    public void WarmMaskedFrameAllocatesNothing(string adapter)
    {
        using D3D11Renderer renderer = OffscreenRenderer.Create(adapter);
        byte[] pixels = new byte[64 * 64 * 4];
        var scene = new Scene();
        AddDiamondClip(scene, 16, 16, 32, 32, () =>
            scene.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0))));
        scene.Finish();

        for (int i = 0; i < 4; i++)
            renderer.RenderToPixels(scene, new PixelSize(64, 64), Color.Black, pixels);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            renderer.RenderToPixels(scene, new PixelSize(64, 64), Color.Black, pixels);
        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
