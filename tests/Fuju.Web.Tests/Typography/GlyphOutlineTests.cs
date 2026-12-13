using System.Numerics;
using Fuju.Graphics;
using Fuju.HarfRust;

namespace Fuju.Web.Tests.Typography;

/// <summary>A synthetic bold's outline (<see cref="GlyphOutline.Embolden"/>): one shape made heavier, not two.</summary>
[TestClass]
public sealed class GlyphOutlineTests
{
    [TestMethod]
    public void EmboldeningGrowsAnOutlineRightAndUpAndShrinksItsCounterWhicheverWayItWinds()
    {
        foreach (bool clockwise in new[] { true, false })
        {
            // A 100 by 100 square with a 40 by 40 counter, wound as TrueType (clockwise, y up) or PostScript outlines are.
            var outline = new GlyphOutline();
            Square(outline, 0, 0, 100, clockwise);
            Square(outline, 30, 30, 40, !clockwise);
            outline.Embolden(10, 10);

            (Vector2 min, Vector2 max) = Bounds(outline.Points[..4]);
            Assert.AreEqual((new Vector2(0, 0), new Vector2(110, 110)), (min, max), $"clockwise {clockwise}: the left and bottom stay, the right and top move out");
            (min, max) = Bounds(outline.Points[4..]);
            Assert.AreEqual((new Vector2(40, 40), new Vector2(70, 70)), (min, max), $"clockwise {clockwise}: the counter closes in by the strength, so every stem grows by it");

            // One contour for each the glyph had: a stroke follows the heavier shape, with no edge inside it.
            var path = new PathBuilder();
            outline.AppendTo(path, Matrix3x2.Identity);
            Assert.AreEqual(10, path.ToPath().CommandCount, "a move, three lines and a close for each");
        }
    }

    [TestMethod]
    public void ACurvesControlPointsMoveWithItsEnds()
    {
        // A quarter disc: both ends and the control point move, so the curve stays a curve between them.
        var outline = new GlyphOutline();
        outline.MoveTo(0, 0);
        outline.LineTo(0, 100);
        outline.QuadTo(100, 100, 100, 0);
        outline.Embolden(10, 10);
        ReadOnlySpan<Vector2> points = outline.Points;
        Assert.AreEqual(new Vector2(0, 0), points[0]);
        Assert.AreEqual(new Vector2(0, 110), points[1]);
        Assert.AreEqual(new Vector2(110, 110), points[2]);
        Assert.AreEqual(new Vector2(110, 0), points[3]);
    }

    private static void Square(GlyphOutline outline, float x, float y, float side, bool clockwise)
    {
        outline.MoveTo(x, y);
        if (clockwise)
        {
            outline.LineTo(x, y + side);
            outline.LineTo(x + side, y + side);
            outline.LineTo(x + side, y);
        }
        else
        {
            outline.LineTo(x + side, y);
            outline.LineTo(x + side, y + side);
            outline.LineTo(x, y + side);
        }
    }

    private static (Vector2 Min, Vector2 Max) Bounds(ReadOnlySpan<Vector2> points)
    {
        Vector2 min = points[0], max = points[0];
        foreach (Vector2 point in points)
        {
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        return (min, max);
    }
}
