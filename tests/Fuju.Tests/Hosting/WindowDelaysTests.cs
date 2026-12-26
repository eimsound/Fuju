using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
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
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        Assert.AreEqual(0, sleeperA.Ticks, "the original deadline passed without waking");
        delays.Cancel(sleeperA);
        Assert.AreEqual(0, delays.SleeperCount);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, sleeperA.Ticks);

        // Rescheduling earlier preempts again; closing the window clears all waiting sleepers.
        delays.WakeAt(sleeperA, delays.After(TimeSpan.FromMilliseconds(300)));
        delays.WakeAt(sleeperA, delays.After(TimeSpan.FromMilliseconds(80)));
        Assert.AreEqual(TimeSpan.FromTicks(delays.Now) + TimeSpan.FromMilliseconds(80), ui.Window.DelayedFrameAt);
        Assert.AreEqual(1, delays.SleeperCount);

        ui.Window.Close();
        Assert.AreEqual(0, delays.SleeperCount);
    }

    [TestMethod]
    public void AWaitAskedForAgainAsAFrameStartsCountsFromThatFrameWhereThePlatformHasNoClock()
    {
        // Every real platform leaves the frame clock to the core (IPlatformWindow.FrameClockNow is null). A frame after a
        // long stillness wakes the delays before the clock advances; a wait not yet due asks for its frame again then,
        // counted from this frame's timestamp, not from the last frame's: a tooltip's 800 ms became seconds.
        using var platform = new ClocklessPlatform();
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(200, 100), () => Stack()));
        TestWindow inner = platform.Inner.Windows[0];
        inner.Settle();
        WindowDelays delays = host.Delays;
        var sleeper = new TestSleeper();

        TimeSpan still = TimeSpan.FromSeconds(10);
        TimeSpan wait = TimeSpan.FromMilliseconds(800);
        TimeSpan frame = inner.Now + still;
        delays.WakeAt(sleeper, (frame + wait).Ticks); // As an input at that moment asks, on a clock that runs.
        inner.RequestFrame();
        inner.Frame(still);
        Assert.AreEqual(0, sleeper.Ticks);
        Assert.IsLessThanOrEqualTo(wait, platform.Window!.LastDelay, "counted from the frame, not from the one 10 s before");
        host.Close();
    }

    /// <summary>The test platform, its windows leaving the frame clock to the core as a real platform's do.</summary>
    private sealed class ClocklessPlatform : IPlatform, IDisposable
    {
        public TestPlatform Inner { get; } = new();

        public ClocklessWindow? Window { get; private set; }

        public ITextSystem TextSystem => Inner.TextSystem;

        public IClipboard? Clipboard => Inner.Clipboard;

        public KeyModifiers PrimaryModifier => Inner.PrimaryModifier;

        public SystemAppearance Appearance => Inner.Appearance;

        public IPlatformWindow CreateWindow(in WindowOptions options, IWindowEvents events) =>
            Window = new ClocklessWindow((TestWindow)Inner.CreateWindow(options, events));

        public void Run(Action onReady) => Inner.Run(onReady);

        public void Quit() => Inner.Quit();

        public void Post(Action action) => Inner.Post(action);

        public void ObserveAppearance(Action? changed) => Inner.ObserveAppearance(changed);

        public void Dispose() => Inner.Dispose();
    }

    /// <summary>A test window without <see cref="IPlatformWindow.FrameClockNow"/>, recording the delayed frames asked of it.</summary>
    private sealed class ClocklessWindow(TestWindow inner) : IPlatformWindow
    {
        public TimeSpan LastDelay { get; private set; }

        public Size Size => inner.Size;

        public float Scale => inner.Scale;

        public PixelSize PixelSize => inner.PixelSize;

        public IRenderer Renderer => inner.Renderer;

        public bool IsFocused => inner.IsFocused;

        public void RequestFrame() => inner.RequestFrame();

        public void RequestFrameAfter(TimeSpan delay) => LastDelay = delay;

        public void Close() => inner.Close();

        public void Dispose() => inner.Dispose();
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
