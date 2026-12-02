using System.Diagnostics;
using Fuju.Apple.Metal;
using Fuju.Apple.Tests.Support;
using Fuju.Graphics;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// The two ways of getting the shaders into the application: the library compiled at build time and
/// embedded (what the renderer uses), and compilation of the source at run time.
/// </summary>
/// <remarks>
/// Both tests print how long the library and pipeline creation took. The first Metal work in a
/// process pays for creating the device; to compare the two deliveries in a fresh process, run each
/// test alone, for example <c>Fuju.Apple.Tests --filter "Name=EmbeddedLibraryBuildsBothPipelines"</c>.
/// </remarks>
[TestClass]
public sealed class ShaderDeliveryTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly string SourcePath = Path.Combine(TestPaths.ShaderDirectory, "Fuju.metal");

    private void Report(string what, Stopwatch device, Stopwatch total)
    {
        TestContext.WriteLine(what + ": device " + device.Elapsed.TotalMilliseconds.ToString("F2") + " ms, library and pipelines " +
            total.Elapsed.TotalMilliseconds.ToString("F2") + " ms");
    }

    [TestMethod]
    public void EmbeddedLibraryBuildsBothPipelines()
    {
        Stopwatch device = Stopwatch.StartNew();
        _ = Fuju.Apple.Metal.MetalFunctions.MTLCreateSystemDefaultDevice();
        device.Stop();

        Stopwatch total = Stopwatch.StartNew();
        MetalContext context = MetalContext.Create();
        total.Stop();
        Report("Embedded library (" + ShaderLibrary.Bytes.Length + " bytes)", device, total);

        Assert.AreNotEqual((nint)0, context.QuadPipeline);
        Assert.AreNotEqual((nint)0, context.MonoSpritePipeline);
    }

    [TestMethod]
    public void SourceCompiledAtRunTimeRendersIdentically()
    {
        string source = File.ReadAllText(SourcePath);

        Stopwatch device = Stopwatch.StartNew();
        _ = Fuju.Apple.Metal.MetalFunctions.MTLCreateSystemDefaultDevice();
        device.Stop();

        Stopwatch total = Stopwatch.StartNew();
        MetalContext context = MetalContext.CreateFromSource(source);
        total.Stop();
        Report("Source compiled at run time (" + source.Length + " characters)", device, total);

        // Same scene through both libraries: the pixels agree exactly.
        using MetalRenderer fromSource = MetalRenderer.CreateOffscreen(context);
        using MetalRenderer embedded = MetalRenderer.CreateOffscreen();
        Image a = OffscreenRenderer.Render(BuildScene(), 64, 48, new Color(0, 0, 0, 1), fromSource);
        Image b = OffscreenRenderer.Render(BuildScene(), 64, 48, new Color(0, 0, 0, 1), embedded);
        for (int y = 0; y < 48; y++)
        {
            for (int x = 0; x < 64; x++)
                Assert.AreEqual(b[x, y], a[x, y], "pixel " + x + ", " + y);
        }
    }

    private static Scene BuildScene()
    {
        Scene scene = new();
        scene.Add(Prim.Bordered(4.5f, 4.25f, 40, 30, new Color(1, 1, 1, 1), new Color(0, 0, 1, 1), new Edges(2, 3, 1, 4), new CornerRadii(9, 3, 0, 12)));
        uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(30, 10, 30, 30), CornerRadii = new CornerRadii(6) });
        scene.Add(Prim.Quad(20, 0, 44, 48, new Color(1, 0, 0, 0.5f), clip));
        return scene;
    }
}
