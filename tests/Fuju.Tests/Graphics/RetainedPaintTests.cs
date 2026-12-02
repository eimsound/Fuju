using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Retained paint: which changes make which nodes paint again, and that a frame built from replayed
/// ranges is the frame a full repaint produces.
/// </summary>
[TestClass]
public sealed class RetainedPaintTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    /// <summary>A container that shows its child moved up by a scroll offset, like a scroll area.</summary>
    internal sealed class ScrollBox : Fuju.Layout
    {
        private float _offset;

        public void Add(Node child) => AddChild(child);

        public float Offset
        {
            get => _offset;
            set
            {
                if (value == _offset)
                    return;
                _offset = value;
                InvalidateLayout();
            }
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            for (int i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
                children[i].Place(0, -_offset);
            }

            return constraints.Max;
        }
    }

    /// <summary>Everything a renderer reads from a scene, copied.</summary>
    private sealed record Snapshot(Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines, LayerComposite[] Composites, Rect[] Clips, CornerRadii[] ClipRadii, DrawTransform[] ClipTransforms, Batch[] Batches, LayerInfo[] Layers)
    {
        public static Snapshot Of(Scene scene)
        {
            Rect[] clips = new Rect[scene.Clips.Length];
            CornerRadii[] radii = new CornerRadii[clips.Length];
            DrawTransform[] transforms = new DrawTransform[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = scene.Clips[i].Bounds;
                radii[i] = scene.Clips[i].CornerRadii;
                transforms[i] = scene.Clips[i].Transform;
            }

            return new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(), scene.Shadows.ToArray(),
                scene.Underlines.ToArray(), scene.LayerComposites.ToArray(), clips, radii, transforms, scene.Batches.ToArray(), scene.Layers.ToArray());
        }

        public void AssertSameAs(Snapshot other)
        {
            CollectionAssert.AreEqual(other.Quads, Quads, "quads");
            CollectionAssert.AreEqual(other.Sprites, Sprites, "sprites");
            CollectionAssert.AreEqual(other.ColorSprites, ColorSprites, "colour sprites");
            CollectionAssert.AreEqual(other.Shadows, Shadows, "shadows");
            CollectionAssert.AreEqual(other.Underlines, Underlines, "underlines");
            CollectionAssert.AreEqual(other.Composites, Composites, "composites");
            CollectionAssert.AreEqual(other.Clips, Clips, "clips");
            CollectionAssert.AreEqual(other.ClipRadii, ClipRadii, "clip radii");
            CollectionAssert.AreEqual(other.ClipTransforms, ClipTransforms, "clip transforms");
            CollectionAssert.AreEqual(other.Batches, Batches, "batches");
            CollectionAssert.AreEqual(other.Layers, Layers, "layers");
        }
    }

    /// <summary>
    /// Asserts that the frame just rendered, built with replay, equals a full repaint of the same tree, which
    /// it then renders. Returns the counts of the retained frame.
    /// </summary>
    private static (int Painted, int Replayed) AssertSameAsFullRepaint(Harness ui)
    {
        PaintContext paint = ui.Host.PaintContext!;
        (int, int) counts = (paint.PaintedNodes, paint.ReplayedNodes);
        Snapshot retained = Snapshot.Of(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(0, paint.ReplayedNodes, "the reference frame repaints everything");
        Snapshot.Of(ui.Scene).AssertSameAs(retained);
        return counts;
    }

    private static int CountNodes(Node node)
    {
        int count = node.IsVisible ? 1 : 0;
        if (!node.IsVisible)
            return 0;
        foreach (Node child in node.Children)
            count += CountNodes(child);
        return count;
    }

    /// <summary>A column of rows, each a box with a label.</summary>
    private static (ColumnLayout Root, List<StackLayout> Boxes, List<TextNode> Labels) Grid(int rows, int columns)
    {
        var boxes = new List<StackLayout>();
        var labels = new List<TextNode>();
        ColumnLayout root = Column().Gap(2);
        for (int r = 0; r < rows; r++)
        {
            RowLayout row = Row().Gap(2);
            for (int c = 0; c < columns; c++)
            {
                TextNode label = Text("ab").Color(Blue);
                StackLayout box = Stack(label).Width(30).Height(20).Background(Red).CornerRadius(3);
                boxes.Add(box);
                labels.Add(label);
                row.Add(box);
            }

            root.Add(row);
        }

        return (root, boxes, labels);
    }

    [TestMethod]
    public void AnIdleRepaintReplaysTheRootAndPaintsNothing()
    {
        (ColumnLayout root, _, _) = Grid(4, 4);
        using var ui = Harness.Open(() => root);
        ui.Host.PatchesFrames = false; // A full frame: what it replays (PatchedFrameTests has the patched ones).
        Snapshot before = Snapshot.Of(ui.Scene);

        ui.Host.RequestPaint();
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(0, ui.Host.PaintContext!.PaintedNodes);
        Assert.AreEqual(1, ui.Host.PaintContext.ReplayedNodes, "the root's range holds the whole frame");
        Snapshot.Of(ui.Scene).AssertSameAs(before);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void AChangedColourRepaintsTheNodeAndItsAncestorsOnly(float scale)
    {
        (ColumnLayout root, List<StackLayout> boxes, _) = Grid(4, 5);
        using var ui = Harness.Open(() => root, scale: scale);
        ui.Host.PatchesFrames = false;

        boxes[7].Background(Green);
        ui.Settle();
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(3, painted, "the box, its row and the column");
        Assert.AreEqual(1 + 3 + 4, replayed, "the box's label, the other rows and the other boxes of its row");
        Assert.AreEqual(Green, ui.Scene.Quads[7].Background);
    }

    [TestMethod]
    public void ALayoutChangeRepaintsWhatItLaysOutAndReplaysWhatOnlyMoves()
    {
        (ColumnLayout root, List<StackLayout> boxes, List<TextNode> labels) = Grid(3, 3);
        using var ui = Harness.Open(() => root);

        // Wider text in a fixed-size box: only the label is laid out again.
        labels[0].Content = "abcd";
        ui.Settle();
        (int painted, _) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(4, painted, "label, box, row, column");

        // A wider first box moves the two boxes after it by 10 pixels: they replay, moved. Its label is
        // measured again under the new width, so it paints again.
        boxes[0].Width(40);
        ui.Settle();
        (painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(4, painted, "the label, the box, its row and the column");
        Assert.AreEqual(2 + 2, replayed, "the moved boxes and the other rows");
    }

    [TestMethod]
    public void AScaleChangeRepaintsEverything()
    {
        (ColumnLayout root, _, _) = Grid(3, 3);
        using var ui = Harness.Open(() => root);
        ui.Window.Resize(new Size(400, 300), 2);
        ui.Settle();
        Assert.AreEqual(CountNodes(root), ui.Host.PaintContext!.PaintedNodes);
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void ScrollingByWholePixelsReplaysTheContentMoved(float scale)
    {
        (ColumnLayout content, _, _) = Grid(20, 3);
        var scroll = new ScrollBox();
        StackLayout viewport = Stack(scroll).Clip().Width(120).Height(100);
        using var ui = Harness.Open(() =>
        {
            scroll.Add(content);
            return Stack(viewport);
        }, scale: scale);
        Assert.IsTrue(ui.Scene.Quads.Length < 60, "rows outside the viewport are dropped");

        // Rows that nothing of can be seen are left out of the scene, so the content's range is incomplete and paints
        // again when it moves: the rows in view replay moved, those still out of view are skipped, and those coming into
        // view paint.
        scroll.Offset = 45;
        ui.Settle();
        int skipped = ui.Host.PaintContext!.DroppedNodes;
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.IsGreaterThan(0, skipped, "rows out of view are skipped");
        Assert.IsGreaterThan(5, replayed, "the rows still in view replay, moved");
        Assert.IsLessThan(40, painted, "the scroll box, the nodes above it, the content and the rows coming into view (of 82 nodes): " + painted);

        scroll.Offset = 0;
        ui.Settle();
        (painted, replayed) = AssertSameAsFullRepaint(ui);
        Assert.IsGreaterThan(5, replayed);
        Assert.IsLessThan(40, painted);
    }

    [TestMethod]
    public void AMoveByPartOfAPixelRepaints()
    {
        (ColumnLayout content, _, _) = Grid(3, 3);
        var scroll = new ScrollBox();
        using var ui = Harness.Open(() =>
        {
            scroll.Add(content);
            return Stack(scroll);
        }, scale: 2);

        scroll.Offset = 0.25f; // Half a device pixel.
        ui.Settle();
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(0, replayed);
        Assert.AreEqual(CountNodes(ui.Root), painted);

        scroll.Offset = 0.75f; // Moved by one device pixel from there.
        ui.Settle();
        (_, replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(1, replayed);
    }

    [TestMethod]
    public void AChangedClipAroundACleanSubtreeIsAppliedAgain()
    {
        (ColumnLayout content, _, _) = Grid(4, 4);
        StackLayout viewport = Stack(content).Clip().Width(60).Height(50).CornerRadius(4);
        using var ui = Harness.Open(() => Stack(viewport));

        // The clip's radii change: the content replays under the new clip entry.
        viewport.CornerRadius(10);
        ui.Settle();
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(2, painted, "the clipping node and the root");
        Assert.AreEqual(1, replayed, "the content");
        Assert.AreEqual(new CornerRadii(10), ui.Scene.Clips[1].CornerRadii);

        // The clip grows (the content is laid out again under the wider constraints, except what does not
        // depend on them), and what the old clip dropped reappears.
        viewport.Width(100).Height(70);
        ui.Settle();
        AssertSameAsFullRepaint(ui);
        Assert.AreEqual(new Rect(0, 0, 100, 70), ui.Scene.Clips[1].Bounds);
    }

    [TestMethod]
    [DataRow(1f, 0f)]
    [DataRow(2f, 0f)]
    [DataRow(1f, 130f)]
    [DataRow(2f, 130f)]
    public void AClippingChildMovedUnderAClippingParentReplaysWhatItsOldClipDropped(float scale, float start)
    {
        // A clipping node (the chunk) cut short by the viewport's clip around it, then moved by whole pixels: the
        // text editor's chunks scrolling into view. Starting at 130 the chunk lies wholly outside at first.
        (ColumnLayout content, _, _) = Grid(12, 3);
        StackLayout chunk = Stack(content).Clip().Width(110).Height(260);
        var scroll = new ScrollBox { Offset = start };
        StackLayout viewport = Stack(scroll).Clip().Width(120).Height(100);
        using var ui = Harness.Open(() =>
        {
            scroll.Add(Column(Stack().Width(10).Height(120), chunk));
            return Stack(viewport);
        }, scale: scale);

        foreach (float offset in new[] { 60f, 140f, 100f, 0f, 200f })
        {
            scroll.Offset = offset;
            ui.Settle();
            AssertSameAsFullRepaint(ui);
        }
    }

    [TestMethod]
    public void ASubtreeSkippedByAnEmptyClipRepaintsWhenTheClipAroundItChanges()
    {
        StackLayout inner = Stack(Stack().Width(10).Height(10).Background(Red)).Clip().Width(20).Height(20).Padding(0);
        RowLayout row = Row(Stack().Width(50).Height(10), inner); // inner at x = 50
        StackLayout viewport = Stack(row).Clip().Width(40).Height(30);
        using var ui = Harness.Open(() => Stack(viewport));
        Assert.AreEqual(0, ui.Scene.Quads.Length, "the inner clip lies outside the viewport: its content is never painted");

        viewport.Width(70);
        ui.Settle();
        AssertSameAsFullRepaint(ui);
        Assert.AreEqual(1, ui.Scene.Quads.Length, "the red box is visible now");
        Assert.AreEqual(Red, ui.Scene.Quads[0].Background);
    }

    [TestMethod]
    public void HoverRepaintsOnlyTheHoveredButton()
    {
        using var ui = Harness.Open(() => Row(Button("One", () => { }), Button("Two", () => { }), Button("Three", () => { })).Gap(10));
        ui.Host.PatchesFrames = false;
        ui.Window.Move(5, 5);
        ui.Settle();
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(2, painted, "the button and the row");
        Assert.AreEqual(1 + 2, replayed, "its label and the other buttons");
    }

    [TestMethod]
    public void DisablingANodeRepaintsItsWholeSubtree()
    {
        StackLayout button = Button("One", () => { });
        using var ui = Harness.Open(() => Row(button, Button("Two", () => { })));
        button.Enabled(false);
        Assert.IsTrue(ui.Window.Frame());
        PaintContext paint = ui.Host.PaintContext!;
        Assert.AreEqual(3, paint.PaintedNodes, "the row, the button and its label");
        Assert.AreEqual(1, paint.ReplayedNodes);

        // The button's disabled colours fade in; the frames after the first repaint the button alone.
        ui.Settle();
        AssertSameAsFullRepaint(ui);
    }

    [TestMethod]
    public void ShowingAHiddenNodeRepaintsIt()
    {
        StackLayout hidden = Stack().Width(10).Height(10).Background(Red).Visible(false);
        using var ui = Harness.Open(() => Column(Stack().Width(10).Height(10).Background(Blue), hidden));
        Assert.AreEqual(1, ui.Scene.Quads.Length);
        hidden.Visible(true);
        ui.Settle();
        AssertSameAsFullRepaint(ui);
        Assert.AreEqual(2, ui.Scene.Quads.Length);
    }

    [TestMethod]
    public void ChildrenOfAGroupOpacityNodeReplayInsideItsLayer()
    {
        (ColumnLayout content, List<StackLayout> boxes, _) = Grid(2, 2);
        StackLayout group = Stack(content).Opacity(0.5f);
        using var ui = Harness.Open(() => Stack(group));
        Assert.AreEqual(2, ui.Scene.Layers.Length);

        boxes[0].Background(Green);
        ui.Settle();
        AssertSameAsFullRepaint(ui);

        group.Opacity(0.25f);
        ui.Settle();
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(2, painted, "the group and the root");
        Assert.AreEqual(1, replayed, "its content, inside the new layer");
        Assert.AreEqual(0.25f, ui.Scene.LayerComposites[0].Opacity);
    }

    [TestMethod]
    public void ChangingOneNodeEveryFrameAllocatesNothing()
    {
        (ColumnLayout root, List<StackLayout> boxes, _) = Grid(10, 10);
        using var ui = Harness.Open(() => root);
        void Frame(int i)
        {
            boxes[i % boxes.Count].BackgroundColor = (i & 1) == 0 ? Green : Red;
            ui.Settle();
        }

        // Under Native AOT the first call through an interface call site that is not devirtualized allocates
        // the site's dispatch cache, so a whole pass runs before the measured one.
        long bytes = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 40; i++)
                Frame(i);
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void EvictionNeverTakesAGlyphThatAReplayedRangeDraws()
    {
        // A 64-texel page holds nine 20 x 20 glyphs; every label below has new glyphs, so pages fill quickly.
        var labels = new List<TextNode>();
        TextNode still = Text("ab");
        using var ui = Harness.Open(() =>
        {
            ColumnLayout column = Column(still);
            for (int i = 0; i < 4; i++)
            {
                TextNode label = Text("");
                labels.Add(label);
                column.Add(label);
            }

            return column;
        }, maxTextureSize: 64);
        ui.Text.GlyphSizeOverride = (20, 20);
        GlyphAtlas atlas = ui.Host.Atlas!;
        atlas.EvictionAge = 2;

        for (int frame = 0; frame < 40; frame++)
        {
            labels[frame % labels.Count].Content = ((char)('c' + frame % 20)).ToString() + (char)('C' + frame % 23);
            ui.Settle();
            foreach (MonoSprite sprite in ui.Scene.MonoSprites)
                Assert.IsTrue(atlas.Holds(sprite.Texture, sprite.Source), "frame " + frame + ": a drawn glyph was evicted");
        }

        Assert.IsTrue(atlas.EvictedCount > 0, "the test must make the atlas evict");
        Assert.IsTrue(atlas.PageCount <= 3, "evicted space is reused: " + atlas.PageCount + " pages");
        Assert.AreEqual(2 + 2 * labels.Count, ui.Scene.MonoSprites.Length, "the still label and two glyphs per changing label");
        Assert.AreEqual(1, ui.Host.PaintContext!.ReplayedNodes > 0 ? 1 : 0, "the still label is replayed, not painted");
    }

    [TestMethod]
    public void AReplayedImageUnderARoundedClipEqualsAFullRepaint()
    {
        using var bitmap = new Bitmap(4, 4, new byte[4 * 4 * 4]);
        var image = new PrimitivePaintTests.Canvas(20, 20, c => c.DrawImage(bitmap, new Rect(0, 0, 20, 20), new CornerRadii(3), opacity: 0.5f, nearest: true));
        Color color = Red;
        var changing = new PrimitivePaintTests.Canvas(20, 20, c => c.FillRect(new Rect(0, 0, 20, 20), color));
        using var ui = Harness.Open(() => Row(Stack(image).Clip().CornerRadius(6), changing));
        ui.Host.PatchesFrames = false; // A full frame, which replays the image.
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);

        color = Blue;
        changing.Repaint();
        ui.Settle();
        (_, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.IsTrue(replayed > 0, "the image is replayed");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        Assert.AreNotEqual(default, ui.Scene.Clips[1].CornerRadii);
    }

    [TestMethod]
    public void ScrollFramesOverLeftOutRangesAllocateNothing()
    {
        var rows = new Node[200];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = Row(Text("Row " + i), Stack().Width(10).Height(10).Background(Color.Rgb(0, 0, 200))).Gap(8);
        var scroll = new ScrollBox();
        using Harness ui = Harness.Open(() =>
        {
            scroll.Add(Column(rows));
            return Stack(scroll).Clip().Width(200).Height(150);
        }, 200, 150);
        int n = 0;
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
            {
                scroll.Offset = (n++ % 10) * 23;
                ui.Settle();
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.IsGreaterThan(0, ui.Host.PaintContext!.DroppedNodes, "rows out of view are left out");
        Assert.AreEqual(0, bytes);
    }
}
