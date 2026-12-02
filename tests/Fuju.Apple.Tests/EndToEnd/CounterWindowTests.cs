using CounterFixture;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The counter through the whole stack: <see cref="App.Run"/> on <see cref="ApplePlatform"/> with a real
/// <c>NSWindow</c>, ended by the application's quit.
/// </summary>
/// <remarks>
/// Like the window tests, these run the event loop on the process's main thread (see <see cref="MainThread"/>),
/// open one small window that does not activate the application, and close it within a second. They need a
/// logged-in desktop session.
/// </remarks>
[TestClass]
public sealed class CounterWindowTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The sample's counter in a window smaller than the sample's.</summary>
    private sealed class SmallCounterApp : App
    {
        // The test ends by closing the window: on macOS the application would otherwise run on in the Dock.
        protected override bool QuitsWithLastWindow => true;

        protected override Window MainWindow() => Window("Counter", new Size(260, 140), () => new Counter());
    }

    /// <summary>Runs the application on the main thread, with steps at the given times and a watchdog.</summary>
    private static int Run(ApplePlatform platform, params (double Seconds, Action Step)[] steps)
    {
        int exit = -1;
        bool timedOut = false;
        MainThread.Invoke(() =>
        {
            var timers = new List<IDisposable>
            {
                RunLoopTimer.After(10, () =>
                {
                    timedOut = true;
                    platform.Quit();
                }),
            };
            foreach ((double seconds, Action step) in steps)
                timers.Add(RunLoopTimer.After(seconds, step));
            try
            {
                exit = App.Run(new SmallCounterApp(), platform);
            }
            finally
            {
                foreach (IDisposable timer in timers)
                    timer.Dispose();
            }
        }, TestTimeout);
        Assert.IsFalse(timedOut, "the application did not finish before the watchdog fired");
        return exit;
    }

    [TestMethod]
    public void QuittingEndsRunAndClosesTheWindow()
    {
        // Cmd+Q sends -[NSApplication terminate:], which ends the event loop rather than the process.
        using var platform = new ApplePlatform();
        Counter? counter = null;
        int exit = Run(platform,
            (0.3, () =>
            {
                counter = (Counter)((WindowHost)MacApplication.Instance.Windows[0].Events).Root!;
                nint app = Msg.Id(ObjC.Class("NSApplication"u8), ObjC.Sel("sharedApplication"u8));
                Msg.Void(app, ObjC.Sel("terminate:"u8), 0);
            }));

        Assert.AreEqual(0, exit);
        Assert.IsNotNull(counter);
        Assert.IsFalse(counter.IsMounted, "App.Run closed the window that was still open");
        Assert.AreEqual(0, MacApplication.Instance.Windows.Count);
    }
}
