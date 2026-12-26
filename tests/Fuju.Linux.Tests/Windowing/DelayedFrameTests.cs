using Fuju.Linux.Platform;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>Frame replacement, cancellation and wakeups on the timer shared by Linux windows.</summary>
[TestClass]
public sealed class DelayedFrameTests
{
    [TestMethod]
    public void ALaterRequestReplacesAnEarlierOneAndAWaitingWindowSleeps()
    {
        using Sway server = new();
        (LinuxPlatform platform, IPlatformWindow window, RecordingEvents events) = WaylandWindowTests.Open(server, 200, 150);
        using (platform)
        {
            WaylandWindowTests.DrawAndSettle(platform, window, events);
            platform.Pump(() => false, 30);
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
            window.Close();
        }
    }
}
