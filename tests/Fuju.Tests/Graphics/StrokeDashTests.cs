using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>Stroke dashes: the pattern's own rules, and where the dashes of a stroked path land.</summary>
[TestClass]
public sealed class StrokeDashTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);

    private static byte[] Render(Scene scene, int width, int height)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[width * height * 4];
        software.RenderToPixels(scene, new PixelSize(width, height), Color.Black, pixels);
        return pixels;
    }

    private static bool Covered(byte[] pixels, int width, int x, int y) => pixels[(y * width + x) * 4] > 128;

    private static byte[] Draw(int width, int height, Action<PaintContext> paint, float scale = 1)
    {
        using var ui = Harness.Open(() => new TestCanvas(width, height, paint), width: width, height: height, scale: scale);
        return Render(ui.Scene, (int)(width * scale), (int)(height * scale));
    }

    private static PathBuilder Line(float length) => new PathBuilder().MoveTo(0, 0).LineTo(length, 0);

    [TestMethod]
    public void APatternRepeatsAnOddCountMakesInvalidOnesSolidAndComparesByValue()
    {
        var odd = new DashPattern([1f, 2f, 3f], 4);
        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f, 1f, 2f, 3f }, odd.Intervals.ToArray());
        Assert.AreEqual(12f, odd.Length);
        Assert.AreEqual(4f, odd.Offset);
        Assert.IsFalse(odd.IsSolid);

        Assert.IsTrue(new DashPattern([]).IsSolid);
        Assert.IsTrue(new DashPattern([0f, 0f]).IsSolid);
        Assert.IsTrue(new DashPattern([3f, -1f]).IsSolid);
        Assert.IsTrue(new DashPattern([3f, float.NaN]).IsSolid);
        Assert.IsFalse(new DashPattern([0f, 3f]).IsSolid);

        Assert.AreEqual(new DashPattern([1f, 2f, 3f], 4), odd);
        Assert.AreEqual(new DashPattern([1f, 2f, 3f], 4).GetHashCode(), odd.GetHashCode());
        Assert.AreNotEqual(new DashPattern([1f, 2f, 3f], 5), odd);
        Assert.AreNotEqual(new DashPattern([1f, 2f]), odd);
    }

    [TestMethod]
    public void DashesCoverTheirIntervalsAndNotTheGapsAndAnOffsetShiftsThemBackAlongThePath()
    {
        PathBuilder line = Line(40);
        var plain = new DashPattern([10f, 10f]);
        var shifted = new DashPattern([10f, 10f], 5);
        byte[] a = Draw(60, 20, c => c.StrokePath(line, new Point(5, 10), 1, Red, 4, dash: plain));
        byte[] b = Draw(60, 20, c => c.StrokePath(line, new Point(5, 10), 1, Red, 4, dash: shifted));

        // On from 0 to 10 and 20 to 30 (path units), and the stroke ends at 40.
        Assert.IsTrue(Covered(a, 60, 5 + 5, 10) && !Covered(a, 60, 5 + 15, 10) && Covered(a, 60, 5 + 25, 10) && !Covered(a, 60, 5 + 35, 10));
        // Shifted by 5: on from -5 to 5, 15 to 25, 35 to 40.
        Assert.IsTrue(Covered(b, 60, 5 + 2, 10) && !Covered(b, 60, 5 + 10, 10) && Covered(b, 60, 5 + 20, 10) && !Covered(b, 60, 5 + 30, 10) && Covered(b, 60, 5 + 37, 10));
        Assert.IsFalse(Covered(a, 60, 5, 2), "the stroke is no wider than it was");
    }

    [TestMethod]
    public void AZeroLengthDashWithARoundCapIsADotAndWithAButtCapIsNothing()
    {
        PathBuilder line = Line(40);
        var dots = new DashPattern([0f, 10f]);
        byte[] round = Draw(60, 20, c => c.StrokePath(line, new Point(5, 10), 1, Red, 6, cap: StrokeCap.Round, dash: dots));
        byte[] butt = Draw(60, 20, c => c.StrokePath(line, new Point(5, 10), 1, Red, 6, dash: dots));

        Assert.IsTrue(Covered(round, 60, 5 + 10, 10) && Covered(round, 60, 5 + 20, 9) && !Covered(round, 60, 5 + 15, 10));
        Assert.IsFalse(Covered(butt, 60, 5 + 10, 10));
    }

    [TestMethod]
    public void DashesOfAClosedPathRunRoundItsCornersAndDashItsClosingEdge()
    {
        PathBuilder rect = new PathBuilder().MoveTo(0, 0).LineTo(30, 0).LineTo(30, 20).LineTo(0, 20).Close();
        var dash = new DashPattern([25f, 15f]);
        byte[] p = Draw(50, 40, c => c.StrokePath(rect, new Point(10, 10), 1, Red, 4, dash: dash));

        bool At(int x, int y) => Covered(p, 50, 10 + x, 10 + y);
        Assert.IsTrue(At(20, 0), "the first dash runs along the top");
        Assert.IsFalse(At(28, 0), "the gap starts before the corner");
        Assert.IsFalse(At(30, 5), "and continues down the right edge");
        Assert.IsTrue(At(30, 15), "the next dash starts on the right edge");
        Assert.IsTrue(At(20, 20), "and goes on round the corner along the bottom");
        Assert.IsFalse(At(5, 20), "a gap");
        Assert.IsTrue(At(0, 10), "the closing edge is dashed too");
    }

    [TestMethod]
    public void ADashThatIsOnWhereAClosedPathStartsAndEndsRunsRoundItsStart()
    {
        PathBuilder rect = new PathBuilder().MoveTo(0, 0).LineTo(30, 0).LineTo(30, 20).LineTo(0, 20).Close();
        // Round the 100 of the outline: on to 10, off to 90, on to the start again.
        byte[] joined = Draw(50, 40, c => c.StrokePath(rect, new Point(10, 10), 1, Red, 6, dash: new DashPattern([20f, 80f], 10)));
        Assert.IsTrue(Covered(joined, 50, 8, 8), "the two halves of the dash meet in the path's miter join, not in two butt ends");
        Assert.IsTrue(Covered(joined, 50, 17, 10) && Covered(joined, 50, 10, 17));
        Assert.IsFalse(Covered(joined, 50, 25, 10));

        byte[] whole = Draw(50, 40, c => c.StrokePath(rect, new Point(10, 10), 1, Red, 6, dash: new DashPattern([200f, 10f])));
        Assert.IsTrue(Covered(whole, 50, 8, 8), "a dash longer than the outline closes it");

        byte[] apart = Draw(50, 40, c => c.StrokePath(rect, new Point(10, 10), 1, Red, 6, dash: new DashPattern([20f, 30f])));
        Assert.IsFalse(Covered(apart, 50, 8, 8), "a gap before the start leaves the first dash its end");
        Assert.IsTrue(Covered(apart, 50, 15, 10));
    }

    [TestMethod]
    public void AZeroLengthDashWithASquareCapFacesAlongThePath()
    {
        PathBuilder diagonal = new PathBuilder().MoveTo(0, 0).LineTo(40, 40);
        byte[] p = Draw(60, 60, c => c.StrokePath(diagonal, new Point(10, 10), 1, Red, 12, cap: StrokeCap.Square, dash: new DashPattern([0f, 28.284271f])));

        // The square round (30, 30) stands on its corner: 8.5 along the axes, and 6 along the diagonal, where one along x
        // would reach 6 and 8.5.
        Assert.IsTrue(Covered(p, 60, 37, 30) && Covered(p, 60, 30, 37) && Covered(p, 60, 22, 30));
        Assert.IsFalse(Covered(p, 60, 35, 35) || Covered(p, 60, 24, 24) || Covered(p, 60, 35, 24));
        // The one the path starts with does too.
        Assert.IsTrue(Covered(p, 60, 17, 10) && !Covered(p, 60, 15, 15));
    }

    [TestMethod]
    public void DashesUnderARotationLandWhereThePathUnitsPutThem()
    {
        PathBuilder line = Line(40);
        var dash = new DashPattern([10f, 10f]);
        byte[] p = Draw(40, 70, c =>
        {
            var saved = c.PushTransform(AffineTransform.CreateRotationDegrees(90).Then(AffineTransform.CreateTranslation(20, 5)));
            c.StrokePath(line, default, 1.5f, Red, 4, dash: dash);
            c.PopTransform(saved);
        });

        // The line runs down from (20, 5) and the dashes are 15 long: on to 20, off to 35, on to 50.
        Assert.IsTrue(Covered(p, 40, 20, 5 + 10) && !Covered(p, 40, 20, 5 + 27) && Covered(p, 40, 20, 5 + 40) && !Covered(p, 40, 20, 5 + 57));
    }

    [TestMethod]
    public void RedrawingADashedStrokeWithTheSamePatternAllocatesNothing()
    {
        var rect = new PathBuilder().MoveTo(0, 0).LineTo(30, 0).CubicTo(40, 10, 40, 20, 30, 30).LineTo(0, 20).Close();
        var dash = new DashPattern([6f, 3f, 0f, 3f]);
        TestCanvas.AssertRepaintsAllocateNothing(60, 50, (c, i) =>
            c.StrokePath(rect, new Point(6 + (i & 1), 5), 1, Red, 3, StrokeJoin.Round, StrokeCap.Round, dash: dash));
    }

    [TestMethod]
    public void APaintSinkIsHandedTheDash()
    {
        PathBuilder line = Line(40);
        var dash = new DashPattern([4f, 2f], 1);
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(60, 20, c =>
        {
            c.StrokePath(line, new Point(5, 10), 1, Red, 2, dash: dash);
            c.DrawPath(line, new Point(5, 10), 1, PaintBrush.Solid(Red).Stroked(2).Dashed(dash));
        }));

        string dump = ui.Window.RecordingSink!.Describe();
        Assert.AreEqual(2, dump.Split("dash=4,2@1").Length - 1, dump);
    }
}
