using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Strokes that do not scale (SVG's <c>non-scaling-stroke</c>): their width and dashes in logical pixels under every
/// scale, their outline moved rather than stroked again when only the scale changes, and what a paint sink receives.
/// </summary>
[TestClass]
public sealed class NonScalingStrokeTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static byte[] Draw(int width, int height, Action<PaintContext> paint, float windowScale = 1)
    {
        using var ui = Harness.Open(() => new Canvas(width, height, paint), width: width, height: height, scale: windowScale);
        using var software = new SoftwareRenderer();
        int w = (int)(width * windowScale), h = (int)(height * windowScale);
        byte[] pixels = new byte[w * h * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(w, h), Color.Black, pixels);
        return pixels;
    }

    private static int CoveredRows(byte[] pixels, int width, int height, int x)
    {
        int rows = 0;
        for (int y = 0; y < height; y++)
        {
            if (pixels[(y * width + x) * 4] > 128)
                rows++;
        }

        return rows;
    }

    private static VectorPath Line(float length) => new PathBuilder().MoveTo(0, 0).LineTo(length, 0).ToPath();

    [TestMethod]
    public void TheWidthIsInLogicalPixelsWhateverScalesThePath()
    {
        VectorPath line = Line(10);
        // The path's scale, a painted transform's scale and both: 4 logical pixels wide each time.
        byte[] a = Draw(80, 40, c => c.StrokePath(line, new Point(10, 20), 2, Red, 4, nonScaling: true));
        byte[] b = Draw(80, 40, c => c.StrokePath(line, new Point(10, 20), 6, Red, 4, nonScaling: true));
        byte[] d = Draw(80, 40, c =>
        {
            var saved = c.PushTransform(0, 0, 3, 0, 0);
            c.StrokePath(line, new Point(4, 7), 2, Red, 4, nonScaling: true);
            c.PopTransform(saved);
        });
        Assert.AreEqual(4, CoveredRows(a, 80, 40, 20));
        Assert.AreEqual(4, CoveredRows(b, 80, 40, 20));
        Assert.AreEqual(4, CoveredRows(d, 80, 40, 20));

        // At a window scale of 2 the 4 logical pixels are 8 device pixels.
        byte[] e = Draw(80, 40, c => c.StrokePath(line, new Point(10, 20), 6, Red, 4, nonScaling: true), windowScale: 2);
        Assert.AreEqual(8, CoveredRows(e, 160, 80, 40));

        // A stroke in path units scales with the path, for contrast.
        byte[] f = Draw(80, 40, c => c.StrokePath(line, new Point(10, 20), 2, Red, 4));
        Assert.AreEqual(8, CoveredRows(f, 80, 40, 20));
    }

    [TestMethod]
    public void UnderATurnedTransformTheWidthIsAsShown()
    {
        // A turn of 45 degrees is painted upright at twice the scale and shown at half: the stroke must be the width shown.
        VectorPath line = Line(60);
        byte[] pixels = Draw(80, 80, c =>
        {
            float k = MathF.Sqrt(0.5f);
            var saved = c.PushTransform(new AffineTransform(k, k, -k, k, 10, 10));
            c.StrokePath(line, default, 1, Red, 4, nonScaling: true);
            c.PopTransform(saved);
        });
        // A line at 45 degrees 4 pixels wide covers 4·√2 ≈ 5.7 pixels of a column.
        int rows = CoveredRows(pixels, 80, 80, 30);
        Assert.IsTrue(rows is >= 5 and <= 6, $"{rows} rows covered");
    }

    [TestMethod]
    public void DashesAreInLogicalPixelsToo()
    {
        VectorPath line = Line(20);
        var dash = new DashPattern([5f, 5f]);
        // Drawn at 3 pixels per unit: on from 0 to 5 pixels, off from 5 to 10, as SVG's non-scaling-stroke cuts them.
        byte[] pixels = Draw(80, 20, c => c.StrokePath(line, new Point(10, 10), 3, Red, 2, dash: dash, nonScaling: true));
        bool On(int x) => pixels[(10 * 80 + x) * 4] > 128;
        Assert.IsTrue(On(10 + 2) && !On(10 + 7) && On(10 + 12) && !On(10 + 17) && On(10 + 22));
    }

    [TestMethod]
    public void AZoomMovesTheOutlineInsteadOfStrokingItAgain()
    {
        VectorPath zigzag = new PathBuilder().MoveTo(0, 0).LineTo(10, 8).LineTo(20, 0).LineTo(30, 8).ToPath();
        float scale = 2, width = 3;
        Canvas? canvas = null;
        using var ui = Harness.Open(() => canvas = new Canvas(120, 60, c =>
            c.StrokePath(zigzag, new Point(4, 4), scale, Red, width, StrokeJoin.Round, StrokeCap.Round, nonScaling: true)), width: 120, height: 60);
        PathMesh mesh = zigzag.Mesh!;
        Assert.AreEqual(1, mesh.Made);

        for (int step = 1; step <= 8; step++)
        {
            scale = 2 + step * 0.25f;
            width = 3 + step * 0.25f; // A width that follows the zoom, as a map style's often does.
            canvas!.Repaint();
            ui.Settle();
        }

        Assert.AreSame(mesh, zigzag.Mesh);
        Assert.AreEqual(1, mesh.Made, "the stroke was outlined once, at the first scale");
        Assert.AreEqual(4f, mesh.Scale);

        // What it moved to covers what the stroke at that scale covers, within a tenth of a pixel.
        Rect moved = ui.Scene.PathFills[0].Bounds;
        VectorPath fresh = new PathBuilder().MoveTo(0, 0).LineTo(10, 8).LineTo(20, 0).LineTo(30, 8).ToPath();
        using (var direct = Harness.Open(() => new Canvas(120, 60, c =>
            c.StrokePath(fresh, new Point(4, 4), 4, Red, 5, StrokeJoin.Round, StrokeCap.Round, nonScaling: true)), width: 120, height: 60))
        {
            Rect expected = direct.Scene.PathFills[0].Bounds;
            Assert.IsTrue(MathF.Abs(moved.X - expected.X) < 0.1f && MathF.Abs(moved.Y - expected.Y) < 0.1f
                && MathF.Abs(moved.Width - expected.Width) < 0.1f && MathF.Abs(moved.Height - expected.Height) < 0.1f,
                $"moved to {moved.X},{moved.Y},{moved.Width},{moved.Height}, stroked at that scale {expected.X},{expected.Y},{expected.Width},{expected.Height}");
        }

        // Zooming back out, within the range its outline holds for, moves it as well.
        scale = 3;
        canvas!.Repaint();
        ui.Settle();
        Assert.AreEqual(1, mesh.Made, "a smaller scale within the range moves it too");

        // A width past twice the one it was outlined at would show the chords of its round joins: it is stroked again.
        width = 7;
        canvas!.Repaint();
        ui.Settle();
        Assert.AreEqual(2, mesh.Made);
    }

    [TestMethod]
    public void ASinkReceivesTheStrokeAsNonScaling()
    {
        VectorPath line = Line(10);
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true },
            () => new Canvas(40, 20, c => c.StrokePath(line, new Point(2, 10), 3, Red, 2, nonScaling: true)));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(), "stroke=2 nonScaling=1");
    }
}
