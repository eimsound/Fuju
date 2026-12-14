using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// Arbitrary path clipping (<see cref="LayerMask"/> + <see cref="LayerComposite.PathMaskFlag"/>) on the renderer: masked
/// frames that allocate nothing once warm.
/// </summary>
[TestClass]
public sealed class D3D11PathClipTests
{
    private static void AddDiamondClip(Scene scene, float x, float y, float w, float h, Action drawInside)
    {
        var bounds = new Rect(x, y, w, h);
        float cx = w * 0.5f, cy = h * 0.5f;
        Point[] verts =
        [
            new(cx, 0), new(w, cy), new(cx, h),
            new(cx, 0), new(cx, h), new(0, cy),
        ];
        PathPiece[] pieces = [new PathPiece { VertexCount = 6, Flags = 0, Alpha = 1f }];
        uint mask = scene.AddLayerMask(bounds, pieces, verts);
        scene.PushLayer(new LayerOptions { Opacity = 1f, Mask = mask });
        drawInside();
        scene.PopLayer();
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

        Allocations.AssertNone(20, _ => renderer.RenderToPixels(scene, new PixelSize(64, 64), Color.Black, pixels), "masked frames");
    }
}
