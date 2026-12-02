using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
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

    // ---- Index widths ----

    [TestMethod]
    public void AnIndexBeyondTheRecordsTwentySevenBitsIsRefused()
    {
        // 2^27 primitives of one kind take gigabytes, so the guard every index goes through is tested on its own: an
        // index of 2^27 would otherwise set the bit that marks a primitive culled and be read back as another one.
        Assert.AreEqual(Scene.IndexMask, Scene.CheckIndex((int)Scene.IndexMask));
        Assert.ThrowsExactly<NotSupportedException>(() => Scene.CheckIndex((int)Scene.IndexMask + 1));
    }

    [TestMethod]
    public void AMillionPrimitivesAreOrderedAndBatchedWithAndWithoutALayer()
    {
        const int Count = 1 << 20;
        foreach (bool layered in new[] { false, true })
        {
            var scene = new Scene();
            if (layered)
                scene.PushLayer(new LayerOptions { Opacity = 0.5f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(0, 0, 4096, 4096) } });
            for (int i = 0; i < Count; i++)
                scene.Add(new Quad { Bounds = new Rect(i % 1024 * 4, i / 1024 * 4, 3, 3), Background = new Color(0, 0, 0, 1) });
            scene.Add(new Quad { Bounds = new Rect(0, 0, 8, 8), Background = new Color(1, 0, 0, 1) }); // Over the first.
            if (layered)
                scene.PopLayer();
            scene.Finish();

            Assert.AreEqual(Count + 1, scene.Quads.Length);
            Assert.AreEqual(new Rect(0, 0, 8, 8), scene.Quads[^1].Bounds, "the last quad, over others of its rank, is drawn after them");
            Assert.AreEqual(layered ? 2 : 1, scene.Batches.Length, "one batch of quads (and the composite)");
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

    // ---- Summaries ----

    [TestMethod]
    public void ANodeSpaceOfMoreThanEightOrdersIsPlacedThroughItsMergedSummaryInPaintOrder()
    {
        // Twelve boxes over one another make twelve orders in their parent's space; its summary keeps eight entries and
        // merges the rest into the last, and the box painted after the parent, over part of it, must still be drawn over
        // all of them; a replay of the parent must give the same scene.
        Color colour = new(0.2f, 0.4f, 0.8f, 0.5f);
        Board stack = new();
        for (int i = 0; i < 12; i++)
            stack.Add(Stack().Width(100).Height(40).Background(colour), new Point(i * 8, i * 4));
        Node after = Stack().Width(60).Height(60).Background(new Color(0.9f, 0.1f, 0.1f, 0.6f));
        var root = new Board().Add(stack, new Point(10, 10)).Add(after, new Point(70, 30));

        using var ui = Harness.Open(() => root, 400, 300);
        ui.Host.PatchesFrames = false; // Full frames, which replay the parent.
        ui.Settle();
        AssertPaintOrderAndRepaint(ui, "twelve orders");
        Quad red = ui.Scene.Quads.ToArray().Single(q => q.Background.R > 0.8f);
        Assert.IsTrue(ui.Scene.Quads.ToArray().Where(q => q.Background.R < 0.5f).All(q => q.Order <= red.Order), "the box after them is over all twelve");

        // The parent replays, unchanged, while the box after it changes.
        after.Background(new Color(0.9f, 0.2f, 0.1f, 0.6f));
        ui.Settle();
        Assert.IsTrue(ui.Host.PaintContext!.ReplayedNodes > 0);
        AssertPaintOrderAndRepaint(ui, "replayed");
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

    // ---- Coordinates ----

    [TestMethod]
    [DataRow(1000f)]
    [DataRow(40_000f)]
    [DataRow(9_000_000f)]
    public void AShadowedCardFarDownAScrollReplaysMovedAsItRepaints(float y)
    {
        // At scale 2: 2,000, 80,000 and 18,000,000 device pixels down; a shadow's offset is a multiple of 1/256 px, which
        // whole pixels can be added to exactly only below 65,536, and whole pixels themselves only below 16,777,216.
        var board = new Board();
        Node card = Stack(Text("card")).Width(120).Height(60).Background(new Color(1, 1, 1, 1)).CornerRadius(8).Elevation(FluentElevation.Flyout);
        board.Add(card, new Point(40, y)).Add(Stack().Width(10).Height(10), new Point(0, 0));
        board.ScrollOffset = y - 100;

        using var ui = Harness.Open(() => board, 400, 300, scale: 2);
        ui.Settle();
        for (int step = 0; step < 6; step++)
        {
            board.ScrollOffset += step % 2 == 0 ? 7 : -3;
            ui.Settle();
            Assert.IsTrue(ui.Host.PaintContext!.ReplayedNodes > 0, "the card replays, moved");
            AssertPaintOrderAndRepaint(ui, "scrolled " + step);
        }
    }

    /// <summary>A node that paints a box at its top and a shadowed box far below it, in one range.</summary>
    private sealed class Tall(float far) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(200, far + 100);

        protected override void PaintContent(PaintContext context)
        {
            context.FillRect(new Rect(0, 0, 50, 20), new Color(0, 0, 1, 1));
            context.DrawShadow(new Rect(20, far, 120, 60), new CornerRadii(8), new BoxShadow(0, 7.31f, 20, 0, new Color(0, 0, 0, 0.3f)));
            context.FillQuad(new Rect(20, far, 120, 60), new Color(1, 1, 1, 1), default, default, new CornerRadii(8));
        }
    }

    [TestMethod]
    [DataRow(1000f)]
    [DataRow(40_000f)]
    [DataRow(4_000_000f)]
    public void ARangeHoldingAShadowFarFromWhereItIsDrawnReplaysMovedAsItRepaints(float far)
    {
        // At scale 2 the shadow is recorded 2,000, 80,000 or 8,000,000 device pixels down, out of view, and the node's
        // range replays moved, by whole pixels, until it is in view: its offset, a multiple of 1/256 px, survives whole
        // pixels being added only below 65,536 device pixels, and whole pixels themselves only below 16,777,216.
        var tall = new Tall(far);
        var board = new Board().Add(tall, new Point(0, 0));
        using var ui = Harness.Open(() => board, 400, 300, scale: 2);
        ui.Settle();
        float step = MathF.Floor((far - 50) / 3);
        for (int i = 1; i <= 3; i++)
        {
            board.ScrollOffset = i * step;
            ui.Settle();
            AssertPaintOrderAndRepaint(ui, $"scrolled to {board.ScrollOffset}");
        }

        Assert.AreEqual(1, ui.Scene.Shadows.Length, "the shadow is in view at the end");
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
