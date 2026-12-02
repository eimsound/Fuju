using Fuju;
using Fuju.Testing;
using Fuju.Theming;

namespace Windows.Tests;

[TestClass]
public sealed class ReachingTheWindowTests
{
    [TestMethod]
    public void AComponentReachesItsWindowInBuildAndInItsHandlers()
    {
        using var ui = UITest.Mount(() => new Toolbar());
        Assert.AreEqual("Light", ui.FindByTestId<TextNode>("theme").Content);

        ui.Click(ui.FindByText("Mirror"));
        Assert.AreEqual(LayoutDirection.RightToLeft, ui.Host.AppWindow.Direction);

        ui.SetThemeMode(ThemeMode.Dark);
        ui.RunUntilIdle();
        Assert.AreEqual("Dark", ui.FindByTestId<TextNode>("theme").Content, "the theme is a tracked read");

        ui.Click(ui.FindByText("Saved"));
        ui.Click(ui.FindByText("Close"));
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Window.IsClosed);
    }

    [TestMethod]
    public void ClosingWithChangesAsksAndWaitsForTheAnswer()
    {
        var editor = new Draft();
        using var ui = UITest.Mount(editor.Describe());

        ui.Window.RequestClose(); // The close button.
        ui.RunUntilIdle();
        ui.Click(ui.FindByText("Cancel"));
        ui.RunUntilIdle();
        Assert.IsFalse(ui.Window.IsClosed);
        ui.AdvanceTime(TimeSpan.FromSeconds(2)); // The dialog plays its exit.

        ui.Window.RequestClose();
        ui.RunUntilIdle();
        ui.Click(ui.FindByText("Discard"));
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Window.IsClosed);
    }

    [TestMethod]
    public void TheApplicationStartsReadsItsSettingsAndQuitsAfterAsking()
    {
        UITest.Run(new DraftApp(), ui =>
        {
            Assert.AreEqual("notes.txt", ui.Window.Title, "OnStarted ran in the main window");
            Task<bool> quitting = App.Current.Quit();
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Discard"));
            Assert.IsTrue(ui.Await(quitting));
            Assert.IsTrue(ui.Platform.QuitRequested);
        }, new TestOptions { Settings = new() { ["lastFile"] = "notes.txt" } });

        UITest.Run(new QuitApp(), ui =>
        {
            ui.Click(ui.FindByText("Quit"));
            Assert.IsTrue(ui.Platform.QuitRequested);
        });
    }

    private sealed class QuitApp : App
    {
        protected override Window MainWindow() => new("Quit", () => new QuitButton());
    }

    [TestMethod]
    public void ACustomTitleBarKeepsClearOfTheSystemsButtons()
    {
        using var ui = UITest.Mount(new Window("Browser", new Size(600, 200), () => new CaptionBar()) { TitleBar = TitleBarStyle.Custom });
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "✕" }), "the application draws the buttons where the system does not");

        ui.Window.SystemTitleBarControls = new Rect(8, 8, 60, 16); // As macOS reports its traffic lights.
        ui.Window.Events.OnResize(new Size(600, 200), 1);
        ui.RunUntilIdle();
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "✕" }));
        Assert.AreEqual(68, UITest.BoundsOf(ui.FindByTestId("caption")).X);
    }

    [TestMethod]
    public void AFlyoutsButtonClosesTheFlyout()
    {
        using var ui = UITest.Mount(() => new Sharing());
        Node share = ui.FindByText("Share");
        ui.Click(share);
        ui.Click(ui.FindAll(n => n is TextNode { Content: "Share" })[^1]);
        ui.RunUntilIdle();
        Assert.AreEqual("Shared", ui.FindByTestId<TextNode>("shared").Content);
        Assert.IsFalse(FlyoutBehaviour.Of(share.Parent!)!.IsOpen);
    }
}
