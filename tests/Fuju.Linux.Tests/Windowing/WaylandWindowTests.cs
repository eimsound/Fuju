using Fuju.Graphics;
using Fuju.Linux.Wayland;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// Wayland windows on a headless sway: geometry, scales, frames and their pacing, idle behaviour, resizing, closing,
/// pointer and keyboard input through virtual devices, and the exception boundary. Pixels are checked in grim's
/// screenshot of the output, which shows what the compositor actually composited.
/// </summary>
[TestClass]
public sealed class WaylandWindowTests
{
    private static readonly Color Blue = new(0.2f, 0.4f, 0.8f, 1);

    public TestContext TestContext { get; set; } = null!;

    internal static (LinuxPlatform Platform, IPlatformWindow Window, RecordingEvents Events) Open(DisplayServer server, int width = 400, int height = 300, RecordingEvents? events = null)
    {
        LinuxPlatform platform = new(null, LinuxBackend.Wayland, server.ConnectionName);
        events ??= new RecordingEvents();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions("Fuju test", new Size(width, height)), events);
        events.Window = window;
        return (platform, window, events);
    }

    /// <summary>Requests a frame and pumps until it has been delivered and the compositor has shown it.</summary>
    internal static void DrawAndSettle(LinuxPlatform platform, IPlatformWindow window, RecordingEvents events)
    {
        int frames = events.Frames;
        window.RequestFrame();
        Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "no frame was delivered");
        // The frame callback of that frame fires once the compositor has shown it.
        WaylandWindow wayland = (WaylandWindow)window;
        Assert.IsTrue(platform.Pump(() => !wayland.IsThrottled, 5000), "the compositor never released the frame");
    }

    internal static (byte R, byte G, byte B) PixelAt((int Width, int Height, byte[] Rgb) shot, int x, int y)
    {
        int i = (y * shot.Width + x) * 3;
        return (shot.Rgb[i], shot.Rgb[i + 1], shot.Rgb[i + 2]);
    }

    [TestMethod]
    public void AWindowStartsWithItsSizeAndScaleAndShowsItsFirstFrame()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            Assert.AreEqual(new Size(400, 300), window.Size);
            Assert.AreEqual(1f, window.Scale);
            Assert.AreEqual(new PixelSize(400, 300), window.PixelSize);
            Assert.AreEqual(LinuxBackend.Wayland, platform.Backend);

            DrawAndSettle(platform, window, events);
            var shot = sway.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 200, 150), "inside the window");
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 399, 299), "the window's last pixel");
            Assert.AreNotEqual((51, 102, 204), PixelAt(shot, 401, 301), "outside the window");
            Assert.AreEqual(0, events.Resizes.Count, "no initial OnResize");
            window.Close();
            Assert.IsTrue(events.Closed);
        }
    }

    [TestMethod]
    [DataRow(1.5f, 600, 450)]
    [DataRow(2f, 800, 600)]
    [DataRow(1.25f, 500, 375)]
    public void AWindowOnAScaledOutputDrawsAtTheFractionalScale(float scale, int pixelWidth, int pixelHeight)
    {
        using Sway sway = new(scale);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            // sway reports the output's scale once the surface is mapped, after its first frame.
            DrawAndSettle(platform, window, events);
            Assert.IsTrue(platform.Pump(() => window.Scale == scale, 5000), "the output's scale was not reported");
            Assert.AreEqual((new Size(400, 300), scale), events.Resizes[^1]);
            Assert.AreEqual(new Size(400, 300), window.Size);
            Assert.AreEqual(new PixelSize(pixelWidth, pixelHeight), window.PixelSize);
            Assert.AreEqual(new PixelSize(pixelWidth, pixelHeight), ((Fuju.Wgpu.WgpuRenderer)window.Renderer).Size);

            DrawAndSettle(platform, window, events);
            var shot = sway.Screenshot();
            // sway's pixman renderer filters a viewport-scaled buffer, which blends the very last row and column with
            // what lies outside at some scales (1.25); the pixel before them is the window's own.
            Assert.AreEqual((51, 102, 204), PixelAt(shot, pixelWidth - 2, pixelHeight - 2), "the window's device pixels reach its edge");
            Assert.AreNotEqual((51, 102, 204), PixelAt(shot, pixelWidth + 1, pixelHeight + 1), "just outside it");
            window.Close();
        }
    }

    [TestMethod]
    public void AScaleChangeResizesTheSurfaceAndIsReported()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            sway.Message("output HEADLESS-1 scale 1.5");
            Assert.IsTrue(platform.Pump(() => events.Resizes.Count > 0 && window.Scale == 1.5f, 5000), "no scale change was reported");
            Assert.AreEqual((new Size(400, 300), 1.5f), events.Resizes[^1]);
            Assert.AreEqual(new PixelSize(600, 450), window.PixelSize);
            DrawAndSettle(platform, window, events);
            var shot = sway.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 599, 449));
            window.Close();
        }
    }

    [TestMethod]
    public void ACompositorResizeIsReportedAfterTheSurfaceIsResized()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            sway.Message("[app_id=\".*\"] resize set width 520 px height 330 px, move position 0 0");
            Assert.IsTrue(platform.Pump(() => window.Size == new Size(520, 330), 5000), "the resize was not reported; size " + window.Size.Width + "x" + window.Size.Height);
            Assert.AreEqual((new Size(520, 330), 1f), events.Resizes[^1]);
            Assert.AreEqual(new PixelSize(520, 330), window.PixelSize);
            Assert.AreEqual(new PixelSize(520, 330), ((Fuju.Wgpu.WgpuRenderer)window.Renderer).Size);
            DrawAndSettle(platform, window, events);
            var shot = sway.Screenshot();
            Assert.AreEqual((51, 102, 204), PixelAt(shot, 519, 329));
            window.Close();
        }
    }

    [TestMethod]
    public void ACloseRequestIsReportedAndTheWindowClosesWhenTheCoreCloses()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            sway.Message("[app_id=\".*\"] kill");
            Assert.IsTrue(platform.Pump(() => events.CloseRequests > 0, 5000), "no close request");
            Assert.IsFalse(events.Closed, "the window stays open until the core closes it");
            events.CloseOnRequest = true;
            sway.Message("[app_id=\".*\"] kill");
            Assert.IsTrue(platform.Pump(() => events.Closed, 5000));
            Assert.AreEqual(0, platform.Windows.Count);
            string tree = sway.Tree();
            Assert.IsFalse(tree.Contains("Fuju test", StringComparison.Ordinal), "the toplevel is gone from the compositor");
        }
    }

    [TestMethod]
    [TestCategory("RealTime")]
    public void ContinuousFramesArePacedByTheCompositorAndAnIdleWindowSleeps()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            events.Continuous = true;
            window.RequestFrame();
            int start = events.Frames;
            platform.PumpIdle(1000);
            int frames = events.Frames - start;
            TestContext.WriteLine("Frames in one second of continuous drawing: " + frames);
            Assert.IsTrue(frames is >= 40 and <= 75, "frames should follow the 60 Hz output, got " + frames);

            // Stop asking: after the last frame's callback, the loop sleeps until the deadline.
            events.Continuous = false;
            platform.Pump(() => false, 300);
            long wakeups = platform.Loop.Wakeups;
            int delivered = events.Frames;
            platform.PumpIdle(1000);
            TestContext.WriteLine("Wake-ups in one idle second: " + (platform.Loop.Wakeups - wakeups));
            Assert.AreEqual(delivered, events.Frames, "no frame while nothing is requested");
            Assert.AreEqual(1L, platform.Loop.Wakeups - wakeups, "only the pump's own deadline wakes the loop");
            window.Close();
        }
    }

    [TestMethod]
    public void AFrameThatPresentsNothingStillReleasesTheNextFrame()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            DrawAndSettle(platform, window, events);
            events.Draw = false;
            for (int i = 0; i < 3; i++)
                DrawAndSettle(platform, window, events);
            window.Close();
        }
    }

    [TestMethod]
    public void AnExceptionInAFrameEndsThePumpAndIsRethrownWithItsStack()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            events.ThrowInFrame = new InvalidOperationException("boom");
            window.RequestFrame();
            InvalidOperationException e = Assert.ThrowsExactly<InvalidOperationException>(() => platform.Pump(() => false, 2000));
            Assert.AreEqual("boom", e.Message);
            // The platform keeps working afterwards.
            DrawAndSettle(platform, window, events);
            window.Close();
        }
    }

    [TestMethod]
    public void PostedActionsRunInOrderUnderLoadFromOtherThreads()
    {
        using Sway sway = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(sway);
        using (platform)
        {
            const int threads = 4;
            const int perThread = 25_000;
            int[] last = new int[threads];
            int ran = 0;
            bool ordered = true;
            int uiThread = Environment.CurrentManagedThreadId;
            bool onUiThread = true;
            Thread[] posters = new Thread[threads];
            for (int t = 0; t < threads; t++)
            {
                int thread = t;
                posters[t] = new Thread(() =>
                {
                    for (int i = 1; i <= perThread; i++)
                    {
                        int value = i;
                        platform.Post(() =>
                        {
                            ordered &= last[thread] == value - 1;
                            last[thread] = value;
                            onUiThread &= Environment.CurrentManagedThreadId == uiThread;
                            ran++;
                        });
                    }
                });
                posters[t].Start();
            }
            events.Continuous = true;
            window.RequestFrame();
            Assert.IsTrue(platform.Pump(() => ran == threads * perThread, 20_000), "ran " + ran);
            foreach (Thread poster in posters)
                poster.Join();
            Assert.IsTrue(ordered, "each thread's actions ran in the order it posted them");
            Assert.IsTrue(onUiThread, "every action ran on the UI thread");
            Assert.IsTrue(events.Frames > 0, "frames kept coming while actions were posted");
            events.Continuous = false;
            window.Close();
        }
    }
}
