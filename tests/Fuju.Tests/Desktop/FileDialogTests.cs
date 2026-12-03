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
}
