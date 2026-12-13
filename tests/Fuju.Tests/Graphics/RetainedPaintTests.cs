using Fuju.Graphics;
using Fuju.Testing;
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
    private sealed record Snapshot(Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines, LayerComposite[] Composites, Rect[] Clips, CornerRadii[] ClipRadii, DrawTransform[] ClipTransforms, ClipRect[] ClipEntries, Batch[] Batches, LayerInfo[] Layers)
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
                scene.Underlines.ToArray(), scene.LayerComposites.ToArray(), clips, radii, transforms, scene.Clips.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());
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
            CollectionAssert.AreEqual(other.ClipEntries, ClipEntries, "clip entries");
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
    [DataRow(1f)]
    [DataRow(2f)]
    public void ScrollingByWholePixelsReplaysTurnedAndScaledContentMoved(float scale)
    {
        // Each row holds a square that turns what it paints and a box that the Scale modifier shrinks: both push a
        // transform of the scene's inside the row's range, which replays with the transform pushed again where the row
        // is now.
        ColumnLayout content = Column().Gap(2);
        for (int r = 0; r < 20; r++)
            content.Add(Row(new TurnedSquare(Red, 10 + 7 * r), Stack(Text("ab").Color(Blue)).Width(30).Height(20).Background(Green).Scale(0.75f)).Gap(2));
        var scroll = new ScrollBox();
        StackLayout viewport = Stack(scroll).Clip().Width(120).Height(100);
        using var ui = Harness.Open(() =>
        {
            scroll.Add(content);
            return Stack(viewport);
        }, scale: scale);
        Assert.IsTrue(ui.Scene.Clips.ToArray().Any(c => !c.Transform.IsScaleTranslate), "the squares are turned");

        foreach (float offset in new[] { 45f, 13f, 0f })
        {
            scroll.Offset = offset;
            ui.Settle();
            (int painted, int replayed) = AssertSameAsFullRepaint(ui);
            Assert.IsGreaterThan(5, replayed, "the rows still in view replay, moved, at " + offset);
            // The nodes above the rows and two rows of four coming into view; every row still in view replays whole.
            Assert.IsLessThanOrEqualTo(16, painted, "at " + offset + ": " + painted);
        }
    }

    /// <summary>A square painted turned about its centre.</summary>
    private sealed class TurnedSquare(Color color, float degrees) : Node
    {
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(20, 20));

        protected override void PaintContent(PaintContext context)
        {
            PaintContext.TransformState saved = context.PushTransform(AffineTransform.CreateRotationDegrees(degrees, new Point(10, 10)));
            context.FillRect(new Rect(3, 3, 14, 14), color);
            context.PopTransform(saved);
        }
    }

    [TestMethod]
    [DataRow(1f, 0f)]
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
    [DataRow(false)]
    [DataRow(true)]
    public void ANodeMovedToAnotherWindowIsPaintedThereAfresh(bool sink)
    {
        // Two windows painted alike number their paintings alike, so what a node kept of its window would match the other's.
        var first = new MovableColumn();
        var second = new MovableColumn();
        var moved = new SquareNode(Red);
        var replaced = new SquareNode(Blue);
        first.Add(new SquareNode(Green));
        first.Add(moved);
        second.Add(new SquareNode(Green));
        second.Add(replaced);
        using var a = Harness.Open(new TestOptions { PaintsIntoSink = sink }, () => first);
        using var b = Harness.Open(new TestOptions { PaintsIntoSink = sink }, () => second);

        first.Remove(moved);
        second.Remove(replaced);
        second.Add(moved);
        b.Settle();
        if (sink)
            StringAssert.Contains(b.Window.RecordingSink!.Describe(moved), "FillQuad [0,0,20,20] bg=rgba(1,0,0,1)");
        else
            CollectionAssert.AreEqual(new[] { Green, Red }, b.Scene.Quads.ToArray().Select(q => q.Background).ToArray());
    }

    /// <summary>A column whose children can be taken out and added.</summary>
    private sealed class MovableColumn : Fuju.Layout
    {
        public void Add(Node child) => AddChild(child);

        public void Remove(Node child) => RemoveChildAt(IndexOfChild(child));

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            for (int i = 0; i < children.Count; i++)
            {
                children[i].Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
                children[i].Place(0, i * 20);
            }

            return constraints.Max;
        }
    }

    /// <summary>A node without style that fills itself with a colour.</summary>
    private sealed class SquareNode(Color color) : Node
    {
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(20, 20));

        protected override void PaintContent(PaintContext context) => context.FillRect(new Rect(0, 0, 20, 20), color);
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
}
