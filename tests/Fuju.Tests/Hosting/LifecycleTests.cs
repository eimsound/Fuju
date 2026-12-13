using Fuju.Animation;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// The application's lifecycle (<see cref="AppLifecycle"/>, <see cref="AppWindow.IsOnScreen"/>): what the platform
/// reports of its windows and of itself becomes the application's state, a drop is reported before the platform's
/// notice returns, and a window that cannot be seen draws nothing while the application's state still moves.
/// </summary>
[TestClass]
public sealed class LifecycleTests
{
    private sealed class Forever : IAnimator
    {
        public int Ticks;

        public bool Tick(TimeSpan now, bool reduceMotion)
        {
            Ticks++;
            return true;
        }
    }

    [TestMethod]
    public void TheStateFollowsTheWindowsDropsAtOnceAndRisesAfterTheMoment()
    {
        var states = new List<AppState>();
        var seen = new List<bool>();
        using var ui = UITest.Mount(() =>
        {
            Effect.Start(() => states.Add(AppLifecycle.State));
            Effect.Start(() => seen.Add(AppWindow.Current.IsOnScreen));
            return Column(
                Stack().Width(10).Height(10),
                ShowPopup(() => true, () => Stack().Width(10).Height(10), new PopupOptions { LightDismiss = false }));
        }, new Size(100, 100));
        CollectionAssert.AreEqual(new[] { AppState.Active }, states);
        CollectionAssert.AreEqual(new[] { true }, seen);
        Assert.IsTrue(ui.Platform.ObservesSuspension, "reading the state follows the platform's suspension");
        Assert.HasCount(1, ui.Window.Popups);

        // Going out of sight is reported before the platform's notice returns: the system may stop the application next.
        // The popup, which never has the focus and which the platform does not report occluded, counts through its owner.
        ui.Window.SetOccluded(true);
        Assert.AreEqual(AppState.Background, states[^1]);
        Assert.IsFalse(seen[^1]);
        ui.RunUntilIdle();

        // Coming back is reported after the events of the moment.
        ui.Window.SetOccluded(false);
        Assert.AreEqual(AppState.Background, states[^1], "a rise waits for the moment's events");
        ui.RunUntilIdle();
        Assert.AreEqual(AppState.Active, states[^1]);
        Assert.IsTrue(seen[^1]);

        // Focus that leaves and comes back within one moment, as it does between two of the application's windows.
        ui.Window.SetFocused(false);
        ui.Window.SetFocused(true);
        ui.RunUntilIdle();
        Assert.AreEqual(AppState.Active, states[^1]);
        Assert.AreEqual(3, states.Count, "no Inactive in between");

        ui.WindowFocused = false;
        Assert.AreEqual(AppState.Inactive, states[^1]);

        ui.Window.UserSetsState(WindowState.Minimized);
        Assert.AreEqual(AppState.Background, states[^1], "a minimised window cannot be seen");
        ui.Window.UserSetsState(WindowState.Normal);
        ui.RunUntilIdle();
        Assert.AreEqual(AppState.Inactive, states[^1]);

        ui.Platform.SetSuspended(true);
        Assert.AreEqual(AppState.Suspended, states[^1], "suspension is a drop, reported at once");
        ui.Suspended = false;
        Assert.AreEqual(AppState.Inactive, states[^1]);
    }

    [TestMethod]
    public void AWindowOffTheScreenHoldsItsFramesWhileTheStateMovesOn()
    {
        var count = new Signal<int>(0);
        int effects = 0;
        using var ui = UITest.Mount(() =>
        {
            Effect.Start(() =>
            {
                _ = count.Value;
                effects++;
            });
            return Stack().Width(10).Height(10);
        });
        var animation = new Forever();
        ui.Host.Clock.Add(animation);
        ui.Window.Frame();
        Assert.IsTrue(ui.Window.FramePending, "a running animation asks for the next frame");

        ui.Window.SetOccluded(true);
        ui.Window.Frame(); // The frame asked for before is delivered; it asks for none after it.
        int ticks = animation.Ticks;
        int requests = ui.Window.FrameRequests;
        ui.RunUntilIdle();
        Assert.IsFalse(ui.Window.FramePending);
        Assert.AreEqual(requests, ui.Window.FrameRequests, "the animation asks the platform for nothing");
        Assert.AreEqual(ticks, animation.Ticks);

        count.Value = 1;
        ui.RunUntilIdle();
        Assert.AreEqual(2, effects, "the application's effects run without a frame");
        Assert.AreEqual(requests, ui.Window.FrameRequests);

        ui.Window.SetOccluded(false);
        Assert.IsTrue(ui.Window.FramePending, "the window asks for the frame it held");
        ui.Window.Frame();
        Assert.IsGreaterThan(ticks, animation.Ticks, "the animation goes on once the window can be seen");
    }

    [TestMethod]
    public void AMemoryWarningGivesBackImagesNoNodeShowsBeforeTheApplicationHearsOfIt()
    {
        var shown = new Signal<bool>(true);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => node = Image(ImageSource.FromBytes(FakeImageDecoder.Encode(10, 10, new Color(1, 0, 0, 1)), "memory")))));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.IsTrue(ui.Platform.ObservesMemoryPressure, "the cache follows the warnings once it keeps an image");
        shown.Value = false;
        ui.Pump();
        Assert.AreEqual(10 * 10 * 4, ImageCache.Size, "kept, though no node shows it");

        long? sizeWhenWarned = null;
        bool? critical = null;
        Action<bool> handler = c =>
        {
            critical = c;
            sizeWhenWarned = ImageCache.Size;
        };
        AppLifecycle.MemoryWarning += handler;
        try
        {
            ui.Platform.WarnMemory(critical: true);
        }
        finally
        {
            AppLifecycle.MemoryWarning -= handler;
        }

        Assert.IsTrue(critical);
        Assert.AreEqual(0, sizeWhenWarned);
    }

    private sealed class Held(List<string> events) : Component
    {
        protected override Node Build() => Stack();

        protected override void OnUnmount()
        {
            events.Add("the window's tree let go");
            base.OnUnmount();
        }
    }

    private sealed class SavingApp(List<string> events) : App
    {
        protected override Window MainWindow() => new("Main", new Size(200, 100), () => new Held(events));
    }

    [TestMethod]
    public void TheSystemEndingTheApplicationEndsItInsideTheNotice()
    {
        var events = new List<string>();
        var platform = new TestPlatform();
        var app = new SavingApp(events);
        app.Ending += () => events.Add(platform.Windows[0].IsClosed ? "ending after the window closed" : "ending");
        using (AppSession session = App.Start(app, platform))
        {
            session.OpenMainWindow();
            Assert.IsTrue(platform.ObservesTermination);

            // The session ends, or the process is told to terminate: nothing may run after the notice returns.
            platform.TerminateFromSystem();
            Assert.AreEqual("ending; the window's tree let go", string.Join("; ", events));
            Assert.IsTrue(platform.Windows[0].IsClosed);
            Assert.IsTrue(platform.QuitRequested, "the event loop ends where the process goes on");
            Assert.IsFalse(platform.ObservesTermination);
            Assert.ThrowsExactly<InvalidOperationException>(() => App.Current);
        }

        Assert.HasCount(2, events, "ended once");
    }
}
