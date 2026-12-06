using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

/// <summary>
/// <see cref="IShape"/>, <see cref="Shapes"/>, <see cref="ShapeOutline"/> and CPU hit testing on
/// <see cref="VectorPath"/> (<see cref="VectorPath.Contains"/>): analytic outlines, scaled/mirrored view boxes,
/// reusable builders, fill rules, curves and composite paths.
/// </summary>
[TestClass]
public sealed class ShapeTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    [TestMethod]
    public void AnalyticShapesProduceRoundedRectOutlinesWithoutBuildingPaths()
    {
        var builder = new PathBuilder();
        builder.MoveTo(1, 2).LineTo(3, 4);

        var size = new Size(100, 40);
        ShapeOutline rect = Shapes.Rectangle.Outline(size, rightToLeft: false, builder);
        Assert.AreEqual(ShapeOutlineKind.RoundedRect, rect.Kind);
        Assert.AreEqual(new Rect(0, 0, 100, 40), rect.Bounds);
        Assert.AreEqual(default, rect.CornerRadii);
        Assert.AreEqual(2, builder.Commands.Length, "analytic shapes leave the builder untouched");

        ShapeOutline circle = Shapes.Circle.Outline(size, rightToLeft: false, builder);
        Assert.AreEqual(ShapeOutlineKind.RoundedRect, circle.Kind);
        Assert.AreEqual(new Rect(30, 0, 40, 40), circle.Bounds, "circle centres its inscribed square");
        Assert.AreEqual(new CornerRadii(20), circle.CornerRadii);
        Assert.IsTrue(circle.Contains(new Point(50, 20), builder));
        Assert.IsFalse(circle.Contains(new Point(32, 2), builder), "corner outside inscribed circle");
        Assert.IsFalse(circle.Contains(new Point(10, 20), builder), "left strip outside inscribed circle");

        ShapeOutline capsule = Shapes.Capsule.Outline(size, rightToLeft: false, builder);
        Assert.AreEqual(ShapeOutlineKind.RoundedRect, capsule.Kind);
        Assert.AreEqual(new Rect(0, 0, 100, 40), capsule.Bounds);
        Assert.AreEqual(new CornerRadii(20), capsule.CornerRadii);
        Assert.IsTrue(capsule.Contains(new Point(20, 20), builder));
        Assert.IsFalse(capsule.Contains(new Point(2, 2), builder), "corner outside capsule arc");

        var relative = Shapes.RoundedRect(RelativeCornerRadii.Start(12));
        ShapeOutline ltr = relative.Outline(size, rightToLeft: false, builder);
        ShapeOutline rtl = relative.Outline(size, rightToLeft: true, builder);
        Assert.AreEqual(new CornerRadii(12, 0, 0, 12), ltr.CornerRadii);
        Assert.AreEqual(new CornerRadii(0, 12, 12, 0), rtl.CornerRadii);
        Assert.IsFalse(ltr.Contains(new Point(2, 2), builder));
        Assert.IsTrue(ltr.Contains(new Point(98, 2), builder));
        Assert.IsTrue(rtl.Contains(new Point(2, 2), builder));
        Assert.IsFalse(rtl.Contains(new Point(98, 2), builder));
    }

    [TestMethod]
    public void EmptyBoxesAndInvalidInputsYieldEmptyOutlinesOrThrow()
    {
        var builder = new PathBuilder();
        var triangle = VectorPath.Parse("M0 0 L10 0 L5 10 Z");
        VectorPath empty = new PathBuilder().ToPath();

        Assert.AreEqual(ShapeOutlineKind.Empty, Shapes.Rectangle.Outline(new Size(0, 10), false, builder).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, Shapes.Circle.Outline(new Size(10, 0), false, builder).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, Shapes.Capsule.Outline(new Size(0, 0), false, builder).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, Shapes.FittedPath(triangle).Outline(new Size(0, 20), false, builder).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, Shapes.FittedPath(empty).Outline(new Size(20, 20), false, builder).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, ShapeOutline.FromPath(empty).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, ShapeOutline.FromPath(triangle, scale: 0).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, ShapeOutline.FromPath(triangle, scale: float.NaN).Kind);
        Assert.AreEqual(ShapeOutlineKind.Empty, ShapeOutline.FromBuilder(scale: -1).Kind);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Shapes.Path(triangle, scale: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Shapes.Path(triangle, scale: float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Shapes.Path(triangle, origin: new Point(float.NaN, 0)));
    }

    [TestMethod]
    public void PathAndFittedPathPlaceScaleMirrorInRtlAndHitTest()
    {
        var builder = new PathBuilder();
        VectorPath triangle = VectorPath.Parse("M0 0 L16 8 L0 16 Z")
            .WithViewBox(new Rect(0, 0, 16, 16))
            .WithMirroredWhenRightToLeft(true);

        IShape fixedShape = Shapes.Path(triangle, origin: new Point(10, 5), scale: 2);
        ShapeOutline placed = fixedShape.Outline(new Size(100, 100), rightToLeft: true, builder);
        Assert.AreEqual(ShapeOutlineKind.VectorPath, placed.Kind);
        Assert.AreEqual(new Point(10, 5), placed.Origin);
        Assert.AreEqual(2f, placed.Scale);
        Assert.IsTrue(float.IsNaN(placed.MirrorAxis), "Shapes.Path does not auto-mirror");
        Assert.IsTrue(placed.Contains(new Point(16, 21), builder), "path (3, 8) -> (16, 21)");
        Assert.IsFalse(placed.Contains(new Point(12, 6), builder), "outside sloped edge");

        IShape fitted = Shapes.FittedPath(triangle);
        var box = new Size(80, 40);
        // Scale = min(80/16, 40/16) = 2.5 -> 40x40 centred at x = 20..60, y = 0..40.
        ShapeOutline ltr = fitted.Outline(box, rightToLeft: false, builder);
        ShapeOutline rtl = fitted.Outline(box, rightToLeft: true, builder);
        Assert.AreEqual(2.5f, ltr.Scale);
        Assert.AreEqual(new Point(20, 0), ltr.Origin);
        Assert.IsTrue(float.IsNaN(ltr.MirrorAxis));
        Assert.AreEqual(8f, rtl.MirrorAxis);

        // Unmirrored: wide base on left (x near 22), apex near x = 58 at y = 20.
        Assert.IsTrue(ltr.Contains(new Point(24, 6), builder));
        Assert.IsFalse(ltr.Contains(new Point(54, 6), builder));

        // Mirrored: apex moves to left (x = 20), wide base moves to right (x = 60).
        Assert.IsFalse(rtl.Contains(new Point(24, 6), builder));
        Assert.IsTrue(rtl.Contains(new Point(54, 6), builder));

        // Non-mirrorable icon keeps orientation in RTL.
        VectorPath unmirrored = triangle.WithMirroredWhenRightToLeft(false);
        ShapeOutline staticRtl = Shapes.FittedPath(unmirrored).Outline(box, rightToLeft: true, builder);
        Assert.IsTrue(float.IsNaN(staticRtl.MirrorAxis));
        Assert.IsTrue(staticRtl.Contains(new Point(24, 6), builder));
    }

    [TestMethod]
    public void CustomShapesClearAndPopulateCallerBuilderAndCompareByValue()
    {
        var builder = new PathBuilder();
        builder.MoveTo(99, 99).LineTo(100, 100);
        int calls = 0;
        IShape diamond = Shapes.Custom((b, size) =>
        {
            calls++;
            // PathClipTests / Node clears before calling, while Shapes.Custom writes directly into caller's builder.
            b.Clear();
            float cx = size.Width * 0.5f, cy = size.Height * 0.5f;
            b.MoveTo(cx, 0).LineTo(size.Width, cy).LineTo(cx, size.Height).LineTo(0, cy).Close();
        });

        ShapeOutline outline = diamond.Outline(new Size(40, 20), false, builder);
        Assert.AreEqual(1, calls);
        Assert.AreEqual(ShapeOutlineKind.PathBuilder, outline.Kind);
        Assert.IsTrue(outline.Contains(new Point(20, 10), builder));
        Assert.IsFalse(outline.Contains(new Point(2, 2), builder));

        IShape directional = Shapes.Custom((b, size, rtl) =>
        {
            b.Clear();
            if (rtl)
                b.MoveTo(size.Width, 0).LineTo(size.Width, size.Height).LineTo(0, size.Height * 0.5f).Close();
            else
                b.MoveTo(0, 0).LineTo(size.Width, size.Height * 0.5f).LineTo(0, size.Height).Close();
        });
        ShapeOutline rtlDir = directional.Outline(new Size(40, 20), rightToLeft: true, builder);
        Assert.IsTrue(rtlDir.Contains(new Point(36, 4), builder));
        Assert.IsFalse(rtlDir.Contains(new Point(4, 4), builder));

        // Equality across built-in shapes and ShapeOutline.
        Assert.AreEqual(Shapes.RoundedRect(8), Shapes.RoundedRect(new CornerRadii(8)));
        Assert.AreNotEqual(Shapes.RoundedRect(8), Shapes.RoundedRect(4));
        VectorPath p = VectorPath.Parse("M0 0 L10 0 L10 10 Z");
        Assert.AreEqual(Shapes.Path(p), Shapes.Path(VectorPath.Parse("M0 0 L10 0 L10 10 Z")));
        Assert.AreEqual(Shapes.FittedPath(p), Shapes.FittedPath(VectorPath.Parse("M0 0 L10 0 L10 10 Z")));
        Assert.AreEqual(ShapeOutline.RoundedRect(new Rect(0, 0, 10, 10), new CornerRadii(2)),
            ShapeOutline.RoundedRect(new Rect(0, 0, 10, 10), new CornerRadii(2)));
    }

    [TestMethod]
    public void VectorPathContainsRespectsFillRulesCurvesOpenContoursAndMultiPartPaths()
    {
        // Two concentric squares with the same winding: NonZero fills the centre, EvenOdd punches a hole.
        const string concentric = "M0 0 H40 V40 H0 Z M10 10 H30 V30 H10 Z";
        VectorPath nonZero = VectorPath.Parse(concentric, FillRule.NonZero);
        VectorPath evenOdd = VectorPath.Parse(concentric, FillRule.EvenOdd);

        Assert.IsTrue(nonZero.Contains(new Point(5, 20)));
        Assert.IsTrue(nonZero.Contains(new Point(20, 20)));
        Assert.IsTrue(evenOdd.Contains(new Point(5, 20)));
        Assert.IsFalse(evenOdd.Contains(new Point(20, 20)), "even-odd hole excludes centre");
        Assert.IsFalse(evenOdd.Contains(new Point(45, 20)));

        // Open contour is closed implicitly, matching GPU fill rasterisation.
        VectorPath openTriangle = VectorPath.Parse("M0 0 L20 0 L10 20");
        Assert.IsTrue(openTriangle.Contains(new Point(10, 8)));
        Assert.IsFalse(openTriangle.Contains(new Point(2, 15)));

        // Quadratic & cubic curves (circle).
        VectorPath circle = new PathBuilder().AddCircle(new Point(20, 20), 10).ToPath();
        Assert.IsTrue(circle.Contains(new Point(20, 20)));
        Assert.IsTrue(circle.Contains(new Point(20, 12)));
        Assert.IsFalse(circle.Contains(new Point(12, 12)), "corner outside circle");

        VectorPath quad = VectorPath.Parse("M0 20 Q20 -10 40 20 Z");
        Assert.IsTrue(quad.Contains(new Point(20, 10)));
        Assert.IsFalse(quad.Contains(new Point(20, 25)));

        // Multi-colour composite path: union of its shape contours.
        VectorPath left = VectorPath.Parse("M0 0 H10 V10 H0 Z");
        VectorPath right = VectorPath.Parse("M20 0 H30 V10 H20 Z");
        VectorPath color = new ColorPathBuilder().Add(left, VectorPaint.Solid(Red)).Add(right, VectorPaint.Solid(Blue)).ToPath();
        Assert.IsTrue(color.Contains(new Point(5, 5)));
        Assert.IsTrue(color.Contains(new Point(25, 5)));
        Assert.IsFalse(color.Contains(new Point(15, 5)));

        // Multi-layer monochrome icon path (encoded): zero-alpha layer does not hit-test.
        byte[] encoded = Encode(64,
            (0, [('M', [0, 0]), ('L', [10, 0]), ('L', [10, 10]), ('L', [0, 10]), ('Z', [])]),
            (255, [('M', [20, 0]), ('L', [30, 0]), ('L', [30, 10]), ('L', [20, 10]), ('Z', [])]));
        VectorPath layered = VectorPath.FromEncoded(encoded, 32);
        Assert.IsFalse(layered.Contains(new Point(5, 5)), "zero-alpha layer ignored by Contains");
        Assert.IsTrue(layered.Contains(new Point(25, 5)));
    }

    private static byte[] Encode(int precision, params (byte Alpha, (char Verb, float[] Points)[] Commands)[] layers)
    {
        var bytes = new List<byte>();
        void Put(uint v)
        {
            do
            {
                uint group = v & 31;
                v >>= 5;
                if (v != 0)
                    group |= 32;
                bytes.Add((byte)(63 + group));
            } while (v != 0);
        }

        Put((uint)precision);
        Put((uint)layers.Length);
        foreach (var layer in layers)
        {
            Put(layer.Alpha);
            Put((uint)layer.Commands.Length);
        }

        foreach (var layer in layers)
            foreach (var c in layer.Commands)
                bytes.Add((byte)(63 + "MLQCZ".IndexOf(c.Verb)));

        long px = 0, py = 0;
        foreach (var layer in layers)
        {
            foreach (var c in layer.Commands)
            {
                for (int i = 0; i < c.Points.Length; i += 2)
                {
                    long x = (long)MathF.Round(c.Points[i] * precision);
                    long y = (long)MathF.Round(c.Points[i + 1] * precision);
                    Put((uint)(((x - px) << 1) ^ ((x - px) >> 63)));
                    Put((uint)(((y - py) << 1) ^ ((y - py) >> 63)));
                    px = x;
                    py = y;
                }
            }
        }

        return [.. bytes];
    }
}
