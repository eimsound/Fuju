using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The renderer on a real window surface: a scene with quads, a shadow, a layer at half opacity and a backdrop blur is
/// presented through headless sway and read back from grim's screenshot, and must equal the same scene rendered
/// offscreen by the window's own renderer. This covers what offscreen tests cannot: the surface's format, the
/// intermediate copy of layer zero when it has a backdrop (a surface image is not sampled), and presentation.
/// </summary>
[TestClass]
public sealed class SurfaceRenderingTests
{
    private static readonly Color Background = new(0.95f, 0.95f, 0.97f, 1);

    private static void Paint(Scene scene, float s)
    {
        scene.Add(new Quad { Bounds = new Rect(20 * s, 20 * s, 120 * s, 80 * s), Background = new Color(0.9f, 0.2f, 0.1f, 1), CornerRadii = new CornerRadii(10 * s) });
        scene.Add(new Quad { Bounds = new Rect(60 * s, 60 * s, 160 * s, 90 * s), Background = new Color(0.1f, 0.3f, 0.9f, 1), BorderColor = new Color(0, 0, 0, 1), BorderWidths = new Edges(2 * s) });
        scene.Add(new ShadowPrimitive { Bounds = new Rect(240 * s, 20 * s, 120 * s, 80 * s), ShapeBounds = new Rect(250 * s, 30 * s, 100 * s, 60 * s), Color = new Color(0, 0, 0, 0.5f), Sigma = 6 * s });
        scene.PushLayer(new LayerOptions { Opacity = 0.5f });
        scene.Add(new Quad { Bounds = new Rect(40 * s, 180 * s, 140 * s, 80 * s), Background = new Color(0.2f, 0.7f, 0.3f, 1) });
        scene.PopLayer();
        scene.PushLayer(new LayerOptions
        {
            Opacity = 1,
            BackdropSigma = 8 * s,
            HasShape = true,
            Shape = new ClipRect { Bounds = new Rect(100 * s, 40 * s, 180 * s, 160 * s), CornerRadii = new CornerRadii(16 * s) },
        });
        scene.Add(new Quad { Bounds = new Rect(100 * s, 40 * s, 180 * s, 160 * s), Background = new Color(1, 1, 1, 0.3f) });
        scene.PopLayer();
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void AScenePresentedOnTheSurfaceEqualsItsOffscreenRender(float scale)
    {
        using Sway sway = new(scale);
        RecordingEvents events = new() { Clear = Background, Paint = Paint };
        (LinuxPlatform platform, IPlatformWindow window, _) = WaylandWindowTests.Open(sway, 400, 300, events);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            Assert.IsTrue(platform.Pump(() => window.Scale == scale, 5000));
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            var shot = sway.Screenshot();

            PixelSize size = window.PixelSize;
            Scene scene = new();
            Paint(scene, window.Scale);
            scene.Finish();
            byte[] expected = new byte[size.Width * size.Height * 4];
            ((WgpuRenderer)window.Renderer).RenderToPixels(scene, size, Background, expected);

            int worst = 0, worstX = 0, worstY = 0;
            for (int y = 0; y < size.Height; y++)
            {
                for (int x = 0; x < size.Width; x++)
                {
                    (byte r, byte g, byte b) = WaylandWindowTests.PixelAt(shot, x, y);
                    int i = (y * size.Width + x) * 4;
                    int d = Math.Max(Math.Abs(r - expected[i]), Math.Max(Math.Abs(g - expected[i + 1]), Math.Abs(b - expected[i + 2])));
                    if (d > worst)
                        (worst, worstX, worstY) = (d, x, y);
                }
            }
            Assert.IsLessThanOrEqualTo(1, worst, "largest difference " + worst + " at " + worstX + "," + worstY);
            window.Close();
        }
    }
}
