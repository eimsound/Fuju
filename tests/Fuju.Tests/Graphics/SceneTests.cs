using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class SceneTests
{
    private static Quad QuadAt(float x, float y, float size = 10) => new() { Bounds = new Rect(x, y, size, size) };

    private static MonoSprite SpriteAt(float x, float y, uint texture = 1, float size = 10) =>
        new() { Bounds = new Rect(x, y, size, size), Texture = new TextureId(texture) };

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
