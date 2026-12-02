using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting paths and icons: what reaches the scene, clipping, paint-time scale, direction, colour,
/// the glyph set, retained paint and allocation.
/// </summary>
[TestClass]
public sealed class PathPaintTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public Action<PaintContext> Painter { get; set; } = paint;

        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => Painter(context);
    }

    private static readonly VectorPath Square = VectorPath.Parse("M0 0 H10 V10 H0 Z");

    private static PathPiece[] Pieces(Scene scene, int index) => ScenePaths.Pieces(scene, index);

    private static Point[] Points(Scene scene, int index) => ScenePaths.Points(scene, index);

    private static string Paths(Scene scene) => ScenePaths.Describe(scene);

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void AFilledPathIsAPathFillOfTrianglesAtTheDeviceScale(float scale)
    {
        using var ui = Harness.Open(() => new Canvas(40, 40, c => c.FillPath(Square, new Point(4.3f, 6), 2, Red)), scale: scale);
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
    public void PathsDrawInOneBatchAndAnEvenOddFillSaysSo()
    {
        var canvas = new Canvas(100, 40, c =>
        {
            c.FillPath(Square, new Point(0, 0), 1, Red);
            c.FillPath(VectorPath.Parse("M0 0 H20 V20 H0 Z M5 5 H15 V15 H5 Z", FillRule.EvenOdd), new Point(20, 0), 1, Blue);
            c.FillPath(Square, new Point(60, 0), 2, Red);
        });
        using var ui = Harness.Open(() => canvas);
        Assert.AreEqual(3, ui.Scene.PathFills.Length);
        Assert.AreEqual(1, ui.Scene.Batches.Length, "every path draws in one batch");
        Assert.AreEqual(PrimitiveKind.Path, ui.Scene.Batches[0].Kind);
        Assert.AreEqual(PathPiece.EvenOddFlag, Pieces(ui.Scene, 1)[0].Flags & PathPiece.EvenOddFlag);
    }

    [TestMethod]
    public void AStrokedPathScalesItsWidthWithThePath()
    {
        var canvas = new Canvas(60, 60, c => c.StrokePath(VectorPath.Parse("M0 5 H20"), new Point(0, 0), 2, Blue, 1, cap: StrokeCap.Butt));
        using var ui = Harness.Open(() => canvas);
        Assert.AreEqual(new Rect(0, 9, 40, 2), ui.Scene.PathFills[0].Bounds, "one unit wide at two pixels per unit");
    }

    [TestMethod]
    public void APathAfterAQuadIsDrawnOverItAndAClipConfinesIt()
    {
        Node content = Column(Stack(new Canvas(40, 40, c =>
        {
            c.FillRect(new Rect(0, 0, 40, 40), Color.White);
            c.FillPath(Square, new Point(30, 30), 2, Red);
        })).Width(35).Height(35).Clip());
        using var ui = Harness.Open(() => content);
        Assert.AreEqual(2, ui.Scene.Batches.Length);
        Assert.AreEqual(PrimitiveKind.Quad, ui.Scene.Batches[0].Kind);
        Assert.AreEqual(PrimitiveKind.Path, ui.Scene.Batches[1].Kind);
        PathFill path = ui.Scene.PathFills[0];
        Assert.AreNotEqual(0u, path.Clip);
        Assert.AreEqual(new Rect(0, 0, 35, 35), ui.Scene.Clips[(int)path.Clip].Bounds);
    }

    /// <summary>A dot half as wide as the default 16-unit view box, centred.</summary>
    private static readonly VectorPath HalfDot = new PathBuilder().AddCircle(new Point(8, 8), 4).ToPath();

    [TestMethod]
    public void APaintTimeScaleRasterisesAtTheScaledSize()
    {
        Node icon = Icon(HalfDot).Scale(2);
        using var ui = Harness.Open(() => Stack(icon).Padding(20));
        PathFill path = ui.Scene.PathFills[0];
        Rect bounds = ui.Scene.Clips[(int)path.Clip].Transform.Map(path.Bounds);
        Assert.AreEqual(16, bounds.Width, 1e-3f, "a dot 8 wide in a 16-pixel icon, scaled by two about its centre");
        Assert.AreEqual(20, bounds.X, 1e-3f, "the icon at 20..36, its scaled dot at 28 - 8");
    }

    [TestMethod]
    public void AnIconIsSixteenPixelsUnlessSizedAndFitsItsViewBox()
    {
        IconNode small = Icon(HalfDot), large = Icon(HalfDot).Width(32).Height(24);
        IconNode boxed = Icon(VectorPath.Parse("M0 0 H48 V48 H0 Z").WithViewBox(new Rect(0, 0, 48, 48)));
        using var ui = Harness.Open(() => Column(small, large, boxed));
        Assert.AreEqual(new Size(16, 16), small.Size);
        Assert.AreEqual(new Size(32, 24), large.Size);
        ReadOnlySpan<PathFill> paths = ui.Scene.PathFills;
        Assert.AreEqual(new Rect(4, 4, 8, 8), paths[0].Bounds, "the dot is half the box, centred");
        Assert.AreEqual(new Rect(10, 16 + 6, 12, 12), paths[1].Bounds, "fitted by height (1.5 per unit) and centred along x");
        Assert.AreEqual(new Rect(0, 40, 16, 16), paths[2].Bounds, "a 48-unit view box fills the 16-pixel icon");
    }

    [TestMethod]
    public void AnIconTakesTheInheritedForegroundUnlessItsOwnColourIsSet()
    {
        var label = new Signal<Color>(Red);
        IconNode? tracked = null;
        using var ui = Harness.Open(() => Column(
            Row(Icon(Glyphs.Dot), Icon(Glyphs.Dot).Color(Blue), tracked = Icon(Glyphs.Dot).Color(label)).Foreground(Red),
            Icon(Glyphs.Dot)));
        ReadOnlySpan<PathFill> sprites = ui.Scene.PathFills;
        Assert.AreEqual(Red, sprites[0].Color);
        Assert.AreEqual(Blue, sprites[1].Color);
        Assert.AreEqual(Red, sprites[2].Color);
        Assert.AreEqual(AppTheme.Light.Get(FluentColors.TextFillColorPrimary), sprites[3].Color, "the theme's text colour by default");

        label.Value = Blue;
        ui.Settle();
        Assert.AreEqual(Blue, tracked!.IconColor);
        Assert.AreEqual(Blue, ui.Scene.PathFills[2].Color);
        Assert.AreEqual(1, ui.Host.PaintContext!.PaintedNodes, "a colour change repaints the icon alone");
        Assert.AreEqual(1, ui.Host.PaintContext!.PatchedNodes, "written over its last paint, in place");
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
    public void EveryGlyphIsTheOfficialIconOnItsOwnViewBox()
    {
        // Each glyph is generated from the Fluent UI System Icons file named here (tools/icons/fluent-icons.cs), at the
        // size WinUI draws its glyph, on that size's view box.
        (string Name, VectorPath Path, int Size)[] glyphs =
        [
            ("Checkmark", Glyphs.Checkmark, 12), ("Dash", Glyphs.Dash, 12), ("ChevronDown", Glyphs.ChevronDown, 12),
            ("ChevronUp", Glyphs.ChevronUp, 12), ("ChevronStart", Glyphs.ChevronStart, 12), ("ChevronEnd", Glyphs.ChevronEnd, 12),
            ("Close", Glyphs.Close, 16), ("Clear", Glyphs.Clear, 12), ("Add", Glyphs.Add, 12), ("More", Glyphs.More, 16),
            ("Search", Glyphs.Search, 16), ("Dot", Glyphs.Dot, 12),
            ("CaretUp", Glyphs.CaretUp, 12), ("CaretDown", Glyphs.CaretDown, 12), ("CaretStart", Glyphs.CaretStart, 12),
            ("CaretEnd", Glyphs.CaretEnd, 12), ("Reveal", Glyphs.Reveal, 12),
            ("SortAscending", Glyphs.SortAscending, 16), ("SortDescending", Glyphs.SortDescending, 16),
            ("InfoBadge", Glyphs.InfoBadge, 16), ("SuccessBadge", Glyphs.SuccessBadge, 16), ("WarningBadge", Glyphs.WarningBadge, 16),
            ("ErrorBadge", Glyphs.ErrorBadge, 16),
            ("ToastInfo", Glyphs.ToastInfo, 20), ("ToastSuccess", Glyphs.ToastSuccess, 20), ("ToastWarning", Glyphs.ToastWarning, 20),
            ("ToastError", Glyphs.ToastError, 20),
        ];
        var rasterizer = new OutlineRasterizer();
        foreach ((string name, VectorPath path, int size) in glyphs)
        {
            Assert.IsFalse(path.IsEmpty, name);
            Assert.AreEqual(new Rect(0, 0, size, size), path.ViewBox, name);
            Assert.IsTrue(path.Bounds.X >= 0 && path.Bounds.Y >= 0 && path.Bounds.Right <= size && path.Bounds.Bottom <= size,
                name + " lies inside its box: " + path.Bounds.X + ", " + path.Bounds.Y + ", " + path.Bounds.Right + ", " + path.Bounds.Bottom);
            Assert.AreEqual(name is "ChevronStart" or "ChevronEnd" or "CaretStart" or "CaretEnd", path.MirroredWhenRightToLeft, name);
        }

        static int At(OutlineRasterizer r, VectorPath path, float x, float y)
        {
            r.Begin(new OutlineTransform(4, 0, 0, 4, 0, 0)); // Four pixels per unit.
            r.Append(path.Commands, path.Coordinates);
            GlyphBitmap mask = r.Finish();
            int px = (int)(x * 4) - mask.Left, py = (int)(y * 4) - mask.Top;
            return px >= 0 && py >= 0 && px < mask.Width && py < mask.Height ? mask.Coverage[py * mask.Width + px] : 0;
        }

        // A few points of the official drawings: on the stroke, and in the openings.
        Assert.AreEqual(255, At(rasterizer, Glyphs.Checkmark, 5, 8), "the check mark's joint");
        Assert.AreEqual(255, At(rasterizer, Glyphs.Clear, 6, 6), "the cross's centre");
        Assert.AreEqual(255, At(rasterizer, Glyphs.Add, 6, 6), "the plus's centre");
        Assert.AreEqual(255, At(rasterizer, Glyphs.Dot, 6, 6));
        foreach (VectorPath caret in new[] { Glyphs.CaretUp, Glyphs.CaretDown, Glyphs.CaretStart, Glyphs.CaretEnd })
            Assert.AreEqual(255, At(rasterizer, caret, caret.Bounds.X + caret.Bounds.Width / 2, caret.Bounds.Y + caret.Bounds.Height / 2), "a caret is solid");
        foreach (VectorPath badge in new[] { Glyphs.InfoBadge, Glyphs.SuccessBadge, Glyphs.WarningBadge, Glyphs.ErrorBadge })
            Assert.AreEqual(255, At(rasterizer, badge, 8, 1.5f), "the badge's circle");
        Assert.AreEqual(0, At(rasterizer, Glyphs.ErrorBadge, 8, 8), "the error badge's cross is cut out");
    }

    private static List<int> Covered(OutlineRasterizer r, VectorPath path, int level)
    {
        r.Begin(new OutlineTransform(4, 0, 0, 4, 0, 0));
        r.Append(path.Commands, path.Coordinates);
        GlyphBitmap mask = r.Finish();
        var pixels = new List<int>();
        for (int y = 0; y < mask.Height; y++)
        {
            for (int x = 0; x < mask.Width; x++)
            {
                if (mask.Coverage[y * mask.Width + x] >= level)
                    pixels.Add((y + mask.Top) * 1000 + x + mask.Left);
            }
        }

        return pixels;
    }

    [TestMethod]
    public void AGlyphIsCreatedOnce()
    {
        VectorPath first = Glyphs.ChevronDown;
        VectorPath second = Glyphs.ChevronDown;
        Assert.IsTrue(ReferenceEquals(first, second));
    }

    [TestMethod]
    public void ReplayedFramesWithPathsEqualFullRepaintsInBothDirections()
    {
        var changing = new Signal<Color>(Red);
        StackLayout? moving = null;
        Node Content() => Column(
            Row(Icon(Glyphs.Checkmark), Icon(Glyphs.ChevronEnd).Color(Blue), Text("Label")).Gap(4),
            new Canvas(60, 30, c =>
            {
                c.FillPath(VectorPath.Parse("M0 0 L10 0 L5 8 Z", FillRule.EvenOdd), new Point(2.3f, 1.6f), 1.5f, Red);
                c.StrokePath(Glyphs.Search, new Point(30, 0), 1, Blue, 1, StrokeJoin.Round, StrokeCap.Round);
            }),
            moving = Stack(Icon(Glyphs.Close).Color(changing)).Padding(2),
            Stack(Icon(Glyphs.More)).Width(10).Height(10).Clip());

        foreach (LayoutDirection direction in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            using var ui = Harness.Open(() => Content().Direction(direction), scale: 1.5f);
            int patched = ui.Host.PatchedFrames;
            changing.Value = changing.Value == Red ? Blue : Red;
            ui.Settle();
            PaintContext paint = ui.Host.PaintContext!;
            Assert.IsTrue(paint.ReplayedNodes > 0 || ui.Host.PatchedFrames > patched, "the unchanged nodes were replayed or kept");
            string retained = Paths(ui.Scene);
            Batch[] batches = ui.Scene.Batches.ToArray();
            ui.Host.InvalidatePaint();
            ui.Settle();
            Assert.AreEqual(0, paint.ReplayedNodes);
            Assert.AreEqual(retained, Paths(ui.Scene), direction + ": paths");
            CollectionAssert.AreEqual(ui.Scene.Batches.ToArray(), batches, direction + ": batches");
            _ = moving;
        }
    }

    [TestMethod]
    public void FramesThatPaintCachedPathsAllocateNothing()
    {
        var hover = new Signal<Color>(Red);
        var canvas = new Canvas(200, 40, c =>
        {
            c.FillPath(Glyphs.Checkmark, new Point(0, 0), 1, Red);
            c.StrokePath(Glyphs.Search, new Point(20, 0), 2, Blue, 1, StrokeJoin.Round, StrokeCap.Round);
        });
        using var ui = Harness.Open(() => Column(canvas, Row(Icon(Glyphs.ChevronDown).Color(hover), Icon(Glyphs.Add))), scale: 2);

        void Round()
        {
            canvas.Repaint();
            hover.Value = hover.Value == Red ? Blue : Red;
            ui.Settle();
            ui.Host.InvalidatePaint(); // A full repaint too, as after a theme change.
            ui.Settle();
        }

        for (int i = 0; i < 4; i++)
            Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
            Round();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void APathPaintedAtANewScaleEveryFrameAllocatesNothing()
    {
        // Every frame paints the icon at a new size: its triangles are made again, in the arrays they were made in.
        int frame = 0;
        var canvas = new Canvas(64, 64, c => c.FillPath(Glyphs.Search, new Point(0, 0), 2 + frame % 1000 / 1000f, Red));
        using var ui = Harness.Open(() => Column(canvas));
        for (frame = 1; frame < 1000; frame++) // Until the largest size has been painted.
        {
            canvas.Repaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (; frame < 1400; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>An arc that turns and grows every frame, as an indeterminate progress ring's, rebuilt in one builder.</summary>
    private static void Arc(PathBuilder builder, int frame, float radius)
    {
        float p = frame % 120 / 120f;
        builder.Clear().AddArc(new Point(radius + 2, radius + 2), radius, p * 900 - 90, 10 + 170 * MathF.Sin(p * MathF.PI));
    }

    [TestMethod]
    [DataRow(1f, 14f)]
    [DataRow(2f, 14f)]
    [DataRow(2f, 120f)]
    public void AShapeRebuiltEveryFrameInABuilderAllocatesNothing(float scale, float radius)
    {
        // A builder painted every frame is triangulated into the paint context's arrays: no Path, nothing kept.
        var builder = new PathBuilder();
        int frame = 0;
        var canvas = new Canvas(2 * radius + 4, 2 * radius + 4, c =>
        {
            Arc(builder, frame, radius);
            c.StrokePath(builder, default, 1, Red, 3, StrokeJoin.Round, StrokeCap.Round);
        });
        using var ui = Harness.Open(() => Column(canvas, Text("label")), scale: scale);
        for (frame = 1; frame < 240; frame++) // Two cycles, so that the slot has grown to the largest arc.
        {
            canvas.Repaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (; frame < 600; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(1, ui.Scene.PathFills.Length);
    }

    [TestMethod]
    public void ABuilderPaintsWhatItsPathWouldAndEqualsAFullRepaintWhenReplayed()
    {
        var builder = new PathBuilder();
        VectorPath reference = null!;
        var other = new Signal<Color>(Red);
        int frame = 30;
        var canvas = new Canvas(40, 40, c =>
        {
            Arc(builder, frame, 14);
            reference = builder.ToPath();
            c.StrokePath(builder, new Point(1.3f, 0.6f), 1, Red, 3, StrokeJoin.Round, StrokeCap.Round);
            c.StrokePath(reference, new Point(1.3f, 0.6f), 1, Blue, 3, StrokeJoin.Round, StrokeCap.Round);
        });
        using var ui = Harness.Open(() => Column(canvas, Icon(Glyphs.Add).Color(other)), scale: 1.5f);
        PathFill fromBuilder = ui.Scene.PathFills[0], fromPath = ui.Scene.PathFills[1];
        Assert.AreEqual(fromPath.Bounds, fromBuilder.Bounds);
        CollectionAssert.AreEqual(Points(ui.Scene, 1), Points(ui.Scene, 0), "the same triangles as the path's");

        // The canvas replays while something else changes, then the arc changes and the canvas paints again.
        foreach (int next in new[] { 30, 31, 31, 90 })
        {
            if (next != frame)
            {
                frame = next;
                canvas.Repaint();
            }

            other.Value = other.Value == Red ? Blue : Red;
            ui.Settle();
            string retained = Paths(ui.Scene);
            ui.Host.InvalidatePaint();
            ui.Settle();
            Assert.AreEqual(retained, Paths(ui.Scene), "paths");
        }
    }

    [TestMethod]
    public void ABuilderPaintedInALoopDrawsEveryShapeAndThenAllocatesNothing()
    {
        // One builder reused for nine shapes in a frame: every one drawn.
        var builder = new PathBuilder();
        int frame = 0;
        var canvas = new Canvas(400, 40, c =>
        {
            for (int i = 0; i < 9; i++)
            {
                builder.Clear().AddCircle(new Point(8, 8), 3 + (i + frame) % 5);
                c.FillPath(builder, new Point(i * 40, 0), 1, Red);
            }
        });
        using var ui = Harness.Open(() => canvas);
        Assert.AreEqual(9, ui.Scene.PathFills.Length);
        for (frame = 1; frame < 10; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (; frame < 30; frame++)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(9, ui.Scene.PathFills.Length);
    }

    [TestMethod]
    public void ABuilderPaintedTwiceInAFrameDrawsTwoShapesAndEmptyShapesNone()
    {
        var builder = new PathBuilder();
        var canvas = new Canvas(80, 40, c =>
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
