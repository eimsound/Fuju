using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace Windows.Tests;

[TestClass]
public sealed class WindowsTests
{
    [TestMethod]
    public void TheApplicationAsksForItsMainWindow()
    {
        UITest.Run(new NotesApp(), ui =>
        {
            WindowOptions asked = ui.Window.Options;
            Assert.AreEqual("Notes", asked.Title);
            Assert.AreEqual(new Size(900, 600), asked.Size);
            Assert.AreEqual(new Size(480, 320), asked.MinSize);
            Assert.AreEqual("main", asked.PlacementKey);
            Assert.AreEqual("No document", ui.FindByTestId<TextNode>("editor").Content);
        });
    }

    [TestMethod]
    public void TheDescriptionBecomesTheWindowsOptions()
    {
        using var ui = UITest.Mount(Descriptions.Palette());

        WindowOptions asked = ui.Window.Options;
        Assert.AreEqual(new Point(40, 40), asked.Position);
        Assert.IsTrue(asked.AlwaysOnTop);
        Assert.IsTrue(asked.ShowInactive);
        Assert.AreEqual(new Size(320, 0), asked.MaxSize);
        Assert.AreEqual(LayoutDirection.RightToLeft, ui.Host.Direction);
    }

    [TestMethod]
    public void AAppWindowFollowsAndChangesTheWindow()
    {
        using var ui = UITest.Mount(ViewerWindow.Create());
        Assert.AreEqual("800 wide", ui.FindByTestId<TextNode>("state").Content);

        ui.Click(ui.FindByText("Maximise"));
        Assert.AreEqual(WindowState.Maximized, ui.Window.State);
        Assert.AreEqual("Maximised", ui.FindByTestId<TextNode>("state").Content);

        ui.Window.UserSetsState(WindowState.Normal); // The user restores it.
        ui.RunUntilIdle();
        Assert.AreEqual("800 wide", ui.FindByTestId<TextNode>("state").Content);

        ui.Click(ui.FindByText("Full screen"));
        Assert.AreEqual(WindowState.FullScreen, ui.Window.State);
    }

    [TestMethod]
    public void ASecondWindowExistsWhileItsStateHolds()
    {
        using var ui = UITest.Mount(() => new Workspace());
        Assert.HasCount(1, ui.Platform.Windows);

        ui.Click(ui.FindByText("Settings"));
        TestWindow settings = ui.Platform.Windows[^1];
        Assert.AreEqual("Settings", settings.Options.Title);
        Assert.IsFalse(settings.IsClosed);

        settings.RequestClose(); // The user closes it.
        ui.RunUntilIdle();
        Assert.IsTrue(settings.IsClosed);
        Assert.IsFalse(ui.Find<Workspace>().SettingsOpen);

        ui.Click(ui.FindByText("Settings"));
        Assert.IsFalse(ui.Platform.Windows[^1].IsClosed);
    }

    [TestMethod]
    public void AHiddenWindowIsOpenAndComesBackAndItsCloseButtonHidesIt()
    {
        using var ui = UITest.Mount(() => new Inspector());
        TestWindow inspector = ui.Platform.Windows[^1];
        Assert.AreEqual("Inspector", inspector.Options.Title);
        Assert.IsFalse(inspector.IsVisible, "opened hidden");
        Assert.AreEqual("Inspector hidden", ui.FindByTestId<TextNode>("inspector").Content);

        ui.Click(ui.FindByText("Inspector"));
        Assert.IsTrue(inspector.IsVisible);
        Assert.AreEqual(1, inspector.Activations);
        Assert.AreEqual("Inspector shown", ui.FindByTestId<TextNode>("inspector").Content);

        inspector.RequestClose(); // The user closes it.
        ui.RunUntilIdle();
        Assert.IsFalse(inspector.IsClosed, "hidden, not closed");
        Assert.IsFalse(inspector.IsVisible);
        Assert.AreEqual("Inspector hidden", ui.FindByTestId<TextNode>("inspector").Content);
    }

    [TestMethod]
    public void CanCloseKeepsAWindowWithChangesOpen()
    {
        var document = new Document();
        using var ui = UITest.Mount(document.Describe());

        ui.Window.RequestClose();
        ui.RunUntilIdle();
        Assert.IsFalse(ui.Window.IsClosed);

        ui.Click(ui.FindByText("Save"));
        ui.Window.RequestClose();
        ui.RunUntilIdle();
        Assert.IsTrue(ui.Window.IsClosed);
    }

    [TestMethod]
    public void ClosingTheMainWindowClosesItsWindowsAndQuits()
    {
        UITest.Run(new WorkspaceApp(), ui =>
        {
            ui.Click(ui.FindByText("Settings"));
            TestWindow settings = ui.Platform.Windows[^1];
            Assert.IsFalse(settings.IsClosed);

            ui.Window.RequestClose(); // The user closes the main window.
            ui.RunUntilIdle();

            Assert.IsTrue(settings.IsClosed);
            Assert.IsTrue(ui.Platform.QuitRequested);
        });
    }

    [TestMethod]
    public void TheCustomTitleBarTellsTheSystemWhatEachPartIs()
    {
        using var ui = UITest.Mount(TitleBars.Create());
        Assert.AreEqual(TitleBarStyle.Custom, ui.Window.Options.TitleBar);

        Assert.AreEqual(FrameHit.Caption, ui.Host.HitTestFrame(UITest.CenterOf(ui.FindByTestId("caption"))));
        Assert.AreEqual(FrameHit.CloseButton, ui.Host.HitTestFrame(UITest.CenterOf(ui.FindByText("✕"))));
        Assert.AreEqual(FrameHit.Client, ui.Host.HitTestFrame(UITest.CenterOf(ui.FindByText("Page"))));
    }

    [TestMethod]
    public void ATallTitleBarMovesTheSystemsButtonsByItsOffset()
    {
        using var ui = UITest.Mount(TitleBars.Tall());
        Assert.AreEqual(new Point(12, 11), ui.Window.Options.WindowButtonsOffset);
        Assert.AreEqual(new Point(12, 11), ui.Host.AppWindow.WindowButtonsOffset);
    }

    [TestMethod]
    public void APopupIsASurfaceOfItsOwnThatEscapeDismisses()
    {
        using var ui = UITest.Mount(() => new ColourPicker());

        ui.Click(ui.FindByText("Colour"));
        Assert.IsTrue(ui.Find<ColourPicker>().Open);
        TestPopup popup = ui.Platform.Windows.OfType<TestPopup>().Single();
        Assert.IsFalse(popup.IsClosed);

        ui.Press(Key.Escape);
        Assert.IsTrue(popup.IsClosed);
        Assert.IsFalse(ui.Find<ColourPicker>().Open);
    }

    [TestMethod]
    public void APopupGetsItsSystemsMaterialWhereThePlatformHasOne()
    {
        using var ui = UITest.Mount(() => new Palette(), new TestOptions { MaterialSupport = MaterialSupport.Full });

        ui.Click(ui.FindByText("Palette"));
        MaterialRequest material = ui.MaterialOf(ui.Find<PopupNode>());
        Assert.IsTrue(material.ShowsMaterial);
        Assert.AreEqual(WindowsMaterial.Acrylic, material.Backdrop.Windows.Material);
    }

    [TestMethod]
    public void APopupWithoutPlatformSupportPaintsItsSolidBackground()
    {
        using var ui = UITest.Mount(() => new Palette()); // MaterialSupport.None, as with transparency effects off.

        ui.Click(ui.FindByText("Palette"));
        Assert.IsFalse(ui.MaterialOf(ui.Find<PopupNode>()).ShowsMaterial);
    }

    [TestMethod]
    public void AWindowBackdropIsAskedForPerSystem()
    {
        using var ui = UITest.Mount(MaterialWindows.Mica());

        Backdrop asked = ui.Window.Options.Backdrop;
        Assert.AreEqual(WindowsMaterial.Mica, asked.Windows.Material);
        Assert.AreEqual(MacBackdropKind.VisualEffect, asked.MacOS.Kind);
        Assert.AreEqual(LinuxBackdrop.None, asked.Linux); // Not stated: the solid colour on Linux.
        Assert.IsFalse(asked.IsSolid);
    }

    [TestMethod]
    public void ATransparentWindowAsksForNothingBehindIt()
    {
        using var ui = UITest.Mount(MaterialWindows.Clear());
        Assert.IsTrue(ui.Window.Options.Backdrop.IsTransparent);
    }
}
