using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;
using Fuju.Graphics;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>
/// Pixel tests of layers: group opacity, rounded composites, nesting and backdrop blur; the Metal tests
/// (<c>tests/Fuju.Apple.Tests/Metal/LayerRenderingTests.cs</c>) with the same references and tolerances.
/// </summary>
[TestClass]
public sealed class LayerRenderingTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color White = new(1, 1, 1, 1);
    private static readonly Color Red = new(1, 0, 0, 1);
    private static readonly Color Blue = new(0, 0, 1, 1);

    private static Rgba Over(Rgba top, float alpha, Rgba under) => new(
        (byte)Math.Round(top.R * alpha + under.R * (1 - alpha)),
        (byte)Math.Round(top.G * alpha + under.G * (1 - alpha)),
        (byte)Math.Round(top.B * alpha + under.B * (1 - alpha)),
        255);

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void GroupOpacityShowsOnlyTheTopChildWhereChildrenOverlap(int scale)
    {
        // Red then blue, overlapping, both opaque, over white: as a group at 50 %, the overlap is blue at 50 %
        // over white; each at 50 % on its own, the overlap is blue at 50 % over red at 50 % over white.
        Scene group = new();
        group.Add(Prim.Quad(0, 0, 100 * scale, 100 * scale, White));
        group.PushLayer(new LayerOptions { Opacity = 0.5f });
        group.Add(Prim.Quad(10 * scale, 10 * scale, 40 * scale, 40 * scale, Red));
        group.Add(Prim.Quad(30 * scale, 30 * scale, 40 * scale, 40 * scale, Blue));
        group.PopLayer();
        Image grouped = OffscreenRenderer.Render(OffscreenRenderer.Hardware, group, 100 * scale, 100 * scale, White);

        Scene each = new();
        each.Add(Prim.Quad(0, 0, 100 * scale, 100 * scale, White));
        each.Add(Prim.Quad(10 * scale, 10 * scale, 40 * scale, 40 * scale, Red with { A = 0.5f }));
        each.Add(Prim.Quad(30 * scale, 30 * scale, 40 * scale, 40 * scale, Blue with { A = 0.5f }));
        Image separate = OffscreenRenderer.Render(OffscreenRenderer.Hardware, each, 100 * scale, 100 * scale, White);

        Rgba white = Rgba.Of(White), red = Rgba.Of(Red), blue = Rgba.Of(Blue);
        int overlap = 40 * scale;
        grouped.AssertPixel(overlap, overlap, Over(blue, 0.5f, white), 1, "group: only the top child shows in the overlap");
        separate.AssertPixel(overlap, overlap, Over(blue, 0.5f, Over(red, 0.5f, white)), 1, "each: the lower child shows through");
        Assert.IsTrue(grouped[overlap, overlap].MaxDifference(separate[overlap, overlap]) > 50, "the two must differ");

        int redOnly = 15 * scale;
        grouped.AssertPixel(redOnly, redOnly, Over(red, 0.5f, white), 1, "elsewhere both are the same");
        separate.AssertPixel(redOnly, redOnly, Over(red, 0.5f, white), 1);
        grouped.AssertPixel(90 * scale, 90 * scale, white, what: "outside the group");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void ARoundedLayerClipsItsCompositedResult(int scale)
    {
        // A layer confined to a 40 x 40 rectangle with 10 px corners, holding a quad larger than it.
        float s = scale;
        Scene scene = new();
        scene.PushLayer(new LayerOptions { Opacity = 1, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20 * s, 20 * s, 40 * s, 40 * s), CornerRadii = new CornerRadii(10 * s) } });
        scene.Add(Prim.Quad(0, 0, 80 * s, 80 * s, Red));
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(OffscreenRenderer.Hardware, scene, 80 * scale, 80 * scale, White);

        image.AssertPixel(10 * scale, 40 * scale, White, what: "outside the shape");
        image.AssertPixel(20 * scale, 20 * scale, White, what: "the corner, outside the arc");
        image.AssertPixel(22 * scale, 22 * scale, White, 2, "still outside the arc (10.6 px from its centre at scale 1)");
        image.AssertPixel(26 * scale, 26 * scale, Red, 1, "inside the arc");
        image.AssertPixel(40 * scale, 20 * scale, Red, 1, "the straight top edge");
        image.AssertPixel(40 * scale, 40 * scale, Red, what: "centre");
        Assert.IsTrue(image.CountBetween(20 * scale, 20 * scale, 30 * scale, 30 * scale, Rgba.Of(Red), Rgba.Of(White)) > 4, "the arc is anti-aliased");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void NestedLayersMultiplyTheirOpacities(int scale)
    {
        float s = scale;
        Scene scene = new();
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(Prim.Quad(0, 0, 20 * s, 20 * s, Red));
        scene.PushLayer(new LayerOptions { Opacity = 0.5f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(30 * s, 0, 20 * s, 20 * s), CornerRadii = new CornerRadii(4 * s) } });
        scene.Add(Prim.Quad(25 * s, 0, 30 * s, 20 * s, Blue));
        scene.PopLayer();
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(OffscreenRenderer.Hardware, scene, 60 * scale, 20 * scale, White);

        Rgba white = Rgba.Of(White);
        image.AssertPixel(10 * scale, 10 * scale, Over(Rgba.Of(Red), 0.5f, white), 1, "the outer layer at 50 %");
        image.AssertPixel(40 * scale, 10 * scale, Over(Rgba.Of(Blue), 0.25f, white), 1, "the inner one at 50 % of 50 %");
        image.AssertPixel(27 * scale, 10 * scale, white, what: "the inner layer's shape cuts its content");
    }

    /// <summary>A Gaussian blur of premultiplied pixels with edges clamped, as the reference for backdrop blur.</summary>
    private static float[] BlurReference(Image image, double sigma)
    {
        int w = image.Width, h = image.Height, radius = (int)Math.Ceiling(4 * sigma);
        double[] kernel = new double[2 * radius + 1];
        double sum = 0;
        for (int i = -radius; i <= radius; i++)
            sum += kernel[i + radius] = Math.Exp(-i * i / (2 * sigma * sigma));
        for (int i = 0; i < kernel.Length; i++)
            kernel[i] /= sum;

        float[] horizontal = new float[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                for (int c = 0; c < 4; c++)
                {
                    double v = 0;
                    for (int i = -radius; i <= radius; i++)
                        v += kernel[i + radius] * image.Bytes[(y * w + Math.Clamp(x + i, 0, w - 1)) * 4 + c];
                    horizontal[(y * w + x) * 4 + c] = (float)v;
                }
            }
        }

        float[] result = new float[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                for (int c = 0; c < 4; c++)
                {
                    double v = 0;
                    for (int i = -radius; i <= radius; i++)
                        v += kernel[i + radius] * horizontal[(Math.Clamp(y + i, 0, h - 1) * w + x) * 4 + c];
                    result[(y * w + x) * 4 + c] = (float)v;
                }
            }
        }

        return result;
    }

    /// <summary>Stripes and squares of colour: content with detail at every scale for the blur to smear.</summary>
    private static void AddPattern(Scene scene, int size, int scale)
    {
        scene.Add(Prim.Quad(0, 0, size, size, White));
        for (int i = 0; i < size / (6 * scale); i++)
            scene.Add(Prim.Quad(i * 6 * scale, 0, 2 * scale, size, new Color(0.1f, 0.2f, 0.9f, 1)));
        scene.Add(Prim.Quad(size / 4, size / 3, size / 3, size / 4, Red));
        scene.Add(Prim.Rounded(size / 2, size / 2, size / 3, size / 3, new Color(0.1f, 0.8f, 0.2f, 1), new CornerRadii(8 * scale)));
    }

    [TestMethod]
    [DataRow(1, 3f, 2.5)]
    [DataRow(2, 3f, 2.5)]
    [DataRow(1, 12f, 4.0)]
    [DataRow(2, 12f, 4.0)]
    public void BackdropBlurMatchesACpuGaussianOfWhatIsBehind(int scale, float sigma, double tolerance)
    {
        int size = 120 * scale;
        var shape = new Rect(20 * scale, 20 * scale, 80 * scale, 70 * scale);
        float deviceSigma = sigma * scale;

        Scene behind = new();
        AddPattern(behind, size, scale);
        float[] reference = BlurReference(OffscreenRenderer.Render(OffscreenRenderer.Hardware, behind, size, size, White), deviceSigma);

        Scene scene = new();
        AddPattern(scene, size, scale);
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = deviceSigma, HasShape = true, Shape = new ClipRect { Bounds = shape } });
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(OffscreenRenderer.Hardware, scene, size, size, White);

        double worst = 0, total = 0;
        int count = 0;
        for (int y = (int)shape.Y + 1; y < (int)shape.Bottom - 1; y++)
        {
            for (int x = (int)shape.X + 1; x < (int)shape.Right - 1; x++)
            {
                for (int c = 0; c < 3; c++)
                {
                    double difference = Math.Abs(image.Bytes[(y * size + x) * 4 + c] - reference[(y * size + x) * 4 + c]);
                    worst = Math.Max(worst, difference);
                    total += difference;
                    count++;
                }
            }
        }

        TestContext.WriteLine($"scale {scale}, sigma {sigma} ({deviceSigma} device px): largest difference {worst:F2}, mean {total / count:F3} of 255");
        Assert.IsTrue(worst <= tolerance, $"largest difference {worst:F2} of 255, tolerance {tolerance}");
        image.AssertPixel(5 * scale, 5 * scale, OffscreenRenderer.Render(OffscreenRenderer.Hardware, Fresh(behind, size, scale), size, size, White)[5 * scale, 5 * scale], what: "outside the shape the backdrop is untouched");
    }

    private static Scene Fresh(Scene _, int size, int scale)
    {
        Scene scene = new();
        AddPattern(scene, size, scale);
        return scene;
    }

    [TestMethod]
    public void AnAcrylicSurfaceIsItsContentOverTheBlurredBackdropInsideARoundedShape()
    {
        const int size = 100;
        Scene scene = new();
        AddPattern(scene, size, 1);
        var shape = new ClipRect { Bounds = new Rect(20, 20, 60, 60), CornerRadii = new CornerRadii(12) };
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 6, HasShape = true, Shape = shape });
        scene.Add(Prim.Rounded(20, 20, 60, 60, new Color(1, 1, 1, 0.5f), new CornerRadii(12))); // the tint
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(OffscreenRenderer.Hardware, scene, size, size, White);

        Scene behind = new();
        AddPattern(behind, size, 1);
        float[] blurred = BlurReference(OffscreenRenderer.Render(OffscreenRenderer.Hardware, behind, size, size, White), 6);
        int i = (50 * size + 50) * 4;
        for (int c = 0; c < 3; c++)
            Assert.AreEqual(255 * 0.5 + blurred[i + c] * 0.5, image.Bytes[i + c], 3, "half white over the blur, channel " + c);
        image.AssertPixel(21, 21, OffscreenRenderer.Render(OffscreenRenderer.Hardware, Fresh(behind, size, 1), size, size, White)[21, 21], 2, "outside the rounded corner the backdrop is not blurred");
    }

    [TestMethod]
    public void ABackdropBlurInsideALayerBlursOnlyThatLayersContent()
    {
        // The outer layer holds a red square on transparency; the blur inside it sees only that, not the
        // white behind the outer layer.
        Scene scene = new();
        scene.PushLayer(new LayerOptions { Opacity = 1 });
        scene.Add(Prim.Quad(0, 0, 30, 60, Red));
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 4, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20, 0, 30, 60) } });
        scene.PopLayer();
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(OffscreenRenderer.Hardware, scene, 60, 60, White);

        Rgba at40 = image[40, 30];
        Assert.IsTrue(at40.R > 240 && at40.G > 200, "far from the square: the white behind shows through the transparent blur");
        Rgba at31 = image[31, 30];
        Assert.IsTrue(at31.G < 200, "next to the square: red smeared over white");
    }

    [TestMethod]
    public void RenderingWithLayersAndBackdropsAllocatesNothingAfterWarmUp()
    {
        using D3D11Renderer renderer = D3D11Renderer.CreateOffscreen();
        Scene scene = new();
        AddPattern(scene, 100, 1);
        scene.PushLayer(new LayerOptions { Opacity = 0.7f });
        scene.Add(Prim.Quad(10, 10, 30, 30, Red));
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 20, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20, 20, 50, 50), CornerRadii = new CornerRadii(8) } });
        scene.Add(Prim.Quad(25, 25, 10, 10, Blue));
        scene.PopLayer();
        scene.PopLayer();
        scene.Finish();
        byte[] pixels = new byte[100 * 100 * 4];

        for (int i = 0; i < 5; i++)
            renderer.RenderToPixels(scene, new PixelSize(100, 100), White, pixels);
        int targets = renderer.PooledTargetCount;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++)
            renderer.RenderToPixels(scene, new PixelSize(100, 100), White, pixels);
        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.AreEqual(targets, renderer.PooledTargetCount, "the same offscreen targets are reused every frame");
    }

    private static Scene SurfaceBackdropScene()
    {
        Scene scene = new();
        AddPattern(scene, 80, 1);
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 5, HasShape = true, Shape = new ClipRect { Bounds = new Rect(10, 10, 50, 40) } });
        scene.PopLayer();
        scene.Finish();
        return scene;
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Hardware)]
    [DataRow(OffscreenRenderer.Warp)]
    public void ABackdropBlurOnAnUnreadableTargetGoesThroughAnIntermediateTarget(string adapter)
    {
        // A swap chain's back buffer cannot be sampled. The offscreen target, told to behave like one, takes the
        // same route: layer zero into a pooled texture, copied over. The pixels are those of the direct route,
        // within one level: the blur samples a texture of another size (the pooled one is rounded up), and WARP
        // rounds the normalised coordinates differently.
        using D3D11Renderer renderer = OffscreenRenderer.Create(adapter);
        Scene scene = SurfaceBackdropScene();
        Image direct = OffscreenRenderer.Render(renderer, scene, 120, 80, White);
        int pooledDirect = renderer.PooledTargetCount;

        renderer.TreatsOffscreenTargetAsUnreadable = true;
        Image intermediate = OffscreenRenderer.Render(renderer, scene, 120, 80, White);
        Assert.IsTrue(renderer.PooledTargetCount > pooledDirect, "an intermediate target was used");
        for (int y = 0; y < 80; y++)
        {
            for (int x = 0; x < 120; x++)
                intermediate.AssertPixel(x, y, direct[x, y], 1, "the intermediate route");
        }

        byte[] pixels = new byte[120 * 80 * 4];
        for (int i = 0; i < 5; i++)
            renderer.RenderToPixels(scene, new PixelSize(120, 80), White, pixels);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
            renderer.RenderToPixels(scene, new PixelSize(120, 80), White, pixels);
        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>
    /// The swap chain's buffers can be read by the shaders, so a backdrop blur at the top level reads the back buffer it is
    /// drawn into: no intermediate target of the surface's size, only the two passes of the blur.
    /// </summary>
    [TestMethod]
    public void ABackdropBlurOnTheSurfaceReadsTheBackBufferItself()
    {
        InteractiveSession.Require();
        long allocated = -1;
        int pooled = 0;
        UiThread.Run(() =>
        {
            using Fuju.Windows.WindowsPlatform platform = new();
            Fuju.Platform.IPlatformWindow? window = null;
            Loop.Run(platform, () =>
            {
                window = platform.CreateWindow(new Fuju.Platform.WindowOptions("Fuju test", new Size(120, 80)) { ShowInactive = true }, new Recorder());
                D3D11Renderer renderer = (D3D11Renderer)window.Renderer;
                Scene scene = SurfaceBackdropScene();
                for (int i = 0; i < 5; i++)
                    renderer.Render(scene, White);
                pooled = renderer.PooledTargetCount;
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 20; i++)
                    renderer.Render(scene, White);
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                window.Close();
            });
            window!.Dispose();
        });
        Assert.AreEqual(2, pooled, "the two passes of the blur are pooled targets; the surface needs none of its own");
        Assert.AreEqual(0L, allocated);
    }

    [TestMethod]
    public void TheBlurKernelIsNormalisedAndPairsTexels()
    {
        D3D11Renderer.BlurUniforms uniforms = default;
        uint taps = D3D11Renderer.BlurTaps(4, ref uniforms);
        Assert.AreEqual(1u + 6, taps, "radius 12: the centre and six pairs");
        double total = 0;
        unsafe
        {
            total += uniforms.Taps[1];
            for (int i = 1; i < taps; i++)
            {
                total += 2 * uniforms.Taps[i * 4 + 1];
                Assert.IsTrue(uniforms.Taps[i * 4] > 2 * i - 1 && uniforms.Taps[i * 4] < 2 * i, "between texels " + (2 * i - 1) + " and " + 2 * i);
            }
        }

        Assert.AreEqual(1, total, 1e-5);
    }
}
