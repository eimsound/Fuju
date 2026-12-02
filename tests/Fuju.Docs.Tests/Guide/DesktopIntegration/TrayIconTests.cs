using Fuju;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class TrayIconTests
{
    [TestMethod]
    public void WithoutATrayTheIconDoesNothingAndTheWindowWorksAsBefore()
    {
        SyncApp.Syncs.Value = 0;
        UITest.Run(new SyncApp(), ui =>
        {
            Assert.IsFalse(TrayIcon.IsSupported, "the test platform has no tray");
            Assert.AreEqual("Synced 0 times", ui.FindByTestId<TextNode>("syncs").Content);
        });
    }

    [TestMethod]
    public void AComponentCreatesChangesAndDisposesItsIconWithoutATray()
    {
        using var ui = UITest.Mount(() => new UploadStatus());
        ui.Click(ui.FindByText("Upload"));
        ui.Click(ui.FindByText("Upload"));
        Assert.AreEqual(2, ui.Find<UploadStatus>().Uploads);
    }

    [TestMethod]
    public void WithoutATrayTheCloseButtonClosesAndTheWindowCanStillBeHiddenAndBroughtBack()
    {
        UITest.Run(new InboxApp(), ui =>
        {
            Assert.IsFalse(ui.Window.Options.Hidden);
            AppWindow window = ui.Host.AppWindow;
            window.Hide();
            Assert.IsFalse(ui.Window.IsVisible);
            Assert.IsTrue(window.IsOpen, "hidden, not closed");
            window.Activate();
            Assert.IsTrue(ui.Window.IsVisible);
            Assert.AreEqual(1, ui.Window.Activations);
            ui.Window.RequestClose();
            Assert.IsTrue(ui.Window.IsClosed, "no tray to come back from: the close button closes");
        });
    }

    [TestMethod]
    public void OnMacOSTheMenuBarApplicationLeavesTheDockWithItsWindowAndComesBackWithIt()
    {
        var platform = new TestPlatform { BehavesAsMacOS = true }; // As macOS: the application runs on without windows.
        var app = new HistoryApp();
        platform.Script = p =>
        {
            p.Windows[0].RequestClose();
            Assert.IsFalse(p.QuitRequested, "macOS: the application runs on");
            Assert.IsFalse(app.HasOpenWindows);
            Assert.IsFalse(p.ShowsInDock, "out of the Dock");

            app.ShowMainWindow(); // The tray icon's click.
            Assert.IsTrue(app.HasOpenWindows);
            Assert.IsTrue(p.ShowsInDock, "back in the Dock with its window");
            Assert.AreEqual(1, p.Windows[^1].Activations, "and in front");
            _ = app.Quit();
            p.DrainPosted();
        };
        App.Run(app, platform);
        Assert.IsTrue(platform.QuitRequested);
    }
}
