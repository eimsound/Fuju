using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

internal static class FrameTestSupport
{
    /// <summary>Draw commands, clips and layers of a frame of boxes and text.</summary>
    internal sealed record Snapshot(Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines,
        LayerComposite[] Composites, ClipRect[] Clips, Batch[] Batches, LayerInfo[] Layers)
    {
        public static Snapshot Of(Scene scene) => new(scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(),
            scene.Shadows.ToArray(), scene.Underlines.ToArray(), scene.LayerComposites.ToArray(), scene.Clips.ToArray(), scene.Batches.ToArray(),
            scene.Layers.ToArray());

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
