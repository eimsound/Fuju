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
            ui.AnswerFilePicker(new TestFile("notes.md", "# Notes"));
            Assert.AreEqual("# Notes", ui.FindByTestId<TextNode>("content").Content);
        }

        using (var ui = UITest.Mount(() => new Editor()))
        {
            var file = new TestFile("notes.txt");
            ui.Find<Editor>().Body = "first";
            ui.Click(ui.FindByText("Save"));
            ui.AnswerFilePicker(file);
            ui.Find<Editor>().Body = "second";
            ui.Click(ui.FindByText("Save"));
            Assert.IsNull(ui.OpenFilePicker, "The second save asks nothing.");
            Assert.AreEqual("second", file.Text);
        }

        using (var ui = UITest.Mount(() => new Exporter()))
        {
            var folder = new TestFolder("Export");
            ui.Click(ui.FindByText("Export to folder…"));
            ui.AnswerFilePicker(folder);
            Assert.AreEqual("month,total\n", ((TestFile)folder.Items.Single()).Text);
        }

        string recent = Path.Combine(Path.GetTempPath(), "fuju-recent-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(recent, "x");
        try
        {
            Dictionary<string, string> stored;
            using (var first = UITest.Mount(() => new RecentDocument()))
            {
                first.Click(first.FindByText("Open…"));
                first.AnswerFilePicker(recent);
                stored = new(first.Platform.Settings);
            }

            using var ui = UITest.Mount(() => new RecentDocument(), new TestOptions { Settings = stored }); // A later run.
            ui.Click(ui.FindByText("Reopen last"));
            ui.RunUntil(() => ui.FindByTestId<TextNode>("recent").Content == Path.GetFileName(recent));
        }
        finally
        {
            File.Delete(recent);
        }

        using (var ui = UITest.Mount(() => new FileMenu()))
        {
            ui.Click(ui.FindByText("File"));
            ui.Click(ui.FindByText("Open…"));
            ui.RunAnimations();
            ui.AnswerFilePicker("/Users/me/plan.txt");
            Assert.AreEqual("plan.txt", ui.FindByTestId<TextNode>("opened").Content);
        }

        using (var ui = UITest.Mount(() => new RecentFiles()))
        {
            ui.Click(ui.FindByText("Recent"));
            ui.Click(ui.FindByText("Browse…"));
            ui.WindowFocused = false;
            ui.AnswerFilePicker("/Users/me/old.txt");
            Assert.AreEqual("old.txt", ui.Find<RecentFiles>().Opened);
        }

        var syncOpener = new SyncOpener();
        using (var ui = UITest.Mount(() => syncOpener))
        {
            ui.Click(ui.FindByText("Open…"));
            ui.Window.FilePickers[0].Cancel();
            Assert.IsNull(ui.Await(syncOpener.Pending!));
        }

        string opened = Path.Combine(Path.GetTempPath(), "fuju-docs-" + Guid.NewGuid().ToString("N") + ".md");
        File.WriteAllText(opened, "# Notes");
        try
        {
            UITest.Run(new MarkdownApp(), ui =>
            {
                ui.Platform.RequestOpenFromSystem(FileItem.FromPath(opened));
                ui.RunUntil(() => ui.FindByTestId<TextNode>("body").Content == "# Notes");
            });
        }
        finally
        {
            File.Delete(opened);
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

        using (var ui = UITest.Mount(() => new MessageBox()))
        {
            ui.Focus(ui.FindByTestId("draft"));
            ui.Platform.TestClipboard.Image = [0x89, 0x50, 0x4E, 0x47];
            ui.PressShortcut('v');
            ui.Platform.TestClipboard.Text = "hello";
            ui.PressShortcut('v');
            ui.RunUntilIdle();
            Assert.AreEqual("1 pictures", ui.FindByTestId<TextNode>("pictures").Content);
            Assert.AreEqual("hello", ui.FindByTestId<TextEditorNode>("draft").Text);
        }

        using (var ui = UITest.Mount(() => new NotePad()))
        {
            ui.Focus(ui.FindByTestId("pad"));
            var copied = new ClipboardContent("bold"); // As a browser copies bold text.
            copied.Set("text/html", "<b>bold</b>");
            _ = ui.Platform.TestClipboard.SetContentAsync(copied);
            ui.PressShortcut('v');
            ui.RunUntilIdle();
            Assert.AreEqual("HTML: <b>bold</b>", ui.FindByTestId<TextNode>("pad").Content);

            ui.Platform.TestClipboard.Text = "plain";
            ui.PressShortcut('v');
            ui.RunUntilIdle();
            Assert.AreEqual("plain", ui.FindByTestId<TextNode>("pad").Content);
        }

        using (var ui = UITest.Mount(() => new FileShelf()))
        {
            StorageItem[] files = [StorageItem.FromPath("/tmp/a.txt"), StorageItem.FromPath("/tmp/b.png")];
            ui.Focus(ui.FindByTestId("shelf"));
            ui.Platform.TestClipboard.Files = files;
            ui.PressShortcut('v');
            ui.RunUntilIdle();
            Assert.AreEqual("a.txt, b.png", ui.FindByTestId<TextNode>("shelf").Content);
            ui.Platform.TestClipboard.Text = "text";
            ui.PressShortcut('c');
            CollectionAssert.AreEqual(files, ui.Platform.TestClipboard.Files);
        }

        using (var ui = UITest.Mount(() => new PicturePad()))
        {
            ui.Focus(ui.FindByTestId("picture-pad"));
            byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            _ = ui.Platform.TestClipboard.SetImageAsync(png);
            ui.PressShortcut('v');
            ui.RunUntilIdle();
            Assert.AreEqual("8 bytes", ui.FindByTestId<TextNode>("picture-pad").Content);
            CollectionAssert.AreEqual(png, ui.Find<PicturePad>().Png);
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
