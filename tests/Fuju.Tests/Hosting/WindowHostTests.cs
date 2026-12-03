using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class WindowHostTests
{
    [TestMethod]
    public void TheDisplayIsToldWhatMovesAtOnceAndThatItSlowedOnlyASecondLater()
    {
        using var ui = Harness.Open(() => Column(Stack().Height(10)));
        void Frames(int count)
        {
            for (int i = 0; i < count; i++)
                ui.Window.Frame();
        }

        Assert.AreEqual(FrameRateCategory.None, ui.Window.FrameRateCategory, "nothing moves");

        // A video alone: its own rate, at once.
        IDisposable video = ui.Host.AppWindow.OnFrameTick(_ => true, 29.97f);
        Frames(1);
        Assert.AreEqual(FrameRateCategory.Content, ui.Window.FrameRateCategory);
        Assert.AreEqual(29.97f, ui.Window.FrameRateFps);

        // A finger moving something: the display's full rate, at once; the video's again a second after it stopped.
        ui.Window.Pointer(new PointerEvent(PointerEventKind.Move, new Point(5, 5), PointerButton.None) { PointerType = PointerType.Touch, PointerId = 1 });
        Frames(1);
        Assert.AreEqual(FrameRateCategory.High, ui.Window.FrameRateCategory);
        Frames(30);
        Assert.AreEqual(FrameRateCategory.High, ui.Window.FrameRateCategory, "half a second later, still");
        Frames(40);
        Assert.AreEqual(FrameRateCategory.Content, ui.Window.FrameRateCategory);

        // The video stopped: nothing, a second later, in a window that has no frame to draw by then.
        video.Dispose();
        Frames(1);
        int requests = ui.Window.FrameRequests;
        ui.Window.Wait(TimeSpan.FromSeconds(1.1));
        Assert.AreEqual(FrameRateCategory.None, ui.Window.FrameRateCategory);
        Assert.AreEqual(requests, ui.Window.FrameRequests, "it waited without frames");
    }

    [TestMethod]
    public void AnIdleWindowRequestsNoFrames()
    {
        using var ui = Harness.Open(() => new Counter());
        int requests = ui.Window.FrameRequests;
        int renders = ui.Renderer.RenderCount;

        // Pointer moves over parts of the tree without hover styles, and over nothing in particular.
        ui.Window.Move(390, 290);
        ui.Window.Move(395, 295);
        ui.Window.Leave();
        Reactive.Flush();

        Assert.IsFalse(ui.Window.FramePending);
        Assert.AreEqual(requests, ui.Window.FrameRequests);

        // A frame the platform delivers anyway does no work.
        ui.Window.Events.OnFrame(TimeSpan.FromSeconds(1));
        Assert.AreEqual(renders, ui.Renderer.RenderCount);
        Assert.IsFalse(ui.Window.FramePending);
    }

    [TestMethod]
    public void ACloseRequestClosesTheWindowAndTearsTheTreeDown()
    {
        NamedCounter counter = null!;
        var ui = Harness.Open(() => counter = new NamedCounter("A"));
        WindowHost? closed = null;
        ui.Host.Closed += h => closed = h;

        ui.Window.Events.OnCloseRequested();
        Assert.IsTrue(ui.Window.IsClosed);
        Assert.AreSame(ui.Host, closed);
        Assert.IsTrue(ui.Host.IsClosed);
        Assert.IsNull(ui.Host.Root);
        Assert.IsFalse(counter.IsMounted);
        Assert.AreEqual(0, counter.SubscriptionCount);

        counter.Count = 1;
        Assert.IsFalse(ui.Window.FramePending, "A closed window requests nothing.");
        Reactive.Flush();
    }

    [TestMethod]
    public void WindowsStillOpenWhenTheLoopEndsAreClosedBeforeRunReturns()
    {
        var platform = new TestPlatform();
        Counter? counter = null;
        platform.Script = p =>
        {
            p.Windows[0].Settle();
            counter = (Counter)((WindowHost)p.Windows[0].Events).Root!;
            p.Quit(); // As Cmd+Q does: the loop ends with the window open.
        };

        Assert.AreEqual(0, App.Run(new CounterApp(), platform));
        Assert.IsTrue(platform.Windows[0].IsClosed);
        Assert.IsTrue(platform.Windows[0].IsDisposed);
        Assert.IsFalse(counter!.IsMounted);
    }

    [TestMethod]
    public void UnownedComputationsWakeTheApplication()
    {
        var platform = new TestPlatform();
        var value = new Signal<int>(0);
        Effect? effect = null;
        int seen = -1;
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();

            // An effect started outside any window: it still gets a frame to flush in.
            effect = Effect.Start(() => seen = value.Value);
            value.Value = 5;
            Assert.IsTrue(window.FramePending);
            window.Settle();
            Assert.AreEqual(5, seen);
            effect.Dispose();
            window.Events.OnCloseRequested();
        };

        App.Run(new CounterApp(), platform);
        Assert.AreEqual(5, seen);
        Assert.IsNull(Reactive.WakeRequested, "The hook is removed when the application ends.");
    }
}
