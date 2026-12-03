using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class FilePickerTests
{
    [TestMethod]
    public void TheOpenPickerGivesAFileToRead()
    {
        using var ui = UITest.Mount(() => new Opener());

        ui.Click(ui.FindByText("Open…"));
        TestFilePicker picker = ui.AnswerFilePicker(new TestFile("notes.md", "# Notes"));

        Assert.AreEqual(FilePickerKind.Open, picker.Kind);
        Assert.AreEqual("Text", picker.Request.Types[0].Name);
        Assert.AreEqual("notes.md", ui.FindByTestId<TextNode>("opened").Content);
        Assert.AreEqual("# Notes", ui.FindByTestId<TextNode>("content").Content);
    }

    [TestMethod]
    public void CancellingGivesNull()
    {
        using var ui = UITest.Mount(() => new Opener());

        ui.Click(ui.FindByText("Open…"));
        ui.CancelFilePicker();

        Assert.AreEqual("Nothing open", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void SavingAsksOnceAndThenWritesTheSameFile()
    {
        using var ui = UITest.Mount(() => new Editor());
        var editor = ui.Find<Editor>();
        editor.Body = "first";

        ui.Click(ui.FindByText("Save"));
        var file = new TestFile("notes.txt");
        TestFilePicker save = ui.AnswerFilePicker(file);
        Assert.AreEqual(FilePickerKind.Save, save.Kind);
        Assert.AreEqual("notes.txt", save.Request.SuggestedName);
        Assert.AreEqual("first", file.Text);

        editor.Body = "second";
        ui.Click(ui.FindByText("Save"));
        Assert.IsNull(ui.OpenFilePicker, "The second save asks nothing.");
        Assert.AreEqual("second", file.Text);
    }

    [TestMethod]
    public void AFolderIsListedAndWrittenThroughTheItem()
    {
        using var ui = UITest.Mount(() => new Exporter());
        var folder = new TestFolder("Export");

        ui.Click(ui.FindByText("Export to folder…"));
        TestFilePicker picker = ui.AnswerFilePicker(folder);

        Assert.AreEqual(FilePickerKind.Folder, picker.Kind);
        Assert.AreEqual("Export", ui.Find<Exporter>().Exported);
        Assert.AreEqual("month,total\n", ((TestFile)folder.Items.Single()).Text);
    }

    [TestMethod]
    public void ARememberedFileIsReopened()
    {
        string path = Path.Combine(Path.GetTempPath(), "fuju-recent-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, "x");
        try
        {
            Dictionary<string, string> stored;
            using (var first = UITest.Mount(() => new RecentDocument()))
            {
                first.Click(first.FindByText("Open…"));
                first.AnswerFilePicker(path);
                stored = new(first.Platform.Settings);
            }

            using var ui = UITest.Mount(() => new RecentDocument(), new TestOptions { Settings = stored }); // A later run.
            Assert.AreEqual("Nothing open", ui.FindByTestId<TextNode>("recent").Content);
            ui.Click(ui.FindByText("Reopen last"));
            ui.RunUntil(() => ui.FindByTestId<TextNode>("recent").Content != "Nothing open");
            Assert.AreEqual(Path.GetFileName(path), ui.FindByTestId<TextNode>("recent").Content);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void APickerFromAMenuItemOutlivesTheMenu()
    {
        using var ui = UITest.Mount(() => new FileMenu());

        ui.Click(ui.FindByText("File"));
        ui.Click(ui.FindByText("Open…"));
        ui.RunAnimations();
        Assert.IsFalse(ui.Platform.Windows.OfType<TestPopup>().Any(p => !p.IsClosed), "The menu closed.");

        ui.AnswerFilePicker("/Users/me/plan.txt");
        Assert.AreEqual("plan.txt", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void APickerFromALightDismissedPopupStaysButTheCodeInThePopupDoesNotResume()
    {
        using var ui = UITest.Mount(() => new RecentFiles());

        ui.Click(ui.FindByText("Recent"));
        ui.Click(ui.FindByText("Browse…"));
        ui.WindowFocused = false; // The picker takes the focus: the popup is light-dismissed.
        Assert.IsFalse(ui.Find<RecentFiles>().Open);

        Assert.IsNotNull(ui.OpenFilePicker, "The picker stays up.");
        ui.AnswerFilePicker("/Users/me/old.txt");

        Assert.AreEqual("Nothing open", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void ASynchronousClickHandlerOpensAPickerToo()
    {
        var opener = new SyncOpener();
        using var ui = UITest.Mount(() => opener);

        ui.Click(ui.FindByText("Open…"));
        Assert.HasCount(1, ui.Window.FilePickers);
        ui.Window.FilePickers[0].Cancel();
        Assert.IsNull(ui.Await(opener.Pending!));
    }
}

[TestClass]
public sealed class DragAndDropTests
{
    [TestMethod]
    public void FilesDroppedFromAnotherApplicationAreRead()
    {
        using var ui = UITest.Mount(() => new Attachments());

        DragEffects effect = ui.DropFiles(ui.FindByTestId("drop"), "/Users/me/a.png", "/Users/me/b.png");

        Assert.AreEqual(DragEffects.Copy, effect);
        Assert.AreEqual("a.png, b.png", ui.FindByTestId<TextNode>("drop").Content);
    }

    [TestMethod]
    public void ACardDraggedWithinTheApplicationMovesAsTheSameObject()
    {
        using var ui = UITest.Mount(() => new Board());
        var board = ui.Find<Board>();
        Card card = board.Todo[0];

        DragEffects effect = ui.DragAndDrop(ui.FindByText("Write the guide"), ui.FindByTestId("done"));

        Assert.AreEqual(DragEffects.Move, effect);
        Assert.AreSame(card, board.Done.Single());
        Assert.IsEmpty(board.Todo);
    }

    [TestMethod]
    public void FormatsAreVisibleWhileHoveringAndTextIsReadAfterTheDrop()
    {
        using var ui = UITest.Mount(() => new TextTarget());

        Assert.AreEqual(DragEffects.Copy, ui.DropText(ui.FindByTestId("text"), "hello"));
        Assert.AreEqual("hello", ui.FindByTestId<TextNode>("text").Content);
    }

    [TestMethod]
    public void ReadingDuringHoverThrows()
    {
        TextTarget? target = null;
        using var ui = UITest.Mount(() => (target = new TextTarget()).Hasty());

        ui.DropText(ui.FindByTestId("hasty"), "hello");

        Assert.IsInstanceOfType<InvalidOperationException>(target!.ReadDuringHover);
    }

    [TestMethod]
    public void TheBehaviourAppliedLastWins()
    {
        using var ui = UITest.Mount(() => new TwoBehaviours());

        Assert.AreEqual(DragEffects.Move, ui.DragAndDrop(ui.FindByTestId("drag-source-wins"), ui.FindByTestId("bin")));
        Assert.AreEqual(0, ui.Find<TwoBehaviours>().Moves);

        Assert.ThrowsExactly<UITestException>(() => ui.DragAndDrop(ui.FindByTestId("draggable-wins"), ui.FindByTestId("bin")));
        Assert.IsGreaterThan(0, ui.Find<TwoBehaviours>().Moves);
    }
}

[TestClass]
public sealed class ClipboardTests
{
    [TestMethod]
    public void CopyAndPasteGoThroughTheSystemClipboard()
    {
        using var ui = UITest.Mount(() => new Swatch());
        ui.Focus(ui.FindByTestId("swatch"));

        ui.PressShortcut('c');
        Assert.AreEqual("#0F6CBD", ui.Platform.TestClipboard.Text);

        ui.Platform.TestClipboard.Text = "#C42B1C";
        ui.PressShortcut('v');
        Assert.AreEqual("#C42B1C", ui.FindByTestId<TextNode>("swatch").Content);
    }

    [TestMethod]
    public void ACopyButtonReachesTheClipboardFromAClick()
    {
        using var ui = UITest.Mount(() => new Snippet("var x = 1;"));
        ui.Click(ui.FindByText("Copy"));
        ui.RunUntilIdle();
        Assert.AreEqual("var x = 1;", ui.Platform.TestClipboard.Text);
        Assert.AreEqual("Copied", ui.FindByTestId<TextNode>("status").Content);
    }
}

[TestClass]
public sealed class SettingsTests
{
    [TestMethod]
    public void SettingsAreReadFromAndStoredWhereTheSystemKeepsThem()
    {
        using var ui = UITest.Mount(() => new Preferences(), new TestOptions { Settings = new() { ["recentCount"] = "8" } });
        Assert.AreEqual("Showing 8 recent files", ui.FindByTestId<TextNode>("recent").Content);
        ui.Click(ui.FindByText("Show more"));
        Assert.AreEqual("Showing 9 recent files", ui.FindByTestId<TextNode>("recent").Content);
        Assert.AreEqual("9", ui.Platform.Settings["recentCount"]);
    }
}
