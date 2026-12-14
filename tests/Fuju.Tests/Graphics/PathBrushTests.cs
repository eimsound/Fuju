using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting what a path builder holds with a brush: a gradient filling it or laid along a stroke, kept from nothing, so that
/// a shape and a gradient that change every frame (an animation's) cost no allocation.
/// </summary>
[TestClass]
public sealed class PathBrushTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly GradientStop[] RedToBlue = [new(0, Red), new(1, Blue)];

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static PathBuilder Blob(PathBuilder b) =>
        b.MoveTo(2, 4).LineTo(30, 1).CubicTo(38, 10, 36, 26, 28, 30).LineTo(4, 28).Close();

    /// <summary>Asserts that two scenes hold the same paths: their primitives, geometry and paints.</summary>
    private static void AssertSamePaths(Scene expected, Scene actual)
    {
        Assert.AreNotEqual(0, expected.PathFills.Length, "the shape is painted");
        CollectionAssert.AreEqual(expected.PathFills.ToArray(), actual.PathFills.ToArray(), "the path primitives");
        CollectionAssert.AreEqual(expected.PathPieces.ToArray(), actual.PathPieces.ToArray(), "the pieces");
        CollectionAssert.AreEqual(expected.PathVertices.ToArray(), actual.PathVertices.ToArray(), "the vertices");
        CollectionAssert.AreEqual(expected.PathPaints.ToArray(), actual.PathPaints.ToArray(), "the paints");
        CollectionAssert.AreEqual(expected.PathStops.ToArray(), actual.PathStops.ToArray(), "the stops");
    }

    [TestMethod]
    [DataRow(true, 1f)]
    [DataRow(true, 1.5f)]
    [DataRow(false, 1f)]
    [DataRow(false, 1.5f)]
    public void AGradientFillsABuilderAsTheSameGradientFillsTheSameShapeAsAColourPath(bool linear, float scale)
    {
        var origin = new Point(5.25f, 3);
        PathBuilder builder = Blob(new PathBuilder());
        VectorPaint vectorPaint = linear
            ? VectorPaint.LinearGradient(new Point(2, 0), new Point(34, 8), RedToBlue)
            : VectorPaint.RadialGradient(new Point(18, 16), 14, RedToBlue);
        VectorPath colorPath = new ColorPathBuilder().Add(builder.ToPath(), vectorPaint).ToPath();

        using var brushUi = Harness.Open(() => new Canvas(48, 40, c => c.DrawPath(builder, origin, 1.5f,
            linear
                ? PaintBrush.LinearGradient(new Point(2, 0), new Point(34, 8), RedToBlue)
                : PaintBrush.RadialGradient(new Point(18, 16), 14, RedToBlue))), width: 48, height: 40, scale: scale);
        using var pathUi = Harness.Open(() => new Canvas(48, 40, c => c.FillPath(colorPath, origin, 1.5f, Color.White)),
            width: 48, height: 40, scale: scale);

        AssertSamePaths(pathUi.Scene, brushUi.Scene);
    }

    [TestMethod]
    public void ASolidBrushPaintsAsAColourDoes()
    {
        PathBuilder builder = Blob(new PathBuilder());
        using var brushUi = Harness.Open(() => new Canvas(48, 40, c =>
        {
            c.DrawPath(builder, new Point(4, 4), 1, PaintBrush.Solid(Red));
            c.DrawPath(builder, new Point(4, 4), 1, PaintBrush.Solid(Blue).Stroked(2, StrokeJoin.Round));
        }), width: 48, height: 40);
        using var colorUi = Harness.Open(() => new Canvas(48, 40, c =>
        {
            c.FillPath(builder, new Point(4, 4), 1, Red);
            c.StrokePath(builder, new Point(4, 4), 1, Blue, 2, StrokeJoin.Round);
        }), width: 48, height: 40);

        AssertSamePaths(colorUi.Scene, brushUi.Scene);
    }

    [TestMethod]
    public void APaintSinkIsHandedTheBrush()
    {
        PathBuilder builder = Blob(new PathBuilder());
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(48, 40, c =>
            c.DrawPath(builder, new Point(4, 4), 1, PaintBrush.RadialGradient(new Point(18, 16), 14, RedToBlue, opacity: 0.5f).Stroked(3))));

        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "RadialGradient");
        StringAssert.Contains(dump, "stroke=3");
    }

    [TestMethod]
    public void AShapeAndAGradientChangingEveryFrameAllocateNothingOnceWarm()
    {
        var builder = new PathBuilder();
        GradientStop[] stops = [new(0, Red), new(0.5f, Blue), new(1, Red)];
        var t = new Signal<float>(0);
        using var ui = Harness.Open(() => new Canvas(60, 60, c =>
        {
            float k = t.Value;
            builder.Clear();
            builder.MoveTo(0, k).LineTo(40, 0).LineTo(40 - k, 40).LineTo(0, 40).Close();
            stops[1] = new GradientStop(0.25f + k / 40, Blue);
            c.DrawPath(builder, new Point(10, 10), 1, PaintBrush.LinearGradient(new Point(0, 0), new Point(40, k), stops));
            c.DrawPath(builder, new Point(10, 10), 1, PaintBrush.RadialGradient(new Point(20, 20), 10 + k, stops).Stroked(2));
        }), width: 60, height: 60);

        Allocations.AssertNone(16, i =>
        {
            t.Value = (i & 1) == 0 ? 2 : 6 + i;
            ui.Settle();
        });
    }

    [TestMethod]
    public void AGradientNeedsStopsInOrderAndFiniteGeometry()
    {
        Assert.ThrowsExactly<ArgumentException>(() => PaintBrush.LinearGradient(default, new Point(1, 0), []));
        Assert.ThrowsExactly<ArgumentException>(() =>
            PaintBrush.LinearGradient(default, new Point(1, 0), [new(1, Red), new(0, Blue)]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.LinearGradient(new Point(float.NaN, 0), new Point(1, 0), RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.RadialGradient(default, 0, RedToBlue));
    }

    private static PathBuilder Square(float size) =>
        new PathBuilder().MoveTo(0, 0).LineTo(size, 0).LineTo(size, size).LineTo(0, size).Close();

    private delegate PaintBrush BrushFactory();

    [TestMethod]
    public void AFocalGradientWhoseFocusIsOutsideItsCircleHasItMovedInsideAsSvgDoes()
    {
        // The focus is two radii from the centre; it is moved onto the line to the centre, just inside the circle, so the
        // whole circle is painted and nothing is a cone.
        PaintBrush brush = PaintBrush.FocalRadialGradient(new Point(10.5f, 20.5f), 8, new Point(32.5f, 20.5f), 0, RedToBlue);
        Assert.AreEqual(0.999f, brush.FocalPoint.X, 1e-5f);
        Assert.AreEqual(0f, brush.FocalPoint.Y, 1e-6f);

        PaintBrush inside = PaintBrush.FocalRadialGradient(new Point(10.5f, 20.5f), 8, new Point(14.5f, 20.5f), 0, RedToBlue);
        Assert.AreEqual(0.5f, inside.FocalPoint.X, 1e-6f, "a focus inside the circle is kept");
    }

    [TestMethod]
    public void APaintSinkIsHandedTheFocalAndSweepBrushes()
    {
        PathBuilder builder = Blob(new PathBuilder());
        string Dump(BrushFactory brush)
        {
            using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(48, 40, c =>
                c.DrawPath(builder, new Point(4, 4), 1, brush())));
            return ui.Window.RecordingSink!.Describe();
        }

        string focal = Dump(() => PaintBrush.FocalRadialGradient(new Point(18, 16), 14, new Point(20, 16), 3, RedToBlue));
        StringAssert.Contains(focal, "FocalRadialGradient focus=");
        StringAssert.Contains(focal, "focusRadius=0.21");
        string moved = Dump(() => PaintBrush.FocalRadialGradient(new Point(18, 16), 14, new Point(20, 16), 4, RedToBlue));
        Assert.AreNotEqual(focal, moved, "the focal radius is described");
        string sweep = Dump(() => PaintBrush.SweepGradient(new Point(18, 16), 30, 200, RedToBlue));
        StringAssert.Contains(sweep, "SweepGradient from=30 to=200");

        PaintBrush brush = PaintBrush.FocalRadialGradient(new Point(18, 16), 14, new Point(20, 16), 3, RedToBlue).Stroked(2);
        Assert.AreEqual(PaintBrushKind.FocalRadialGradient, brush.Kind);
        Assert.AreEqual(3f / 14, brush.FocalRadius, 1e-6f);
        Assert.AreEqual(2f / 14, brush.FocalPoint.X, 1e-6f);
        PaintBrush sweepBrush = PaintBrush.SweepGradient(new Point(18, 16), 30, 200, RedToBlue).Stroked(2).Dashed(null);
        Assert.AreEqual(PaintBrushKind.SweepGradient, sweepBrush.Kind);
        Assert.AreEqual((30f, 200f), (sweepBrush.StartAngle, sweepBrush.EndAngle));
    }

    [TestMethod]
    public void TheFocalAndSweepFieldsOfAPathPaintTakePartInItsEquality()
    {
        var paint = new PathPaint { Kind = PathPaintKind.FocalRadialGradient, G = 0.5f, H = 0.25f, I = 0.1f };
        Assert.AreEqual(paint, paint with { });
        foreach (PathPaint other in new[] { paint with { G = 0.6f }, paint with { H = 0.3f }, paint with { I = 0.2f } })
        {
            Assert.AreNotEqual(paint, other);
            Assert.AreNotEqual(paint.GetHashCode(), other.GetHashCode());
        }
    }

    [TestMethod]
    public void AFocalOrSweepGradientNeedsAValidFocusOrAngles()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.FocalRadialGradient(default, 5, default, -1, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.FocalRadialGradient(default, 0, default, 0, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            PaintBrush.FocalRadialGradient(default, 5, new Point(float.NaN, 0), 0, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.SweepGradient(new Point(0, 0), 10, 10, RedToBlue));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.SweepGradient(new Point(0, 0), float.NaN, 10, RedToBlue));
        Assert.ThrowsExactly<ArgumentException>(() => PaintBrush.SweepGradient(new Point(0, 0), 0, 10, []));
    }

    [TestMethod]
    public void AnimatedFocalAndSweepGradientsAllocateNothingOnceWarm()
    {
        var builder = Square(40);
        GradientStop[] stops = [new(0, Red), new(0.5f, Blue), new(1, Red)];
        var t = new Signal<float>(0);
        using var ui = Harness.Open(() => new Canvas(60, 60, c =>
        {
            float k = t.Value;
            stops[1] = new GradientStop(0.25f + k / 40, Blue);
            c.DrawPath(builder, new Point(10, 10), 1,
                PaintBrush.FocalRadialGradient(new Point(20, 20), 18, new Point(20 + k, 20 - k), k / 4, stops));
            c.DrawPath(builder, new Point(10, 10), 1, PaintBrush.SweepGradient(new Point(20, 20), k, 200 + k, stops).Stroked(2));
        }), width: 60, height: 60);

        Allocations.AssertNone(16, i =>
        {
            t.Value = (i & 1) == 0 ? 2 : 6 + i;
            ui.Settle();
        });
    }
}
