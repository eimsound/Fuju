using Fuju.Testing;

namespace Gallery.Tests;

/// <summary>The gallery as an application: its settings at start, the window it reaches from a click, quitting.</summary>
[TestClass]
public sealed class ApplicationTests
{
    [TestMethod]
    public void TheGalleryStartsOnItsLastPageCopiesCodeAndQuitsFromTheSettingsPage()
    {
        var app = new GalleryApp();
        UITest.Run(app, ui =>
        {
            Assert.AreEqual("windows", app.State.CurrentPage, "the page stored last time");
            Assert.AreEqual(new Point(6, 9), ui.Window.Options.WindowButtonsOffset, "macOS: the traffic lights centred in the 48-point title bar");

            // The copy button of a code sample reaches its window's clipboard from a plain click.
            Node copy = ui.FindAll(n => n.TestIdentifier == "code-copy")[0];
            GalleryHarness.Reveal(ui, copy);
            ui.Click(copy);
            ui.RunUntilIdle();
            StringAssert.Contains(ui.Platform.TestClipboard.Text, "class Second");

            app.State.Navigate("settings");
            ui.RunUntilIdle();
            Node quit = ui.FindByTestId("settings-quit");
            GalleryHarness.Reveal(ui, quit);
            ui.Click(quit);
            ui.RunUntilIdle();
            Assert.IsTrue(ui.Platform.QuitRequested, "Quit the gallery ends the application");
        }, new TestOptions { Settings = new() { ["lastPage"] = "windows" } });
    }

    [TestMethod]
    public void AMainWindowOpenedAgainShowsWhereTheGalleryLeftOff()
    {
        var app = new GalleryApp();
        UITest.Run(app, ui =>
        {
            app.State.Navigate("settings");

            // On macOS the gallery runs on without a window, and the Dock's click opens the main window again.
            ui.Platform.BehavesAsMacOS = true;
            ui.Window.RequestClose();
            ui.RunUntilIdle();
            Assert.IsFalse(app.HasOpenWindows);
            app.ShowMainWindow();
            ui.RunUntilIdle();
            Assert.AreEqual("settings", app.State.CurrentPage, "where the gallery left off");
            _ = app.Quit();
        }, new TestOptions { Settings = new() { ["lastPage"] = "home" } });
    }
}
