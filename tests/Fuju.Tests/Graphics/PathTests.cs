using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Graphics;

/// <summary>
/// <see cref="VectorPath"/>, <see cref="PathBuilder"/> and SVG path data: commands, normalisation and bounds.
/// </summary>
[TestClass]
public sealed class PathTests
{
    /// <summary>The commands of a path as text, for comparisons: verb letters and coordinates rounded to 1/1000.</summary>
    private static string Describe(VectorPath path)
    {
        var text = new System.Text.StringBuilder();
        ReadOnlySpan<float> p = path.Coordinates;
        int c = 0;
        foreach (byte verb in path.Commands)
        {
            int n = (OutlineVerb)verb switch { OutlineVerb.MoveTo or OutlineVerb.LineTo => 2, OutlineVerb.QuadTo => 4, OutlineVerb.CubicTo => 6, _ => 0 };
            text.Append((OutlineVerb)verb switch { OutlineVerb.MoveTo => 'M', OutlineVerb.LineTo => 'L', OutlineVerb.QuadTo => 'Q', OutlineVerb.CubicTo => 'C', _ => 'Z' });
            for (int i = 0; i < n; i++)
                text.Append(i == 0 ? "" : ",").Append(Math.Round(p[c + i], 3).ToString(System.Globalization.CultureInfo.InvariantCulture));
            c += n;
            text.Append(' ');
        }

        return text.ToString().TrimEnd();
    }

    [TestMethod]
    public void EveryCommandParsesInAbsoluteAndRelativeForm()
    {
        Assert.AreEqual("M10,10 L20,10 L20,30 L5,30 Z", Describe(VectorPath.Parse("M10 10 H20 V30 L5 30 Z")));
        Assert.AreEqual("M10,10 L20,10 L20,30 L5,30 Z", Describe(VectorPath.Parse("m10 10 h10 v20 l-15 0 z")));
        Assert.AreEqual("M0,0 C1,2,3,4,5,6 C7,8,9,10,11,12", Describe(VectorPath.Parse("M0 0 C1 2 3 4 5 6 7 8 9 10 11 12")));
        Assert.AreEqual("M1,1 C2,3,4,5,6,7", Describe(VectorPath.Parse("M1 1 c1 2 3 4 5 6")));
        Assert.AreEqual("M0,0 Q1,1,2,0", Describe(VectorPath.Parse("M0 0 q1 1 2 0")));

        // S reflects the previous cubic's second control point about the current point; after anything else
        // its first control point is the current point. T does the same for quadratics.
        Assert.AreEqual("M0,0 C0,1,2,2,3,0 C4,-2,6,1,7,0", Describe(VectorPath.Parse("M0 0 C0 1 2 2 3 0 S6 1 7 0")));
        Assert.AreEqual("M0,0 L1,0 C1,0,2,2,3,0", Describe(VectorPath.Parse("M0 0 L1 0 S2 2 3 0")));
        Assert.AreEqual("M0,0 Q1,1,2,0 Q3,-1,4,0 Q5,1,6,0", Describe(VectorPath.Parse("M0 0 Q1 1 2 0 T4 0 t2 0")));
        Assert.AreEqual("M0,0 Q0,0,1,1", Describe(VectorPath.Parse("M0 0 T1 1")));
    }

    [TestMethod]
    public void ArcsReachTheirEndPointAndCompactFlagsParse()
    {
        // A half circle of radius 5 from (0, 5) to (10, 5), the upper half (sweep 1 is clockwise with y down).
        VectorPath half = VectorPath.Parse("M0 5 A5 5 0 0 1 10 5");
        Assert.AreEqual(10, half.Coordinates[^2], 1e-5);
        Assert.AreEqual(5, half.Coordinates[^1], 1e-5);
        Assert.AreEqual(0, half.Bounds.Y, 1e-3, "the arc rises to the top of the circle");
        Assert.AreEqual(5, half.Bounds.Height, 1e-3);

        // Flags written together, and radii too small to reach the end scaled up (to 5 here).
        VectorPath compact = VectorPath.Parse("M0 5a1 1 0 0010 0");
        Assert.AreEqual(10, compact.Bounds.Width, 1e-3);
        Assert.AreEqual(5, compact.Bounds.Height, 1e-3);
        Assert.AreEqual(10, compact.Bounds.Bottom, 1e-3, "sweep 0 takes the lower half");

        // A zero radius is a straight line; an arc to its own start adds nothing.
        Assert.AreEqual("M0,0 L3,4", Describe(VectorPath.Parse("M0 0 A0 2 0 0 1 3 4")));
        Assert.AreEqual("", Describe(VectorPath.Parse("M0 0 A2 2 0 0 1 0 0")));

        // A large rotated elliptical arc stays on its ellipse: every point of a full turn of two arcs is within
        // the ellipse's extent about its centre (5, 5).
        // An ellipse with radii 2 and 4 rotated a quarter turn (so 4 along x and 2 along y), from its left to its right
        // point and back: its bounds are 8 wide and 4 tall about (5, 5).
        VectorPath ellipse = VectorPath.Parse("M1 5 A2 4 90 1 1 9 5 A2 4 90 1 1 1 5");
        Assert.AreEqual(1, ellipse.Bounds.X, 1e-3);
        Assert.AreEqual(8, ellipse.Bounds.Width, 1e-3);
        Assert.AreEqual(3, ellipse.Bounds.Y, 1e-3);
        Assert.AreEqual(4, ellipse.Bounds.Height, 1e-3);
    }

    [TestMethod]
    public void BoundsHoldCurvesByTheirExtentNotTheirControlPoints()
    {
        VectorPath circle = new PathBuilder().AddCircle(new Point(8, 8), 4).ToPath();
        Assert.AreEqual(4, circle.Bounds.X, 1e-4);
        Assert.AreEqual(4, circle.Bounds.Y, 1e-4);
        Assert.AreEqual(8, circle.Bounds.Width, 1e-4);
        Assert.AreEqual(8, circle.Bounds.Height, 1e-4);

        // A quadratic whose control point lies far above: its top is halfway there.
        VectorPath quad = VectorPath.Parse("M0 10 Q5 0 10 10");
        Assert.AreEqual(5, quad.Bounds.Y, 1e-5);
        Assert.AreEqual(new Rect(), new PathBuilder().ToPath().Bounds);
    }
}
