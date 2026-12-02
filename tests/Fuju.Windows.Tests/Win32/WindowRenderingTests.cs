using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Direct3D;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Rendering into a window's swap chain: allocation once warm for the whole frame path through the platform,
/// and surfaces without area. Needs the interactive session.
/// </summary>
[TestClass]
public sealed class WindowRenderingTests
{
    private static WindowOptions DemoWindow => new("Fuju test", new Size(200, 100)) { ShowInactive = true };

    [TestMethod]
    public void TheWholeFramePathAllocatesNothingOnceWarm()
    {
        // Pacer tick, message dispatch, frame delivery, scene building and rendering, measured on the UI
        // thread between the 5th and the 25th frame.
        InteractiveSession.Require();
        const int warmUp = 5;
        const int measured = 20;
        long allocated = -1;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            TextureId texture = default;
            long bytesAtStart = 0;
            Loop.Run(platform, () =>
            {
                _ = GC.GetAllocatedBytesForCurrentThread();
                window = platform.CreateWindow(DemoWindow, events);
                D3D11Renderer renderer = (D3D11Renderer)window.Renderer;
                texture = RendererBehaviourTests.CreateMask(renderer);
                Scene scene = RendererBehaviourTests.BuildDemoLikeScene(texture);
                Color clear = new(0.1f, 0.1f, 0.12f, 1);
                events.Frame = _ =>
                {
                    int frame = events.Frames.Count;
                    if (frame == warmUp)
                        bytesAtStart = GC.GetAllocatedBytesForCurrentThread();
                    renderer.Render(scene, clear);
                    if (frame == warmUp + measured)
                    {
                        allocated = GC.GetAllocatedBytesForCurrentThread() - bytesAtStart;
                        renderer.DestroyTexture(texture);
                        window.Close();
                        return;
                    }
                    window.RequestFrame();
                };
                window.RequestFrame();
            });
            window!.Dispose();
        });

        Assert.AreEqual(0L, allocated);
    }

    [TestMethod]
    public void RenderOnAWindowHandlesAnEmptySurface()
    {
        InteractiveSession.Require();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            Loop.Run(platform, () =>
            {
                window = platform.CreateWindow(DemoWindow, new Recorder());
                D3D11Renderer renderer = (D3D11Renderer)window.Renderer;
                Scene scene = new();
                scene.Finish();
                PixelSize size = renderer.Size;
                renderer.Resize(new PixelSize(0, 0));
                renderer.Render(scene, Color.Black); // No area: nothing happens.
                renderer.Resize(size);
                renderer.Render(scene, Color.Black);
                Assert.AreEqual(size, renderer.Size);
                window.Close();
                renderer.Render(scene, Color.Black); // The window is gone: nothing happens.
            });
            window!.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => window.Renderer.Render(new Scene(), Color.Black));
        });
    }
}
