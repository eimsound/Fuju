using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Hosting;

/// <summary>
/// Hiding a window, showing it again and bringing it to the front (<see cref="AppWindow.IsVisible"/>,
/// <see cref="AppWindow.Activate"/>, <see cref="Window.Hidden"/>, <see cref="Window.HidesOnClose"/>), on the test platform:
/// the tracked value, what reaches the platform window, and that a hidden window keeps the application running.
/// </summary>
[TestClass]
public sealed class WindowVisibilityTests
{
    [TestMethod]
    public void TheVisibilityIsTrackedAndHidingAndShowingReachThePlatform()
    {
        bool seen = false;
        int builds = 0;
        using var ui = UITest.Mount(new Window("T", new Size(200, 100), () =>
        {
            builds++;
            return Stack().Width(10).Height(10).Opacity(() =>
            {
                seen = AppWindow.Current.IsVisible;
                return 1;
            });
        }));
        AppWindow window = ui.Host.AppWindow;
        Assert.IsTrue(seen);
        Assert.IsTrue(ui.Window.IsVisible);

        window.Hide();
        ui.RunUntilIdle();
        Assert.IsFalse(seen, "a binding follows it");
        Assert.IsFalse(ui.Window.IsVisible, "the platform window was hidden");
        Assert.IsFalse(ui.Window.IsFocused, "a hidden window has no keyboard focus");
        Assert.IsTrue(window.IsOpen, "a hidden window is open");
        window.Hide();
        Assert.AreEqual(1, ui.Window.VisibilityRequests, "only a change reaches the platform");

        ui.Window.SetFocused(false);
        window.Show();
        ui.RunUntilIdle();
        Assert.IsTrue(seen);
        Assert.IsTrue(ui.Window.IsVisible);
        Assert.IsFalse(ui.Window.IsFocused, "showing does not take the focus");
        Assert.AreEqual(1, builds, "the content is kept: built once");

        window.IsVisible = false;
        Assert.IsFalse(ui.Window.IsVisible, "setting the property hides it as Hide does");
    }

    [TestMethod]
    public void AWindowDescribedHiddenOpensHiddenWithItsContentBuiltAndActivationShowsIt()
    {
        int builds = 0;
        using (var ui = UITest.Mount(new Window("T", new Size(200, 100), () =>
        {
            builds++;
            return Text("Kept");
        })
        { Hidden = true }))
        {
            Assert.IsTrue(ui.Window.Options.Hidden, "the description reaches the platform");
            Assert.IsFalse(ui.Window.IsVisible);
            Assert.IsFalse(ui.Host.AppWindow.IsVisible);
            Assert.AreEqual(1, builds, "a hidden window's content is built when it opens");

            ui.Window.SetFocused(false);
            ui.Host.AppWindow.Activate();
            Assert.IsTrue(ui.Host.AppWindow.IsVisible);
            Assert.IsTrue(ui.Window.IsVisible);
            Assert.AreEqual(1, ui.Window.Activations);
            Assert.IsTrue(ui.Window.IsFocused);
        }

        var early = new AppWindow();
        early.Hide();
        using var later = UITest.Mount(new Window("Late", new Size(100, 100), () => Stack()) { Control = early });
        Assert.IsTrue(later.Window.Options.Hidden, "hidden before opening, it opens hidden");
        Assert.IsFalse(early.IsVisible);
    }

    [TestMethod]
    public void ActivationRestoresAMinimisedWindowAndGivesItTheFocus()
    {
        using var ui = UITest.Mount(new Window("T", new Size(200, 100), () => Stack()));
        AppWindow window = ui.Host.AppWindow;
        ui.Window.UserSetsState(WindowState.Minimized);
        ui.Window.SetFocused(false);
        Assert.AreEqual(WindowState.Minimized, window.State);

        window.Activate();
        Assert.AreEqual(1, ui.Window.Activations);
        Assert.AreEqual(WindowState.Normal, window.State, "the platform's restore is tracked");
        Assert.IsTrue(window.IsFocused);
    }

    [TestMethod]
    public void AStateSetWhileHiddenWaitsUntilTheWindowShows()
    {
        using var ui = UITest.Mount(new Window("T", new Size(200, 100), () => Stack()));
        AppWindow window = ui.Host.AppWindow;
        window.Hide();
        int requests = ui.Window.StateRequests;
        window.Maximize();
        Assert.AreEqual(WindowState.Maximized, window.State, "tracked at once");
        Assert.AreEqual(requests, ui.Window.StateRequests, "not asked of a hidden window");

        window.Show();
        Assert.AreEqual(WindowState.Maximized, ui.Window.State, "applied when it shows");

        window.Hide();
        window.Minimize();
        window.Activate();
        Assert.AreEqual(WindowState.Maximized, ui.Window.State, "activating restores: a minimise asked while hidden is not applied");
        Assert.AreEqual(WindowState.Maximized, window.State);
    }

    private sealed class MainApp(Window main) : App
    {
        protected override Window MainWindow() => main;
    }

    [TestMethod]
    public void HidingTheOnlyWindowDoesNotEndTheApplicationAndTheSystemsRequestBringsItBack()
    {
        var platform = new TestPlatform();
        platform.Script = p =>
        {
            Assert.IsFalse(p.ObservesReopenRequests, "an application that never hid a window does not observe these");
            Assert.IsFalse(p.RequestReopenFromSystem());
            var host = (WindowHost)p.Windows[0].Events;
            host.AppWindow.Hide();
            Assert.IsFalse(p.QuitRequested, "a hidden window is an open window");
            Assert.IsTrue(p.ObservesReopenRequests);

            Assert.IsTrue(p.RequestReopenFromSystem(), "the Dock icon's click brings the hidden main window forward");
            Assert.IsTrue(p.Windows[0].IsVisible);
            Assert.AreEqual(1, p.Windows[0].Activations);
            Assert.IsTrue(host.AppWindow.IsVisible);
            Assert.IsFalse(p.RequestReopenFromSystem(), "with nothing hidden, the system's own handling");

            host.AppWindow.Close();
            Assert.IsTrue(p.QuitRequested, "closing it still ends the application");
        };
        App.Run(new MainApp(new Window("Main", () => Text("Main"))), platform);
        Assert.IsFalse(platform.ObservesReopenRequests, "stopped when the application ends");
    }

    [TestMethod]
    public void AWindowThatHidesOnCloseHidesAtTheUsersRequestAndStillClosesWhenTheApplicationQuits()
    {
        int asked = 0;
        var platform = new TestPlatform();
        Task<bool>? quitting = null;
        platform.Script = p =>
        {
            var host = (WindowHost)p.Windows[0].Events;
            p.Windows[0].RequestClose();
            Assert.IsFalse(p.Windows[0].IsClosed);
            Assert.IsFalse(p.Windows[0].IsVisible, "the close button hid it");
            Assert.IsFalse(host.AppWindow.IsVisible);
            Assert.AreEqual(0, asked, "nothing closes, so nothing is asked");
            Assert.IsFalse(p.QuitRequested);

            host.AppWindow.Activate();
            Assert.IsTrue(p.Windows[0].IsVisible);

            quitting = App.Current.Quit();
            p.DrainPosted();
            Assert.AreEqual(1, asked, "quitting asks");
            Assert.IsTrue(p.QuitRequested);
        };
        var main = new Window("Main", () => Text("Main"))
        {
            HidesOnClose = true,
            CanClose = () =>
            {
                asked++;
                return true;
            },
        };
        Assert.IsTrue(main.HidesOnClose);
        App.Run(new MainApp(main), platform);
        Assert.IsTrue(quitting!.Result);
        Assert.IsTrue(platform.Windows[0].IsClosed);
    }
}

/// <summary>
/// The application's lifetime without windows (<see cref="IPlatform.RunsWithoutWindows"/>, macOS's convention) and its
/// presence in the Dock (<see cref="App.ShowsInDock"/>), on the test platform as Windows and Linux behave and as macOS
/// does.
/// </summary>
[TestClass]
public sealed class ApplicationLifetimeTests
{
    private sealed class LifetimeApp(bool quitsWithLastWindow = false) : App
    {
        public readonly List<string> Calls = [];

        public int MainWindowsDescribed;

        protected override bool QuitsWithLastWindow => quitsWithLastWindow;

        protected override Window MainWindow()
        {
            MainWindowsDescribed++;
            return new Window("Main", () => Text("Main"));
        }

        protected override void OnLastWindowClosed()
        {
            Calls.Add("last closed, has windows " + HasOpenWindows);
            ShowsInDock = false; // An application that lives in the menu bar leaves the Dock.
        }

        protected override void OnWindowReopened()
        {
            Calls.Add("reopened, has windows " + HasOpenWindows);
            ShowsInDock = true;
        }
    }

    [TestMethod]
    public void WhereTheApplicationEndsWithItsLastWindowNothingChangesAndTheDockSettingDoesNothing()
    {
        var platform = new TestPlatform();
        var app = new LifetimeApp();
        platform.Script = p =>
        {
            Assert.IsTrue(app.HasOpenWindows);
            app.ShowsInDock = false;
            Assert.IsTrue(app.ShowsInDock, "no Dock: it reads true");
            Assert.IsTrue(p.ShowsInDock, "and nothing reached the platform");
            Assert.IsFalse(p.ObservesReopenRequests, "nothing to reopen from the start");
            p.Windows[0].RequestClose();
            Assert.IsTrue(p.QuitRequested, "the last window ends the application");
        };
        App.Run(app, platform);
        Assert.HasCount(0, app.Calls, "the application did not run on, so it is not told");
    }

    [TestMethod]
    public void WithTheMacConventionTheApplicationRunsOnAndTheReopenRequestOrTheTrayOpensTheMainWindowAgain()
    {
        var platform = new TestPlatform { BehavesAsMacOS = true };
        var app = new LifetimeApp();
        platform.Script = p =>
        {
            Assert.IsTrue(p.ObservesReopenRequests, "the Dock's click is routed from the start");
            p.Windows[0].RequestClose();
            Assert.IsTrue(p.Windows[0].IsClosed, "the window closed for real");
            Assert.IsFalse(p.QuitRequested, "the application runs on");
            Assert.IsFalse(app.HasOpenWindows);
            Assert.IsFalse(p.ShowsInDock, "OnLastWindowClosed took it out of the Dock");
            Assert.IsFalse(app.ShowsInDock);

            Assert.IsTrue(p.RequestReopenFromSystem());
            Assert.HasCount(2, p.Windows);
            Assert.IsFalse(p.Windows[1].IsClosed, "the main window opened again from its description");
            Assert.AreEqual(2, app.MainWindowsDescribed);
            Assert.AreEqual(1, p.Windows[1].Activations, "and brought to the front");
            Assert.IsTrue(p.ShowsInDock, "OnWindowReopened put it back in the Dock");

            p.Windows[1].RequestClose();
            app.ShowMainWindow(); // What a tray icon's "Show" does.
            Assert.HasCount(3, p.Windows);
            app.ShowMainWindow();
            Assert.HasCount(3, p.Windows, "an open main window is activated, not opened twice");
            Assert.AreEqual(2, p.Windows[2].Activations);

            _ = app.Quit();
            p.DrainPosted();
            Assert.IsTrue(p.QuitRequested, "quitting ends it");
        };
        App.Run(app, platform);
        CollectionAssert.AreEqual(new[]
        {
            "last closed, has windows False", "reopened, has windows True", "last closed, has windows False", "reopened, has windows True",
        }, app.Calls);
    }

    [TestMethod]
    public void AnApplicationThatQuitsWithItsLastWindowEndsWithItOnMacOS()
    {
        var platform = new TestPlatform { BehavesAsMacOS = true };
        var app = new LifetimeApp(quitsWithLastWindow: true);
        platform.Script = p =>
        {
            p.Windows[0].RequestClose();
            Assert.IsTrue(p.QuitRequested);
        };
        App.Run(app, platform);
        Assert.HasCount(0, app.Calls);
    }

    [TestMethod]
    public void TheDockSettingStatedBeforeTheApplicationRunsReachesThePlatformFirst()
    {
        var platform = new TestPlatform { BehavesAsMacOS = true };
        var app = new LifetimeApp { ShowsInDock = false };
        bool atStart = true;
        platform.Script = p =>
        {
            atStart = p.ShowsInDock;
            app.ShowsInDock = true;
            Assert.IsTrue(p.ShowsInDock);
            _ = app.Quit();
            p.DrainPosted();
        };
        App.Run(app, platform);
        Assert.IsFalse(atStart);
    }
}
