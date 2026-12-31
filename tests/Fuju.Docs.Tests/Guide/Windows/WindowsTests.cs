using Fuju;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;

namespace Windows.Tests;

[TestClass]
public sealed class WindowsTests
{
    private sealed class QuitApp : App
    {
        protected override Window MainWindow() => new("Quit", () => new QuitButton());
    }

    [TestMethod]
    public void EveryExampleRuns()
    {
        UITest.Run(new NotesApp(), ui => Assert.AreEqual("Notes", ui.Window.Options.Title));

        using (var ui = UITest.Mount(Descriptions.Palette()))
            Assert.AreEqual(LayoutDirection.RightToLeft, ui.Host.Direction);

        using (var ui = UITest.Mount(ViewerWindow.Create()))
        {
            ui.Click(ui.FindByText("Maximise"));
            Assert.AreEqual(WindowState.Maximized, ui.Window.State);
        }

        using (var ui = UITest.Mount(() => new PictureViewer()))
        {
            ui.Click(ui.FindByText("Next"));
            ui.Click(ui.FindByText("Full screen"));
            Assert.AreEqual(WindowState.FullScreen, ui.Window.State);
            ui.Click(ui.FindByText("Next"));
            ui.Press(NamedKey.Escape);
            Assert.AreEqual(WindowState.Normal, ui.Window.State);
            _ = ui.FindByText("Picture 3");
        }

        using (var ui = UITest.Mount(() => new Workspace()))
        {
            ui.Click(ui.FindByText("Settings"));
            ui.Platform.Windows[^1].RequestClose();
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new Inspector()))
        {
            ui.Click(ui.FindByText("Inspector"));
            ui.Platform.Windows[^1].RequestClose();
            ui.RunUntilIdle();
        }

        var document = new Document();
        using (var ui = UITest.Mount(document.Describe()))
        {
            ui.Click(ui.FindByText("Save"));
            ui.Window.RequestClose();
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(TitleBars.Create()))
            Assert.AreEqual(TitleBarStyle.Custom, ui.Window.Options.TitleBar);

        var search = new Signal<string>("");
        using (var ui = UITest.Mount(TitleBars.Fluent(new AppWindow(), search, new Signal<string>("Shopping"))))
        {
            ui.Type(ui.Find<TextEditorNode>(), "milk");
            Assert.AreEqual("milk", search.Value);
            ui.FindByText("Shopping");
        }

        using (var ui = UITest.Mount(TitleBars.OwnLayout()))
            Assert.AreEqual(56, UITest.BoundsOf(ui.Find<CaptionButtonsNode>().CloseButton).Height);

        using (var ui = UITest.Mount(TitleBars.Tall()))
            Assert.AreEqual(new Point(12, 11), ui.Window.Options.WindowButtonsOffset);

        using (var ui = UITest.Mount(() => new ColourPicker()))
        {
            ui.Click(ui.FindByText("Colour"));
            ui.Press(Key.Escape);
        }

        using (var ui = UITest.Mount(() => new Palette(), new TestOptions { MaterialSupport = MaterialSupport.Full }))
        {
            ui.Click(ui.FindByText("Palette"));
            Assert.IsTrue(ui.MaterialOf(ui.Find<PopupNode>()).ShowsMaterial);
        }

        using (var ui = UITest.Mount(MaterialWindows.Mica()))
            Assert.IsFalse(ui.Window.Options.Backdrop.IsSolid);

        using (var ui = UITest.Mount(MaterialWindows.Clear()))
            Assert.IsTrue(ui.Window.Options.Backdrop.IsTransparent);

        using (var ui = UITest.Mount(() => new Toolbar()))
        {
            ui.Click(ui.FindByText("Mirror"));
            ui.SetThemeMode(ThemeMode.Dark);
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Close"));
            ui.RunUntilIdle();
        }

        var draft = new Draft();
        using (var ui = UITest.Mount(draft.Describe()))
        {
            ui.Window.RequestClose();
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Discard"));
            ui.RunUntilIdle();
        }

        UITest.Run(new DraftApp(), ui =>
        {
            Task<bool> quitting = App.Current.Quit();
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Discard"));
            Assert.IsTrue(ui.Await(quitting));
        }, new TestOptions { Settings = new() { ["lastFile"] = "notes.txt" } });

        UITest.Run(new QuitApp(), ui =>
        {
            ui.Click(ui.FindByText("Quit"));
            Assert.IsTrue(ui.Platform.QuitRequested);
        });

        using (var ui = UITest.Mount(new Window("Browser", new Size(600, 200), () => new CaptionBar()) { TitleBar = TitleBarStyle.Custom }))
        {
            ui.Window.SystemTitleBarControls = new Rect(8, 8, 60, 16);
            ui.Window.Events.OnResize(new Size(600, 200), 1);
            ui.RunUntilIdle();
        }

        using (var ui = UITest.Mount(() => new DragHandle()))
        {
            // The test platform offers no window system's objects: the press goes on, and nothing is given.
            Point centre = UITest.CenterOf(ui.FindByText("Drag me"));
            ui.Window.Down(centre);
            ui.Window.Move(new Point(centre.X + 10, centre.Y));
            ui.Window.Up(new Point(centre.X + 10, centre.Y));
            Assert.IsNull(ui.Host.AppWindow.Native);
            Assert.AreEqual(0, ui.Window.ReleasePressRequests);
        }

        using (var ui = UITest.Mount(() => new Sharing()))
        {
            ui.Click(ui.FindByText("Share"));
            ui.Click(ui.FindAll(n => n is TextNode { Content: "Share" })[^1]);
            ui.RunUntilIdle();
        }
    }
}
