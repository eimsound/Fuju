using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class SceneTests
{
    private static Quad QuadAt(float x, float y, float size = 10) => new() { Bounds = new Rect(x, y, size, size) };

    private static MonoSprite SpriteAt(float x, float y, uint texture = 1, float size = 10) =>
        new() { Bounds = new Rect(x, y, size, size), Texture = new TextureId(texture) };

    [TestMethod]
    public void QuadsThatDoNotOverlapShareOneBatch()
    {
        var scene = new Scene();
        scene.Add(QuadAt(0, 0));
        scene.Add(QuadAt(100, 0));
        scene.Add(QuadAt(200, 0));
        scene.Finish();

        Assert.AreEqual(1, scene.Batches.Length);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 0, 3, default), scene.Batches[0]);
    }

    [TestMethod]
    public void LabelsOverSeparateBackgroundsNeedOnlyTwoBatches()
    {
        // Two buttons side by side, each a background with a glyph on top, painted button by button.
        var scene = new Scene();
        scene.Add(QuadAt(0, 0));
        scene.Add(SpriteAt(2, 2, size: 4));
        scene.Add(QuadAt(100, 0));
        scene.Add(SpriteAt(102, 2, size: 4));
        scene.Finish();

        Assert.AreEqual(2, scene.Batches.Length);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 0, 2, default), scene.Batches[0]);
        Assert.AreEqual(new Batch(PrimitiveKind.MonoSprite, 0, 2, new TextureId(1)), scene.Batches[1]);
    }

    [TestMethod]
    public void QuadPaintedOverSpriteIsDrawnAfterIt()
    {
        var scene = new Scene();
        scene.Add(SpriteAt(0, 0));
        scene.Add(QuadAt(5, 5));
        scene.Finish();

        Assert.AreEqual(2, scene.Batches.Length);
        Assert.AreEqual(PrimitiveKind.MonoSprite, scene.Batches[0].Kind);
        Assert.AreEqual(PrimitiveKind.Quad, scene.Batches[1].Kind);
        Assert.IsTrue(scene.Quads[0].Order > scene.MonoSprites[0].Order);
    }

    [TestMethod]
    public void OverlappingQuadsKeepPaintOrder()
    {
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 10, 10), Background = Color.Black });
        scene.Add(new Quad { Bounds = new Rect(5, 5, 10, 10), Background = Color.White });
        scene.Finish();

        Assert.AreEqual(1, scene.Batches.Length);
        Assert.AreEqual(Color.Black, scene.Quads[0].Background);
        Assert.AreEqual(Color.White, scene.Quads[1].Background);
    }

    [TestMethod]
    public void PrimitivesAreSortedWhenLaterOnesGetLowerOrders()
    {
        var scene = new Scene();
        scene.Add(SpriteAt(0, 0));
        scene.Add(new Quad { Bounds = new Rect(5, 5, 10, 10), Background = Color.White }); // over the sprite
        scene.Add(new Quad { Bounds = new Rect(100, 0, 10, 10), Background = Color.Black }); // overlaps nothing
        scene.Finish();

        Assert.AreEqual(Color.Black, scene.Quads[0].Background);
        Assert.AreEqual(Color.White, scene.Quads[1].Background);
        Assert.AreEqual(3, scene.Batches.Length);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 0, 1, default), scene.Batches[0]);
        Assert.AreEqual(PrimitiveKind.MonoSprite, scene.Batches[1].Kind);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 1, 1, default), scene.Batches[2]);
    }

    [TestMethod]
    public void SpritesFromDifferentTexturesAreSeparateBatches()
    {
        var scene = new Scene();
        scene.Add(SpriteAt(0, 0, texture: 1));
        scene.Add(SpriteAt(100, 0, texture: 2));
        scene.Finish();

        Assert.AreEqual(2, scene.Batches.Length);
        Assert.AreEqual(new TextureId(1), scene.Batches[0].Texture);
        Assert.AreEqual(new TextureId(2), scene.Batches[1].Texture);
    }

    [TestMethod]
    public void PrimitivesOutsideTheirClipAreDropped()
    {
        var scene = new Scene();
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(0, 0, 50, 50) });
        scene.Add(new Quad { Bounds = new Rect(100, 100, 10, 10), Clip = clip });
        scene.Add(new Quad { Bounds = new Rect(40, 40, 20, 20), Clip = clip });
        scene.Finish();

        Assert.AreEqual(1, scene.Quads.Length);
        Assert.AreEqual(clip, scene.Quads[0].Clip);
    }

    [TestMethod]
    public void ClearMakesTheSceneReusable()
    {
        var scene = new Scene();
        scene.Add(QuadAt(0, 0));
        scene.Finish();
        scene.Clear();
        scene.Add(SpriteAt(0, 0));
        scene.Finish();

        Assert.AreEqual(0, scene.Quads.Length);
        Assert.AreEqual(1, scene.MonoSprites.Length);
        Assert.AreEqual(1, scene.Batches.Length);
        Assert.AreEqual(1, scene.Clips.Length);
    }

    [TestMethod]
    public void KeySortSortsEveryLengthAndShape()
    {
        var random = new Random(7);
        int[] lengths = [0, 1, 2, 15, 16, 17, 31, 32, 33, 100, 255, 256, 257, 1000, 4097];
        foreach (int length in lengths)
        {
            for (int shape = 0; shape < 4; shape++)
            {
                ulong[] keys = new ulong[length];
                for (int i = 0; i < length; i++)
                {
                    keys[i] = shape switch
                    {
                        0 => (ulong)random.NextInt64(),
                        1 => (ulong)i,                              // already sorted
                        2 => (ulong)(length - i),                   // reversed
                        _ => ((ulong)(i % 7) << 32) | (uint)i,      // ascending runs, as a scene produces
                    };
                }

                ulong[] expected = (ulong[])keys.Clone();
                Array.Sort(expected);
                KeySort.Sort(keys, new ulong[length]);
                CollectionAssert.AreEqual(expected, keys, "length " + length + ", shape " + shape);
            }
        }
    }

    [TestMethod]
    public void ManyOutOfOrderPrimitivesAreSortedStably()
    {
        // Columns of a quad under a sprite under a quad. The sprite shares the background's order 1 (sprites
        // draw after quads within an order) and the overlay gets 2; every column starts again at 1, so the
        // quads are out of order in insertion order. Enough columns to need several merge passes.
        const int columns = 300;
        var scene = new Scene();
        for (int c = 0; c < columns; c++)
        {
            scene.Add(QuadAt(c * 20, 0) with { Background = new Color(c, 0, 0, 1) });
            scene.Add(SpriteAt(c * 20 + 2, 2, size: 4) with { Color = new Color(c, 0, 0, 1) });
            scene.Add(QuadAt(c * 20 + 1, 1, size: 8) with { Background = new Color(c, 1, 0, 1) });
        }

        scene.Finish();

        ReadOnlySpan<Quad> quads = scene.Quads;
        Assert.AreEqual(2 * columns, quads.Length);
        for (int c = 0; c < columns; c++)
        {
            // Order 1 holds every column's background in painting order, then order 2 every overlay.
            Assert.AreEqual(1u, quads[c].Order);
            Assert.AreEqual(new Color(c, 0, 0, 1), quads[c].Background);
            Assert.AreEqual(2u, quads[columns + c].Order);
            Assert.AreEqual(new Color(c, 1, 0, 1), quads[columns + c].Background);
            Assert.AreEqual(new Color(c, 0, 0, 1), scene.MonoSprites[c].Color);
        }

        Assert.AreEqual(3, scene.Batches.Length, "backgrounds, then sprites, then overlays");
    }

    [TestMethod]
    public void SortingAFrameAgainAllocatesNothing()
    {
        var scene = new Scene();
        void Fill()
        {
            scene.Clear();
            for (int c = 0; c < 200; c++)
            {
                scene.Add(QuadAt(c * 20, 0));
                scene.Add(SpriteAt(c * 20 + 2, 2, size: 4));
                scene.Add(QuadAt(c * 20 + 1, 1, size: 8));
            }

            scene.Finish();
        }

        Fill();
        Fill();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Fill();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void PrimitiveLayoutsMatchTheShaderContract()
    {
        unsafe
        {
            Assert.AreEqual(96, sizeof(Quad));
            Assert.AreEqual(64, sizeof(MonoSprite));
            Assert.AreEqual(48, sizeof(ClipRect));
            Assert.AreEqual(16, sizeof(DrawTransform));
        }
    }
}
