using System.Numerics;
using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Arbitrary path clipping (<see cref="LayerMask"/> + <see cref="LayerComposite.PathMaskFlag"/>) across every
/// <see cref="WgpuRenderer"/> configuration: mask-only scenes (no <see cref="PathFill"/> primitives), even-odd holes,
/// nested path/rect clips, culled offscreen masks and zero steady-state allocations.
/// </summary>
[TestClass]
public sealed class WgpuPathClipTests
{
    private static void AddDiamondClip(Scene scene, float x, float y, float w, float h, Action drawInside, bool evenOddHole = false)
    {
        var bounds = new Rect(x, y, w, h);
        float cx = w * 0.5f, cy = h * 0.5f;
        Point[] verts;
        PathPiece[] pieces;
        if (evenOddHole)
        {
            // Outer square [0..w, 0..h] + inner square [w/4..3w/4, h/4..3h/4] under even-odd rule.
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

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void DiamondPathClipEvenOddHoleAndMaskOnlySceneRenderCorrectly(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);

        // 1. Mask-only scene (no PathFills at all): diamond [16..48, 16..48] clipping a 64x64 red quad.
        var diamondScene = new Scene();
        AddDiamondClip(diamondScene, 16, 16, 32, 32, () =>
            diamondScene.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0))));
        Image img = OffscreenRenderer.Render(renderer, diamondScene, 64, 64, Color.Black);

        Assert.IsGreaterThan(240, img[32, 32].R, "diamond centre filled");
        Assert.AreEqual((byte)0, img[18, 18].R, "corner of diamond bounds left black");
        bool hasAntialiasedEdge = false;
        for (int x = 16; x <= 32; x++)
        {
            if (img[x, 24].R is > 10 and < 245)
                hasAntialiasedEdge = true;
        }
        Assert.IsTrue(hasAntialiasedEdge, "diagonal edge should have partial MSAA coverage");

        // 2. Even-odd hole + coexisting PathFill primitive + nested Rect & Path clips.
        var nestedScene = new Scene();
        AddDiamondClip(nestedScene, 8, 8, 48, 48, () =>
        {
            nestedScene.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(0, 220, 0)));
            uint rectClip = nestedScene.AddClip(new ClipRect { Bounds = new Rect(20, 20, 24, 24) });
            nestedScene.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(0, 0, 255), rectClip));
        }, evenOddHole: true);

        Image holeImg = OffscreenRenderer.Render(renderer, nestedScene, 64, 64, Color.Black);
        Assert.IsGreaterThan(200, holeImg[14, 14].G, "outer ring keeps green");
        Assert.AreEqual((byte)0, holeImg[32, 32].R);
        Assert.AreEqual((byte)0, holeImg[32, 32].G);
        Assert.AreEqual((byte)0, holeImg[32, 32].B, "inner even-odd hole punches out inner blue rect too");

        // 3. Nested Path inside Path: shifted second diamond overlaps only half of first diamond.
        var nestedPaths = new Scene();
        AddDiamondClip(nestedPaths, 8, 16, 32, 32, () =>
            AddDiamondClip(nestedPaths, 24, 16, 32, 32, () =>
                nestedPaths.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0)))));
        Image twoDiamonds = OffscreenRenderer.Render(renderer, nestedPaths, 64, 64, Color.Black);
        Assert.IsGreaterThan(240, twoDiamonds[32, 32].R, "intersection centre");
        Assert.AreEqual((byte)0, twoDiamonds[18, 32].R, "left-only diamond region clipped out by right diamond");
        Assert.AreEqual((byte)0, twoDiamonds[46, 32].R, "right-only diamond region clipped out by left diamond");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void OffscreenOrCulledMaskAndWarmMaskedFramesWorkAndAllocateNothing(string backend)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(backend);
        byte[] pixels = new byte[64 * 64 * 4];

        // Offscreen mask does not crash or touch surface.
        var offscreen = new Scene();
        AddDiamondClip(offscreen, 200, 200, 32, 32, () =>
            offscreen.Add(Prim.Quad(200, 200, 32, 32, Color.Rgb(255, 0, 0))));
        offscreen.Finish();
        renderer.RenderToPixels(offscreen, new PixelSize(64, 64), Color.Black, pixels);
        Assert.AreEqual((byte)0, pixels[0]);

        // Warm scene with LayerMask allocates zero managed bytes.
        var steady = new Scene();
        AddDiamondClip(steady, 16, 16, 32, 32, () =>
            steady.Add(Prim.Quad(0, 0, 64, 64, Color.Rgb(255, 0, 0))));
        steady.Finish();

        for (int i = 0; i < 4; i++)
            renderer.RenderToPixels(steady, new PixelSize(64, 64), Color.Black, pixels);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            renderer.RenderToPixels(steady, new PixelSize(64, 64), Color.Black, pixels);
        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
