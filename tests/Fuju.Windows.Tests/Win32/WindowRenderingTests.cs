using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Direct3D;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Rendering into a window's swap chain: allocation once warm, for the renderer alone and for the whole
/// frame path through the platform, and surfaces without area. Needs the interactive session.
/// </summary>
[TestClass]
public sealed class WindowRenderingTests
{
    public TestContext TestContext { get; set; } = null!;

    private static WindowOptions DemoWindow => new("Fuju test", new Size(200, 100)) { ShowInactive = true };

    [TestMethod]
    public void RenderToAWindowAllocatesNothingAfterWarmUp()
    {
        InteractiveSession.Require();
        long allocated = -1;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            Loop.Run(platform, () =>
            {
                window = platform.CreateWindow(DemoWindow, new Recorder());
                D3D11Renderer renderer = (D3D11Renderer)window.Renderer;
                TextureId texture = RendererBehaviourTests.CreateMask(renderer);
                Scene scene = RendererBehaviourTests.BuildDemoLikeScene(texture);
                Color clear = new(0.1f, 0.1f, 0.12f, 1);
                for (int i = 0; i < 10; i++)
                    renderer.Render(scene, clear);

                const int frames = 120;
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < frames; i++)
                    renderer.Render(scene, clear);
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                renderer.DestroyTexture(texture);
                window.Close();
            });
            window!.Dispose();
        });
        TestContext.WriteLine("Managed bytes allocated by 120 calls to Render on a window after warm-up: " + allocated);
        Assert.AreEqual(0L, allocated);
    }

    [TestMethod]
    public void TheWholeFramePathAllocatesNothingOnceWarm()
    {
        // Pacer tick, message dispatch, frame delivery, scene building and rendering, measured on the UI
        // thread between the 30th and the 150th frame. Also reports the CPU cost per frame.
        InteractiveSession.Require();
        const int warmUp = 30;
        const int measured = 120;
        long allocated = -1, threadCycles = 0, processCycles = 0;
        TimeSpan elapsed = default;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            Scene scene = new();
            long bytesAtStart = 0, threadAtStart = 0, processAtStart = 0;
            TimeSpan start = default;
            Loop.Run(platform, () =>
            {
                // The counters are called once before measuring: on the JIT runtime their first call compiles stubs.
                _ = Cpu.ThreadCycles() + Cpu.ProcessCycles() + GC.GetAllocatedBytesForCurrentThread();
                window = platform.CreateWindow(DemoWindow, events);
                events.Frame = timestamp =>
                {
                    int frame = events.Frames.Count;
                    if (frame == warmUp)
                    {
                        threadAtStart = Cpu.ThreadCycles();
                        processAtStart = Cpu.ProcessCycles();
                        start = timestamp;
                        // Last, so that nothing the measurement itself does on first use is counted.
                        bytesAtStart = GC.GetAllocatedBytesForCurrentThread();
                    }
                    WindowTests.DrawSomething(window, scene);
                    if (frame == warmUp + measured)
                    {
                        allocated = GC.GetAllocatedBytesForCurrentThread() - bytesAtStart;
                        threadCycles = Cpu.ThreadCycles() - threadAtStart;
                        processCycles = Cpu.ProcessCycles() - processAtStart;
                        elapsed = timestamp - start;
                        window.Close();
                        return;
                    }
                    window.RequestFrame();
                };
                window.RequestFrame();
            });
            window!.Dispose();
        });

        string line = (threadCycles / measured) + " cycles on the UI thread and " + (processCycles / measured) +
            " cycles in the whole process per frame, over " + measured + " frames in " + elapsed.TotalMilliseconds.ToString("F1") + " ms";
        TestContext.WriteLine("Managed bytes allocated by the frame path over " + measured + " frames: " + allocated + "; " + line);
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

    [TestMethod]
    public void CreatingAWindowInSessionZeroFailsCleanly()
    {
        // The other side of InteractiveSession: in session 0 the swap chain cannot be created; the window
        // must then be destroyed again and the error reported, not leave a half-made window behind.
        if (InteractiveSession.IsInteractive)
            Assert.Inconclusive("Only meaningful in session 0, where no swap chain can be created.");
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            System.Runtime.InteropServices.COMException error = Assert.ThrowsExactly<System.Runtime.InteropServices.COMException>(() =>
                platform.CreateWindow(DemoWindow, new Recorder()));
            StringAssert.Contains(error.Message, "CreateSwapChainForHwnd");
            Assert.IsEmpty(platform.Windows);
        });
    }
}
