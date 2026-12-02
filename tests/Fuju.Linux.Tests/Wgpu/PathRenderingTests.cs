using System.Diagnostics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;
using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using static Fuju.UI;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Paths and icons through a window, the paint context and the wgpu renderer (Vulkan on lavapipe): every glyph at 12, 16, 20 and 32
/// pixels and scales 1, 1.5 and 2 matches its exact coverage to within one level; fills, strokes, clips and layers
/// reach the pixels; mirroring; replayed frames equal fresh ones; texture updates of animated paths allocate
/// nothing. A port of the Metal test of the same name, checking the guarantees of shaders/metal/PORTING.md, "Vector paths".
/// </summary>
[TestClass]
public sealed class PathRenderingTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Ink = Color.Rgb(0, 0, 0);
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    /// <summary>Every glyph of <see cref="Glyphs"/>, as the shared fidelity tests list them.</summary>
    private static readonly (string Name, VectorPath Path)[] AllGlyphs =
    [
        ("Checkmark", Glyphs.Checkmark), ("Dash", Glyphs.Dash), ("ChevronDown", Glyphs.ChevronDown), ("ChevronUp", Glyphs.ChevronUp), ("ChevronStart", Glyphs.ChevronStart), ("ChevronEnd", Glyphs.ChevronEnd), ("Close", Glyphs.Close), ("Clear", Glyphs.Clear), ("Add", Glyphs.Add), ("More", Glyphs.More), ("Search", Glyphs.Search), ("Dot", Glyphs.Dot), ("CaretUp", Glyphs.CaretUp), ("CaretDown", Glyphs.CaretDown), ("CaretStart", Glyphs.CaretStart), ("CaretEnd", Glyphs.CaretEnd), ("Reveal", Glyphs.Reveal), ("SortAscending", Glyphs.SortAscending), ("SortDescending", Glyphs.SortDescending), ("InfoBadge", Glyphs.InfoBadge), ("SuccessBadge", Glyphs.SuccessBadge), ("WarningBadge", Glyphs.WarningBadge), ("ErrorBadge", Glyphs.ErrorBadge), ("ToastInfo", Glyphs.ToastInfo), ("ToastSuccess", Glyphs.ToastSuccess), ("ToastWarning", Glyphs.ToastWarning), ("ToastError", Glyphs.ToastError),
    ];

    private static readonly int[] Sizes = [12, 16, 20, 32];

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    /// <summary>Opens a white window on content, renders it, and returns the frame.</summary>
    private static Image RenderWindow(Func<Node> content, float scale, Size size)
    {
        using var platform = new OffscreenPlatform(OffscreenRenderer.Vulkan) { Scale = scale };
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

    /// <summary>The exact coverage of a path at a device scale, placed with its origin at a whole pixel.</summary>
    private static GlyphBitmap Reference(VectorPath path, float deviceScale)
    {
        var rasterizer = new OutlineRasterizer();
        return PathMasks.RasterizeFill(rasterizer, path, new OutlineTransform(deviceScale, 0, 0, deviceScale, 0, 0), null);
    }

    private static int CoverageAt(GlyphBitmap mask, int x, int y)
    {
        int mx = x - mask.Left, my = y - mask.Top;
        return mx >= 0 && my >= 0 && mx < mask.Width && my < mask.Height ? mask.Coverage[my * mask.Width + mx] : 0;
    }

    /// <summary>One row per size, one icon per glyph, 4 pixels apart and 4 in from the edges.</summary>
    private static Node GlyphSheet() => Column(Array.ConvertAll(Sizes, size =>
        (Node)Row(Array.ConvertAll(AllGlyphs, g => (Node)Icon(g.Path).Width(size).Height(size).Color(Ink))).Gap(4))).Gap(4).Padding(4);

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void EveryGlyphMatchesItsExactCoverageAtEverySize(float scale)
    {
        Image image = RenderWindow(GlyphSheet, scale, new Size(AllGlyphs.Length * 36 + 8, 4 + 16 + 20 + 24 + 36 + 4));
        SaveSample(image, "glyphs-x" + scale.ToString(System.Globalization.CultureInfo.InvariantCulture));

        int worst = 0, compared = 0;
        float y = 4;
        foreach (int size in Sizes)
        {
            for (int g = 0; g < AllGlyphs.Length; g++)
            {
                float x = 4 + g * (size + 4);
                int ox = (int)MathF.Floor(x * scale + 0.5f), oy = (int)MathF.Floor(y * scale + 0.5f);
                GlyphBitmap mask = Reference(AllGlyphs[g].Path, scale * size / AllGlyphs[g].Path.ViewBox.Width);
                int extent = (int)MathF.Ceiling(size * scale);
                for (int py = 0; py < extent; py++)
                {
                    for (int px = 0; px < extent; px++)
                    {
                        // Black ink over white: every channel is 255 minus the coverage.
                        int expected = 255 - CoverageAt(mask, px, py);
                        Rgba actual = image[ox + px, oy + py];
                        int error = Math.Abs(actual.R - expected);
                        worst = Math.Max(worst, error);
                        compared++;
                        Assert.IsTrue(error <= 1, $"{AllGlyphs[g].Name} at {size} px, scale {scale}: pixel {px}, {py} is {actual}, expected {expected}");
                    }
                }
            }

            y += size + 4;
        }

        TestContext.WriteLine($"Scale {scale}: {compared} pixels of {AllGlyphs.Length * Sizes.Length} icons within {worst} of their exact coverage");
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
    public void ARightToLeftLayoutMirrorsDirectionalGlyphs()
    {
        Image rtl = RenderWindow(() => Row(Icon(Glyphs.ChevronEnd).Color(Ink)).Direction(LayoutDirection.RightToLeft), 2, new Size(40, 20));
        Image ltr = RenderWindow(() => Row(Icon(Glyphs.ChevronStart).Color(Ink)), 2, new Size(40, 20));
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
                Assert.IsTrue(ltr[x, y].MaxDifference(rtl[80 - 32 + x, y]) <= 1, $"pixel {x}, {y}: {ltr[x, y]} and {rtl[80 - 32 + x, y]}");
        }

        Assert.IsTrue(ltr.CountBetween(0, 0, 32, 32, Rgba.Of(Ink), Rgba.Of(Color.White)) > 10, "something was drawn");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void AChangedFrameReplayingUnchangedIconsEqualsAFreshOne(float scale)
    {
        // The second frame replays every icon but the one whose colour changed; a window opened on the changed
        // state paints everything. Their pixels are the same.
        var colour = new Signal<Color>(Red);
        Node Content() => Column(
            Row(Icon(Glyphs.Checkmark), Icon(Glyphs.Search).Color(Blue), Icon(Glyphs.ChevronEnd), Text("Label")).Gap(3),
            Row(Icon(Glyphs.More).Width(24).Height(24), Icon(Glyphs.Close).Color(colour)).Padding(2.5f),
            new Canvas(80, 30, c => c.StrokePath(Glyphs.ChevronDown, new Point(3.3f, 1.7f), 1.5f, Red, 1.5f, StrokeJoin.Round, StrokeCap.Round)));

        using var platform = new OffscreenPlatform(OffscreenRenderer.Vulkan) { Scale = scale };
        WindowHost host = WindowHost.Open(platform, new Window("Replay", new Size(120, 90), Content) { Background = Color.White });
        Image retained;
        try
        {
            platform.Windows[0].Settle();
            int patched = host.PatchedFrames;
            colour.Value = Blue;
            Assert.IsTrue(platform.Windows[0].Settle() > 0);
            Assert.IsTrue(host.PaintContext!.ReplayedNodes > 0 || host.PatchedFrames > patched, "unchanged icons were replayed or kept");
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
    public void AnAnimatedPathsUploadAndDrawAllocateNothingAndAreTimed(int size)
    {
        // An animated path is rasterised again every frame: one mask upload into the atlas page (or its own texture)
        // and one sprite. The rasterisation is the core's (timed in Fuju.Tests); this is the renderer's share.
        using WgpuRenderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Vulkan);
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Alpha8);
        byte[] mask = new byte[size * size];
        for (int i = 0; i < mask.Length; i++)
            mask[i] = (byte)i;
        Scene scene = new();
        scene.Add(Prim.Sprite(texture, new Rect(0, 0, size, size), new Rect(0, 0, size, size), Ink));
        scene.Finish();
        int target = Math.Min(size, 256);
        byte[] pixels = new byte[target * target * 4];

        for (int i = 0; i < 5; i++)
        {
            renderer.UpdateTexture(texture, 0, 0, size, size, mask);
            renderer.RenderToPixels(scene, new PixelSize(target, target), Color.White, pixels);
        }

        // Each frame uploads the new mask and draws it; the upload's CPU time (the copy into the frame's staging
        // buffer and the blit it queues) is timed alone.
        const int frames = 40;
        long before = GC.GetAllocatedBytesForCurrentThread();
        long ticks = 0;
        for (int i = 0; i < frames; i++)
        {
            long start = Stopwatch.GetTimestamp();
            renderer.UpdateTexture(texture, 0, 0, size, size, mask);
            ticks += Stopwatch.GetTimestamp() - start;
            renderer.RenderToPixels(scene, new PixelSize(target, target), Color.White, pixels);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        double upload = ticks * 1e6 / Stopwatch.Frequency / frames;
        TestContext.WriteLine($"wgpu: uploading a {size} x {size} mask for an animated path: {upload:F1} us of CPU per frame");
        Assert.AreEqual(0L, allocated);
        renderer.DestroyTexture(texture);
    }

    private static void SaveSample(Image image, string name)
    {
        // The Metal test writes the sheets to its samples directory for inspection; here they are only checked.
    }
}
