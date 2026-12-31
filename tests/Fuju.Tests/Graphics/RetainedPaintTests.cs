using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Graphics.FrameTestSupport;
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

    [TestMethod]
    public void AChangedColourRepaintsTheNodeAndItsAncestorsOnly()
    {
        (ColumnLayout root, List<StackLayout> boxes, _) = Grid(4, 5);
        using var ui = Harness.Open(() => root, scale: 2);
        ui.Host.PatchesFrames = false;

        boxes[7].Background(Green);
        ui.Settle();
        (int painted, int replayed) = AssertSameAsFullRepaint(ui);
        Assert.AreEqual(3, painted, "the box, its row and the column");
        Assert.AreEqual(1 + 3 + 4, replayed, "the box's label, the other rows and the other boxes of its row");
        Assert.AreEqual(Green, ui.Scene.Quads[7].Background);
    }

    [TestMethod]
    public void ScrollingByWholePixelsReplaysTheContentMoved()
    {
        (ColumnLayout content, _, _) = Grid(20, 3);
        var scroll = new ScrollBox();
        StackLayout viewport = Stack(scroll).Clip().Width(120).Height(100);
        using var ui = Harness.Open(() =>
        {
            scroll.Add(content);
            return Stack(viewport);
        }, scale: 2);
        Assert.IsTrue(ui.Scene.Quads.Length < 60, "rows outside the viewport are dropped");

        // Rows that nothing of can be seen are left out of the scene, so the content's range is incomplete and paints
        // again when it moves: the rows in view replay moved, those still out of view are skipped, and those coming into
        // view paint.
        scroll.Offset = 45;
        ui.Settle();
        int skipped = ui.Host.SceneTarget!.DroppedNodes;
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
    public void PathsReplayWithTheirOwnGeometryAndPaintsWhenEarlierPathsChange()
    {
        VectorPath triangle = VectorPath.Parse("M0 0 L20 0 L10 20 Z");
        VectorPath square = VectorPath.Parse("M0 0 H20 V20 H0 Z M5 5 H15 V15 H5 Z", FillRule.EvenOdd);
        var gradientShape = new PathBuilder().MoveTo(0, 0).LineTo(20, 4).LineTo(12, 20).Close();
        GradientStop[] three = [new(0, Red), new(0.5f, Green), new(1, Blue)];
        GradientStop[] two = [new(0, Blue), new(1, Red)];
        bool changed = false;

        // The first node's path and gradient grow, so the replayed ones move within the scene's arrays.
        var first = new TestCanvas(20, 20, c =>
        {
            c.FillPath(changed ? square : triangle, default, 1, Red);
            c.DrawPath(gradientShape, default, 1, PaintBrush.LinearGradient(default, new Point(20, 0), changed ? three : two));
        });
        var second = new TestCanvas(20, 20, c =>
        {
            c.FillPath(triangle, default, 1, Green);
            c.DrawPath(gradientShape, default, 1, PaintBrush.RadialGradient(new Point(10, 10), 10, three));
        });
        var scroll = new ScrollBox();
        using var ui = Harness.Open(() =>
        {
            scroll.Add(Column(first, second).Gap(10));
            return Stack(scroll).Width(60).Height(100);
        });
        ui.Host.PatchesFrames = false;
        Assert.HasCount(4, ui.Scene.PathFills.ToArray());

        changed = true;
        first.Repaint();
        ui.Settle();
        Assert.IsGreaterThan(0, AssertSameAsFullRepaint(ui, "an earlier path changed").Replayed);

        scroll.Offset = 6;
        ui.Settle();
        Assert.IsGreaterThan(0, AssertSameAsFullRepaint(ui, "scrolled").Replayed);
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

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.25f)]
    [DataRow(2f)]
    public void ContentMovedByAFractionOfAPixelReplaysAllButItsGlyphs(float scale)
    {
        // Rows that hold every kind of thing but text replay where the move puts them; a row with text paints again, since
        // its glyphs are drawn from other masks there.
        var shape = new PathBuilder().MoveTo(0, 0).LineTo(20, 4).LineTo(12, 13).Close();
        GradientStop[] stops = [new(0, Red), new(1, Blue)];
        ColumnLayout content = Column().Gap(2);
        for (int r = 0; r < 12; r++)
        {
            var canvas = new TestCanvas(30, 20, c =>
            {
                c.DrawShadow(new Rect(3, 3, 20, 9), new CornerRadii(2), new BoxShadow(0.4f, 1.3f, 3, 0.5f, Blue));
                if (c.PushClip(new Rect(2.3f, 1.7f, 25.1f, 17.4f), new CornerRadii(3)))
                {
                    c.FillQuad(new Rect(3.1f, 3.3f, 20.4f, 9.2f), Red, Blue, new Edges(0.7f), new CornerRadii(2.2f));
                    c.DrawPath(shape, new Point(4.4f, 5.2f), 0.9f, PaintBrush.LinearGradient(default, new Point(20, 0), stops));
                    c.PopClip();
                }

                c.DrawUnderline(2.2f, 15.1f, 21.3f, 1.1f, Green, wavy: true);
                c.PushLayer(new Rect(1.1f, 1.1f, 12.2f, 9.9f), new CornerRadii(2), 0.5f);
                c.FillRect(new Rect(0, 0, 9.3f, 9.3f), Green);
                c.FillRect(new Rect(5, 5, 9.3f, 9.3f), Blue);
                c.PopLayer();
            });
            content.Add(Row(canvas, new TurnedSquare(Red, 10 + 7 * r), Stack().Width(9.3f).Height(20).Background(Green).Scale(0.75f)).Gap(2));
            content.Add(Text("ab").Color(Blue));
        }

        StackLayout viewport = Stack(content.Translate(0, 0)).Clip().Width(120).Height(100);
        using var ui = Harness.Open(() => Stack(viewport), scale: scale);
        foreach (float offset in new[] { 0.3f, 7.77f, 7.8f, 31.4f, 2.5f })
        {
            content.Translate(offset / 3, -offset);
            ui.Settle();
            (_, int replayed) = AssertSameAsFullRepaint(ui, "at " + offset);
            Assert.IsGreaterThan(20, replayed, "what holds no text, of 49 nodes, at " + offset);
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
    [DataRow(false)]
    [DataRow(true)]
    public void ChangingOneNodeEveryFrameAllocatesNothing(bool sink)
    {
        (ColumnLayout root, List<StackLayout> boxes, _) = Grid(4, 5);
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = sink }, () => root);
        int Frames() => sink ? ui.Window.RecordingSink!.FrameCount : ui.Renderer.RenderCount;
        Allocations.AssertNone(40, i =>
        {
            int before = Frames();
            boxes[7].BackgroundColor = (i & 1) == 0 ? Green : Red;
            ui.Settle();
            if (Frames() == before)
                Assert.Fail("Changing the background did not produce a frame.");
        });
    }
}
