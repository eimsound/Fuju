using Fuju.Testing;

namespace Gallery.Tests;

/// <summary>The gallery as an application: its settings at start, the window it reaches from a click, quitting.</summary>
[TestClass]
public sealed class ApplicationTests
{
    [TestMethod]
    public void TheGalleryStartsOnItsLastPageAndQuitsFromTheSettingsPage()
    {
        var app = new GalleryApp();
        UITest.Run(app, ui =>
        {
            ui.Expect("page:windows").IsVisible();

            app.State.Navigate("settings");
            ui.RunUntilIdle();
            ui.Click("settings-quit");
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
