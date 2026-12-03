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
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(50));
            window.RequestFrameAfter(TimeSpan.FromSeconds(10));
            long wakeups = platform.Loop.Wakeups;
            platform.PumpIdle(150);
            Assert.AreEqual(frames, events.Frames, "the earlier request was replaced");
            Assert.AreEqual(1L, platform.Loop.Wakeups - wakeups, "the waiting window did not wake");

            TimeSpan delay = TimeSpan.FromMilliseconds(80);
            TimeSpan asked = LinuxPlatform.Now();
            window.RequestFrameAfter(delay);
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000), "the later request never came");
            Assert.IsGreaterThanOrEqualTo(delay, events.FrameTimes[^1] - asked);

            // A request of zero is a frame now, and cancels a pending one.
            frames = events.Frames;
            window.RequestFrameAfter(TimeSpan.FromSeconds(10));
            window.RequestFrameAfter(TimeSpan.Zero);
            Assert.IsTrue(platform.Pump(() => events.Frames > frames, 5000));
            Assert.IsFalse(((LinuxWindow)window).DelayedFramePending);
            frames = events.Frames;
            platform.Pump(() => false, 100);
            Assert.AreEqual(frames, events.Frames, "the cancelled request brings no frame");
            window.Close();
        }
    }
}
