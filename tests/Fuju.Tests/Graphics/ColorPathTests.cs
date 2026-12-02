using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Multi-colour and gradient vector paths (<see cref="ColorPathBuilder"/>, <see cref="VectorPaint"/>,
/// <see cref="VectorPath.FromEncodedColor(ReadOnlySpan{byte}, float, bool)"/>) drawn by the renderer's colour pass:
/// stacked paints, even-odd holes, gradients, SVG drop-shadow filters, RTL mirroring, and <see cref="IconNode"/>
/// integration.
/// </summary>
[TestClass]
public sealed class ColorPathTests
{
    /// <summary>Draws a path at the corner of a transparent window, at scale 1, and captures the window.</summary>
    private static Fuju.Testing.Image Render(VectorPath path, float mirrorAxis = float.NaN)
    {
        var window = new Window("Test", new Size(24, 24), () => new Canvas(path, mirrorAxis)) { Background = Color.Transparent };
        using Harness ui = Harness.Open(window);
        return ui.Renderer.Capture();
    }

    private static (byte R, byte G, byte B, byte A) PixelAt(Fuju.Testing.Image image, int x, int y)
    {
        Fuju.Testing.Pixel p = image[x, y];
        return (p.R, p.G, p.B, p.A);
    }

    private sealed class Canvas(VectorPath path, float mirrorAxis) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => constraints.Max;

        protected override void PaintContent(PaintContext context) =>
            context.DrawPath(path, default, 1, Color.White, default, mirrorAxis, snap: false);
    }

    [TestMethod]
    public void PaintsAndStopsValidateAndCompareByValue()
    {
        var s0 = new GradientStop(-0.5f, Color.Rgb(255, 0, 0));
        var s1 = new GradientStop(1.5f, Color.Rgb(0, 0, 255));
        Assert.AreEqual(0f, s0.Offset);
        Assert.AreEqual(1f, s1.Offset);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GradientStop(float.NaN, Color.Black));

        VectorPaint a = VectorPaint.LinearGradient(new Point(0, 0), new Point(10, 0), s1, s0).WithOpacity(0.5f);
        VectorPaint b = VectorPaint.LinearGradient(new Point(0, 0), new Point(10, 0), s0, s1).WithOpacity(0.5f);
        Assert.AreEqual(a, b, "gradient stops sort into ascending order");
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());

        VectorPaint r1 = VectorPaint.RadialGradient(new Point(8, 8), 4, s0, s1);
        VectorPaint r2 = VectorPaint.RadialGradient(4, 0, 0, 4, 8, 8, s0, s1);
        Assert.AreEqual(r1, r2);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => VectorPaint.RadialGradient(new Point(0, 0), 0, s0, s1));
        Assert.ThrowsExactly<ArgumentException>(() => VectorPaint.LinearGradient(default, new Point(1, 0)));
    }

    [TestMethod]
    public void BuilderCombinesShapesStackedPaintsAndEvenOddWithoutChangingEdges()
    {
        VectorPath rect = VectorPath.Parse("M2 2 H14 V14 H2 Z");
        VectorPath hole = VectorPath.Parse("M2 2 H14 V14 H2 Z M5 5 V11 H11 V5 Z", FillRule.EvenOdd);
        var builder = new ColorPathBuilder { ViewBox = new Rect(0, 0, 16, 16), MirroredWhenRightToLeft = true }
            .Add(hole, VectorPaint.Solid(Color.Rgb(200, 40, 20)))
            .Add(VectorPath.Parse("M0 0 H8.5 V16 H0 Z"),
                VectorPaint.Solid(Color.Rgb(0, 100, 200)),
                VectorPaint.Solid(Color.Rgba(255, 255, 255, 128)));
        VectorPath built = builder.ToPath();
        Assert.IsTrue(built.IsColor);
        Assert.IsTrue(built.MirroredWhenRightToLeft);

        Fuju.Testing.Image bmp = Render(built);
        // Right side (x=12, y=8): only hole ring -> red
        Assert.AreEqual(((byte)200, (byte)40, (byte)20, (byte)255), PixelAt(bmp, 12, 8));
        // Centre of hole outside stacked rect (x=9, y=8): hole cut out -> transparent
        Assert.AreEqual((0, 0, 0, 0), PixelAt(bmp, 9, 8));
        // Interior pixel (x=4, y=1): paints[1] (white 128 alpha) composited over paints[0] (blue 0,100,200)
        var (ir, ig, ib, ia) = PixelAt(bmp, 4, 1);
        Assert.AreEqual((byte)255, ia);
        Assert.IsTrue(ir is >= 125 and <= 131, $"Expected blended R in 125..131, got {ir}");
        Assert.IsTrue(ig is >= 175 and <= 181, $"Expected blended G in 175..181, got {ig}");
        Assert.IsTrue(ib is >= 225 and <= 231, $"Expected blended B in 225..231, got {ib}");
        // Stacked half-pixel column at x=8 (covers 50% width of pixel 8):
        // stacked fill before coverage is opaque blend of (0,100,200) and 128/255 white ~= (128, 178, 228, 255),
        // then multiplied by 0.5 pixel coverage => alpha ~= 128 (never inflated to ~192 by double-pass blending).
        var edge = PixelAt(bmp, 8, 1);
        Assert.IsTrue(Math.Abs(edge.A - 128) <= 1, $"expected half coverage alpha ~128, got {edge.A}");

        Assert.ThrowsExactly<ArgumentException>(() => new ColorPathBuilder().Add(built, VectorPaint.Solid(Color.Black)));
    }

    [TestMethod]
    public void LinearAndEllipticalRadialGradientsInterpolateAndMirrorCorrectly()
    {
        VectorPath box = VectorPath.Parse("M0 0 H16 V16 H0 Z");
        VectorPath linear = new ColorPathBuilder()
            .Add(box, VectorPaint.LinearGradient(new Point(0, 0), new Point(16, 0),
                new GradientStop(0, Color.Rgb(255, 0, 0)),
                new GradientStop(1, Color.Rgb(0, 0, 255))))
            .ToPath();

        Fuju.Testing.Image bmp = Render(linear);
        var left = PixelAt(bmp, 0, 8);
        var mid = PixelAt(bmp, 8, 8);
        var right = PixelAt(bmp, 15, 8);
        Assert.IsTrue(left.R > 240 && left.B < 15, $"left start should be red, got {left}");
        Assert.IsTrue(Math.Abs(mid.R - mid.B) <= 20, $"middle should mix red and blue, got {mid}");
        Assert.IsTrue(right.B > 240 && right.R < 15, $"right end should be blue, got {right}");

        // Rotated elliptical radial gradient centred at (8, 8) stretched wide on x=4, narrow on y=1
        VectorPath radial = new ColorPathBuilder()
            .Add(box, VectorPaint.RadialGradient(6, 0, 0, 2, 8, 8,
                new GradientStop(0, Color.Rgb(255, 255, 255)),
                new GradientStop(1, Color.Rgb(0, 0, 0))))
            .ToPath();
        Fuju.Testing.Image rBmp = Render(radial);
        // Pixel (11, 8) center is (11.5, 8.5): dx=3.5/6, dy=0.5/2 -> t≈0.635 -> R≈93; pixel (8, 11) has t>1 -> black.
        var pxX = PixelAt(rBmp, 11, 8);
        var pxY = PixelAt(rBmp, 8, 11);
        Assert.IsTrue(pxX.R is >= 88 and <= 98 && pxY.R < 5, $"anisotropic ellipse radial expected pxX.R in 88..98 & pxY<5, got {pxX} vs {pxY}");

        // RTL mirroring mirrors linear gradient horizontally as well as geometry.
        Fuju.Testing.Image rtl = Render(linear.WithMirroredWhenRightToLeft(true), mirrorAxis: 8);
        var rtlLeft = PixelAt(rtl, 0, 8);
        var rtlRight = PixelAt(rtl, 15, 8);
        Assert.IsTrue(rtlLeft.B > 240 && rtlRight.R > 240, $"mirrored linear gradient should flip red/blue, got left={rtlLeft}, right={rtlRight}");
    }

    [TestMethod]
    public void DropShadowAndEncodedColorRoundTripPreservePixelsAndRejectBadData()
    {
        var bytes = new List<byte>();
        void Put(uint v)
        {
            do
            {
                uint group = v & 31;
                v >>= 5;
                if (v != 0) group |= 32;
                bytes.Add((byte)(63 + group));
            } while (v != 0);
        }
        static uint Zig(long v) => (uint)((v << 1) ^ (v >> 63));

        // 1 shape (EvenOdd + DropShadow), linear gradient, M 4 4 H 12 V 12 H 4 Z
        Put(1024); Put(1); Put(3); Put(5); Put(1);
        Put(Zig(0)); Put(Zig(1024)); Put(1024); Put(0); Put(0); Put(255); Put(180); // dy=1, sigma=1, blue shadow
        Put(1); Put(255); Put(Zig(4 * 1024)); Put(Zig(4 * 1024)); Put(Zig(12 * 1024)); Put(Zig(12 * 1024));
        Put(2); Put(0); Put(255); Put(0); Put(0); Put(255); Put(65535); Put(255); Put(255); Put(0); Put(255);
        bytes.Add(63 + 0); bytes.Add(63 + 1); bytes.Add(63 + 1); bytes.Add(63 + 1); bytes.Add(63 + 4);
        long px = 0, py = 0;
        (int X, int Y)[] pts = [(4, 4), (12, 4), (12, 12), (4, 12)];
        foreach (var pt in pts)
        {
            long qx = pt.X * 1024L, qy = pt.Y * 1024L;
            Put(Zig(qx - px)); Put(Zig(qy - py));
            px = qx; py = qy;
        }

        byte[] encoded = [.. bytes];
        Assert.IsTrue(encoded.All(b => b is >= 63 and <= 126));
        VectorPath decoded = VectorPath.FromEncodedColor(encoded, 16);
        Assert.IsTrue(decoded.IsColor);
        Fuju.Testing.Image bmp = Render(decoded);
        var belowSquare = PixelAt(bmp, 8, 12);
        Assert.IsTrue(belowSquare.A > 20 && belowSquare.B > belowSquare.R, $"blue drop shadow should spill below square at y=12, got {belowSquare}");

        Assert.AreEqual(new Rect(0, 0, 20, 16), VectorPath.FromEncodedColor(encoded, new Rect(0, 0, 20, 16), mirroredWhenRightToLeft: true).ViewBox);
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncodedColor([], 16));
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncodedColor(encoded.AsSpan(0, encoded.Length - 1), 16));
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncodedColor([.. encoded, (byte)'?'], 16));
    }

    [TestMethod]
    public void ColorIconRendersFullAlphaInIconNodeReplaysAndSurvivesReset()
    {
        VectorPath path = new ColorPathBuilder()
            .Add(VectorPath.Parse("M2 2 H14 V14 H2 Z"), VectorPaint.Solid(Color.Rgb(240, 80, 30)))
            .ToPath();
        // Deliberately attach .Color(...) to confirm IsColor icons ignore monochrome foreground tinting in Light theme.
        using var ui = Harness.Open(() => Column(
            Icon(path).Width(16).Height(16).Color(Color.Rgb(0, 0, 0)),
            Icon(path).Width(16).Height(16).Opacity(0.5f)).Padding(4));

        Assert.AreEqual(0, ui.Scene.MonoSprites.Length, "colour icons draw as paths, not MonoSprites");
        Assert.AreEqual(2, ui.Scene.PathFills.Length);
        Assert.AreEqual(2, ui.Scene.PathPaints.Length, "each icon's one shape carries its one paint");
        PathFill full = ui.Scene.PathFills[0];
        PathFill faded = ui.Scene.PathFills[1];
        Assert.AreEqual(1f, full.Color.A, "colour icons keep full opacity in Light theme rather than 0xE4 text alpha");
        Assert.IsTrue(MathF.Abs(faded.Color.A - 0.5f) < 1e-3f, $"Opacity(0.5f) multiplies the path's alpha, got {faded.Color.A}");
        int x = (int)full.Bounds.X + 4, y = (int)full.Bounds.Y + 4;
        Assert.AreEqual(((byte)240, (byte)80, (byte)30, (byte)255), PixelAt(ui.Renderer.Capture(), x, y));

        ui.Window.SimulateRendererReset();
        ui.Window.RequestFrame();
        ui.Window.Settle();
        Assert.AreEqual(2, ui.Scene.PathFills.Length);
        Assert.AreEqual(((byte)240, (byte)80, (byte)30, (byte)255), PixelAt(ui.Renderer.Capture(), x, y));
    }
}
