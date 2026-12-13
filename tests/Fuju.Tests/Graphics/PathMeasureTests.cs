using System.Numerics;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Graphics;

/// <summary>Measuring a path by its length, and text laid along a path, against the test text system's boxes.</summary>
[TestClass]
public sealed class PathMeasureTests
{
    private static readonly TestTextSystem Text = new();

    private sealed class OneLine(string text) : TextSource
    {
        public override int ParagraphCount => 1;

        public override int ParagraphStart(int paragraph) => 0;

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => text;

        public override int SeparatorLength(int paragraph) => 0;
    }

    private static TextLayout Lay(string text)
    {
        var layout = new TextLayout(new OneLine(text));
        layout.Layout(Text, new TextLayoutOptions(new FontId(1), 14));
        return layout;
    }

    [TestMethod]
    public void ALineHasItsLengthPositionsAndDirection()
    {
        var builder = new PathBuilder();
        builder.MoveTo(10, 20).LineTo(10, 60).LineTo(40, 60);
        var measure = new PathMeasure();
        measure.Reset(builder);
        Assert.AreEqual(70, measure.Length, 0.001f);

        Assert.IsTrue(measure.TryGetPosition(10, out Point at, out Vector2 along));
        Assert.AreEqual(10, at.X, 0.001f);
        Assert.AreEqual(30, at.Y, 0.001f);
        Assert.AreEqual(new Vector2(0, 1), along);
        Assert.IsTrue(measure.TryGetPosition(50, out at, out along));
        Assert.AreEqual(20, at.X, 0.001f);
        Assert.AreEqual(60, at.Y, 0.001f);
        Assert.AreEqual(new Vector2(1, 0), along);

        Assert.IsFalse(measure.TryGetPosition(71, out _, out _));
        Assert.IsFalse(measure.TryGetPosition(-1, out _, out _));
        Assert.IsTrue(measure.TryGetPosition(80, out at, out along, extend: true));
        Assert.AreEqual(50, at.X, 0.001f);
        Assert.AreEqual(new Vector2(1, 0), along);
        Assert.IsTrue(measure.TryGetPosition(-5, out at, out _, extend: true));
        Assert.AreEqual(15, at.Y, 0.001f);
    }

    [TestMethod]
    public void AQuarterCircleIsAQuarterOfItsCircumference()
    {
        const float radius = 80;
        var builder = new PathBuilder();
        builder.AddArc(new Point(0, 0), radius, 0, 90);
        var measure = new PathMeasure();
        measure.Reset(builder);
        Assert.AreEqual(MathF.PI * radius / 2, measure.Length, 0.1f);
        Assert.IsTrue(measure.TryGetPosition(measure.Length / 2, out Point at, out Vector2 along));
        Assert.AreEqual(radius, MathF.Sqrt((at.X * at.X) + (at.Y * at.Y)), 0.05f);
        Assert.AreEqual(MathF.Sqrt(0.5f) * radius, at.X, 0.1f);
        Assert.AreEqual(-MathF.Sqrt(0.5f), along.X, 0.05f, "running clockwise on screen, down and to the left");

        // The same path as a VectorPath, drawn at 4 times its size, measured as finely.
        measure.Reset(builder.ToPath(), 4);
        Assert.AreEqual(MathF.PI * radius / 2, measure.Length, 0.1f);
    }

    [TestMethod]
    public void OnlyTheFirstContourIsMeasured()
    {
        var builder = new PathBuilder();
        builder.MoveTo(0, 0).LineTo(10, 0).MoveTo(0, 5).LineTo(100, 5);
        var measure = new PathMeasure();
        measure.Reset(builder);
        Assert.AreEqual(10, measure.Length, 0.001f);
        builder.Clear();
        measure.Reset(builder);
        Assert.AreEqual(0, measure.Length);
        Assert.IsFalse(measure.TryGetPosition(0, out _, out _));
    }

    [TestMethod]
    public void TextAlongAStraightPathIsTheUprightOutlineTurned()
    {
        TextLayout layout = Lay("ABC");
        float baseline = layout.Paragraph(0).Lines[0].Baseline;
        var upright = new PathBuilder();
        Assert.IsTrue(layout.AppendOutline(upright, new Point(0, -baseline)));

        var line = new PathBuilder();
        line.MoveTo(100, 50).LineTo(200, 150);
        var measure = new PathMeasure();
        measure.Reset(line);
        var along = new PathBuilder();
        Assert.IsTrue(layout.AppendOutlineAlongPath(along, measure));

        // The line's start on the path's, its baseline along the path: every point is the upright one turned 45 degrees.
        ReadOnlySpan<float> expected = upright.ToPath().Coordinates, actual = along.ToPath().Coordinates;
        Assert.AreEqual(expected.Length, actual.Length);
        Matrix3x2 turn = Matrix3x2.CreateRotation(MathF.PI / 4) * Matrix3x2.CreateTranslation(100, 50);
        for (int i = 0; i < expected.Length; i += 2)
        {
            Vector2 point = Vector2.Transform(new Vector2(expected[i], expected[i + 1]), turn);
            Assert.AreEqual(point.X, actual[i], 0.01f);
            Assert.AreEqual(point.Y, actual[i + 1], 0.01f);
        }
    }

    [TestMethod]
    public void TextAlongACircleTurnsEachGlyphToItsTangent()
    {
        const float radius = 60;
        TextLayout layout = Lay("ABCDE");
        var circle = new PathBuilder();
        circle.AddCircle(new Point(0, 0), radius);
        var measure = new PathMeasure();
        measure.Reset(circle);
        var target = new PathBuilder();
        layout.AppendOutlineAlongPath(target, measure);

        // Each glyph is a box of 4 points: top left, top right, bottom right, bottom left. Its baseline edge is a
        // chord whose middle is on the circle and which runs along the tangent there.
        ReadOnlySpan<float> c = target.ToPath().Coordinates;
        Assert.AreEqual(5 * 8, c.Length);
        for (int g = 0; g < 5; g++)
        {
            var bottomRight = new Vector2(c[(g * 8) + 4], c[(g * 8) + 5]);
            var bottomLeft = new Vector2(c[(g * 8) + 6], c[(g * 8) + 7]);
            Vector2 middle = (bottomRight + bottomLeft) / 2;
            Assert.AreEqual(radius, middle.Length(), 0.15f, "on the circle");
            Assert.AreEqual(0, Vector2.Dot(Vector2.Normalize(bottomRight - bottomLeft), Vector2.Normalize(middle)), 0.05f, "a tangent");
            var top = new Vector2(c[g * 8], c[(g * 8) + 1]);
            Assert.IsTrue(top.Length() > radius + 10, "the letters stand outside the circle, 11.2 tall");
        }
    }

    [TestMethod]
    public void GlyphsPastTheEndOfThePathAreLeftOut()
    {
        TextLayout layout = Lay("ABCDEFGHIJ"); // Middles at 3.5, 10.5, ... 66.5.
        var line = new PathBuilder();
        line.MoveTo(0, 0).LineTo(30, 0);
        var measure = new PathMeasure();
        measure.Reset(line);

        Assert.AreEqual(4, Glyphs(layout, measure, 0)); // 3.5 to 24.5; 31.5 is past the end.
        Assert.AreEqual(3, Glyphs(layout, measure, 7)); // Middles 10.5, 17.5, 24.5; 31.5 is past the end.
        Assert.AreEqual(4, Glyphs(layout, measure, -7)); // The first glyph starts before the path: its middle, at -3.5, is left out.
    }

    private static int Glyphs(TextLayout layout, PathMeasure measure, float offset)
    {
        var target = new PathBuilder();
        layout.AppendOutlineAlongPath(target, measure, offset);
        int moves = 0;
        foreach (byte command in target.ToPath().Commands)
            moves += command == (byte)OutlineVerb.MoveTo ? 1 : 0;
        return moves;
    }

    [TestMethod]
    public void ReusedBuildersAndMeasuresAllocateNothing()
    {
        TextLayout layout = Lay("Along a curve");
        var curve = new PathBuilder();
        var measure = new PathMeasure();
        var target = new PathBuilder();
        Allocations.AssertNone(4, _ =>
        {
            curve.Clear();
            curve.MoveTo(0, 100).CubicTo(40, 0, 120, 200, 200, 100);
            measure.Reset(curve);
            target.Clear();
            layout.AppendOutlineAlongPath(target, measure, 3);
        }, "text laid along a curve");
    }
}
