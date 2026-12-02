using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>The file dialog API on the fake platform: ownership, options, results, and its async and cancellation behaviour.</summary>
[TestClass]
public sealed class FileDialogTests
{
    private static readonly FileFilter Images = new("Images", "png", "jpg");

    [TestMethod]
    public void OpenFromAClickHandlerShowsOnItsWindowAndResumesOnTheUIThreadWithTheFile()
    {
        FileItem? chosen = null;
        int resumedOn = -1;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(async () =>
        {
            chosen = await FileDialog.Open(new() { Title = "Pick", Filters = [Images], Folder = "/tmp" });
            resumedOn = Environment.CurrentManagedThreadId;
        }));

        ui.Window.Click(button);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        Assert.AreEqual(FileDialogKind.Open, dialog.Kind);
        Assert.IsFalse(dialog.AllowsMultiple);
        Assert.AreEqual("Pick", dialog.Options.Title);
        Assert.AreEqual(Images, dialog.Options.Filters[0]);
        Assert.AreEqual("/tmp", dialog.Options.Folder);
        Assert.IsFalse(button.IsEnabled, "The handler is still running.");

        // The platform completes the dialog from another thread: the continuation still runs on the UI thread.
        Task.Run(() => dialog.Choose("/tmp/a.png")).Wait();
        Assert.IsNull(chosen, "Nothing resumes until the UI thread runs the continuation.");
        ui.PumpUntil(() => chosen is not null);
        Assert.AreEqual("/tmp/a.png", chosen!.Path);
        Assert.AreEqual("a.png", chosen.Name);
        Assert.AreEqual(Environment.CurrentManagedThreadId, resumedOn);
        Assert.IsTrue(button.IsEnabled);
    }

    [TestMethod]
    public void CancellingByTheUserGivesNullOrEmpty()
    {
        FileItem? single = new("/x");
        FileItem[]? many = null;
        StackLayout one = null!, several = null!;
        using var ui = Harness.Open(() => Row(
            one = Stack().Width(50).Height(50).Clickable(async () => single = await FileDialog.Open()),
            several = Stack().Width(50).Height(50).Clickable(async () => many = await FileDialog.OpenMany(new() { Filters = [Images] }))));

        ui.Window.Click(one);
        ui.Window.FileDialogs[0].Cancel();
        ui.Pump();
        Assert.IsNull(single);

        ui.Window.Click(several);
        Assert.IsTrue(ui.Window.FileDialogs[1].AllowsMultiple);
        ui.Window.FileDialogs[1].Cancel();
        ui.Pump();
        Assert.IsNotNull(many);
        Assert.IsEmpty(many);
        _ = several;
    }

    [TestMethod]
    public void OpenManyReturnsEveryFileInOrder()
    {
        FileItem[]? files = null;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(async () => files = await FileDialog.OpenMany()));
        ui.Window.Click(button);
        ui.Window.FileDialogs[0].Choose("/a", "/b", "/c");
        ui.Pump();
        CollectionAssert.AreEqual(new[] { "/a", "/b", "/c" }, Array.ConvertAll(files!, f => f.Path));
    }

    [TestMethod]
    public void SaveAndFolderDialogsPassTheirKindAndOptions()
    {
        StackLayout save = null!, folder = null!;
        FileItem? saved = null, chosenFolder = null;
        using var ui = Harness.Open(() => Row(
            save = Stack().Width(50).Height(50).Clickable(async () =>
                saved = await FileDialog.Save(new() { DefaultName = "report.txt", ConfirmOverwrite = false, Filters = [new("Text", "txt")] })),
            folder = Stack().Width(50).Height(50).Clickable(async () => chosenFolder = await FileDialog.ChooseFolder())));

        ui.Window.Click(save);
        TestFileDialog dialog = ui.Window.FileDialogs[0];
        Assert.AreEqual(FileDialogKind.Save, dialog.Kind);
        Assert.AreEqual("report.txt", dialog.Options.DefaultName);
        Assert.IsFalse(dialog.Options.ConfirmOverwrite);
        dialog.Choose("/home/report.txt");

        ui.Window.Click(folder);
        Assert.AreEqual(FileDialogKind.Folder, ui.Window.FileDialogs[1].Kind);
        Assert.IsTrue(new FileDialogOptions().ConfirmOverwrite, "Overwrite confirmation is on by default.");
        ui.Window.FileDialogs[1].Choose("/home/");
        ui.Pump();
        Assert.AreEqual("/home/report.txt", saved!.Path);
        Assert.AreEqual("home", chosenFolder!.Name, "A folder's name ignores a trailing separator.");
    }

    [TestMethod]
    public void DisposingTheScopeThatAskedClosesTheDialogAndNothingAfterTheAwaitRuns()
    {
        var shown = new Signal<bool>(true);
        StackLayout button = null!;
        int after = 0;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => button = Stack().Width(50).Height(50).Clickable(async () =>
        {
            _ = await FileDialog.Open();
            after++;
        }))));

        ui.Window.Click(button);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        Assert.IsTrue(dialog.IsOpen);
        shown.Value = false;
        ui.Settle();
        Assert.IsTrue(dialog.ClosedByToken, "The component went away: the dialog closes.");
        Assert.IsFalse(dialog.IsOpen);
        Assert.IsTrue(dialog.Task.IsCanceled);
        ui.Pump();
        Assert.AreEqual(0, after);
    }

    [TestMethod]
    public void ClosingTheWindowClosesItsDialog()
    {
        StackLayout button = null!;
        var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(async () => _ = await FileDialog.Open()));
        ui.Window.Click(button);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        ui.Dispose();
        Assert.IsTrue(dialog.ClosedByToken);
    }

    [TestMethod]
    public void TheCallersTokenClosesTheDialogAndCancelsTheTask()
    {
        using var cancel = new CancellationTokenSource();
        Task<FileItem?>? open = null;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(() =>
        {
            open = FileDialog.Open(null, cancel.Token);
            return Task.CompletedTask;
        }));
        ui.Window.Click(button);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        Assert.IsTrue(dialog.Token.CanBeCanceled);
        cancel.Cancel();
        ui.Pump();
        Assert.IsTrue(dialog.ClosedByToken);
        Assert.IsTrue(open!.IsCanceled);
    }

    [TestMethod]
    public void AnAlreadyCancelledTokenShowsNothing()
    {
        Task<FileItem?>? open = null;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(() =>
        {
            open = FileDialog.Open(null, new CancellationToken(canceled: true));
            return Task.CompletedTask;
        }));
        ui.Window.Click(button);
        Assert.IsEmpty(ui.Window.FileDialogs);
        ui.Pump();
        Assert.IsTrue(open!.IsCanceled);
    }

    [TestMethod]
    public void OutsideAnyComponentTheOwnerMustBeGiven()
    {
        using var ui = Harness.Open(() => Stack());
        Assert.ThrowsExactly<InvalidOperationException>(() => FileDialog.Open());
        Task<FileItem?> open = FileDialog.Open(new() { Owner = ui.Host.AppWindow });
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        dialog.Choose("/a");
        ui.PumpUntil(() => open.IsCompleted);
        Assert.AreEqual("/a", open.Result!.Path);
    }
}
