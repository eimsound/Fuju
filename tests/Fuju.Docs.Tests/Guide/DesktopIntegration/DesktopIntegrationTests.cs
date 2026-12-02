using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace DesktopIntegration.Tests;

[TestClass]
public sealed class FileDialogTests
{
    [TestMethod]
    public void TheOpenDialogGivesTheChosenFile()
    {
        using var ui = UITest.Mount(() => new Opener());

        ui.Click(ui.FindByText("Open…"));
        TestFileDialog dialog = ui.AnswerFileDialog("/Users/me/notes.md");

        Assert.AreEqual(FileDialogKind.Open, dialog.Kind);
        Assert.AreEqual("Text", dialog.Options.Filters[0].Name);
        Assert.AreEqual("notes.md", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void CancellingGivesNull()
    {
        using var ui = UITest.Mount(() => new Opener());

        ui.Click(ui.FindByText("Open…"));
        ui.CancelFileDialog();

        Assert.AreEqual("Nothing open", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void SaveAndFolderDialogsAskForWhatTheOptionsSay()
    {
        using var ui = UITest.Mount(() => new Saver());

        ui.Click(ui.FindByText("Save as…"));
        TestFileDialog save = ui.AnswerFileDialog("/Users/me/notes.txt");
        Assert.AreEqual(FileDialogKind.Save, save.Kind);
        Assert.AreEqual("notes.txt", save.Options.DefaultName);
        Assert.IsTrue(save.Options.ConfirmOverwrite);
        Assert.AreEqual("/Users/me/notes.txt", ui.Find<Saver>().Target);

        ui.Click(ui.FindByText("Choose folder…"));
        TestFileDialog folder = ui.AnswerFileDialog("/Users/me/Export");
        Assert.AreEqual(FileDialogKind.Folder, folder.Kind);
        Assert.AreEqual("/Users/me/Export", ui.Find<Saver>().Target);
    }

    [TestMethod]
    public void ADialogFromAMenuItemOutlivesTheMenu()
    {
        using var ui = UITest.Mount(() => new FileMenu());

        ui.Click(ui.FindByText("File"));
        ui.Click(ui.FindByText("Open…"));
        ui.RunAnimations();
        Assert.IsFalse(ui.Platform.Windows.OfType<TestPopup>().Any(p => !p.IsClosed), "The menu closed.");

        ui.AnswerFileDialog("/Users/me/plan.txt");
        Assert.AreEqual("plan.txt", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void ADialogFromALightDismissedPopupStaysButTheCodeInThePopupDoesNotResume()
    {
        using var ui = UITest.Mount(() => new RecentFiles());

        ui.Click(ui.FindByText("Recent"));
        ui.Click(ui.FindByText("Browse…"));
        ui.WindowFocused = false; // The dialog takes the focus: the popup is light-dismissed.
        Assert.IsFalse(ui.Find<RecentFiles>().Open);

        TestFileDialog? dialog = ui.OpenFileDialog;
        Assert.IsNotNull(dialog, "The dialog stays up.");
        ui.AnswerFileDialog("/Users/me/old.txt");

        Assert.AreEqual("Nothing open", ui.FindByTestId<TextNode>("opened").Content);
    }

    [TestMethod]
    public void ASynchronousClickHandlerOpensADialogToo()
    {
        var opener = new SyncOpener();
        using var ui = UITest.Mount(() => opener);

        ui.Click(ui.FindByText("Open…"));
        Assert.HasCount(1, ui.Window.FileDialogs);
        ui.Window.FileDialogs[0].Cancel();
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
