using Fuju.Animation;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class WindowDelaysTests
{
    [TestMethod]
    public void DelaysPreemptRearmRescheduleCancelAndClearOnWindowClose()
    {
        using var ui = Harness.Open(() => Stack());
        WindowDelays delays = ui.Host.Delays;
        var sleeperA = new TestSleeper();
        var sleeperB = new TestSleeper();
        long startTicks = delays.Now;

        // Scheduling a 200 ms sleeper sets DelayedFrameAt to now + 200 ms.
        delays.WakeAt(sleeperA, delays.After(TimeSpan.FromMilliseconds(200)));
        Assert.AreEqual(1, delays.SleeperCount);
        Assert.AreEqual(TimeSpan.FromTicks(startTicks) + TimeSpan.FromMilliseconds(200), ui.Window.DelayedFrameAt);

        // An earlier 50 ms sleeper preempts DelayedFrameAt to now + 50 ms.
        delays.WakeAt(sleeperB, delays.After(TimeSpan.FromMilliseconds(50)));
        Assert.AreEqual(2, delays.SleeperCount);
        Assert.AreEqual(TimeSpan.FromTicks(startTicks) + TimeSpan.FromMilliseconds(50), ui.Window.DelayedFrameAt);

        // Advancing 50 ms wakes sleeperB onto the clock and re-arms DelayedFrameAt for sleeperA (~150 ms remaining).
        ui.Window.Wait(TimeSpan.FromMilliseconds(50));
        Assert.AreEqual(1, sleeperB.Ticks, "earlier sleeper woke and ticked once");
        Assert.AreEqual(0, sleeperA.Ticks);
        Assert.AreEqual(1, delays.SleeperCount);
        Assert.AreEqual(TimeSpan.FromTicks(startTicks) + TimeSpan.FromMilliseconds(200), ui.Window.DelayedFrameAt);

        // Rescheduling sleeperA later (400 ms from start) and then cancelling removes it without waking.
        delays.WakeAt(sleeperA, startTicks + TimeSpan.FromMilliseconds(400).Ticks);
        Assert.AreEqual(1, delays.SleeperCount);
        delays.Cancel(sleeperA);
        Assert.AreEqual(0, delays.SleeperCount);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, sleeperA.Ticks);
        ui.Window.RequestFrame();
        ui.Window.Frame();

        // Rescheduling earlier preempts again; closing the window clears all waiting sleepers.
        delays.WakeAt(sleeperA, delays.After(TimeSpan.FromMilliseconds(300)));
        delays.WakeAt(sleeperA, delays.After(TimeSpan.FromMilliseconds(80)));
        Assert.AreEqual(TimeSpan.FromTicks(delays.Now) + TimeSpan.FromMilliseconds(80), ui.Window.DelayedFrameAt);
        Assert.AreEqual(1, delays.SleeperCount);

        ui.Window.Close();
        Assert.AreEqual(0, delays.SleeperCount);
    }

    private sealed class TestSleeper : ISlottedAnimator
    {
        public int ClockSlot { get; set; } = -1;
        public int Ticks { get; private set; }

        public bool Tick(TimeSpan now, bool reduceMotion)
        {
            Ticks++;
            return false;
        }
    }
}
