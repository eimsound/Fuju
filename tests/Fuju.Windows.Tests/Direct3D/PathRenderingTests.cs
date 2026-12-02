using Fuju.Graphics;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.EndToEnd;
using Fuju.Windows.Tests.Support;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// Paths and icons through a window, the paint context and the Direct3D renderer, ported from the Metal test of the
/// same name: every glyph at 12, 16, 20 and 32 pixels and scales 1, 1.5 and 2, on the hardware adapter and on WARP, and
/// mirrored, is drawn as the software renderer of <c>Fuju.Testing</c> draws it, to within one level, and so is every
/// colour path sample, mirrored and translucent too; fills, strokes, clips and layers reach the pixels; replayed frames
/// equal fresh ones; a path drawn at a new size every frame allocates nothing. Paths drawn after a lost device are
/// covered by <see cref="RendererResetTests"/>.
/// </summary>
/// <remarks>
/// This assembly cannot see the core's internals, so replay shows through a canvas whose paint callback is not
/// called again, as in <see cref="RetainedRenderingTests"/>.
/// </remarks>
[TestClass]
public sealed class PathRenderingTests
{
    private static readonly Color Ink = Color.Rgb(0, 0, 0);
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    /// <summary>Every glyph of <see cref="Glyphs"/> (tests/Shared/ControlPixels/ControlGlyphs.cs).</summary>
    private static readonly (string Name, VectorPath Path)[] AllGlyphs =
        Fuju.Tests.ControlPixels.ControlGlyphs.All;

    private static readonly int[] Sizes = [12, 16, 20, 32];

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    /// <summary>Opens a white window on content, renders it, and returns the frame.</summary>
    private static Image RenderWindow(Func<Node> content, float scale, Size size, D3D11Context? context = null)
    {
        using var platform = new OffscreenPlatform { Scale = scale, Context = context };
        WindowHost host = WindowHost.Open(platform, new Window("Paths", size, content) { Background = Color.White });
        try
        {
            platform.Windows[0].Settle();
            return platform.Windows[0].Image;
        }
        finally
        {
            host.Close();
        }
    }

    /// <summary>The same window drawn by the software renderer of <c>Fuju.Testing</c>.</summary>
    private static Image RenderSoftware(Func<Node> content, float scale, Size size)
    {
        using var ui = Fuju.Testing.UITest.Mount(new Window("Paths", size, content) { Background = Color.White },
            new Fuju.Testing.TestOptions { Scale = scale });
        Fuju.Testing.Image image = ui.Capture();
        return new Image(image.Width, image.Height, image.Bytes);
    }

    /// <summary>Fails unless a window drawn by Direct3D is the one the software renderer draws, to within one level.</summary>
    private static int AssertMatchesSoftware(Image gpu, Func<Node> content, float scale, Size size, string what)
    {
        Image software = RenderSoftware(content, scale, size);
        Assert.AreEqual((software.Width, software.Height), (gpu.Width, gpu.Height), what + ": size");
        int worst = 0;
        for (int y = 0; y < gpu.Height; y++)
        {
            for (int x = 0; x < gpu.Width; x++)
            {
                int error = gpu[x, y].MaxDifference(software[x, y]);
                worst = Math.Max(worst, error);
                Assert.IsTrue(error <= 1, $"{what}: pixel {x}, {y} is {gpu[x, y]}, the software renderer's {software[x, y]}");
            }
        }

        return worst;
    }

    /// <summary>One row per size, one icon per glyph, 4 pixels apart and 4 in from the edges.</summary>
    private static Node GlyphSheet() => Column(Array.ConvertAll(Sizes, size =>
        (Node)Row(Array.ConvertAll(AllGlyphs, g => (Node)Icon(g.Path).Width(size).Height(size).Color(Ink))).Gap(4))).Gap(4).Padding(4);

    [TestMethod]
    [DataRow(1f, OffscreenRenderer.Hardware)]
    [DataRow(1.5f, OffscreenRenderer.Hardware)]
    [DataRow(2f, OffscreenRenderer.Hardware)]
    [DataRow(1f, OffscreenRenderer.Warp)]
    [DataRow(1.5f, OffscreenRenderer.Warp)]
    [DataRow(2f, OffscreenRenderer.Warp)]
    public void EveryGlyphIsDrawnAsTheSoftwareRendererDrawsItAtEverySize(float scale, string adapter)
    {
        var size = new Size(AllGlyphs.Length * 36 + 8, 4 + 16 + 20 + 24 + 36 + 4);
        Image image = RenderWindow(GlyphSheet, scale, size, adapter == OffscreenRenderer.Warp ? OffscreenRenderer.WarpContext : null);
        AssertMatchesSoftware(image, GlyphSheet, scale, size, $"scale {scale}, {adapter}");
    }

    /// <summary>Each colour path sample at 16 and 24 pixels, the same mirrored, and the same at half opacity, 4 pixels apart.</summary>
    private static Node ColorPathSheet()
    {
        Node Line(Func<VectorPath, Node> icon) => Row(Array.ConvertAll(Fuju.Tests.ControlPixels.ColorPathSamples.All, s => icon(s.Path))).Gap(4);
        return Column(
            Line(p => Icon(p).Width(16).Height(16)),
            Line(p => Icon(p).Width(24).Height(24)),
            Line(p => Icon(p).Width(24).Height(24)).Direction(LayoutDirection.RightToLeft),
            Line(p => Icon(p).Width(24).Height(24).Opacity(0.5f))).Gap(4).Padding(4);
    }

    [TestMethod]
    [DataRow(1f, OffscreenRenderer.Hardware)]
    [DataRow(1.5f, OffscreenRenderer.Hardware)]
    [DataRow(2f, OffscreenRenderer.Hardware)]
    [DataRow(1f, OffscreenRenderer.Warp)]
    [DataRow(1.5f, OffscreenRenderer.Warp)]
    [DataRow(2f, OffscreenRenderer.Warp)]
    public void EveryColorPathIsDrawnAsTheSoftwareRendererDrawsIt(float scale, string adapter)
    {
        var size = new Size(Fuju.Tests.ControlPixels.ColorPathSamples.All.Length * 28 + 8, 4 + 16 + 3 * 28 + 4);
        Image image = RenderWindow(ColorPathSheet, scale, size, adapter == OffscreenRenderer.Warp ? OffscreenRenderer.WarpContext : null);
        SaveSample(image, "color-paths-x" + scale.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + adapter);
        int worst = AssertMatchesSoftware(image, ColorPathSheet, scale, size, $"scale {scale}, {adapter}");
        TestContext.WriteLine($"Scale {scale}, {adapter}: colour paths within {worst} of the software renderer");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void FillsStrokesClipsAndLayersReachThePixels(float scale)
    {
        VectorPath square = VectorPath.Parse("M0 0 H10 V10 H0 Z");
        VectorPath ring = VectorPath.Parse("M0 0 H20 V20 H0 Z M5 5 H15 V15 H5 Z", FillRule.EvenOdd);
        Image image = RenderWindow(() => Column(
            new Canvas(100, 30, c =>
            {
                c.FillPath(square, new Point(2.5f, 2), 1, Red);        // x from 2.5 to 12.5: half-covered edge columns
                c.FillPath(ring, new Point(20, 2), 1, Blue);           // an even-odd hole
                c.StrokePath(VectorPath.Parse("M50 6 H90"), new Point(0, 0), 1, Ink, 4); // 4 wide, y from 4 to 8
            }),
            Stack(new Canvas(60, 30, c => c.FillPath(square, new Point(0, 0), 3, Red))).Width(20).Height(20).Clip(),
            Stack(new Canvas(30, 30, c => c.FillPath(square, new Point(0, 0), 2, Blue))).Opacity(0.5f)), scale, new Size(100, 100));

        int S(float v) => (int)(v * scale);
        image.AssertPixel(S(6), S(6), Red, 1, "inside the square");
        if (scale == 1)
        {
            image.AssertPixel(2, 6, new Rgba(255, 128, 128, 255), 1, "half of the left column");
            image.AssertPixel(12, 6, new Rgba(255, 128, 128, 255), 1, "half of the right column");
        }

        image.AssertPixel(S(22), S(4), Blue, 1, "the ring");
        image.AssertPixel(S(30), S(12), Color.White, 1, "the even-odd hole");
        image.AssertPixel(S(70), S(5), Ink, 1, "the stroke");
        image.AssertPixel(S(70), S(3), Color.White, 1, "above the stroke");
        image.AssertPixel(S(70), S(8.5f), Color.White, 1, "below the stroke");
        image.AssertPixel(S(10), S(40), Red, 1, "inside the clip");
        image.AssertPixel(S(25), S(40), Color.White, 1, "outside the clip: the 30-pixel square is cut at 20");
        image.AssertPixel(S(10), S(60), new Rgba(128, 128, 255, 255), 1, "half opacity through a layer");
    }

    [TestMethod]
    public void ARightToLeftLayoutsMirroredGlyphsAreDrawnAsTheSoftwareRendererDrawsThem()
    {
        Node Content() => Row(Icon(Glyphs.ChevronEnd).Color(Ink), Icon(Glyphs.CaretStart).Color(Ink)).Direction(LayoutDirection.RightToLeft);
        var size = new Size(40, 20);
        AssertMatchesSoftware(RenderWindow(Content, 2, size), Content, 2, size, "right to left");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void AChangedFrameReplayingUnchangedIconsEqualsAFreshOne(float scale)
    {
        // The second frame replays every node but the icon whose colour changed (the canvas does not paint again);
        // a window opened on the changed state paints everything. Their pixels are the same.
        var colour = new Signal<Color>(Red);
        int canvasPaints = 0;
        Node Content() => Column(
            Row(Icon(Glyphs.Checkmark), Icon(Glyphs.Search).Color(Blue), Icon(Glyphs.ChevronEnd), Text("Label")).Gap(3),
            Row(Icon(Glyphs.More).Width(24).Height(24), Icon(Glyphs.Close).Color(colour)).Padding(2.5f),
            new Canvas(80, 30, c =>
            {
                canvasPaints++;
                c.StrokePath(Glyphs.ChevronDown, new Point(3.3f, 1.7f), 1.5f, Red, 1.5f, StrokeJoin.Round, StrokeCap.Round);
            }));

        using var platform = new OffscreenPlatform { Scale = scale };
        WindowHost host = WindowHost.Open(platform, new Window("Replay", new Size(120, 90), Content) { Background = Color.White });
        Image retained;
        try
        {
            platform.Windows[0].Settle();
            int painted = canvasPaints;
            colour.Value = Blue;
            Assert.IsTrue(platform.Windows[0].Settle() > 0);
            Assert.AreEqual(painted, canvasPaints, "the canvas was replayed, not painted");
            retained = platform.Windows[0].Image;
        }
        finally
        {
            host.Close();
        }

        Image fresh = RenderWindow(Content, scale, new Size(120, 90));
        for (int y = 0; y < fresh.Height; y++)
        {
            for (int x = 0; x < fresh.Width; x++)
                Assert.AreEqual(fresh[x, y], retained[x, y], $"pixel {x}, {y}");
        }
    }

    [TestMethod]
    [DataRow(64)]
    [DataRow(256)]
    [DataRow(1024)]
    public void APathDrawnAtANewSizeEveryFrameAllocatesNothing(int size)
    {
        // A path drawn at a new size every frame, as an animated one is: its triangles are mapped into the coverage
        // texture, filled there and drawn.
        using D3D11Renderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Hardware);
        var points = new Point[3 * 62];
        for (int i = 0; i < 62; i++)
        {
            (float sin0, float cos0) = MathF.SinCos(2 * MathF.PI * (i + 1) / 64);
            (float sin1, float cos1) = MathF.SinCos(2 * MathF.PI * (i + 2) / 64);
            points[3 * i] = new Point(0.5f, 0);
            points[3 * i + 1] = new Point(0.5f - 0.5f * sin0, 0.5f - 0.5f * cos0);
            points[3 * i + 2] = new Point(0.5f - 0.5f * sin1, 0.5f - 0.5f * cos1);
        }

        var mapped = new Point[points.Length];
        PathPiece[] pieces = [new PathPiece((uint)points.Length, evenOdd: false, alpha: 1)];
        Scene scene = new();
        int target = Math.Min(size, 256);
        byte[] pixels = new byte[target * target * 4];
        void Frame(int i)
        {
            float d = size - i % 7;
            for (int p = 0; p < points.Length; p++)
                mapped[p] = new Point(points[p].X * d, points[p].Y * d);
            scene.Clear();
            scene.Add(new PathFill { Bounds = new Rect(0, 0, d, d), Color = Ink }, pieces, mapped);
            scene.Finish();
            renderer.RenderToPixels(scene, new PixelSize(target, target), Color.White, pixels);
        }

        for (int i = 0; i < 5; i++)
            Frame(i);
        const int frames = 10;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < frames; i++)
            Frame(i);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, allocated);
        Assert.IsTrue(pixels.AsSpan().IndexOfAnyExcept((byte)255) >= 0, "the path was drawn");
    }
}
