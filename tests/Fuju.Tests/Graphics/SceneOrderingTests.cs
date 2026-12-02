using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Draw-order assignment with the bounds tree, the new primitive kinds, and layers in the scene.
/// </summary>
[TestClass]
public sealed class SceneOrderingTests
{
    /// <summary>The rule the bounds tree must reproduce, by comparing against every earlier rectangle.</summary>
    internal sealed class LinearReference
    {
        private readonly List<(Rect Bounds, uint Order, int Rank)> _placed = [];

        public uint Place(Rect visible, int rank)
        {
            uint highest = 0;
            int highestRank = 0;
            foreach ((Rect bounds, uint order, int r) in _placed)
            {
                if (!bounds.Intersects(visible))
                    continue;
                if (order > highest)
                {
                    highest = order;
                    highestRank = r;
                }
                else if (order == highest && r > highestRank)
                {
                    highestRank = r;
                }
            }

            uint result = highest == 0 ? 1 : rank >= highestRank ? highest : highest + 1;
            _placed.Add((visible, result, rank));
            return result;
        }
    }

    private static int RankOf(PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Shadow => 0,
        PrimitiveKind.Quad => 1,
        PrimitiveKind.Underline => 2,
        PrimitiveKind.MonoSprite => 3,
        PrimitiveKind.PolySprite => 4,
        PrimitiveKind.Path => 6,
        _ => 5,
    };

    /// <summary>A triangle filling the top-left half of a path's bounds.</summary>
    private static readonly Point[] Triangle = [new(0, 0), new(1, 0), new(0, 1)];

    private static readonly PathPiece[] OnePiece = [new PathPiece(3, evenOdd: false, alpha: 1)];

    [TestMethod]
    [DataRow(1, 200)]
    [DataRow(3, 5000)]
    public void TheBoundsTreeAssignsTheSameOrdersAsAScanOfEverything(int seed, int count)
    {
        var random = new Random(seed);
        var scene = new Scene();
        var reference = new LinearReference();
        var expectedQuads = new List<(uint Order, int Index)>();
        var expectedSprites = new List<(uint Order, int Index)>();
        var expectedShadows = new List<(uint Order, int Index)>();
        var expectedUnderlines = new List<(uint Order, int Index)>();
        var expectedPaths = new List<(uint Order, int Index)>();
        for (int i = 0; i < count; i++)
        {
            // Mostly small rectangles in a 2000 x 2000 area, some large ones, like an interface.
            float size = random.Next(10) == 0 ? random.Next(100, 800) : random.Next(2, 40);
            var bounds = new Rect(random.Next(0, 2000), random.Next(0, 2000), size * (0.5f + (float)random.NextDouble()), size);
            var marker = new Color(i, 0, 0, 1);
            switch (random.Next(5))
            {
                case 0:
                    scene.Add(new Quad { Bounds = bounds, Background = marker });
                    expectedQuads.Add((reference.Place(bounds, RankOf(PrimitiveKind.Quad)), i));
                    break;
                case 1:
                    scene.Add(new MonoSprite { Bounds = bounds, Color = marker, Texture = new TextureId(1) });
                    expectedSprites.Add((reference.Place(bounds, RankOf(PrimitiveKind.MonoSprite)), i));
                    break;
                case 2:
                    var shadow = new ShadowPrimitive { Bounds = bounds, ShapeBounds = bounds, Sigma = 2, Color = marker };
                    scene.Add(shadow);
                    expectedShadows.Add((reference.Place(shadow.PaintBounds, RankOf(PrimitiveKind.Shadow)), i));
                    break;
                case 3:
                    scene.Add(new PathFill { Bounds = bounds, Color = marker }, OnePiece, Triangle);
                    expectedPaths.Add((reference.Place(bounds, RankOf(PrimitiveKind.Path)), i));
                    break;
                default:
                    scene.Add(new Underline { Bounds = bounds, Color = marker });
                    expectedUnderlines.Add((reference.Place(bounds, RankOf(PrimitiveKind.Underline)), i));
                    break;
            }
        }

        scene.Finish();
        AssertSorted(expectedQuads, scene.Quads.ToArray().Select(q => (q.Order, (int)q.Background.R)).ToList(), "quads");
        AssertSorted(expectedSprites, scene.MonoSprites.ToArray().Select(q => (q.Order, (int)q.Color.R)).ToList(), "sprites");
        AssertSorted(expectedShadows, scene.Shadows.ToArray().Select(q => (q.Order, (int)q.Color.R)).ToList(), "shadows");
        AssertSorted(expectedUnderlines, scene.Underlines.ToArray().Select(q => (q.Order, (int)q.Color.R)).ToList(), "underlines");
        AssertSorted(expectedPaths, scene.PathFills.ToArray().Select(q => (q.Order, (int)q.Color.R)).ToList(), "paths");
        AssertBatchesCoverEverythingInOrder(scene);
    }

    private static void AssertSorted(List<(uint Order, int Index)> expected, List<(uint Order, int Index)> actual, string what)
    {
        List<(uint Order, int Index)> sorted = expected.OrderBy(e => e.Order).ThenBy(e => e.Index).ToList();
        Assert.HasCount(sorted.Count, actual, what);
        for (int i = 0; i < sorted.Count; i++)
            Assert.AreEqual(sorted[i], actual[i], what + " at " + i);
    }

    /// <summary>Every primitive is in exactly one batch, and batches never go back in (layer, order, rank).</summary>
    private static void AssertBatchesCoverEverythingInOrder(Scene scene)
    {
        var covered = new Dictionary<PrimitiveKind, int>();
        (int Layer, uint Order, int Rank) last = (0, 0, -1);
        foreach (Batch batch in scene.Batches)
        {
            Assert.IsGreaterThan(0, batch.Count);
            covered.TryGetValue(batch.Kind, out int next);
            Assert.AreEqual(next, batch.Start, "batches of a kind are consecutive");
            covered[batch.Kind] = batch.Start + batch.Count;
            for (int i = batch.Start; i < batch.Start + batch.Count; i++)
            {
                (int Layer, uint Order, int Rank) key = (batch.Layer, OrderOf(scene, batch.Kind, i), RankOf(batch.Kind));
                Assert.IsTrue(key.CompareTo(last) >= 0, "batch order goes back at " + batch.Kind + " " + i);
                last = key;
            }
        }

        Assert.AreEqual(scene.Quads.Length, covered.GetValueOrDefault(PrimitiveKind.Quad));
        Assert.AreEqual(scene.MonoSprites.Length, covered.GetValueOrDefault(PrimitiveKind.MonoSprite));
        Assert.AreEqual(scene.Shadows.Length, covered.GetValueOrDefault(PrimitiveKind.Shadow));
        Assert.AreEqual(scene.Underlines.Length, covered.GetValueOrDefault(PrimitiveKind.Underline));
        Assert.AreEqual(scene.PolySprites.Length, covered.GetValueOrDefault(PrimitiveKind.PolySprite));
        Assert.AreEqual(scene.PathFills.Length, covered.GetValueOrDefault(PrimitiveKind.Path));
        Assert.AreEqual(scene.LayerComposites.Length, covered.GetValueOrDefault(PrimitiveKind.Layer));
    }

    private static uint OrderOf(Scene scene, PrimitiveKind kind, int index) => kind switch
    {
        PrimitiveKind.Quad => scene.Quads[index].Order,
        PrimitiveKind.MonoSprite => scene.MonoSprites[index].Order,
        PrimitiveKind.Shadow => scene.Shadows[index].Order,
        PrimitiveKind.Underline => scene.Underlines[index].Order,
        PrimitiveKind.PolySprite => scene.PolySprites[index].Order,
        PrimitiveKind.Path => scene.PathFills[index].Order,
        _ => scene.LayerComposites[index].Order,
    };

    [TestMethod]
    public void AShadowPaintedUnderItsBoxSharesTheBoxsOrder()
    {
        // Cards side by side, each a shadow, a background and a label: three batches however many cards.
        var scene = new Scene();
        for (int i = 0; i < 10; i++)
        {
            var box = new Rect(i * 100, 0, 80, 40);
            scene.Add(new ShadowPrimitive { Bounds = box, ShapeBounds = box.Offset(0, 2), Sigma = 4, Color = new Color(0, 0, 0, 0.3f) });
            scene.Add(new Quad { Bounds = box, Background = Color.White });
            scene.Add(new MonoSprite { Bounds = new Rect(i * 100 + 10, 10, 8, 10), Texture = new TextureId(1) });
        }

        scene.Finish();
        Assert.AreEqual(3, scene.Batches.Length);
        Assert.AreEqual(PrimitiveKind.Shadow, scene.Batches[0].Kind);
        Assert.AreEqual(PrimitiveKind.Quad, scene.Batches[1].Kind);
        Assert.AreEqual(PrimitiveKind.MonoSprite, scene.Batches[2].Kind);
        Assert.AreEqual(1u, scene.Quads[9].Order, "the quad reuses the shadow's order: shadows draw first within an order");
    }

    [TestMethod]
    public void AShadowPaintedOverAQuadIsDrawnAfterIt()
    {
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 100, 100) });
        scene.Add(new ShadowPrimitive { Bounds = new Rect(10, 10, 20, 20), ShapeBounds = new Rect(10, 10, 20, 20), Sigma = 1 });
        scene.Finish();
        Assert.AreEqual(2u, scene.Shadows[0].Order);
        Assert.AreEqual(PrimitiveKind.Quad, scene.Batches[0].Kind);
        Assert.AreEqual(PrimitiveKind.Shadow, scene.Batches[1].Kind);
    }

    [TestMethod]
    public void UnderlinesShareTheirTextsOrderAndPolySpritesBatchByTexture()
    {
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 200, 40) });
        scene.Add(new Underline { Bounds = new Rect(4, 30, 100, 1) });
        scene.Add(new MonoSprite { Bounds = new Rect(4, 10, 8, 20), Texture = new TextureId(1) });
        scene.Add(new PolySprite { Bounds = new Rect(120, 4, 20, 20), Texture = new TextureId(2) });
        scene.Add(new PolySprite { Bounds = new Rect(150, 4, 20, 20), Texture = new TextureId(3) });
        scene.Finish();

        Assert.AreEqual(1u, scene.Underlines[0].Order);
        Assert.AreEqual(5, scene.Batches.Length);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 0, 1, default), scene.Batches[0]);
        Assert.AreEqual(new Batch(PrimitiveKind.Underline, 0, 1, default), scene.Batches[1]);
        Assert.AreEqual(new Batch(PrimitiveKind.MonoSprite, 0, 1, new TextureId(1)), scene.Batches[2]);
        Assert.AreEqual(new Batch(PrimitiveKind.PolySprite, 0, 1, new TextureId(2)), scene.Batches[3]);
        Assert.AreEqual(new Batch(PrimitiveKind.PolySprite, 1, 1, new TextureId(3)), scene.Batches[4]);
    }

    [TestMethod]
    public void ASceneWithoutLayersHasOneLayerHoldingEveryBatch()
    {
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 10, 10) });
        scene.Add(new MonoSprite { Bounds = new Rect(0, 0, 10, 10), Texture = new TextureId(1) });
        scene.Finish();
        Assert.AreEqual(1, scene.Layers.Length);
        Assert.AreEqual(new LayerInfo(0, -1, 0, 2, false), scene.Layers[0]);
    }

    [TestMethod]
    public void LayerContentIsOrderedOnItsOwnAndTheCompositeLikeAnyPrimitive()
    {
        var scene = new Scene();
        scene.Add(new Quad { Bounds = new Rect(0, 0, 100, 100), Background = Color.White });        // layer 0, order 1
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(new MonoSprite { Bounds = new Rect(10.5f, 10, 20, 20), Texture = new TextureId(1) }); // layer 1, order 1
        scene.Add(new Quad { Bounds = new Rect(20, 20, 20, 20), Background = Color.Black });       // layer 1, order 2
        scene.PopLayer();                                                                         // composite in layer 0, order 1, after the quad
        scene.Add(new Quad { Bounds = new Rect(30, 30, 10, 10), Background = Color.White });       // layer 0, over the composite: order 2
        scene.Finish();

        Assert.AreEqual(2, scene.Layers.Length);
        ReadOnlySpan<LayerComposite> composites = scene.LayerComposites;
        Assert.AreEqual(1, composites.Length);
        Assert.AreEqual(1u, composites[0].Source);
        Assert.AreEqual(1u, composites[0].Order, "the composite's rank is highest, so it shares the order of what it covers");
        Assert.AreEqual(2u, scene.Quads[1].Order, "a quad painted over the composite comes after it");
        Assert.AreEqual(2u, scene.Quads[2].Order, "inside the layer, the quad over the sprite comes after it");
        Assert.AreEqual(new Rect(10, 10, 30, 30), composites[0].ContentBounds, "the content's bounds on whole pixels");
        Assert.AreEqual(composites[0].ContentBounds, composites[0].Bounds, "without a shape the composite covers the content");
        Assert.AreEqual(0.5f, composites[0].Opacity);

        LayerInfo root = scene.Layers[0];
        LayerInfo layer = scene.Layers[1];
        Assert.AreEqual(0, layer.Parent);
        Assert.AreEqual(0, layer.Composite);
        ReadOnlySpan<Batch> batches = scene.Batches;
        Assert.AreEqual(3, root.BatchCount);
        Assert.AreEqual(0, root.BatchStart);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 0, 1, default), batches[0]);
        Assert.AreEqual(new Batch(PrimitiveKind.Layer, 0, 1, default), batches[1]);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 1, 1, default), batches[2]);
        Assert.AreEqual(2, layer.BatchCount);
        Assert.AreEqual(new Batch(PrimitiveKind.MonoSprite, 0, 1, new TextureId(1)) { Layer = 1 }, batches[layer.BatchStart]);
        Assert.AreEqual(new Batch(PrimitiveKind.Quad, 2, 1, default) { Layer = 1 }, batches[layer.BatchStart + 1]);
        Assert.AreEqual(Color.Black, scene.Quads[2].Background);
    }

    [TestMethod]
    public void NestedLayersHaveHigherIndicesThanTheirParents()
    {
        var scene = new Scene();
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(new Quad { Bounds = new Rect(0, 0, 10, 10) });
        scene.PushLayer(new LayerOptions { Opacity = 0.5f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(2, 2, 6, 6), CornerRadii = new CornerRadii(3) } });
        scene.Add(new Quad { Bounds = new Rect(0, 0, 10, 10) });
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();

        Assert.AreEqual(3, scene.Layers.Length);
        Assert.AreEqual(1, scene.Layers[2].Parent);
        Assert.AreEqual(0, scene.Layers[1].Parent);
        Assert.AreEqual(2, scene.LayerComposites.Length);
        int inner = scene.Layers[2].Composite;
        Assert.AreEqual(new Rect(2, 2, 6, 6), scene.LayerComposites[inner].Bounds, "the shape");
        Assert.AreEqual(LayerComposite.ShapeFlag, scene.LayerComposites[inner].Flags);
        Assert.AreEqual(2, scene.Batches[scene.Layers[2].BatchStart].Layer);
        AssertBatchesCoverEverythingInOrder(scene);
    }

    [TestMethod]
    public void ABackdropBlurOrdersItselfAfterEverythingItsBlurCanReach()
    {
        var scene = new Scene();
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 2, HasShape = true, Shape = new ClipRect { Bounds = new Rect(30, 0, 50, 50) } });
        scene.PopLayer();
        // Painted later, next to the shape without overlapping it: within the blur's reach (3σ + 1 = 7 px), or not.
        scene.Add(new Quad { Bounds = new Rect(14, 0, 10, 50) });
        scene.Add(new Quad { Bounds = new Rect(0, 0, 10, 50) });
        scene.Finish();

        Assert.AreEqual(1, scene.LayerComposites.Length, "a backdrop blur is drawn even without content");
        Assert.AreEqual(new Rect(30, 0, 50, 50), scene.LayerComposites[0].Bounds);
        Assert.AreEqual(1u, scene.Quads[0].Order, "the quad 20 px away is independent of the blur");
        Assert.AreEqual(2u, scene.Quads[1].Order, "the quad 6 px away must not be drawn before the blur reads it");
        Assert.IsTrue(scene.Layers[0].HasBackdrop);
    }

    [TestMethod]
    public void EmptyAndInvisibleLayersProduceNoComposite()
    {
        var scene = new Scene();
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.PopLayer();
        scene.PushLayer(new LayerOptions { Opacity = 0 });
        scene.Add(new Quad { Bounds = new Rect(0, 0, 10, 10) });
        scene.PopLayer();
        scene.Finish();
        Assert.AreEqual(0, scene.LayerComposites.Length);
        Assert.AreEqual(-1, scene.Layers[2].Composite);
    }

    [TestMethod]
    public void UnbalancedLayersAreRejected()
    {
        var scene = new Scene();
        Assert.ThrowsExactly<InvalidOperationException>(() => scene.PopLayer());
        scene.PushLayer(new LayerOptions { Opacity = 1 });
        Assert.ThrowsExactly<InvalidOperationException>(() => scene.Finish());
    }

    [TestMethod]
    public void AFrameWithEveryKindAndLayersAllocatesNothingOnceWarm()
    {
        var scene = new Scene();
        void Fill()
        {
            scene.Clear();
            for (int c = 0; c < 200; c++)
            {
                var box = new Rect(c * 20, 0, 18, 18);
                scene.Add(new ShadowPrimitive { Bounds = box, ShapeBounds = box, Sigma = 2 });
                scene.Add(new Quad { Bounds = box });
                scene.Add(new Underline { Bounds = new Rect(c * 20, 16, 10, 1) });
                if (c % 20 == 0)
                    scene.PushLayer(new LayerOptions { Opacity = 0.5f });
                scene.Add(new MonoSprite { Bounds = new Rect(c * 20 + 2, 2, 4, 4), Texture = new TextureId(1) });
                scene.Add(new PolySprite { Bounds = new Rect(c * 20 + 8, 2, 4, 4), Texture = new TextureId(2) });
                scene.Add(new PathFill { Bounds = new Rect(c * 20 + 12, 2, 4, 4) }, OnePiece, Triangle);
                if (c % 20 == 0)
                    scene.PopLayer();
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
    public void NewPrimitiveLayoutsMatchTheShaderContract()
    {
        unsafe
        {
            Assert.AreEqual(112, sizeof(ShadowPrimitive));
            Assert.AreEqual(64, sizeof(Underline));
            Assert.AreEqual(96, sizeof(PolySprite));
            Assert.AreEqual(64, sizeof(PathFill));
            Assert.AreEqual(16, sizeof(PathPiece));
            Assert.AreEqual(80, sizeof(LayerComposite));
        }
    }
}
