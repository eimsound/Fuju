using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

internal static class FrameTestSupport
{
    /// <summary>A path with what it refers to in the scene, wherever in the scene's arrays that lies.</summary>
    internal sealed record PathContent(PathFill Fill, PathPiece[] Pieces, Point[] Points, PathPaint[] Paints, GradientStop[] Stops)
    {
        public static PathContent[] Of(Scene scene)
        {
            var paths = new PathContent[scene.PathFills.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                PathFill fill = scene.PathFills[i];
                PathPaint[] paints = scene.PaintsOf(fill).ToArray();
                GradientStop[] stops = scene.StopsOf(paints, out uint first).ToArray();
                foreach (ref PathPaint paint in paints.AsSpan())
                    paint.StopStart = PathPaint.IsGradient(paint.Kind) ? paint.StopStart - first : 0;
                PathPiece[] pieces = scene.PiecesOf(fill).ToArray();
                Point[] points = scene.VerticesOf(fill).ToArray();
                fill.PieceStart = fill.VertexStart = fill.PaintStart = 0;
                paths[i] = new PathContent(fill, pieces, points, paints, stops);
            }

            return paths;
        }

        public void AssertSameAs(PathContent other, string what)
        {
            Assert.AreEqual(other.Fill, Fill, what);
            CollectionAssert.AreEqual(other.Pieces, Pieces, what + ": pieces");
            CollectionAssert.AreEqual(other.Points, Points, what + ": points");
            CollectionAssert.AreEqual(other.Paints, Paints, what + ": paints");
            CollectionAssert.AreEqual(other.Stops, Stops, what + ": stops");
        }
    }

    /// <summary>Draw commands, clips and layers of a frame of boxes, text and paths.</summary>
    internal sealed record Snapshot(Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines,
        LayerComposite[] Composites, ClipRect[] Clips, Batch[] Batches, LayerInfo[] Layers, PathContent[] Paths)
    {
        public static Snapshot Of(Scene scene) => new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(),
            scene.Shadows.ToArray(), scene.Underlines.ToArray(), scene.LayerComposites.ToArray(), scene.Clips.ToArray(), scene.Batches.ToArray(),
            scene.Layers.ToArray(), PathContent.Of(scene));

        public void AssertSameAs(Snapshot other, string what)
        {
            CollectionAssert.AreEqual(other.Quads, Quads, what + ": quads");
            CollectionAssert.AreEqual(other.Sprites, Sprites, what + ": sprites");
            CollectionAssert.AreEqual(other.ColorSprites, ColorSprites, what + ": colour sprites");
            CollectionAssert.AreEqual(other.Shadows, Shadows, what + ": shadows");
            CollectionAssert.AreEqual(other.Underlines, Underlines, what + ": underlines");
            CollectionAssert.AreEqual(other.Composites, Composites, what + ": composites");
            CollectionAssert.AreEqual(other.Clips, Clips, what + ": clips");
            CollectionAssert.AreEqual(other.Batches, Batches, what + ": batches");
            CollectionAssert.AreEqual(other.Layers, Layers, what + ": layers");
            Assert.HasCount(other.Paths.Length, Paths, what + ": paths");
            for (int i = 0; i < Paths.Length; i++)
                Paths[i].AssertSameAs(other.Paths[i], $"{what}: path {i}");
        }
    }

    /// <summary>The frame just rendered equals a full repaint at the same time, which it then renders.</summary>
    public static (int Painted, int Replayed) AssertSameAsFullRepaint(Harness ui, string what = "")
    {
        PaintContext paint = ui.Host.PaintContext!;
        var counts = (paint.PaintedNodes, paint.ReplayedNodes);
        Snapshot kept = Snapshot.Of(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        Snapshot.Of(ui.Scene).AssertSameAs(kept, what);
        return counts;
    }

    /// <summary>A column of rows, each a box with a label.</summary>
    public static (ColumnLayout Root, List<StackLayout> Boxes, List<TextNode> Labels) Grid(int rows, int columns)
    {
        var boxes = new List<StackLayout>();
        var labels = new List<TextNode>();
        ColumnLayout root = Column().Gap(2);
        for (int r = 0; r < rows; r++)
        {
            RowLayout row = Row().Gap(2);
            for (int c = 0; c < columns; c++)
            {
                TextNode label = Text("ab").Color(Color.Rgb(0, 0, 255));
                StackLayout box = Stack(label).Width(30).Height(20).Background(Color.Rgb(255, 0, 0)).CornerRadius(3);
                boxes.Add(box);
                labels.Add(label);
                row.Add(box);
            }

            root.Add(row);
        }

        return (root, boxes, labels);
    }
}
