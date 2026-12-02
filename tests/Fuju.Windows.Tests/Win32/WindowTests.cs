using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// Windows, frame pacing, input translation and closing, exercised on the real message loop.
/// </summary>
/// <remarks>
/// Each test runs <see cref="WindowsPlatform.Run"/> on a thread of its own (<see cref="UiThread"/>), opens one
/// small window that does not take the focus, and closes it again; a watchdog quits the loop if something
/// hangs. Windows need the interactive desktop session: in session 0 these tests are inconclusive.
/// </remarks>
[TestClass]
public sealed unsafe class WindowTests
{
    public TestContext TestContext { get; set; } = null!;

    internal static WindowOptions SmallWindow => new("Fuju test", new Size(160, 100)) { ShowInactive = true };

    internal static void DrawSomething(IPlatformWindow window, Scene scene)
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
        InteractiveSession.Require();
        const int frameCount = 240;
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Scene scene = new();
            IPlatformWindow? window = null;
            Loop.Run(platform, () =>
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
        });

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
        string statistics = Statistics.Describe(intervals);
        TestContext.WriteLine("Frame intervals over " + intervals.Count + ": " + statistics);
        double median = Statistics.Percentile(intervals, 50);
        Assert.IsTrue(median > 4 && median < 34, "the median interval is one display refresh (" + median + " ms)");
    }

    [TestMethod]
    public void RepeatedRequestsGiveOneFrameAndAnIdleWindowGetsNoCallbacks()
    {
        InteractiveSession.Require();
        Recorder events = new();
        int ticksAfterFrame = -1, ticksLater = -1, handledAfterFrame = -1, handledLater = -1;
        long idleCycles = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            long cyclesBefore = 0;
            Timer? first = null, second = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, events);
                window.RequestFrame();
                window.RequestFrame();
                window.RequestFrame();
                first = Loop.After(platform, 150, () =>
                {
                    ticksAfterFrame = platform.Pacer!.Ticks;
                    handledAfterFrame = platform.TicksHandled;
                    cyclesBefore = Cpu.ProcessCycles();
                });
                second = Loop.After(platform, 650, () =>
                {
                    idleCycles = Cpu.ProcessCycles() - cyclesBefore;
                    ticksLater = platform.Pacer!.Ticks;
                    handledLater = platform.TicksHandled;
                    window.Close();
                });
            });
            first?.Dispose();
            second?.Dispose();
            window!.Dispose();
        });

        Assert.AreEqual(1, events.Frames.Count, "three requests before the refresh give one frame");
        Assert.AreEqual(1, ticksAfterFrame, "the pacer posted one tick");
        Assert.AreEqual(1, handledAfterFrame, "the UI thread handled one tick");
        Assert.AreEqual(ticksAfterFrame, ticksLater, "no ticks while idle");
        Assert.AreEqual(handledAfterFrame, handledLater, "nothing handled while idle");
        TestContext.WriteLine("CPU cycles of the whole test process over 500 ms with an idle window: " + idleCycles);
    }

    [TestMethod]
    public void ADelayedFrameComesNoEarlierThanItsDelayAndNothingRunsWhileItWaits()
    {
        InteractiveSession.Require();
        Recorder events = new();
        int ticksWhileWaiting = -1, framesWhileWaiting = -1, firings = -1;
        double firstFrameMs = -1;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Timer? check = null, close = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            events.Frame = _ => firstFrameMs = firstFrameMs < 0 ? clock.Elapsed.TotalMilliseconds : firstFrameMs;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, events);
                clock.Restart();
                window.RequestFrameAfter(TimeSpan.FromMilliseconds(250));
                check = Loop.After(platform, 200, () =>
                {
                    ticksWhileWaiting = platform.Pacer?.Ticks ?? 0;
                    framesWhileWaiting = events.Frames.Count;
                });
                close = Loop.After(platform, 700, () =>
                {
                    firings = window.DelayTimerFirings;
                    window.Close();
                });
            });
            check?.Dispose();
            close?.Dispose();
            window!.Dispose();
        });

        Assert.AreEqual(0, ticksWhileWaiting, "the pacer is not woken while the window waits");
        Assert.AreEqual(0, framesWhileWaiting);
        Assert.AreEqual(1, events.Frames.Count, "one frame after the delay");
        Assert.AreEqual(1, firings);
        Assert.IsGreaterThanOrEqualTo(250, firstFrameMs, "no earlier than the delay");
    }

    [TestMethod]
    public void ALaterDelayedRequestReplacesThePendingOneAndClosingWithOnePendingIsSafe()
    {
        InteractiveSession.Require();
        Recorder events = new(), other = new();
        int framesSoon = -1, closedFirings = -1;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null, closing = null;
            Timer? check = null, close = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, events);
                closing = (Win32Window)platform.CreateWindow(SmallWindow, other);
                window.RequestFrameAfter(TimeSpan.FromSeconds(1));
                window.RequestFrameAfter(TimeSpan.FromMilliseconds(100)); // Replaces the first.
                closing.RequestFrameAfter(TimeSpan.FromMilliseconds(100));
                closing.Close();
                check = Loop.After(platform, 400, () => framesSoon = events.Frames.Count);
                close = Loop.After(platform, 1400, () =>
                {
                    closedFirings = closing.DelayTimerFirings;
                    window.Close();
                });
            });
            check?.Dispose();
            close?.Dispose();
            window!.Dispose();
            closing!.Dispose();
        });

        Assert.AreEqual(1, framesSoon, "the second request's frame");
        Assert.AreEqual(1, events.Frames.Count, "and no frame for the first, which it replaced");
        Assert.AreEqual(0, other.Frames.Count, "a closed window's timer never fires");
        Assert.AreEqual(0, closedFirings);
    }

    [TestMethod]
    public void TheCloseButtonOnlyRequestsAClose()
    {
        InteractiveSession.Require();
        Recorder events = new();
        bool visibleAfterRequest = false, existsAfterClose = true;
        int closedBeforeClose = -1, closedWhenCloseReturned = -1;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, events);
                nint handle = window.NativeWindow;
                // What the close button and Alt+F4 do.
                NativeWindows.SendMessageW(handle, NativeWindows.WM_SYSCOMMAND, NativeWindows.SC_CLOSE, 0);
                visibleAfterRequest = NativeWindows.IsWindowVisible(handle) != 0;
                closedBeforeClose = events.Closed;
                window.Close();
                closedWhenCloseReturned = events.Closed;
                existsAfterClose = NativeWindows.IsWindow(handle) != 0;
            });
            window!.Dispose();
        });

        Assert.AreEqual(1, events.CloseRequests);
        Assert.IsTrue(visibleAfterRequest, "the window stays open after the close request");
        Assert.AreEqual(0, closedBeforeClose);
        Assert.AreEqual(1, closedWhenCloseReturned, "OnClosed has fired when Close returns");
        Assert.IsFalse(existsAfterClose, "the native window is gone");
        Assert.AreEqual(1, events.Closed);
    }

    [TestMethod]
    public void ClosingAndDisposingFromTheCloseRequestIsSafe()
    {
        InteractiveSession.Require();
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            Loop.Run(platform, () =>
            {
                window = platform.CreateWindow(SmallWindow, events);
                events.CloseRequested = () => window.Dispose();
                NativeWindows.SendMessageW(((Win32Window)window).NativeWindow, NativeWindows.WM_SYSCOMMAND, NativeWindows.SC_CLOSE, 0);
            });
            window!.RequestFrame(); // Ignored once closed.
            window.Dispose();
        });

        Assert.AreEqual(1, events.CloseRequests);
        Assert.AreEqual(1, events.Closed);
    }

    [TestMethod]
    public void ClosingTheLastWindowEndsRunAndQuitLeavesWindowsOpen()
    {
        InteractiveSession.Require();
        Recorder first = new();
        Recorder second = new();
        int openWhenRunReturned = -1;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? a = null, b = null;
            Loop.Run(platform, () =>
            {
                a = platform.CreateWindow(SmallWindow, first);
                b = platform.CreateWindow(SmallWindow, second);
                platform.Post(platform.Quit);
            });
            openWhenRunReturned = platform.Windows.Count;

            // Run again: closing one window keeps the loop going, closing the last one ends it.
            Loop.Run(platform, () =>
            {
                a!.Close();
                platform.Post(() => b!.Close());
            });
            a!.Dispose();
            b!.Dispose();
        });

        Assert.AreEqual(2, openWhenRunReturned, "Quit leaves windows open");
        Assert.AreEqual(1, first.Closed);
        Assert.AreEqual(1, second.Closed);
    }

    [TestMethod]
    public void MouseMessagesBecomePointerEventsInTopLeftLogicalCoordinates()
    {
        InteractiveSession.Require();
        Recorder events = new();
        List<PointerEvent> synthetic = [];
        float scale = 0;
        nint captureWhilePressed = 0, captureAfterRelease = -1, captureWhileTwoHeld = 0, captureAfterBoth = -1;
        nint handle = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 100)) { ShowInactive = true }, events);
                handle = window.NativeWindow;
                scale = window.Scale;

                // Delivered straight to the window procedure without pumping in between, so that real mouse
                // input, which is posted, cannot interleave.
                int start = events.Pointers.Count;
                NativeWindows.SendMessageW(handle, NativeWindows.WM_MOUSEMOVE, 0, NativeWindows.Position(15, 15));
                NativeWindows.SendMessageW(handle, NativeWindows.WM_LBUTTONDOWN, NativeWindows.MK_LBUTTON, NativeWindows.Position(75, 45));
                captureWhilePressed = NativeWindows.GetCapture();
                NativeWindows.SendMessageW(handle, NativeWindows.WM_MOUSEMOVE, NativeWindows.MK_LBUTTON, NativeWindows.Position(-30, 400));
                NativeWindows.SendMessageW(handle, NativeWindows.WM_LBUTTONUP, 0, NativeWindows.Position(-30, 400));
                captureAfterRelease = NativeWindows.GetCapture();
                NativeWindows.SendMessageW(handle, NativeWindows.WM_RBUTTONDOWN, NativeWindows.MK_RBUTTON, NativeWindows.Position(30, 30));
                NativeWindows.SendMessageW(handle, NativeWindows.WM_MBUTTONDOWN, NativeWindows.MK_RBUTTON | NativeWindows.MK_MBUTTON, NativeWindows.Position(30, 30));
                NativeWindows.SendMessageW(handle, NativeWindows.WM_RBUTTONUP, NativeWindows.MK_MBUTTON, NativeWindows.Position(30, 30));
                captureWhileTwoHeld = NativeWindows.GetCapture();
                NativeWindows.SendMessageW(handle, NativeWindows.WM_MBUTTONUP, 0, NativeWindows.Position(31, 32));
                captureAfterBoth = NativeWindows.GetCapture();
                NativeWindows.SendMessageW(handle, NativeWindows.WM_MOUSELEAVE, 0, 0);
                for (int i = start; i < events.Pointers.Count; i++)
                    synthetic.Add(events.Pointers[i]);
                window.Close();
            });
            window!.Dispose();
        });

        PointerEvent[] expected =
        [
            new(PointerEventKind.Move, new Point(15 / scale, 15 / scale), PointerButton.None),
            new(PointerEventKind.Down, new Point(75 / scale, 45 / scale), PointerButton.Primary) { ClickCount = 1 },
            new(PointerEventKind.Move, new Point(-30 / scale, 400 / scale), PointerButton.None),
            new(PointerEventKind.Up, new Point(-30 / scale, 400 / scale), PointerButton.Primary) { ClickCount = 1 },
            new(PointerEventKind.Down, new Point(30 / scale, 30 / scale), PointerButton.Secondary) { ClickCount = 1 },
            new(PointerEventKind.Down, new Point(30 / scale, 30 / scale), PointerButton.Middle) { ClickCount = 1 },
            new(PointerEventKind.Up, new Point(30 / scale, 30 / scale), PointerButton.Secondary) { ClickCount = 1 },
            new(PointerEventKind.Up, new Point(31 / scale, 32 / scale), PointerButton.Middle) { ClickCount = 1 },
        ];
        // The lock states are whatever the test thread's key state holds.
        List<PointerEvent> withoutLocks = synthetic.ConvertAll(e => e with { Modifiers = e.Modifiers & ~(KeyModifiers.CapsLock | KeyModifiers.NumLock) });
        Assert.HasCount(expected.Length + 1, synthetic);
        CollectionAssert.AreEqual(expected, withoutLocks.GetRange(0, expected.Length));
        Assert.AreEqual(PointerEventKind.Leave, synthetic[^1].Kind);
        Assert.AreEqual(handle, captureWhilePressed, "the window captures the mouse while a button is held");
        Assert.AreEqual((nint)0, captureAfterRelease, "and releases it with the button");
        Assert.AreEqual(handle, captureWhileTwoHeld, "the capture lasts until the last button is released");
        Assert.AreEqual((nint)0, captureAfterBoth);
    }

    [TestMethod]
    public void ResizingReportsLogicalSizeAndScaleAndResizesTheSurface()
    {
        InteractiveSession.Require();
        Recorder events = new();
        Size initialSize = default;
        float scale = 0;
        uint dpi = 0;
        PixelSize initialPixels = default, clientPixels = default, pixelsWhenReported = default, surfaceWhenReported = default, surfaceAfter = default;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(new WindowOptions("Fuju test", new Size(200, 100)) { ShowInactive = true }, events);
                events.Resized = () =>
                {
                    pixelsWhenReported = window.PixelSize;
                    surfaceWhenReported = ((D3D11Renderer)window.Renderer).Size;
                };
                initialSize = window.Size;
                initialPixels = window.PixelSize;
                clientPixels = NativeWindows.ClientSize(window.NativeWindow);
                scale = window.Scale;
                dpi = NativeWindows.GetDpiForWindow(window.NativeWindow);
                NativeWindows.SetClientSize(window.NativeWindow, (int)MathF.Round(240 * scale), (int)MathF.Round(130 * scale));
                surfaceAfter = ((D3D11Renderer)window.Renderer).Size;
                window.Close();
            });
            window!.Dispose();
        });

        Assert.AreEqual(dpi / 96f, scale, "the scale is the window's DPI over 96");
        PixelSize expectedInitial = new((int)MathF.Round(200 * scale), (int)MathF.Round(100 * scale));
        Assert.AreEqual(expectedInitial, initialPixels, "created with round(size × scale) device pixels");
        Assert.AreEqual(clientPixels, initialPixels, "the pixel size is the client rectangle");
        Assert.AreEqual(new Size(initialPixels.Width / scale, initialPixels.Height / scale), initialSize);

        Assert.HasCount(1, events.Resizes);
        PixelSize expected = new((int)MathF.Round(240 * scale), (int)MathF.Round(130 * scale));
        Assert.AreEqual(new Size(expected.Width / scale, expected.Height / scale), events.Resizes[0].Size);
        Assert.AreEqual(scale, events.Resizes[0].Scale);
        Assert.AreEqual(expected, pixelsWhenReported, "the window's pixel size is updated before OnResize");
        Assert.AreEqual(expected, surfaceWhenReported, "the surface is resized before OnResize");
        Assert.AreEqual(expected, surfaceAfter);
    }

    [TestMethod]
    public void DuringALiveResizeTheRequestedFrameIsDrawnInsideTheResize()
    {
        InteractiveSession.Require();
        Recorder events = new();
        int framesWhenResizeReturned = -1, framesAfterOrdinaryResize = -1;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Scene scene = new();
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, events);
                events.Resized = window.RequestFrame;
                events.Frame = _ => DrawSomething(window, scene);
                nint handle = window.NativeWindow;
                PixelSize size = window.PixelSize;

                // What DefWindowProc's sizing loop sends around a drag of the window edge.
                NativeWindows.SendMessageW(handle, NativeWindows.WM_ENTERSIZEMOVE, 0, 0);
                NativeWindows.SetClientSize(handle, size.Width + 30, size.Height + 20);
                framesWhenResizeReturned = events.Frames.Count;
                NativeWindows.SendMessageW(handle, NativeWindows.WM_EXITSIZEMOVE, 0, 0);

                // Outside a live resize the frame comes from the pacer, at the next refresh.
                NativeWindows.SetClientSize(handle, size.Width + 10, size.Height + 10);
                framesAfterOrdinaryResize = events.Frames.Count;
                events.Frame = _ =>
                {
                    DrawSomething(window, scene);
                    window.Close();
                };
            });
            window!.Dispose();
        });

        Assert.AreEqual(1, framesWhenResizeReturned, "the frame was drawn during the resize");
        Assert.AreEqual(1, framesAfterOrdinaryResize, "no synchronous frame outside a live resize");
        Assert.AreEqual(2, events.Frames.Count);
    }

    [TestMethod]
    public void TheProcessAndItsWindowsArePerMonitorDpiAware()
    {
        InteractiveSession.Require();
        bool perMonitorV2 = false;
        float scale = 0;
        uint dpi = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, new Recorder());
                nint context = NativeWindows.GetWindowDpiAwarenessContext(window.NativeWindow);
                perMonitorV2 = NativeWindows.AreDpiAwarenessContextsEqual(context, Fuju.Windows.Interop.User32.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2) != 0;
                dpi = NativeWindows.GetDpiForWindow(window.NativeWindow);
                scale = window.Scale;
                window.Close();
            });
            window!.Dispose();
        });

        TestContext.WriteLine("Window DPI " + dpi + ", scale " + scale);
        Assert.IsTrue(perMonitorV2, "the window is per-monitor DPI aware (v2)");
        Assert.AreEqual(dpi / 96f, scale);
        Assert.IsTrue(scale >= 1);
    }

    [TestMethod]
    public void AnExceptionInAFrameStopsTheLoopAndIsRethrownByRun()
    {
        InteractiveSession.Require();
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            InvalidOperationException thrown = Assert.ThrowsExactly<InvalidOperationException>(() =>
                Loop.Run(platform, () =>
                {
                    window = platform.CreateWindow(SmallWindow, events);
                    events.Frame = _ => throw new InvalidOperationException("thrown in OnFrame");
                    window.RequestFrame();
                }));
            Assert.AreEqual("thrown in OnFrame", thrown.Message);
            // The original stack trace, from the frame delivery, is preserved.
            StringAssert.Contains(thrown.StackTrace, nameof(Win32Window.DeliverFrame));

            window!.Dispose();
            Assert.AreEqual(1, events.Closed);

            // The platform is usable again afterwards.
            Loop.Run(platform, platform.Quit);
        });
    }

    [TestMethod]
    public void AnExceptionInTheWindowProcedureIsRethrownByRun()
    {
        InteractiveSession.Require();
        Recorder events = new();
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            IPlatformWindow? window = null;
            Assert.ThrowsExactly<ArithmeticException>(() =>
                Loop.Run(platform, () =>
                {
                    window = platform.CreateWindow(SmallWindow, events);
                    events.Pointer = _ => throw new ArithmeticException("thrown in OnPointer");
                    NativeWindows.PostMessageW(((Win32Window)window).NativeWindow, NativeWindows.WM_MOUSEMOVE, 0, NativeWindows.Position(5, 5));
                }));
            window!.Dispose();
        });
    }

    [TestMethod]
    public void FramesAndPostedActionsKeepComingInsideNestedMessageLoops()
    {
        // A modal loop (window move or resize, a menu, a dialog) is a message loop that is not ours. Frames
        // and posted actions arrive as posted messages, which every loop dispatches. Checked with a plain
        // nested loop and with the system's own menu loop.
        InteractiveSession.Require();
        Recorder events = new();
        int framesInNestedLoop = 0, actionsInNestedLoop = 0, framesInMenu = 0, actionsInMenu = 0;
        nint foregroundBefore = 0, foregroundAfter = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new();
            Win32Window? window = null;
            Scene scene = new();
            bool inNestedLoop = false, inMenu = false;
            Loop.Run(platform, () =>
            {
                window = (Win32Window)platform.CreateWindow(SmallWindow, events);
                events.Frame = _ =>
                {
                    DrawSomething(window, scene);
                    if (inNestedLoop)
                        framesInNestedLoop++;
                    if (inMenu)
                        framesInMenu++;
                    window.RequestFrame();
                };
                window.RequestFrame();

                platform.Post(() =>
                {
                    // A nested loop, from inside a posted action, fed by a background thread.
                    inNestedLoop = true;
                    bool done = false;
                    Thread feeder = new(() =>
                    {
                        for (int i = 0; i < 20; i++)
                        {
                            platform.Post(() => actionsInNestedLoop++);
                            Thread.Sleep(5);
                        }
                        Thread.Sleep(50);
                        platform.Post(() => done = true);
                    });
                    feeder.Start();
                    Fuju.Windows.Interop.MSG message;
                    while (!done && NativeWindows.GetMessageW(&message, 0, 0, 0) > 0)
                    {
                        NativeWindows.TranslateMessage(&message);
                        NativeWindows.DispatchMessageW(&message);
                    }
                    inNestedLoop = false;

                    // The menu loop of TrackPopupMenuEx, ended from a posted action.
                    foregroundBefore = NativeWindows.GetForegroundWindow();
                    nint menu = NativeWindows.CreatePopupMenu();
                    NativeWindows.AppendMenuW(menu, NativeWindows.MF_STRING, 1, "Fuju test");
                    Thread closer = new(() =>
                    {
                        for (int i = 0; i < 10; i++)
                        {
                            platform.Post(() => actionsInMenu++);
                            Thread.Sleep(5);
                        }
                        Thread.Sleep(30);
                        platform.Post(() => NativeWindows.EndMenu());
                    });
                    Fuju.Windows.Interop.POINT corner = default;
                    NativeWindows.ClientToScreen(window.NativeWindow, &corner);
                    inMenu = true;
                    closer.Start();
                    NativeWindows.TrackPopupMenuEx(menu, NativeWindows.TPM_RETURNCMD | NativeWindows.TPM_NONOTIFY, corner.X, corner.Y, window.NativeWindow, null);
                    inMenu = false;
                    NativeWindows.DestroyMenu(menu);
                    foregroundAfter = NativeWindows.GetForegroundWindow();
                    events.Frame = null;
                    window.Close();
                });
            });
            window!.Dispose();
        });

        TestContext.WriteLine("Nested loop: " + framesInNestedLoop + " frames, " + actionsInNestedLoop + " actions; menu loop: " + framesInMenu + " frames, " + actionsInMenu + " actions");
        Assert.AreEqual(20, actionsInNestedLoop, "posted actions ran inside the nested loop");
        Assert.IsTrue(framesInNestedLoop >= 5, "frames arrived inside the nested loop");
        Assert.AreEqual(10, actionsInMenu, "posted actions ran inside the menu loop");
        Assert.IsTrue(framesInMenu >= 3, "frames arrived inside the menu loop");
        Assert.AreEqual(foregroundBefore, foregroundAfter, "the menu did not change the foreground window");
    }
}
