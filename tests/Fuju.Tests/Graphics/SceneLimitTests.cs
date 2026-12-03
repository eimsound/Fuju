using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// The fixed capacities, depths, index widths and coordinate ranges of the scene, the bounds tree, the paint context and
/// the replay records, each at (or across) its limit: what is supported keeps working there, and what is not is refused
/// with an exception rather than drawn wrongly.
/// </summary>
[TestClass]
public sealed class SceneLimitTests
{
    /// <summary>Children placed where they are told to be, moved up by a scroll offset.</summary>
    private sealed class Board : Fuju.Layout
    {
        private readonly List<Point> _at = [];
        private float _scroll;

        public float ScrollOffset
        {
            get => _scroll;
            set
            {
                _scroll = value;
                InvalidateLayout();
            }
        }

        public Board Add(Node child, Point at)
        {
            _at.Add(at);
            InsertChild(_at.Count - 1, child);
            return this;
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            for (int i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Constraints(0, float.PositiveInfinity, 0, float.PositiveInfinity));
                children[i].Place(_at[i].X, _at[i].Y - _scroll);
            }

            return constraints.Constrain(new Size(400, 300));
        }
    }

    [TestMethod]
    public void MoreThanSixtyFiveThousandClipsKeepTheirIndices()
    {
        const int Count = 70_000;
        var scene = new Scene();
        for (int i = 0; i < Count; i++)
        {
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(i % 256, i / 256 % 256, 1, 1) });
            scene.Add(new Quad { Clip = clip, Bounds = new Rect(0, 0, 256, 256), Background = new Color(0, 0, 1, 1) });
        }

        scene.Finish();
        Assert.AreEqual(Count + 1, scene.Clips.Length);
        Assert.AreEqual((uint)Count, scene.Quads[^1].Clip);
        var pixels = new byte[16 * 16 * 4];
        using var renderer = new TestRenderer();
        renderer.RenderToPixels(scene, new PixelSize(16, 16), new Color(1, 1, 1, 1), pixels);
        Assert.AreEqual(255, pixels[2], "drawn through clips far beyond 65,535");
    }

    [TestMethod]
    public void MoreThanSixtyFiveThousandLayersSortWhenTheirPrimitivesAreOutOfOrder()
    {
        // A layer inside another, with the outer layer's quad after the inner one's: the quads are not in layer order, so
        // the scene sorts them by layer, order and index, each in as many bits as needed (16 for the layer, once).
        const int Pairs = 40_000;
        var scene = new Scene();
        for (int i = 0; i < Pairs; i++)
        {
            scene.PushLayer(new LayerOptions { Opacity = 0.5f });
            scene.PushLayer(new LayerOptions { Opacity = 0.5f });
            scene.Add(new Quad { Bounds = new Rect(i % 64, 0, 1, 1), Background = new Color(0, 0, 0, 1) });
            scene.PopLayer();
            scene.Add(new Quad { Bounds = new Rect(i % 64, 1, 1, 1), Background = new Color(0, 0, 0, 1) });
            scene.PopLayer();
        }

        scene.Finish();
        Assert.AreEqual(2 * Pairs + 1, scene.Layers.Length);
        ReadOnlySpan<Quad> quads = scene.Quads;
        for (int i = 1; i < quads.Length; i++)
            Assert.IsTrue(quads[i - 1].Layer < quads[i].Layer, "sorted by layer");
        Assert.AreEqual(new Rect(0, 1, 1, 1), quads[0].Bounds, "the outer layer's quad, in layer 1, first");
    }

    // ---- Depths ----

    [TestMethod]
    [DataRow(20)]
    public void RangesLeftOutDeeperThanTheInitialStacksAndLayersAndClipsNestedDeepPaintAndReplay(int depth)
    {
        // Every level opens a layer that cannot be dissolved (a border over its fill) and clips, more deeply than the
        // initial stacks of layers (4), clips (8), spaces and the marks to drop a range to (16); at the bottom, text far
        // below every clip is left out.
        TextNode hidden = Text("out of view");
        TextNode shown = Text("in view");
        Node node = new Board().Add(shown, new Point(0, 0)).Add(hidden, new Point(0, 2000));
        for (int i = 0; i < depth; i++)
            node = Stack(node).Background(new Color(0.9f, 0.9f, 0.9f, 1)).Border(1, new Color(0, 0, 0, 0.2f)).Opacity(0.99f).Clip();

        using var ui = Harness.Open(() => node, 400, 300);
        ui.Settle();
        Assert.IsTrue(ui.Host.PaintContext!.DroppedNodes > 0, "the text out of view is left out");
        AssertPaintOrderAndRepaint(ui, "deep");

        shown.Content = "still in view";
        ui.Settle();
        AssertPaintOrderAndRepaint(ui, "deep, replayed");
    }

    /// <summary>The frame is drawn in paint order, and a full repaint gives the very same primitives.</summary>
    private static void AssertPaintOrderAndRepaint(Harness ui, string what)
    {
        Scene retained = ui.Scene;
        Quad[] quads = retained.Quads.ToArray();
        MonoSprite[] sprites = retained.MonoSprites.ToArray();
        ShadowPrimitive[] shadows = retained.Shadows.ToArray();
        LayerComposite[] composites = retained.LayerComposites.ToArray();
        Batch[] batches = retained.Batches.ToArray();
        Image capture = ui.Renderer.Capture();
        RandomReplayTests.AssertPaintOrder(ui.Renderer, retained, capture.Bytes, new PixelSize(capture.Width, capture.Height), what);

        ui.Host.InvalidatePaint();
        ui.Window.FrameAtSameTime();
        Scene full = ui.Scene;
        CollectionAssert.AreEqual(full.Quads.ToArray(), quads, what + ": quads");
        CollectionAssert.AreEqual(full.MonoSprites.ToArray(), sprites, what + ": sprites");
        CollectionAssert.AreEqual(full.Shadows.ToArray(), shadows, what + ": shadows");
        CollectionAssert.AreEqual(full.LayerComposites.ToArray(), composites, what + ": composites");
        CollectionAssert.AreEqual(full.Batches.ToArray(), batches, what + ": batches");
    }
}
