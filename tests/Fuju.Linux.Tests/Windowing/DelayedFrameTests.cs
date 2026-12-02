using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// <see cref="IPlatformWindow.RequestFrameAfter"/> on Wayland (headless sway) and X11 (Xvfb): the frame comes after the
/// delay and not before, a later request replaces an earlier one, closing the window cancels it, a waiting window
/// sleeps, and requests allocate nothing once the timer exists.
/// </summary>
[TestClass]
public sealed class DelayedFrameTests
{
    public TestContext TestContext { get; set; } = null!;

    private static DisplayServer Server(LinuxBackend backend) => backend == LinuxBackend.Wayland ? new Sway() : new Xvfb();

    private static (LinuxPlatform Platform, IPlatformWindow Window, RecordingEvents Events) Open(DisplayServer server, LinuxBackend backend)
    {
        LinuxPlatform platform = new(null, backend, server.ConnectionName);
        RecordingEvents events = new();
        IPlatformWindow window = platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 150)) { ShowInactive = true }, events);
        events.Window = window;
        return (platform, window, events);
    }

    private static void Settle(LinuxPlatform platform, IPlatformWindow window, RecordingEvents events)
    {
        int frames = events.Frames;
        window.RequestFrame();
        Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "no frame was delivered");
        LinuxWindow linux = (LinuxWindow)window;
        Assert.IsTrue(platform.Pump(() => !linux.IsThrottled, 5000), "the window system never released the frame");
        platform.Pump(() => false, 30);
    }

    [TestMethod]
    [TestCategory("RealTime")]
    [DataRow(LinuxBackend.Wayland)]
    [DataRow(LinuxBackend.X11)]
    public void ADelayedFrameComesAfterItsDelayAndNotBefore(LinuxBackend backend)
    {
        using DisplayServer server = Server(backend);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(server, backend);
        using (platform)
        {
            Settle(platform, window, events);
            int frames = events.Frames;
            TimeSpan asked = LinuxPlatform.Now();
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(300));
            platform.Pump(() => events.Frames > frames, 250);
            Assert.AreEqual(frames, events.Frames, "no frame before the delay");
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 2000), "the delayed frame never came");
            TimeSpan late = events.FrameTimes[^1] - asked;
            TestContext.WriteLine(backend + ": the frame came " + late.TotalMilliseconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms after the request for 300 ms");
            Assert.IsTrue(late >= TimeSpan.FromMilliseconds(300), "the frame's timestamp is before the delay: " + late);
            Assert.IsTrue(late < TimeSpan.FromMilliseconds(500), "the frame came much later than asked: " + late);
            Assert.AreEqual(frames + 1, events.Frames, "one frame");

            // Nothing more while the window waits for nothing: only the pump's own deadline wakes the loop.
            platform.Pump(() => false, 50);
            long wakeups = platform.Loop.Wakeups;
            int idle = events.Frames;
            platform.PumpIdle(600);
            Assert.AreEqual(idle, events.Frames, "no frame while idle");
            Assert.AreEqual(1L, platform.Loop.Wakeups - wakeups, "an idle window sleeps");
            window.Close();
        }
    }

    [TestMethod]
    [TestCategory("RealTime")]
    [DataRow(LinuxBackend.Wayland)]
    [DataRow(LinuxBackend.X11)]
    public void ALaterRequestReplacesAnEarlierOneAndAWaitingWindowSleeps(LinuxBackend backend)
    {
        using DisplayServer server = Server(backend);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(server, backend);
        using (platform)
        {
            Settle(platform, window, events);
            int frames = events.Frames;
            TimeSpan asked = LinuxPlatform.Now();
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(150));
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(700));
            long wakeups = platform.Loop.Wakeups;
            platform.PumpIdle(550);
            Assert.AreEqual(frames, events.Frames, "the earlier request was replaced");
            Assert.AreEqual(1L, platform.Loop.Wakeups - wakeups, "the waiting window did not wake");
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 2000), "the later request never came");
            Assert.IsTrue(events.FrameTimes[^1] - asked >= TimeSpan.FromMilliseconds(700));

            // A request of zero is a frame now, and cancels a pending one.
            frames = events.Frames;
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(300));
            window.RequestFrameAfter(TimeSpan.Zero);
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 1000));
            Assert.IsFalse(((LinuxWindow)window).DelayedFramePending);
            frames = events.Frames;
            platform.Pump(() => false, 150);
            Assert.AreEqual(frames, events.Frames, "the cancelled request brings no frame");
            window.Close();
        }
    }

    [TestMethod]
    [DataRow(LinuxBackend.Wayland)]
    [DataRow(LinuxBackend.X11)]
    public void ClosingTheWindowCancelsADelayedFrame(LinuxBackend backend)
    {
        using DisplayServer server = Server(backend);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(server, backend);
        // A second window keeps the platform busy, so that the closed one's timer would have a loop to fire in.
        RecordingEvents otherEvents = new();
        IPlatformWindow other = platform.CreateWindow(new WindowOptions("Other", new Size(100, 100)) { ShowInactive = true }, otherEvents);
        otherEvents.Window = other;
        using (platform)
        {
            Settle(platform, window, events);
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(100));
            Assert.IsTrue(((LinuxWindow)window).DelayedFramePending);
            int frames = events.Frames;
            window.Close();
            Assert.IsFalse(((LinuxWindow)window).DelayedFramePending);
            platform.Pump(() => false, 150);
            Assert.AreEqual(frames, events.Frames, "no frame after the window closed");
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(10)); // Ignored once closed.
            platform.Pump(() => false, 40);
            Assert.AreEqual(frames, events.Frames);
            other.Close();
        }
    }

    [TestMethod]
    [DataRow(LinuxBackend.Wayland)]
    [DataRow(LinuxBackend.X11)]
    public void DelayedFrameRequestsAllocateNothingOnceWarm(LinuxBackend backend)
    {
        using DisplayServer server = Server(backend);
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = Open(server, backend);
        using (platform)
        {
            Settle(platform, window, events);
            // Warm: the timer is created with the first request, and one fires through the loop.
            int frames = events.Frames;
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(5));
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 2000));
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(1000));
            window.RequestFrameAfter(TimeSpan.Zero);
            Assert.IsTrue(platform.Pump(() => events.Frames > frames + 1, 2000));

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                window.RequestFrameAfter(TimeSpan.FromMilliseconds(500 + i));
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated, "bytes allocated by 1000 requests");
            window.Close();
        }
    }
}
