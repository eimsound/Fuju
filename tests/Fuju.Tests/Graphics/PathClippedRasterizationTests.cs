using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography.Rasterization;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Paths far larger than the window they are seen through, and more large paths than one layer of the coverage texture
/// holds, against small paths of the same edges, pixel for pixel: in every quadrant, outside the clip, as strokes, in
/// layers, mirrored, after a resize, and repainted while scrolled.
/// </summary>
[TestClass]
public sealed class PathClippedRasterizationTests
{
    private static readonly Color Ink = Color.Rgb(20, 40, 160);
    private static readonly Color TranslucentInk = Color.Rgba(20, 40, 160, 160);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class PaintCanvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public Action<PaintContext> Painter { get; set; } = paint;

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => Painter(context);
    }

    private sealed class OffsetBox : Node
    {
        private readonly float _x;
        private readonly float _y;

        public OffsetBox(Node child, float x, float y)
        {
            _x = x;
            _y = y;
            AddChild(child);
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            Children[0].Measure(pass, Constraints.Unbounded);
            Children[0].SetPosition(new Point(_x, _y));
            return constraints.Max;
        }
    }

    private static void AssertImagesWithin(Image expected, Image actual, int maxChannelDiff, string what)
    {
        Assert.AreEqual(expected.Width, actual.Width, what + ": width");
        Assert.AreEqual(expected.Height, actual.Height, what + ": height");
        byte[] eb = expected.Bytes;
        byte[] ab = actual.Bytes;
        for (int i = 0; i < eb.Length; i++)
        {
            int diff = Math.Abs(eb[i] - ab[i]);
            if (diff > maxChannelDiff)
                Assert.Fail($"{what}: byte[{i}] expected {eb[i]} actual {ab[i]} (diff {diff} > {maxChannelDiff})");
        }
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
        {
            foreach (var c in layer.Commands)
                bytes.Add((byte)(63 + "MLQCZ".IndexOf(c.Verb)));
        }

        long px = 0, py = 0;
        foreach (var layer in layers)
        {
            foreach (var c in layer.Commands)
            {
                for (int i = 0; i < c.Points.Length; i += 2)
                {
                    long x = (long)MathF.Round(c.Points[i] * precision), y = (long)MathF.Round(c.Points[i + 1] * precision);
                    Put((uint)(((x - px) << 1) ^ ((x - px) >> 63)));
                    Put((uint)(((y - py) << 1) ^ ((y - py) >> 63)));
                    px = x;
                    py = y;
                }
            }
        }

        return [.. bytes];
    }

    private static (char, float[])[] RectCommands(float x0, float y0, float x1, float y1, bool clockwise) => clockwise
        ? [('M', [x0, y0]), ('L', [x1, y0]), ('L', [x1, y1]), ('L', [x0, y1]), ('Z', [])]
        : [('M', [x0, y0]), ('L', [x0, y1]), ('L', [x1, y1]), ('L', [x1, y0]), ('Z', [])];

    private static Image RenderCanvas(Func<CanvasNode> build, int width = 200, int height = 200, float scale = 1, int maxTextureSize = 8192)
    {
        using var ui = UITest.Mount(
            () => Stack(build().Width(width).Height(height)).Width(width).Height(height).Clip(),
            new Size(width, height),
            new TestOptions { Scale = scale, MaxTextureSize = maxTextureSize });
        return ui.Capture();
    }

    private static long Allocated(Action step)
    {
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
                step();
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        return bytes;
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void OversizedFilledPathInViewportMatchesNonOversizedReferencePixelForPixel(float scale)
    {
        // A 6000x6000 outer square with a diagonal diamond hole around (3000, 3000), drawn at a fractional origin so
        // quarter-pixel placement is also exercised. The reference shares the exact same origin and diamond hole,
        // bounded by a 400x400 outer square that fits comfortably within OutlineRasterizer.MaxDimension.
        VectorPath oversized = VectorPath.Parse(
            "M0 0 H6000 V6000 H0 Z M3000 2940 L3060 3000 L3000 3060 L2940 3000 Z", FillRule.EvenOdd);
        VectorPath reference = VectorPath.Parse(
            "M2800 2800 H3200 V3200 H2800 Z M3000 2940 L3060 3000 L3000 3060 L2940 3000 Z", FillRule.EvenOdd);
        var origin = new Point(-2900.3f, -2900.7f);

        Image expected = RenderCanvas(() => Canvas(c => c.FillPath(reference, TranslucentInk, origin)), 200, 200, scale);
        Image actual = RenderCanvas(() => Canvas(c => c.FillPath(oversized, TranslucentInk, origin)), 200, 200, scale);

        CollectionAssert.AreEqual(expected.Bytes, actual.Bytes, "oversized clipped fill matches non-oversized reference");
        int s = (int)scale;
        Assert.AreNotEqual(actual[10 * s, 10 * s], actual[100 * s, 100 * s], "hole differs from filled surrounding");
    }

    [TestMethod]
    public void OversizedPathTranslatedToDifferentQuadrantsRendersExpectedGeometry()
    {
        // Distinct holes in each corner of a 6000x6000 shape: top-left, top-right, bottom-left, bottom-right.
        VectorPath huge = VectorPath.Parse(
            "M0 0 H6000 V6000 H0 Z " +
            "M30 30 H110 V110 H30 Z " +
            "M5860 30 L5970 30 L5915 150 Z " +
            "M30 5860 L150 5920 L30 5970 Z " +
            "M5890 5890 H5970 V5970 H5890 Z",
            FillRule.EvenOdd);

        (Point Origin, string ReferenceSvg, string Name)[] quadrants =
        [
            (new Point(0, 0), "M0 0 H300 V300 H0 Z M30 30 H110 V110 H30 Z", "top-left"),
            (new Point(-5800, 0), "M5700 0 H6000 V300 H5700 Z M5860 30 L5970 30 L5915 150 Z", "top-right"),
            (new Point(0, -5800), "M0 5700 H300 V6000 H0 Z M30 5860 L150 5920 L30 5970 Z", "bottom-left"),
            (new Point(-5800, -5800), "M5700 5700 H6000 V6000 H5700 Z M5890 5890 H5970 V5970 H5890 Z", "bottom-right"),
        ];

        foreach ((Point origin, string refSvg, string name) in quadrants)
        {
            VectorPath reference = VectorPath.Parse(refSvg, FillRule.EvenOdd);
            Image expected = RenderCanvas(() => Canvas(c => c.FillPath(reference, Ink, origin)), 200, 200);
            Image actual = RenderCanvas(() => Canvas(c => c.FillPath(huge, Ink, origin)), 200, 200);
            CollectionAssert.AreEqual(expected.Bytes, actual.Bytes, name + " quadrant");
        }
    }

    [TestMethod]
    public void OversizedPathCompletelyOutsideClipDrawsNothingCleanly()
    {
        VectorPath huge = VectorPath.Parse("M0 0 H6000 V6000 H0 Z");
        Image blank = RenderCanvas(() => Canvas(_ => { }), 200, 200);

        Point[] outsideOrigins =
        [
            new Point(250, 0),      // Completely to the right of clip
            new Point(-6250, 0),    // Completely to the left of clip
            new Point(0, 250),      // Completely below clip
            new Point(0, -6250),    // Completely above clip
            new Point(-20000, -20000),
        ];

        foreach (Point origin in outsideOrigins)
        {
            using var ui = Harness.Open(
                () => Stack(Canvas(c => c.FillPath(huge, Ink, origin)).Width(200).Height(200)).Width(200).Height(200).Clip(),
                width: 200, height: 200);
            CollectionAssert.AreEqual(blank.Bytes, ui.Renderer.Capture().Bytes, "clean empty pixels at " + origin);
        }
    }

    [TestMethod]
    public void OversizedStrokedPathMatchesNonOversizedReferencePixelForPixel()
    {
        // Case A: diagonal segment passing through the 200x200 clip.
        VectorPath hugeDiag = VectorPath.Parse("M0 0 L6000 6000");
        VectorPath refDiag = VectorPath.Parse("M2800 2800 L3200 3200");
        var diagOrigin = new Point(-2900.25f, -2900.5f);

        Image expectedDiag = RenderCanvas(() => Canvas(c => c.StrokePath(refDiag, TranslucentInk, 24, StrokeJoin.Round, StrokeCap.Butt, diagOrigin)), 200, 200);
        Image actualDiag = RenderCanvas(() => Canvas(c => c.StrokePath(hugeDiag, TranslucentInk, 24, StrokeJoin.Round, StrokeCap.Butt, diagOrigin)), 200, 200);
        CollectionAssert.AreEqual(expectedDiag.Bytes, actualDiag.Bytes, "oversized diagonal stroke");

        // Case B: corner join inside the 200x200 clip.
        VectorPath hugeCorner = VectorPath.Parse("M0 6000 H6000 V0");
        VectorPath refCorner = VectorPath.Parse("M5800 6000 H6000 V5800");
        var cornerOrigin = new Point(-5900, -5900);

        foreach (StrokeJoin join in new[] { StrokeJoin.Miter, StrokeJoin.Round, StrokeJoin.Bevel })
        {
            Image expectedCorner = RenderCanvas(() => Canvas(c => c.StrokePath(refCorner, Ink, 28, join, StrokeCap.Square, cornerOrigin)), 200, 200);
            Image actualCorner = RenderCanvas(() => Canvas(c => c.StrokePath(hugeCorner, Ink, 28, join, StrokeCap.Square, cornerOrigin)), 200, 200);
            AssertImagesWithin(expectedCorner, actualCorner, 1, "oversized corner stroke " + join);
        }
    }

    [TestMethod]
    public void OversizedLayeredPathMatchesReferenceAndCompositesLayersInsteadOfCancelling()
    {
        // Layer 0 (clockwise, alpha 128) covers 0..6000; Layer 1 (anticlockwise, alpha 200) covers 2950..3050.
        // In a single non-zero fill opposite windings would cancel into a hole; as layers they composite source-over.
        VectorPath oversizedLayered = VectorPath.FromEncoded(
            Encode(1,
                (128, RectCommands(0, 0, 6000, 6000, clockwise: true)),
                (200, RectCommands(2950, 2950, 3050, 3050, clockwise: false))),
            6000);
        VectorPath referenceLayered = VectorPath.FromEncoded(
            Encode(1,
                (128, RectCommands(2800, 2800, 3200, 3200, clockwise: true)),
                (200, RectCommands(2950, 2950, 3050, 3050, clockwise: false))),
            6000);
        var origin = new Point(-2900, -2900);

        Image expected = RenderCanvas(() => Canvas(c => c.FillPath(referenceLayered, Ink, origin)), 200, 200);
        Image actual = RenderCanvas(() => Canvas(c => c.FillPath(oversizedLayered, Ink, origin)), 200, 200);

        CollectionAssert.AreEqual(expected.Bytes, actual.Bytes, "oversized layered fill matches reference");
        // Centre (100, 100) has both layers composited (~228/255 alpha), while outer (10, 10) has only layer 0 (~128/255).
        // Over white background, higher coverage from dark blue Ink produces lower blue/red/green values.
        Assert.IsLessThan(actual[10, 10].B, actual[100, 100].B, "layer 1 composites over layer 0 rather than cancelling");
    }

    [TestMethod]
    public void APathAsLargeAsTheLargestTextureDrawsAsWithALargerOne()
    {
        // A diagonal cut across a 400x400 viewport, on a renderer whose largest texture is 400 texels.
        VectorPath oversized = VectorPath.Parse(
            "M0 0 H6000 V6000 H0 Z M2800 2800 L3200 3200 L2800 3200 Z", FillRule.EvenOdd);
        var origin = new Point(-2800, -2800);

        Image large = RenderCanvas(() => Canvas(c => c.FillPath(oversized, TranslucentInk, origin)), 400, 400, scale: 1, maxTextureSize: 8192);
        Image limited = RenderCanvas(() => Canvas(c => c.FillPath(oversized, TranslucentInk, origin)), 400, 400, scale: 1, maxTextureSize: 400);
        CollectionAssert.AreEqual(large.Bytes, limited.Bytes);
    }

    [TestMethod]
    public void PathsThatFillMoreThanOneLayerOfTheCoverageTextureAreAllDrawn()
    {
        // Five overlapping translucent paths, each 200 pixels tall: a coverage texture at most 256 texels tall holds one
        // per layer.
        VectorPath triangle = VectorPath.Parse("M0 0 H200 L0 200 Z");
        void Paint(CanvasContext c)
        {
            for (int i = 0; i < 5; i++)
                c.FillPath(triangle, TranslucentInk, new Point(i * 3, i * 5));
        }

        Image layered = RenderCanvas(() => Canvas(Paint), 220, 220, scale: 1, maxTextureSize: 256);
        Image single = RenderCanvas(() => Canvas(Paint), 220, 220, scale: 1, maxTextureSize: 8192);
        CollectionAssert.AreEqual(single.Bytes, layered.Bytes);
        Assert.AreNotEqual(layered[20, 20], layered[150, 10], "the paths overlap more at the top left");
    }

    [TestMethod]
    public void AnOversizedBuilderPathDrawsAsAVectorPathDoesAndAllocatesNothing()
    {
        float shift = 0;
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() =>
        {
            canvas = Canvas(c =>
            {
                PathBuilder p = c.NewPath();
                p.MoveTo(-1000 + shift, -1000).LineTo(5000 + shift, -1000).LineTo(5000 + shift, 5000).LineTo(-1000 + shift, 5000).Close();
                c.FillPath(p, TranslucentInk);
            }).Width(260).Height(260);
            return Stack(canvas).Width(260).Height(260).Clip();
        }, width: 260, height: 260, scale: 1, maxTextureSize: 260);

        // Compare pixels against an equivalent tiled VectorPath.
        VectorPath pathRef = VectorPath.Parse("M-1000 -1000 H5000 V5000 H-1000 Z");
        Image expected = RenderCanvas(() => Canvas(c => c.FillPath(pathRef, TranslucentInk)), 260, 260, scale: 1, maxTextureSize: 260);
        CollectionAssert.AreEqual(expected.Bytes, ui.Renderer.Capture().Bytes, "the builder's path matches the VectorPath");

        // Repainting with changing geometry allocates nothing once warm.
        int n = 0;
        long bytes = Allocated(() =>
        {
            shift = n++ % 10 * 3f;
            canvas.Invalidate();
            ui.Settle();
        });
        Assert.AreEqual(0, bytes, "a builder repainted every frame allocates nothing");

        // An oversized stroked builder path too.
        Image expectedStroke = RenderCanvas(
            () => Canvas(c => c.StrokePath(VectorPath.Parse("M0 0 L6000 6000"), Ink, 20, StrokeJoin.Round, StrokeCap.Butt, new Point(-2900, -2900))),
            200, 200, scale: 1, maxTextureSize: 200);
        Image actualStroke = RenderCanvas(
            () => Canvas(c => c.StrokePath(c.NewPath().MoveTo(-2900, -2900).LineTo(3100, 3100), Ink, 20, StrokeJoin.Round, StrokeCap.Butt)),
            200, 200, scale: 1, maxTextureSize: 200);
        CollectionAssert.AreEqual(expectedStroke.Bytes, actualStroke.Bytes, "the stroked builder path matches the VectorPath");
    }

    [TestMethod]
    public void MirroredOversizedPathInRightToLeftLayoutMirrorsExactVisiblePixels()
    {
        // Path occupies [0, 5000] inside a [0, 6000] view box. In RTL (mirrored around x = 3000), it occupies [1000, 6000],
        // so viewing x in [900, 1100] shows [0, 200] filled in LTR and [100, 200] filled in RTL.
        VectorPath asymmetric = VectorPath.Parse("M0 0 H5000 V6000 H0 Z")
            .WithViewBox(new Rect(0, 0, 6000, 6000))
            .WithMirroredWhenRightToLeft(true);

        Image ltr = RenderNode(LayoutDirection.LeftToRight);
        Image rtl = RenderNode(LayoutDirection.RightToLeft);
        Image rtlRef = RenderCanvas(
            () => Canvas(c => c.FillPath(VectorPath.Parse("M100 0 H200 V200 H100 Z"), Ink)),
            200, 200);

        Assert.AreEqual(Pixel.Of(Ink), ltr[50, 100], "LTR left half is filled");
        Assert.AreNotEqual(Pixel.Of(Ink), rtl[50, 100], "RTL left half is empty");
        Assert.AreEqual(Pixel.Of(Ink), rtl[150, 100], "RTL right half is filled");
        CollectionAssert.AreEqual(rtlRef.Bytes, rtl.Bytes, "RTL mirrored oversized path matches reference");

        Image RenderNode(LayoutDirection direction)
        {
            using var ui = Harness.Open(
                () => Stack(new OffsetBox(Icon(asymmetric).Color(Ink).Width(6000).Height(6000), -900, 0))
                    .Width(200).Height(200).Clip().Direction(direction),
                width: 200, height: 200);
            return ui.Renderer.Capture();
        }
    }

    [TestMethod]
    public void ResizingWindowRepaintsSurfaceClippedOversizedPath()
    {
        VectorPath huge = VectorPath.Parse("M0 0 H6000 V6000 H0 Z");
        var canvas = new PaintCanvas(300, 300, c => c.FillPath(huge, default, 1, Ink));
        using var ui = Harness.Open(() => Stack(canvas), width: 100, height: 100);
        Assert.AreEqual(Pixel.Of(Ink), ui.Renderer.Capture()[50, 50]);

        // Enlarge the surface at the same scale: the clean canvas must not replay its 100x100 surface slice.
        ui.Window.Resize(new Size(200, 200), 1);
        ui.Settle();
        byte[] resized = ui.Renderer.Capture().Bytes;
        Assert.AreEqual(Pixel.Of(Ink), ui.Renderer.Capture()[150, 150], "newly exposed surface region is filled");

        ui.Host.InvalidatePaint();
        ui.Window.FrameAtSameTime();
        CollectionAssert.AreEqual(ui.Renderer.Capture().Bytes, resized, "resized frame matches full repaint");
    }

    [TestMethod]
    public void AScrolledPathReplaysAndAHugeOneRepaintedEveryFrameAllocatesNothing()
    {
        VectorPath small = VectorPath.Parse("M0 0 H100 V100 H0 Z");
        var scroll = new RetainedPaintTests.ScrollBox();
        using (var smallUi = Harness.Open(() =>
        {
            scroll.Add(new PaintCanvas(100, 200, c => c.FillPath(small, default, 1, Ink)));
            return Stack(scroll).Width(200).Height(150).Clip();
        }, width: 200, height: 150))
        {
            scroll.Offset = 20;
            smallUi.Settle();
            Assert.IsGreaterThan(0, smallUi.Host.PaintContext!.ReplayedNodes, "the path replays moved without repainting");
            Assert.AreEqual(1, smallUi.Scene.PathFills.Length);
            Assert.AreEqual(new Rect(0, -20, 100, 100), smallUi.Scene.PathFills[0].Bounds);
        }

        VectorPath huge = VectorPath.Parse("M0 0 H6000 V6000 H0 Z");
        int offset = 0;
        CanvasNode scrollCanvas = null!;
        using var hugeUi = Harness.Open(() =>
        {
            scrollCanvas = Canvas(c => c.FillPath(huge, Ink, new Point(-offset, -offset))).Width(120).Height(120);
            return Stack(scrollCanvas).Width(120).Height(120).Clip();
        }, width: 120, height: 120, scale: 1, maxTextureSize: 256);

        long bytes = Allocated(() =>
        {
            offset = (offset + 7) % 240;
            scrollCanvas.Invalidate();
            hugeUi.Settle();
        });
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ALimitBelowTheRasterisersAppliesToo()
    {
        // A 3,000 px path is within the rasteriser's 4,096 but not within a renderer whose largest texture is 2,048.
        VectorPath path = VectorPath.Parse("M0 0H3000V3000H0Z M1450 1450V1550H1550V1450Z", FillRule.EvenOdd);
        using Harness ui = Harness.Open(
            () => Stack(new PaintCanvas(200, 150, c => c.FillPath(path, new Point(-1400, -1400), 1, Ink))).Clip(),
            200, 150, maxTextureSize: 2048);
        Assert.IsGreaterThan(0, ui.Scene.MonoSprites.Length, "something is drawn");
        Assert.IsLessThanOrEqualTo(2048f, ui.Scene.MonoSprites[0].Bounds.Width, "sprite width stays within maxTextureSize");
        Assert.IsLessThanOrEqualTo(2048f, ui.Scene.MonoSprites[0].Bounds.Height, "sprite height stays within maxTextureSize");
        Image image = ui.Renderer.Capture();
        Assert.AreEqual(Pixel.Of(Ink), image[10, 10]);
        Assert.IsGreaterThan(150, image[100, 100].R, "the hole is background");
    }

    [TestMethod]
    public void AHugePathScrolledIntoViewWithoutRepaintingIsDrawnAsAFullRepaintDrawsIt()
    {
        // Out of view at first (below the viewport): nothing of it is drawn, and its range must not replay empty when it
        // scrolls in by whole pixels, nor be left out on a small neighbour's bounds.
        VectorPath huge = VectorPath.Parse("M0 0H6000V6000H0Z M2950 2950V3050H3050V2950Z", FillRule.EvenOdd);
        var content = new PaintCanvas(200, 7000, c =>
        {
            c.FillRect(new Rect(0, 0, 10, 10), Ink);
            c.FillPath(huge, new Point(-2900, 400), 1, Ink);
        });
        var scroll = new RetainedPaintTests.ScrollBox();
        using Harness ui = Harness.Open(() =>
        {
            scroll.Add(content);
            return Stack(scroll).Clip().Width(200).Height(150);
        }, 200, 150);
        foreach (float offset in (ReadOnlySpan<float>)[0, 300, 2950, 3300])
        {
            scroll.Offset = offset;
            ui.Settle();
            byte[] retained = ui.Renderer.Capture().Bytes;
            ui.Host.InvalidatePaint();
            ui.Window.FrameAtSameTime();
            CollectionAssert.AreEqual(ui.Renderer.Capture().Bytes, retained, "scrolled to " + offset);
        }

        Image image = ui.Renderer.Capture();
        Assert.AreEqual(Pixel.Of(Ink), image[10, 140], "the path, scrolled in");
    }
}
