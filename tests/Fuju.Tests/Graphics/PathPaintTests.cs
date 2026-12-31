using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting paths and icons: what reaches the scene, clipping, paint-time scale, direction, and builders.
/// </summary>
[TestClass]
public sealed class PathPaintTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    private static readonly VectorPath Square = VectorPath.Parse("M0 0 H10 V10 H0 Z");

    private static PathPiece[] Pieces(Scene scene, int index) => ScenePaths.Pieces(scene, index);

    private static Point[] Points(Scene scene, int index) => ScenePaths.Points(scene, index);

    [TestMethod]
    public void AFilledPathIsAPathFillOfTrianglesAtTheDeviceScale()
    {
        const float scale = 1.5f;
        using var ui = Harness.Open(() => new TestCanvas(40, 40, c => c.FillPath(Square, new Point(4.3f, 6), 2, Red)), scale: scale);
        Assert.AreEqual(1, ui.Scene.PathFills.Length);
        PathFill path = ui.Scene.PathFills[0];
        Assert.AreEqual(Red, path.Color);
        Assert.AreEqual(4.3f * scale, path.Bounds.X, 1 / 512f, "not snapped to whole pixels, only to 1/256 of one");
        Assert.AreEqual(6 * scale, path.Bounds.Y, 1 / 512f);
        Assert.AreEqual(20 * scale, path.Bounds.Width, 1e-4f, "a 10-unit square at two pixels per unit");
        Assert.AreEqual(20 * scale, path.Bounds.Height, 1e-4f);
        PathPiece[] pieces = Pieces(ui.Scene, 0);
        Assert.AreEqual(1, pieces.Length);
        Assert.AreEqual(6u, pieces[0].VertexCount, "the square's fan: two triangles");
        Assert.AreEqual(1f, pieces[0].Alpha);
        Assert.AreEqual(0u, pieces[0].Flags & PathPiece.EvenOddFlag);
        foreach (Point point in Points(ui.Scene, 0))
            Assert.IsTrue(point.X >= 0 && point.Y >= 0 && point.X <= path.Bounds.Width && point.Y <= path.Bounds.Height, "relative to the bounds");
    }

    [TestMethod]
    public void ARenderersCopyOfThePathsSendsThoseThatDifferAndStartsOverWithANewBuffer()
    {
        static Harness Draw(int count) => Harness.Open(() => new TestCanvas(80, 20, c =>
        {
            for (int i = 0; i < count; i++)
                c.FillPath(Square, new Point(20 * i, 4), 1, Red);
        }));

        using Harness two = Draw(2), three = Draw(3);
        var layout = new PathCoverageLayout();
        byte[] copy = [];
        List<(int, int)> Sent(Scene scene, bool isHeld)
        {
            layout.Build(scene, new PixelSize(400, 300), 8192);
            var sent = new List<(int, int)>();
            foreach ((int, int) range in layout.UpdateCopy(scene, ref copy, isHeld))
                sent.Add(range);
            return sent;
        }

        CollectionAssert.AreEqual(new[] { (0, 3) }, Sent(three.Scene, isHeld: false));
        Assert.IsEmpty(Sent(three.Scene, isHeld: true));
        Assert.IsEmpty(Sent(two.Scene, isHeld: true));
        Assert.IsEmpty(Sent(three.Scene, isHeld: true), "the third path is still in the buffer, after those drawn");

        CollectionAssert.AreEqual(new[] { (0, 2) }, Sent(two.Scene, isHeld: false));
        CollectionAssert.AreEqual(new[] { (2, 1) }, Sent(three.Scene, isHeld: true), "the new buffer never had the third path");
    }

    [TestMethod]
    public void DirectionalGlyphsMirrorInARightToLeftLayoutAndOthersDoNot()
    {
        var host = Row(Icon(Glyphs.ChevronEnd), Icon(Glyphs.ChevronStart), Icon(Glyphs.Checkmark));
        using var ui = Harness.Open(() => host);
        // Each icon's bounds from the left of its 16-pixel box, and its triangles' points from them, x negated when
        // mirrored: a mirrored glyph's triangles are its own, mirrored.
        Rect[] boxes = [new(0, 0, 16, 16), new(16, 0, 16, 16), new(32, 0, 16, 16)];
        (Rect Bounds, Point[] Points) Shape(int index, Rect box, bool mirrored)
        {
            PathFill path = ui.Scene.PathFills[index];
            Rect b = path.Bounds;
            Point[] points = Points(ui.Scene, index);
            if (!mirrored)
                return (new Rect(b.X - box.X, b.Y, b.Width, b.Height), points);
            for (int i = 0; i < points.Length; i++)
                points[i] = new Point(MathF.Round((b.Width - points[i].X) * 1024) / 1024, MathF.Round(points[i].Y * 1024) / 1024);
            return (new Rect(box.Right - b.Right, b.Y, b.Width, b.Height), points);
        }

        static (Rect, Point[]) Rounded((Rect Bounds, Point[] Points) shape) =>
            (shape.Bounds, Array.ConvertAll(shape.Points, p => new Point(MathF.Round(p.X * 1024) / 1024, MathF.Round(p.Y * 1024) / 1024)));

        (Rect, Point[]) endLtr = Rounded(Shape(0, boxes[0], false)), startLtr = Rounded(Shape(1, boxes[1], false));
        (Rect, Point[]) checkLtr = Rounded(Shape(2, boxes[2], false));

        host.Direction(LayoutDirection.RightToLeft);
        ui.Settle();
        // In a right-to-left row the first icon is at the right; ChevronEnd now points left, like ChevronStart did.
        Rect end = ui.Scene.PathFills[0].Bounds;
        Assert.IsTrue(end.X >= 400 - 16 && endLtr.Item1.X < 16, "the first icon moved to the right");
        (Rect, Point[]) endRtl = Shape(0, new Rect(400 - 16, 0, 16, 16), true);
        (Rect, Point[]) startRtl = Shape(1, new Rect(400 - 32, 0, 16, 16), true);
        (Rect, Point[]) checkRtl = Rounded(Shape(2, new Rect(400 - 48, 0, 16, 16), false));
        Assert.AreEqual(endLtr.Item1.Width, endRtl.Item1.Width, 1e-3f, "ChevronEnd keeps its size");
        Assert.AreEqual(endLtr.Item1.X, endRtl.Item1.X, 1e-3f, "ChevronEnd mirrored in its box");
        CollectionAssert.AreEqual(endLtr.Item2, endRtl.Item2, "ChevronEnd is mirrored");
        CollectionAssert.AreEqual(startLtr.Item2, startRtl.Item2, "ChevronStart is mirrored");
        Assert.AreEqual(checkLtr.Item1.X, checkRtl.Item1.X, 1e-3f, "the check mark keeps its place in its box");
        Assert.AreEqual(checkLtr.Item1.Width, checkRtl.Item1.Width, 1e-3f, "the check mark keeps its size");
        CollectionAssert.AreEqual(checkLtr.Item2, checkRtl.Item2, "the check mark keeps its shape");
    }

    [TestMethod]
    public void ABuilderPaintedTwiceInAFrameDrawsTwoShapesAndEmptyShapesNone()
    {
        var builder = new PathBuilder();
        var canvas = new TestCanvas(80, 40, c =>
        {
            builder.Clear().AddCircle(new Point(8, 8), 6);
            c.FillPath(builder, default, 1, Red);
            builder.Clear().AddCircle(new Point(8, 8), 4);
            c.FillPath(builder, new Point(30, 0), 1, Blue);
            builder.Clear().MoveTo(3, 3);
            c.FillPath(builder, new Point(60, 0), 1, Blue); // A lone move: nothing to draw.
        });
        using var ui = Harness.Open(() => canvas);
        Assert.AreEqual(2, ui.Scene.PathFills.Length);
        Assert.AreEqual(new Rect(2, 2, 12, 12), ui.Scene.PathFills[0].Bounds);
        Assert.AreEqual(new Rect(34, 4, 8, 8), ui.Scene.PathFills[1].Bounds);
    }
}
