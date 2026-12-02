using CounterFixture;
using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;

namespace Fuju.Apple.Tests.EndToEnd;

/// <summary>
/// The counter through the whole stack: <see cref="App.Run"/> on <see cref="ApplePlatform"/>, a real
/// <c>NSWindow</c> with its Metal layer and display link, Core Text, and mouse events handed to the view.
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

    private static Point Center(Node node)
    {
        float x = node.Size.Width / 2, y = node.Size.Height / 2;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    [TestMethod]
    public void TheCounterOpensPresentsFramesTakesAClickAndCloses()
    {
        using var platform = new ApplePlatform();
        MacWindow? window = null;
        WindowHost? host = null;
        Counter? counter = null;
        int framesAtOpen = 0, framesAfterClick = 0, displayLinkCallbacks = 0;
        string? labelAtOpen = null, labelAfterClick = null;
        PixelSize pixelSize = default, hostPixelSize = default, surfaceSize = default;
        float scale = 0;

        int exit = Run(platform,
            (0.3, () =>
            {
                window = MacApplication.Instance.Windows[0];
                host = (WindowHost)window.Events;
                counter = (Counter)host.Root!;
                framesAtOpen = host.RenderedFrames;
                labelAtOpen = ((TextNode)counter.Children[0].Children[0]).Content;
                NativeEvents.Click(window, Center(counter.Children[0].Children[1].Children[1]));
            }),
            (0.6, () =>
            {
                framesAfterClick = host!.RenderedFrames;
                labelAfterClick = ((TextNode)counter!.Children[0].Children[0]).Content;
                displayLinkCallbacks = window!.DisplayLinkCallbacks;
                scale = window.Scale;
                pixelSize = window.PixelSize;
                hostPixelSize = host.PixelSize;
                surfaceSize = ((Fuju.Apple.Metal.MetalRenderer)window.Renderer).Size;

                // What the close button does; the core then closes the window and, it being the last,
                // ends the event loop.
                Msg.Void(window.NativeWindow, ObjC.Sel("performClose:"u8), 0);
            }));

        Assert.AreEqual(0, exit);
        Assert.AreEqual("Clicked 0 times", labelAtOpen);
        Assert.IsTrue(framesAtOpen >= 1, "the first frame was presented");
        Assert.AreEqual(1, counter!.Count);
        Assert.AreEqual("Clicked 1 times", labelAfterClick);
        Assert.IsTrue(framesAfterClick > framesAtOpen, $"the click repainted ({framesAtOpen} -> {framesAfterClick} frames)");
        Assert.IsTrue(displayLinkCallbacks >= framesAfterClick, "frames are paced by the display link");
        Assert.AreEqual(new PixelSize((int)MathF.Round(260 * scale), (int)MathF.Round(140 * scale)), pixelSize);
        Assert.AreEqual(pixelSize, hostPixelSize);
        Assert.AreEqual(pixelSize, surfaceSize, "the platform sized the surface");
        Assert.IsTrue(host!.IsClosed);
        Assert.IsFalse(counter.IsMounted, "the tree was torn down");
        Assert.AreEqual(0, MacApplication.Instance.Windows.Count);
        Assert.IsFalse(MacApplication.Instance.IsRunning);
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
