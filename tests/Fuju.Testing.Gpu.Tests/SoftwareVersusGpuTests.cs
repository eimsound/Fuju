using System.Globalization;
using Fuju.Graphics;
using Fuju.Testing.Tests.Rendering;
#if FUJU_METAL
using Fuju.Apple.Metal;
#elif FUJU_D3D11
using Fuju.Windows.Direct3D;
#elif FUJU_WGPU
using Fuju.Wgpu;
#endif

namespace Fuju.Testing.Gpu.Tests;

/// <summary>
/// Renders every reference scene with the software renderer and with the machine's GPU renderer and bounds
/// the largest per-channel difference, per primitive kind.
/// </summary>
[TestClass]
public sealed class SoftwareVersusGpuTests
{
    public TestContext TestContext { get; set; } = null!;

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

    /// <summary>The largest difference, and the number of pixels differing by more than one, of one case.</summary>
    internal readonly record struct Difference(int Max, int Over1, int Pixels);

    internal static Difference Compare(ReferenceScenes.Case c, IRenderer gpu, SoftwareRenderer software)
    {
        byte[] a = Render(c, gpu);
        byte[] b = Render(c, software);
        int max = 0, over = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            int d = Math.Max(Math.Max(Math.Abs(a[i] - b[i]), Math.Abs(a[i + 1] - b[i + 1])), Math.Max(Math.Abs(a[i + 2] - b[i + 2]), Math.Abs(a[i + 3] - b[i + 3])));
            max = Math.Max(max, d);
            if (d > 1)
                over++;
        }

        return new Difference(max, over, a.Length / 4);
    }

    private static byte[] Render(ReferenceScenes.Case c, IRenderer renderer)
    {
        Scene scene = c.Build(renderer);
        scene.Finish();
        var pixels = new byte[c.Width * c.Height * 4];
        renderer.RenderToPixels(scene, new PixelSize(c.Width, c.Height), c.Clear, pixels);
        return pixels;
    }

    /// <summary>
    /// The bound per primitive kind: the pixel tests' tolerance of one per channel for every single primitive on
    /// GPU and software rasterisers, with ±2 where two 8-bit roundings compound on D3D11 frames or wgpu backdrop blurs,
    /// and where Direct3D itself draws in software.
    /// </summary>
    private static int BoundFor(string kind) => kind switch
    {
#if FUJU_D3D11
        "frame" => 2,

        // A machine without a GPU (a virtual machine, as the build machines are) has Direct3D draw with a software
        // rasteriser, whose rounding is its own: measured there, sampled images and the sigma 40 backdrop blur differ by 2.
        "poly sprite" or "backdrop" when D3D11Context.Shared.IsSoftware => 2,
#elif FUJU_WGPU
        "backdrop" => 2,
#endif
        _ => 1,
    };

    [TestMethod]
    [DataRow("quad")]
    [DataRow("clip")]
    [DataRow("mono sprite")]
    [DataRow("poly sprite")]
    [DataRow("shadow")]
    [DataRow("underline")]
    [DataRow("layer")]
    [DataRow("backdrop")]
    [DataRow("transform")]
    [DataRow("path")]
    [DataRow("frame")]
    public void SoftwareMatchesTheGpu(string kind)
    {
        using IRenderer gpu = CreateGpu();
        using var software = new SoftwareRenderer();
        var failures = new List<string>();
        foreach (ReferenceScenes.Case c in ReferenceScenes.All())
        {
            if (c.Kind != kind)
                continue;
            Difference d = Compare(c, gpu, software);
            string line = kind + " | " + c.Name + ": max " + d.Max.ToString(CultureInfo.InvariantCulture) + ", pixels over 1: "
                + d.Over1.ToString(CultureInfo.InvariantCulture) + " of " + d.Pixels.ToString(CultureInfo.InvariantCulture);
            if (d.Max > BoundFor(kind))
                failures.Add(line);
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }
}
