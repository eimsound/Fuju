using Fuju;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class DesktopIntegrationTests
{
    [TestMethod]
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Opener()))
        {
            ui.Click(ui.FindByText("Open…"));
            ui.AnswerFileDialog("/Users/me/notes.md");
            Assert.AreEqual("notes.md", ui.FindByTestId<TextNode>("opened").Content);
        }

        using (var ui = UITest.Mount(() => new Saver()))
        {
            ui.Click(ui.FindByText("Save as…"));
            ui.AnswerFileDialog("/Users/me/notes.txt");
            ui.Click(ui.FindByText("Choose folder…"));
            ui.AnswerFileDialog("/Users/me/Export");
        }

        using (var ui = UITest.Mount(() => new FileMenu()))
        {
            ui.Click(ui.FindByText("File"));
            ui.Click(ui.FindByText("Open…"));
            ui.RunAnimations();
            ui.AnswerFileDialog("/Users/me/plan.txt");
        }

        using (var ui = UITest.Mount(() => new RecentFiles()))
        {
            ui.Click(ui.FindByText("Recent"));
            ui.Click(ui.FindByText("Browse…"));
            ui.WindowFocused = false;
            ui.AnswerFileDialog("/Users/me/old.txt");
        }

        var syncOpener = new SyncOpener();
        using (var ui = UITest.Mount(() => syncOpener))
        {
            ui.Click(ui.FindByText("Open…"));
            ui.Window.FileDialogs[0].Cancel();
            Assert.IsNull(ui.Await(syncOpener.Pending!));
        }

        using (var ui = UITest.Mount(() => new Attachments()))
            Assert.AreEqual(DragEffects.Copy, ui.DropFiles(ui.FindByTestId("drop"), "/Users/me/a.png"));

        using (var ui = UITest.Mount(() => new Board()))
            Assert.AreEqual(DragEffects.Move, ui.DragAndDrop(ui.FindByText("Write the guide"), ui.FindByTestId("done")));

        using (var ui = UITest.Mount(() => new TextTarget()))
            Assert.AreEqual(DragEffects.Copy, ui.DropText(ui.FindByTestId("text"), "hello"));

        TextTarget? hastyTarget = null;
        using (var ui = UITest.Mount(() => (hastyTarget = new TextTarget()).Hasty()))
        {
            ui.DropText(ui.FindByTestId("hasty"), "hello");
            Assert.IsInstanceOfType<InvalidOperationException>(hastyTarget!.ReadDuringHover);
        }

        using (var ui = UITest.Mount(() => new TwoBehaviours()))
            Assert.AreEqual(DragEffects.Move, ui.DragAndDrop(ui.FindByTestId("drag-source-wins"), ui.FindByTestId("bin")));

        using (var ui = UITest.Mount(() => new Swatch()))
        {
            ui.Focus(ui.FindByTestId("swatch"));
            ui.PressShortcut('c');
            ui.Platform.TestClipboard.Text = "#C42B1C";
            ui.PressShortcut('v');
            Assert.AreEqual("#C42B1C", ui.FindByTestId<TextNode>("swatch").Content);
        }

        using (var ui = UITest.Mount(() => new Snippet("var x = 1;")))
        {
            ui.Click(ui.FindByText("Copy"));
            ui.RunUntilIdle();
            Assert.AreEqual("var x = 1;", ui.Platform.TestClipboard.Text);
        }

        using (var ui = UITest.Mount(() => new Preferences(), new TestOptions { Settings = new() { ["recentCount"] = "8" } }))
        {
            ui.Click(ui.FindByText("Show more"));
            Assert.AreEqual("9", ui.Platform.Settings["recentCount"]);
        }

        NoteMenus.Saved.Value = 0;
        UITest.Run(new MenuNotesApp(), ui =>
        {
            ui.Click(ui.FindByText("File"));
            ui.Click(ui.FindByText("Save"));
            Assert.AreEqual("Saved 1 times", ui.FindByTestId<TextNode>("saved").Content);
        });

        using (var ui = UITest.Mount(() => new ExportPanel()))
        {
            ui.Click(ui.FindByText("Export"));
            ui.Click(ui.FindByText("Withdraw"));
        }

        using (var ui = UITest.Mount(() => new ReminderPanel()))
        {
            ui.Click(ui.FindByText("Remind me"));
            StringAssert.StartsWith(ui.Find<ReminderPanel>().Status, "Not shown: ");
        }

        using (var ui = UITest.Mount(() => new DownloadPanel()))
            ui.Click(ui.FindByText("Download"));

        using (var ui = UITest.Mount(() => new About()))
        {
            ui.Tab();
            ui.Press(Key.Enter);
            ui.Click(ui.FindByText("Write to us"));
        }

        using (var ui = UITest.Mount(() => new Contact("+15550100")))
        {
            ui.Click(ui.FindByText("Call"));
            Assert.AreEqual("tel:+15550100", ui.Platform.OpenedUris.Single().AbsoluteUri);
        }

        SyncApp.Syncs.Value = 0;
        UITest.Run(new SyncApp(), ui => Assert.AreEqual("Synced 0 times", ui.FindByTestId<TextNode>("syncs").Content));

        using (var ui = UITest.Mount(() => new UploadStatus()))
        {
            ui.Click(ui.FindByText("Upload"));
            Assert.AreEqual(1, ui.Find<UploadStatus>().Uploads);
        }

        UITest.Run(new InboxApp(), ui =>
        {
            ui.Host.AppWindow.Hide();
            ui.Host.AppWindow.Activate();
            ui.Window.RequestClose();
            Assert.IsTrue(ui.Window.IsClosed);
        });

        var macPlatform = new TestPlatform { BehavesAsMacOS = true };
        var historyApp = new HistoryApp();
        macPlatform.Script = p =>
        {
            p.Windows[0].RequestClose();
            historyApp.ShowMainWindow();
            _ = historyApp.Quit();
            p.DrainPosted();
        };
        App.Run(historyApp, macPlatform);
        Assert.IsTrue(macPlatform.QuitRequested);
    }
}
