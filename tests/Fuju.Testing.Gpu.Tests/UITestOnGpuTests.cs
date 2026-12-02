using Fuju.Graphics;
#if FUJU_METAL
using Fuju.Apple.Metal;
#elif FUJU_D3D11
using Fuju.Windows.Direct3D;
#elif FUJU_WGPU
using Fuju.Wgpu;
#endif
using static Fuju.UI;

namespace Fuju.Testing.Gpu.Tests;

/// <summary>A UITest that captures through the machine's GPU renderer, against the same test captured in software.</summary>
[TestClass]
public sealed class UITestOnGpuTests
{
    private static IRenderer CreateGpu()
    {
#if FUJU_METAL
        return MetalRenderer.CreateOffscreen();
#elif FUJU_D3D11
        return D3D11Renderer.CreateOffscreen();
#elif FUJU_WGPU
        return WgpuRenderer.CreateOffscreen();
#else
        throw new PlatformNotSupportedException("No GPU renderer for this system.");
#endif
    }

    private static Node Content() =>
        Column(
            Text("Fuju").FontSize(20),
            Row(Button("-", () => { }), Button("+", () => { })).Gap(8),
            Stack().Width(60).Height(24).Background(Color.Rgb(0, 120, 212)).CornerRadius(6)
        ).Padding(16).Gap(12);

    private static Image CaptureWith(TestOptions options, Action<UITest>? act = null)
    {
        using var ui = UITest.Mount(Content, new Size(200, 140), options);
        act?.Invoke(ui);
        return ui.Capture();
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TheGpuCaptureMatchesTheSoftwareCapture(float scale)
    {
        Image gpu = CaptureWith(new TestOptions { Scale = scale, CreateRenderer = CreateGpu }, ui => ui.Hover(ui.FindByText("+")));
        Image software = CaptureWith(new TestOptions { Scale = scale }, ui => ui.Hover(ui.FindByText("+")));
        ImageDifference difference = ImageComparison.Compare(gpu, software, tolerance: 1);
        Assert.IsTrue(difference.IsWithin(), difference.Describe());
    }

    private static Node EmojiContent() =>
        Column(
            Text("a\U0001F600b \U0001F469\u200D\U0001F469\u200D\U0001F467 1\uFE0F\u20E3").FontSize(16).Color(Color.Black),
            Text("\U0001F1EF\U0001F1F5 \U0001F44D\U0001F3FD").FontSize(20).Scale(1.13f).Color(new Color(0, 0, 0, 0.6f))
        ).Padding(8).Gap(6).Background(Color.White);

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void EmojiOnTheGpuMatchTheSoftwareCapture(float scale)
    {
        // Colour glyphs at the drawn size (copied texel for texel), under a paint-time scale (filtered) and at an opacity.
        // (At a scale of 1.1 an edge of the scaled flag falls on a row of pixel centres at scale 1, where the two
        // renderers' arithmetic may round either way.)
        Image Capture(TestOptions options)
        {
            using var ui = UITest.Mount(EmojiContent, new Size(200, 90), options);
            return ui.Capture();
        }

        Image gpu = Capture(new TestOptions { Scale = scale, CreateRenderer = CreateGpu, TextSystem = new TestTextSystem { ColorGlyphs = true } });
        Image software = Capture(new TestOptions { Scale = scale, TextSystem = new TestTextSystem { ColorGlyphs = true } });
        ImageDifference difference = ImageComparison.Compare(gpu, software, tolerance: 1);
        Assert.IsTrue(difference.IsWithin(), difference.Describe());
    }
}
