using System.Text.Json;
using Fuju.Graphics;
using Fuju.Web.Graphics;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// Pixel tests of layers on both web renderers: group opacity, rounded composites, nesting and backdrop blur. The
/// Metal renderer's tests (tests/Fuju.Apple.Tests/Metal/LayerRenderingTests.cs), with the same scenes, references
/// and tolerances; the WebGL 2 rows also check the bottom-to-top storage of GL's render targets.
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
    [DataRow("chrome", "webgpu", 1)]
    [DataRow("chrome", "webgpu", 2)]
    [DataRow("chrome", "webgl", 1)]
    [DataRow("chrome", "webgl", 2)]
    [DataRow("zen", "webgl", 1)]
    [DataRow("zen-window", "webgpu", 1)]
    [DataRow("safari", "webgpu", 1)]
    [DataRow("safari", "webgl", 1)]
    public void GroupOpacityShowsOnlyTheTopChildWhereChildrenOverlap(string browser, string backend, int scale)
    {
        SceneScript group = new();
        group.Add(Prim.Quad(0, 0, 100 * scale, 100 * scale, White));
        group.PushLayer(new LayerOptions { Opacity = 0.5f });
        group.Add(Prim.Quad(10 * scale, 10 * scale, 40 * scale, 40 * scale, Red));
        group.Add(Prim.Quad(30 * scale, 30 * scale, 40 * scale, 40 * scale, Blue));
        group.PopLayer();
        Image grouped = OffscreenRenderer.Render(browser, backend, group, 100 * scale, 100 * scale, White);

        SceneScript each = new();
        each.Add(Prim.Quad(0, 0, 100 * scale, 100 * scale, White));
        each.Add(Prim.Quad(10 * scale, 10 * scale, 40 * scale, 40 * scale, Red with { A = 0.5f }));
        each.Add(Prim.Quad(30 * scale, 30 * scale, 40 * scale, 40 * scale, Blue with { A = 0.5f }));
        Image separate = OffscreenRenderer.Render(browser, backend, each, 100 * scale, 100 * scale, White);

        Rgba white = Rgba.Of(White), red = Rgba.Of(Red), blue = Rgba.Of(Blue);
        int overlap = 40 * scale;
        grouped.AssertPixel(overlap, overlap, Over(blue, 0.5f, white), 1, "group: only the top child shows in the overlap");
        separate.AssertPixel(overlap, overlap, Over(blue, 0.5f, Over(red, 0.5f, white)), 1, "each: the lower child shows through");
        Assert.IsTrue(grouped[overlap, overlap].MaxDifference(separate[overlap, overlap]) > 50, "the two must differ");

        int redOnly = 15 * scale;
        grouped.AssertPixel(redOnly, redOnly, Over(red, 0.5f, white), 1, "elsewhere both are the same");
        separate.AssertPixel(redOnly, redOnly, Over(red, 0.5f, white), 1);
        grouped.AssertPixel(90 * scale, 90 * scale, white, what: "outside the group");
        // Not mirrored: the blue square (lower right) is where it belongs, the red one (upper left) too.
        grouped.AssertPixel(65 * scale, 65 * scale, Over(blue, 0.5f, white), 1, "blue only, lower right");
        grouped.AssertPixel(12 * scale, 45 * scale, Over(red, 0.5f, white), 1, "red only, left");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu", 1)]
    [DataRow("chrome", "webgpu", 2)]
    [DataRow("chrome", "webgl", 1)]
    [DataRow("chrome", "webgl", 2)]
    [DataRow("zen", "webgl", 1)]
    [DataRow("zen-window", "webgpu", 1)]
    [DataRow("safari", "webgpu", 1)]
    [DataRow("safari", "webgl", 1)]
    public void ARoundedLayerClipsItsCompositedResult(string browser, string backend, int scale)
    {
        float s = scale;
        SceneScript scene = new();
        scene.PushLayer(new LayerOptions { Opacity = 1, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20 * s, 20 * s, 40 * s, 40 * s), CornerRadii = new CornerRadii(10 * s) } });
        scene.Add(Prim.Quad(0, 0, 80 * s, 80 * s, Red));
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(browser, backend, scene, 80 * scale, 80 * scale, White);

        image.AssertPixel(10 * scale, 40 * scale, White, what: "outside the shape");
        image.AssertPixel(20 * scale, 20 * scale, White, what: "the corner, outside the arc");
        image.AssertPixel(22 * scale, 22 * scale, White, 2, "still outside the arc (10.6 px from its centre at scale 1)");
        image.AssertPixel(26 * scale, 26 * scale, Red, 1, "inside the arc");
        image.AssertPixel(40 * scale, 20 * scale, Red, 1, "the straight top edge");
        image.AssertPixel(40 * scale, 40 * scale, Red, what: "centre");
        Assert.IsTrue(image.CountBetween(20 * scale, 20 * scale, 30 * scale, 30 * scale, Rgba.Of(Red), Rgba.Of(White)) > 4, "the arc is anti-aliased");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu", 1)]
    [DataRow("chrome", "webgpu", 2)]
    [DataRow("chrome", "webgl", 1)]
    [DataRow("chrome", "webgl", 2)]
    [DataRow("zen", "webgl", 1)]
    [DataRow("zen-window", "webgpu", 1)]
    [DataRow("safari", "webgpu", 1)]
    [DataRow("safari", "webgl", 1)]
    public void NestedLayersMultiplyTheirOpacities(string browser, string backend, int scale)
    {
        float s = scale;
        SceneScript scene = new();
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(Prim.Quad(0, 0, 20 * s, 20 * s, Red));
        scene.PushLayer(new LayerOptions { Opacity = 0.5f, HasShape = true, Shape = new ClipRect { Bounds = new Rect(30 * s, 0, 20 * s, 20 * s), CornerRadii = new CornerRadii(4 * s) } });
        scene.Add(Prim.Quad(25 * s, 0, 30 * s, 20 * s, Blue));
        scene.PopLayer();
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(browser, backend, scene, 60 * scale, 20 * scale, White);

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
    private static void AddPattern(SceneScript scene, int size, int scale)
    {
        scene.Add(Prim.Quad(0, 0, size, size, White));
        for (int i = 0; i < size / (6 * scale); i++)
            scene.Add(Prim.Quad(i * 6 * scale, 0, 2 * scale, size, new Color(0.1f, 0.2f, 0.9f, 1)));
        scene.Add(Prim.Quad(size / 4, size / 3, size / 3, size / 4, Red));
        scene.Add(Prim.Rounded(size / 2, size / 2, size / 3, size / 3, new Color(0.1f, 0.8f, 0.2f, 1), new CornerRadii(8 * scale)));
    }

    private static SceneScript Pattern(int size, int scale)
    {
        SceneScript scene = new();
        AddPattern(scene, size, scale);
        return scene;
    }

    [TestMethod]
    [DataRow("chrome", "webgpu", 1, 3f, 2.5)]
    [DataRow("chrome", "webgpu", 2, 3f, 2.5)]
    [DataRow("chrome", "webgpu", 1, 12f, 4.0)]
    [DataRow("chrome", "webgpu", 2, 12f, 4.0)]
    [DataRow("chrome", "webgl", 1, 3f, 2.5)]
    [DataRow("chrome", "webgl", 2, 3f, 2.5)]
    [DataRow("chrome", "webgl", 1, 12f, 4.0)]
    [DataRow("chrome", "webgl", 2, 12f, 4.0)]
    [DataRow("zen", "webgl", 1, 3f, 2.5)]
    [DataRow("zen", "webgl", 2, 12f, 4.0)]
    [DataRow("zen-window", "webgpu", 1, 12f, 4.0)]
    [DataRow("safari", "webgpu", 1, 3f, 2.5)]
    [DataRow("safari", "webgl", 1, 3f, 2.5)]
    public void BackdropBlurMatchesACpuGaussianOfWhatIsBehind(string browser, string backend, int scale, float sigma, double tolerance)
    {
        int size = 120 * scale;
        var shape = new Rect(20 * scale, 20 * scale, 80 * scale, 70 * scale);
        float deviceSigma = sigma * scale;

        Image behindImage = OffscreenRenderer.Render(browser, backend, Pattern(size, scale), size, size, White);
        float[] reference = BlurReference(behindImage, deviceSigma);

        SceneScript scene = Pattern(size, scale);
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = deviceSigma, HasShape = true, Shape = new ClipRect { Bounds = shape } });
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(browser, backend, scene, size, size, White);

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

        TestContext.WriteLine($"{browser}/{backend} scale {scale}, sigma {sigma} ({deviceSigma} device px): largest difference {worst:F2}, mean {total / count:F3} of 255");
        Assert.IsTrue(worst <= tolerance, $"largest difference {worst:F2} of 255, tolerance {tolerance}");
        image.AssertPixel(5 * scale, 5 * scale, behindImage[5 * scale, 5 * scale], what: "outside the shape the backdrop is untouched");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void AnAcrylicSurfaceIsItsContentOverTheBlurredBackdropInsideARoundedShape(string browser, string backend)
    {
        const int size = 100;
        SceneScript scene = Pattern(size, 1);
        var shape = new ClipRect { Bounds = new Rect(20, 20, 60, 60), CornerRadii = new CornerRadii(12) };
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 6, HasShape = true, Shape = shape });
        scene.Add(Prim.Rounded(20, 20, 60, 60, new Color(1, 1, 1, 0.5f), new CornerRadii(12)));
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(browser, backend, scene, size, size, White);

        Image behind = OffscreenRenderer.Render(browser, backend, Pattern(size, 1), size, size, White);
        float[] blurred = BlurReference(behind, 6);
        int i = (50 * size + 50) * 4;
        for (int c = 0; c < 3; c++)
            Assert.AreEqual(255 * 0.5 + blurred[i + c] * 0.5, image.Bytes[i + c], 3, "half white over the blur, channel " + c);
        image.AssertPixel(21, 21, behind[21, 21], 2, "outside the rounded corner the backdrop is not blurred");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void ABackdropBlurInsideALayerBlursOnlyThatLayersContent(string browser, string backend)
    {
        SceneScript scene = new();
        scene.PushLayer(new LayerOptions { Opacity = 1 });
        scene.Add(Prim.Quad(0, 0, 30, 60, Red));
        scene.PushLayer(new LayerOptions { Opacity = 1, BackdropSigma = 4, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20, 0, 30, 60) } });
        scene.PopLayer();
        scene.PopLayer();
        Image image = OffscreenRenderer.Render(browser, backend, scene, 60, 60, White);

        Rgba at40 = image[40, 30];
        Assert.IsTrue(at40.R > 240 && at40.G > 200, "far from the square: the white behind shows through the transparent blur, " + at40);
        Rgba at31 = image[31, 30];
        Assert.IsTrue(at31.G < 200, "next to the square: red smeared over white, " + at31);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void RenderingWithLayersAndBackdropsAllocatesNothingAfterWarmUp(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        JsonElement checks = renderer.Session.EvaluateJsonAsync("fujuTest.layerChecks('" + backend + "')").GetAwaiter().GetResult();
        TestContext.WriteLine(checks.ToString());
        Assert.AreEqual(0, checks.GetProperty("offscreenBytes").GetInt64(), "managed bytes allocated by 30 renders with layers and a backdrop blur");
        Assert.IsTrue(checks.GetProperty("targetsReused").GetBoolean(), "the same offscreen targets are reused every frame");
        long surface = checks.GetProperty("surfaceBytes").GetInt64();
        if (surface >= 0)
            Assert.AreEqual(0, surface, "managed bytes allocated by 20 renders of a top-level backdrop blur into the canvas");
    }

    [TestMethod]
    public unsafe void TheBlurKernelIsNormalisedAndPairsTexels()
    {
        Shaders.BlurUniforms uniforms = default;
        uint taps = Shaders.BlurTaps(4, ref uniforms);
        Assert.AreEqual(1u + 6, taps, "radius 12: the centre and six pairs");
        double total = uniforms.Taps[1];
        for (int i = 1; i < taps; i++)
        {
            total += 2 * uniforms.Taps[i * 4 + 1];
            Assert.IsTrue(uniforms.Taps[i * 4] > 2 * i - 1 && uniforms.Taps[i * 4] < 2 * i, "between texels " + (2 * i - 1) + " and " + 2 * i);
        }

        Assert.AreEqual(1, total, 1e-5);
    }

    [TestMethod]
    public void GlOffsetsCountRowsFromTheBottom()
    {
        // A 64-row target reading a 128-row source from top-down row 10 at scale 1: GL row 128 - 10 - 64 = 54 is
        // where the target's bottom row reads, which is top-down row 10 + 63 = 73 (128 - 1 - 73 = 54).
        Assert.AreEqual(54, Fuju.Web.Graphics.WebGl.WebGlRenderer.FlipOffset(10, 128, 64, 1));
        // Downsampling by 2: the target's 64 rows cover 128 source rows starting at top-down row 0.
        Assert.AreEqual(0, Fuju.Web.Graphics.WebGl.WebGlRenderer.FlipOffset(0, 128, 64, 2));
    }
}
