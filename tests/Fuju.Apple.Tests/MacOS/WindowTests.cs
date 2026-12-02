using Fuju.Apple.Interop;
using Fuju.Apple.MacOS;
using Fuju.Apple.Tests.Support;
using Fuju.Apple.Typography;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;

namespace Fuju.Apple.Tests.MacOS;

/// <summary>
/// Windows, frame pacing, input translation and the event loop, exercised for real on the main thread.
/// </summary>
/// <remarks>
/// Each test runs <see cref="ApplePlatform.Run"/> inside <see cref="MainThread.Invoke"/>, opens one
/// small window that does not activate the application, and closes it again; a watchdog quits the
/// loop if something hangs. These tests need a logged-in desktop session (a display), as every
/// AppKit window does.
/// </remarks>
[TestClass]
public sealed unsafe class WindowTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);
    private const double WatchdogSeconds = 10;

    public TestContext TestContext { get; set; } = null!;

    private sealed class Recorder : IWindowEvents
    {
        public readonly List<TimeSpan> Frames = [];
        public readonly List<(Size Size, float Scale)> Resizes = [];
        public readonly List<PointerEvent> Pointers = [];
        public int CloseRequests;
        public int Closed;
        public Action<TimeSpan>? Frame;
        public Action? CloseRequested;

        public void OnFrame(TimeSpan timestamp)
        {
            Frames.Add(timestamp);
            Frame?.Invoke(timestamp);
        }

        public Action? Resized;

        public void OnResize(Size size, float scale)
        {
            Resizes.Add((size, scale));
            Resized?.Invoke();
        }

        public void OnPointer(in PointerEvent pointerEvent) => Pointers.Add(pointerEvent);

        public void OnCloseRequested()
        {
            CloseRequests++;
            CloseRequested?.Invoke();
        }

        public void OnClosed() => Closed++;
    }

    /// <summary>Runs the platform's event loop on the main thread with a watchdog.</summary>
    private static void RunOnMainThread(ApplePlatform platform, Action onReady)
    {
        bool timedOut = false;
        MainThread.Invoke(() =>
        {
            IDisposable? watchdog = null;
            try
            {
                platform.Run(() =>
                {
                    watchdog = RunLoopTimer.After(WatchdogSeconds, () =>
                    {
                        timedOut = true;
                        platform.Quit();
                    });
                    onReady();
                });
            }
            finally
            {
                watchdog?.Dispose();
            }
        }, TestTimeout);
        Assert.IsFalse(timedOut, "the event loop did not finish before the watchdog fired");
    }

    private static WindowOptions SmallWindow => new("Fuju test", new Size(160, 100));

    private static void DrawSomething(IPlatformWindow window, Scene scene)
    {
        scene.Clear();
        scene.Add(new Quad
        {
            Bounds = new Rect(10, 10, 60, 40),
            Background = new Color(0.2f, 0.5f, 0.9f, 1),
            CornerRadii = new CornerRadii(8),
        });
        scene.Finish();
        window.Renderer.Render(scene, new Color(0.1f, 0.1f, 0.1f, 1));
    }

    [TestMethod]
    public void FramesArriveOncePerRequestAtTheDisplayRate()
    {
        const int frameCount = 120;
        ApplePlatform platform = new();
        Recorder events = new();
        Scene scene = new();
        IPlatformWindow? window = null;

        RunOnMainThread(platform, () =>
        {
            window = platform.CreateWindow(SmallWindow, events);
            events.Frame = _ =>
            {
                DrawSomething(window, scene);
                if (events.Frames.Count < frameCount)
                    window.RequestFrame();
                else
                    window.Close();
            };
            window.RequestFrame();
        });
        window!.Dispose();

        Assert.AreEqual(frameCount, events.Frames.Count);
        Assert.AreEqual(1, events.Closed, "OnClosed once");
        Assert.AreEqual(0, events.CloseRequests);

        List<double> intervals = [];
        for (int i = 1; i < events.Frames.Count; i++)
        {
            double ms = (events.Frames[i] - events.Frames[i - 1]).TotalMilliseconds;
            Assert.IsTrue(ms > 0, "timestamps increase");
            intervals.Add(ms);
        }
        intervals.Sort();
        double median = intervals[intervals.Count / 2];
        TestContext.WriteLine("Frame intervals over " + intervals.Count + ": min " + intervals[0].ToString("F2") + " ms, median " +
            median.ToString("F2") + " ms, p95 " + intervals[intervals.Count * 95 / 100].ToString("F2") + " ms, max " + intervals[^1].ToString("F2") + " ms");
        Assert.IsTrue(median > 4 && median < 34, "the median interval is one display refresh (" + median + " ms)");
    }

    [TestMethod]
    public void RepeatedRequestsGiveOneFrameAndAnIdleWindowGetsNoCallbacks()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        MacWindow? window = null;
        int callbacksAfterFrame = -1;
        int callbacksLater = -1;

        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(SmallWindow, events);
            window.RequestFrame();
            window.RequestFrame();
            window.RequestFrame();
            RunLoopTimer.After(0.15, () => callbacksAfterFrame = window.DisplayLinkCallbacks);
            RunLoopTimer.After(0.45, () =>
            {
                callbacksLater = window.DisplayLinkCallbacks;
                window.Close();
            });
        });
        window!.Dispose();

        Assert.AreEqual(1, events.Frames.Count, "three requests before the refresh give one frame");
        Assert.AreEqual(1, callbacksAfterFrame, "the display link paused in the callback that delivered the frame");
        Assert.AreEqual(callbacksAfterFrame, callbacksLater, "no display-link callbacks while idle");
    }

    [TestMethod]
    public void ADelayedFrameComesNoEarlierThanItsDelayAndNothingRunsWhileItWaits()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        MacWindow? window = null;
        double asked = 0;
        int callbacksWhileWaiting = -1, framesWhileWaiting = -1;

        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(SmallWindow, events);
            asked = QuartzCore.CACurrentMediaTime();
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(250));
            RunLoopTimer.After(0.2, () =>
            {
                callbacksWhileWaiting = window.DisplayLinkCallbacks;
                framesWhileWaiting = events.Frames.Count;
            });
            RunLoopTimer.After(0.6, () => window.Close());
        });
        window!.Dispose();

        Assert.AreEqual(0, callbacksWhileWaiting, "no display-link callbacks while waiting");
        Assert.AreEqual(0, framesWhileWaiting);
        Assert.AreEqual(1, events.Frames.Count, "one frame after the delay");
        Assert.AreEqual(1, window.DelayTimerFirings);
        Assert.IsGreaterThanOrEqualTo(0.25, events.Frames[0].TotalSeconds - asked, "no earlier than the delay, on the frames' clock");
    }

    [TestMethod]
    public void ALaterDelayedRequestReplacesThePendingOneAndClosingWithOnePendingIsSafe()
    {
        ApplePlatform platform = new();
        Recorder events = new(), other = new();
        MacWindow? window = null, closing = null;
        int framesSoon = -1;

        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(SmallWindow, events);
            closing = (MacWindow)platform.CreateWindow(SmallWindow, other);
            window.RequestFrameAfter(TimeSpan.FromSeconds(1));
            window.RequestFrameAfter(TimeSpan.FromMilliseconds(100)); // Replaces the first.
            closing.RequestFrameAfter(TimeSpan.FromMilliseconds(100));
            closing.Close();
            RunLoopTimer.After(0.4, () => framesSoon = events.Frames.Count);
            RunLoopTimer.After(1.4, () => window.Close());
        });
        window!.Dispose();
        closing!.Dispose();

        Assert.AreEqual(1, framesSoon, "the second request's frame");
        Assert.AreEqual(1, events.Frames.Count, "and no frame for the first, which it replaced");
        Assert.AreEqual(0, other.Frames.Count, "a closed window's timer never fires");
        Assert.AreEqual(0, closing.DelayTimerFirings);
    }

    [TestMethod]
    public void TheCloseButtonOnlyRequestsAClose()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        MacWindow? window = null;
        bool visibleAfterRequest = false;
        int closedBeforeClose = -1;

        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(SmallWindow, events);
            Msg.Void(window.NativeWindow, ObjC.Sel("performClose:"u8), 0); // What the close button does.
            visibleAfterRequest = Msg.Bool(window.NativeWindow, ObjC.Sel("isVisible"u8)) != 0;
            closedBeforeClose = events.Closed;
            window.Close();
            Assert.AreEqual(1, events.Closed, "OnClosed has fired when Close returns");
        });
        window!.Dispose();

        Assert.AreEqual(1, events.CloseRequests);
        Assert.IsTrue(visibleAfterRequest, "the window stays open after the close request");
        Assert.AreEqual(0, closedBeforeClose);
        Assert.AreEqual(1, events.Closed);
    }

    [TestMethod]
    public void ClosingAndDisposingFromTheCloseRequestIsSafe()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        IPlatformWindow? window = null;

        RunOnMainThread(platform, () =>
        {
            window = platform.CreateWindow(SmallWindow, events);
            events.CloseRequested = () => window.Dispose();
            Msg.Void(((MacWindow)window).NativeWindow, ObjC.Sel("performClose:"u8), 0);
        });

        Assert.AreEqual(1, events.CloseRequests);
        Assert.AreEqual(1, events.Closed);
        window!.RequestFrame(); // Ignored once closed.
    }

    private static nint MouseEvent(nuint type, double x, double y, nint windowNumber) => NativeEvents.Mouse(type, x, y, windowNumber);

    private static nint ExitEvent(double x, double y, nint windowNumber) => NativeEvents.Exit(x, y, windowNumber);

    [TestMethod]
    public void MouseEventsBecomePointerEventsInTopLeftLogicalCoordinates()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        MacWindow? window = null;

        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 100)), events);
            nint number = (nint)Msg.Int(window.NativeWindow, ObjC.Sel("windowNumber"u8));
            nint view = window.NativeView;

            // Window coordinates have their origin at the bottom-left of the content; (50, 70) is
            // 30 points below the top. The handlers are called directly: sending the events through
            // the window would make it key and activate the application.
            void Deliver(ReadOnlySpan<byte> selector, nuint type, double x, double y) =>
                Msg.Void(view, ObjC.Sel(selector), MouseEvent(type, x, y, number));

            Deliver("mouseMoved:"u8, 5, 10, 90);
            Deliver("mouseDown:"u8, 1, 50, 70);
            Deliver("mouseDragged:"u8, 6, 60.5, 65);
            Deliver("mouseUp:"u8, 2, 61, 64);
            Deliver("rightMouseDown:"u8, 3, 20, 20);
            Deliver("rightMouseUp:"u8, 4, 20, 20);
            Msg.Void(view, ObjC.Sel("mouseExited:"u8), ExitEvent(250, 50, number));
            window.Close();
        });
        window!.Dispose();

        PointerEvent[] expected =
        [
            new(PointerEventKind.Move, new Point(10, 10), PointerButton.None),
            new(PointerEventKind.Down, new Point(50, 30), PointerButton.Primary) { ClickCount = 1 },
            new(PointerEventKind.Move, new Point(60.5f, 35), PointerButton.None),
            new(PointerEventKind.Up, new Point(61, 36), PointerButton.Primary) { ClickCount = 1 },
            new(PointerEventKind.Down, new Point(20, 80), PointerButton.Secondary) { ClickCount = 1 },
            new(PointerEventKind.Up, new Point(20, 80), PointerButton.Secondary) { ClickCount = 1 },
            new(PointerEventKind.Leave, new Point(250, 50), PointerButton.None),
        ];
        CollectionAssert.AreEqual(expected, events.Pointers);
    }

    [TestMethod]
    public void ResizingReportsLogicalSizeAndScaleAndResizesTheSurface()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        MacWindow? window = null;
        Size initialSize = default;
        float scale = 0;
        double backingScale = 0;
        PixelSize initialPixels = default, pixelsWhenReported = default, surfaceWhenReported = default;

        RunOnMainThread(platform, () =>
        {
            window = (MacWindow)platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 100)), events);
            events.Resized = () =>
            {
                pixelsWhenReported = window.PixelSize;
                surfaceWhenReported = ((Fuju.Apple.Metal.MetalRenderer)window.Renderer).Size;
            };
            initialSize = window.Size;
            initialPixels = window.PixelSize;
            scale = window.Scale;
            backingScale = Msg.Double(window.NativeWindow, ObjC.Sel("backingScaleFactor"u8));
            Msg.Void(window.NativeWindow, ObjC.Sel("setContentSize:"u8), new CGSize(240, 130));
            window.Close();
        });
        window!.Dispose();

        Assert.AreEqual(new Size(200, 100), initialSize);
        Assert.AreEqual((float)backingScale, scale);
        Assert.IsTrue(scale >= 1);
        Assert.AreEqual(1, events.Resizes.Count);
        Assert.AreEqual(new Size(240, 130), events.Resizes[0].Size);
        Assert.AreEqual(scale, events.Resizes[0].Scale);
        var expected = new PixelSize((int)(240 * scale), (int)(130 * scale));
        Assert.AreEqual(new PixelSize((int)(200 * scale), (int)(100 * scale)), initialPixels);
        Assert.AreEqual(expected, pixelsWhenReported, "the window's pixel size is updated before OnResize");
        Assert.AreEqual(expected, surfaceWhenReported, "the surface is resized before OnResize");
        Assert.AreEqual(expected, ((Fuju.Apple.Metal.MetalRenderer)window.Renderer).Size);
    }

    [TestMethod]
    public void AnExceptionInACallbackStopsTheLoopAndIsRethrownByRun()
    {
        ApplePlatform platform = new();
        Recorder events = new();
        IPlatformWindow? window = null;

        InvalidOperationException thrown = Assert.ThrowsExactly<InvalidOperationException>(() =>
            RunOnMainThread(platform, () =>
            {
                window = platform.CreateWindow(SmallWindow, events);
                events.Frame = _ => throw new InvalidOperationException("thrown in OnFrame");
                window.RequestFrame();
            }));
        Assert.AreEqual("thrown in OnFrame", thrown.Message);
        // The original stack trace, from the display-link callback, is preserved. (The recorder's own
        // frame may be inlined away under Native AOT.)
        StringAssert.Contains(thrown.StackTrace, nameof(MacWindow.OnDisplayLink));

        MainThread.Invoke(() => window!.Dispose(), TestTimeout);
        Assert.AreEqual(1, events.Closed);

        // The platform is usable again afterwards.
        RunOnMainThread(platform, platform.Quit);
    }

    [TestMethod]
    public void AnExceptionInOnReadyIsRethrownByRun()
    {
        ApplePlatform platform = new();
        Assert.ThrowsExactly<FormatException>(() =>
            RunOnMainThread(platform, () => throw new FormatException("thrown in onReady")));
    }

    [TestMethod]
    public void QuitFromACallbackEndsRun()
    {
        ApplePlatform platform = new();
        int ready = 0;
        RunOnMainThread(platform, () =>
        {
            ready++;
            platform.Quit();
        });
        RunOnMainThread(platform, () =>
        {
            ready++;
            RunLoopTimer.After(0.05, platform.Quit);
        });
        Assert.AreEqual(2, ready);
    }

    [TestMethod]
    public void TerminateEndsRunAndLeavesTheProcessAndWindowsAlive()
    {
        // Cmd+Q sends -[NSApplication terminate:]; so do the Dock and the system at log-out.
        ApplePlatform platform = new();
        Recorder events = new();
        IPlatformWindow? window = null;
        RunOnMainThread(platform, () =>
        {
            window = platform.CreateWindow(SmallWindow, events);
            nint app = Msg.Id(ObjC.Class("NSApplication"u8), ObjC.Sel("sharedApplication"u8));
            RunLoopTimer.After(0.05, () => Msg.Void(app, ObjC.Sel("terminate:"u8), 0));
        });

        // Still running: Run returned and the window is still open until its owner closes it.
        Assert.AreEqual(0, events.Closed);
        MainThread.Invoke(() => window!.Dispose(), TestTimeout);
        Assert.AreEqual(1, events.Closed);
    }

    [TestMethod]
    public void PostedActionsRunOnTheUiThreadInOrder()
    {
        const int perThread = 500;
        ApplePlatform platform = new();
        List<int> order = [];
        bool allOnMainThread = true;
        bool ranInline = false;
        int finishedThreads = 0;

        RunOnMainThread(platform, () =>
        {
            // From the UI thread: deferred, never inline.
            platform.Post(() => ranInline = false);
            ranInline = true;

            // From two background threads: each thread's actions keep their order.
            for (int t = 0; t < 2; t++)
            {
                int thread = t;
                new Thread(() =>
                {
                    for (int i = 0; i < perThread; i++)
                    {
                        int value = thread * perThread + i;
                        platform.Post(() =>
                        {
                            allOnMainThread &= LibSystem.IsMainThread;
                            order.Add(value);
                        });
                    }
                    platform.Post(() =>
                    {
                        if (++finishedThreads == 2)
                            platform.Quit();
                    });
                }).Start();
            }
        });

        Assert.IsFalse(ranInline, "the action posted from the UI thread ran after Post returned");
        Assert.IsTrue(allOnMainThread);
        Assert.AreEqual(2 * perThread, order.Count);
        for (int t = 0; t < 2; t++)
        {
            int previous = -1;
            foreach (int value in order)
            {
                if (value / perThread != t)
                    continue;
                Assert.IsTrue(value > previous, "actions from one thread run in the order they were posted");
                previous = value;
            }
        }
    }

    [TestMethod]
    public void ActionsPostedFromTheUiThreadRunInOrder()
    {
        ApplePlatform platform = new();
        List<int> order = [];
        RunOnMainThread(platform, () =>
        {
            for (int i = 0; i < 100; i++)
            {
                int value = i;
                platform.Post(() => order.Add(value));
            }
            platform.Post(platform.Quit);
        });
        CollectionAssert.AreEqual(Enumerable.Range(0, 100).ToList(), order);
    }

    [TestMethod]
    public void AnExceptionInAPostedActionIsRethrownByRun()
    {
        ApplePlatform platform = new();
        Assert.ThrowsExactly<ArithmeticException>(() =>
            RunOnMainThread(platform, () =>
                new Thread(() => platform.Post(() => throw new ArithmeticException("posted"))).Start()));
        Assert.ThrowsExactly<ArgumentNullException>(() => platform.Post(null!));
    }

    [TestMethod]
    public void PlatformEntryPointsRequireTheMainThread()
    {
        ApplePlatform platform = new();
        Assert.ThrowsExactly<InvalidOperationException>(() => platform.Run(() => { }));
        Assert.ThrowsExactly<InvalidOperationException>(() => platform.CreateWindow(SmallWindow, new Recorder()));
    }

    private sealed class FakeTextSystem : ITextSystem
    {
        public FontId ResolveFont(in FontDescriptor descriptor) => default;

        public FontMetrics GetFontMetrics(FontId font, float size) => default;

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) => output.EndRun(0);

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX) => default;
    }

    [TestMethod]
    public void TheTextSystemIsTheOneGivenToTheConstructor()
    {
        FakeTextSystem text = new();
        using ApplePlatform platform = new(text);
        Assert.AreSame(text, platform.TextSystem);
    }

    [TestMethod]
    public void WithoutATextSystemThePlatformOwnsACoreTextSystem()
    {
        ApplePlatform platform = new();
        ITextSystem text = platform.TextSystem;
        Assert.IsInstanceOfType<CoreTextSystem>(text);
        Assert.AreSame(text, platform.TextSystem, "created once");
        var glyphs = new GlyphBuffer();
        text.ShapeRun("Hi", new ShapingRun(0, 2, text.ResolveFont(default), 14, 0), glyphs);
        Assert.AreEqual(2, glyphs.Count);

        platform.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ShapeRun("Hi", new ShapingRun(0, 2, default, 14, 0), glyphs), "disposed with the platform");
        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = platform.TextSystem);
        platform.Dispose(); // Idempotent.
    }
}
