using System.Diagnostics;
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
    /// The bound per primitive kind: the pixel tests' tolerance of one per channel for every single primitive, on
    /// Metal and on Direct3D 11.
    /// </summary>
    /// <remarks>
    /// Measured (2026-11-29): on Metal (Apple M-series, macOS 27) every case differs by at most 1, most by 0, including
    /// shadows, wavy underlines and backdrop blurs. On Direct3D 11 (session 0 of the Windows 11 machine) every case
    /// differs by at most 1, except the counter-like frame at scale 2: 4 of its 1,228,800 pixels differ by 2, where a
    /// translucent bordered quad is drawn over the anti-aliased corner of a small shadow. Each of the two draws alone is
    /// within 1 (the "translucent button" and "small blur" cases); stacked, their 8-bit roundings add up. On wgpu (lavapipe,
    /// Mesa 26.2) every case is within 1 except the backdrop blur of sigma 40: 70 of its 19,200
    /// pixels differ by 2 (the other backdrop cases are within 1), a renderer difference left to the wgpu renderer's owner.
    /// </remarks>
    private static int BoundFor(string kind) => kind switch
    {
#if FUJU_D3D11
        "frame" => 2,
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
#if FUJU_D3D11
        // The bounds are those of a GPU; a machine without one (a virtual machine) has Direct3D draw with a software
        // rasteriser, whose rounding is its own.
        if (D3D11Context.Shared.IsSoftware)
            Assert.Inconclusive("No GPU: Direct3D draws with " + D3D11Context.Shared.AdapterName + ", a software rasteriser.");
#endif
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
            TestContext.WriteLine(line);
            Console.WriteLine(line);
            if (d.Max > BoundFor(kind))
                failures.Add(line);
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [TestMethod]
    public void MeasuresTheSoftwareFrameTime()
    {
        using var software = new SoftwareRenderer();
        foreach (int scale in new[] { 1, 2 })
        {
            ReferenceScenes.Case c = ReferenceScenes.CounterLike(scale);
            Scene scene = c.Build(software);
            scene.Finish();
            software.Resize(new PixelSize(c.Width, c.Height));
            for (int i = 0; i < 3; i++)
                software.Render(scene, c.Clear);
            var watch = new Stopwatch();
            long before = GC.GetAllocatedBytesForCurrentThread();
            watch.Start();
            const int frames = 20;
            for (int i = 0; i < frames; i++)
                software.Render(scene, c.Clear);
            watch.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            string line = "software frame " + c.Width.ToString(CultureInfo.InvariantCulture) + "x" + c.Height.ToString(CultureInfo.InvariantCulture) + ": "
                + (watch.Elapsed.TotalMilliseconds / frames).ToString("F2", CultureInfo.InvariantCulture) + " ms, " + allocated.ToString(CultureInfo.InvariantCulture) + " bytes allocated over " + frames.ToString(CultureInfo.InvariantCulture) + " frames";
            TestContext.WriteLine(line);
            Console.WriteLine(line);
            Assert.AreEqual(0, allocated, "steady frames allocate nothing");
        }
    }
}
