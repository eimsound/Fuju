using System.Numerics;
using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;
using Allocations = Fuju.Testing.Allocations;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Arbitrary path clipping (<see cref="LayerMask"/> + <see cref="LayerComposite.PathMaskFlag"/>) on the renderer: a mask
/// off the target, and masked frames that allocate nothing once warm.
/// </summary>
[TestClass]
public sealed class WgpuPathClipTests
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
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void OffscreenOrCulledMaskAndWarmMaskedFramesWorkAndAllocateNothing(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        byte[] pixels = new byte[64 * 64 * 4];

        // A mask off the target draws without failing.
        var offscreen = new Scene();
        AddDiamondClip(offscreen, 200, 200, 32, 32, () =>
            offscreen.Add(Prim.Quad(200, 200, 32, 32, Color.Rgb(255, 0, 0))));
        offscreen.Finish();
        renderer.RenderToPixels(offscreen, new PixelSize(64, 64), Color.Black, pixels);

        // Warm scene with LayerMask allocates zero managed bytes.
        var steady = new Scene();
        AddDiamondClip(steady, 16, 16, 32, 32, () =>
            steady.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0))));
        steady.Finish();

        Allocations.AssertNone(20, _ => renderer.RenderToPixels(steady, new PixelSize(64, 64), Color.Black, pixels), "masked frames");
    }
}
