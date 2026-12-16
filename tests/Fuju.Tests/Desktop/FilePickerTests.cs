using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>The file picker API on the fake platform: ownership, options, results, saving, and its async and cancellation behaviour.</summary>
[TestClass]
public sealed class FilePickerTests
{
    private static readonly FileType Images = new("Images", "png", ".jpg");

    [TestMethod]
    public void PickFromAClickHandlerShowsOnItsWindowAndResumesOnTheUIThreadWithAReadableFile()
    {
        string? read = null;
        int resumedOn = -1;
        StackLayout button = null!;
        var start = new TestFolder("Pictures");
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(async () =>
        {
            FileItem? file = await FilePicker.PickFile(new() { Title = "Pick", Types = [Images], StartIn = start });
            read = file is null ? "cancelled" : await file.ReadAllTextAsync();
            resumedOn = Environment.CurrentManagedThreadId;
        }));

        ui.Window.Click(button);
        TestFilePicker picker = ui.Window.FilePickers.Single();
        Assert.AreEqual(FilePickerKind.Open, picker.Kind);
        Assert.IsFalse(picker.Request.AllowsMultiple);
        Assert.AreEqual("Pick", picker.Request.Title);
        Assert.AreSame(Images, picker.Request.Types[0]);
        CollectionAssert.AreEqual(new[] { "png", "jpg" }, Images.Extensions, "Extensions are kept without the dot.");
        Assert.AreSame(start, picker.Request.StartIn);
        Assert.IsFalse(button.IsEnabled, "The handler is still running.");

        // The platform completes the picker from another thread: the continuation still runs on the UI thread.
        Task.Run(() => picker.Choose(new TestFile("a.png", "pixels"))).Wait();
        Assert.IsNull(read, "Nothing resumes until the UI thread runs the continuation.");
        ui.PumpUntil(() => read is not null);
        Assert.AreEqual("pixels", read);
        Assert.AreEqual(Environment.CurrentManagedThreadId, resumedOn);
        Assert.IsTrue(button.IsEnabled);
    }

    [TestMethod]
    public void CancellingByTheUserGivesNullOrEmpty()
    {
        FileItem? single = new TestFile("x");
        FileItem[]? many = null;
        FolderItem? folder = new TestFolder("x");
        StackLayout one = null!, several = null!, folders = null!;
        using var ui = Harness.Open(() => Row(
            one = Stack().Width(50).Height(50).Clickable(async () => single = await FilePicker.PickFile()),
            several = Stack().Width(50).Height(50).Clickable(async () => many = await FilePicker.PickFiles(new() { Types = [Images] })),
            folders = Stack().Width(50).Height(50).Clickable(async () => folder = await FilePicker.PickFolder())));

        ui.Window.Click(one);
        ui.Window.FilePickers[0].Cancel();
        ui.Window.Click(several);
        Assert.IsTrue(ui.Window.FilePickers[1].Request.AllowsMultiple);
        ui.Window.FilePickers[1].Cancel();
        ui.Window.Click(folders);
        Assert.AreEqual(FilePickerKind.Folder, ui.Window.FilePickers[2].Kind);
        ui.Window.FilePickers[2].Cancel();
        ui.Pump();
        Assert.IsNull(single);
        Assert.IsNotNull(many);
        Assert.IsEmpty(many);
        Assert.IsNull(folder);
    }

    [TestMethod]
    public void SaveWritesTheContentIntoTheChosenFileAndReturnsIt()
    {
        StackLayout save = null!;
        FileItem? saved = null;
        using var ui = Harness.Open(() => save = Stack().Width(50).Height(50).Clickable(async () =>
            saved = await FilePicker.Save(new() { SuggestedName = "report.txt", Types = [FileType.Text] }, "Quarterly")));

        ui.Window.Click(save);
        TestFilePicker picker = ui.Window.FilePickers.Single();
        Assert.AreEqual(FilePickerKind.Save, picker.Kind);
        Assert.AreEqual("report.txt", picker.Request.SuggestedName);
        Assert.AreSame(FileType.Text, picker.Request.Types[0]);
        var target = new TestFile("report.txt", "old content that is longer");
        picker.Choose(target);
        ui.PumpUntil(() => saved is not null);
        Assert.AreSame(target, saved);
        Assert.AreEqual("Quarterly", target.Text, "The content is replaced, not overwritten in place.");
        Assert.AreEqual(1, target.Writes);
    }

    [TestMethod]
    public void AFailingWriteFailsTheSave()
    {
        Exception? failure = null;
        StackLayout save = null!;
        using var ui = Harness.Open(() => save = Stack().Width(50).Height(50).Clickable(async () =>
        {
            try
            {
                await FilePicker.Save(new(), (_, _) => throw new InvalidDataException("No content"));
            }
            catch (InvalidDataException e)
            {
                failure = e;
            }
        }));

        ui.Window.Click(save);
        ui.Window.FilePickers.Single().Choose(new TestFile("a.txt"));
        ui.PumpUntil(() => failure is not null);
        Assert.AreEqual("No content", failure!.Message);
    }

    [TestMethod]
    public void WithoutPickersTheCallsShowNothingAndReturnAsCancelled()
    {
        bool? supported = null;
        Task<FileItem?>? open = null;
        Task<FileItem[]>? many = null;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(() =>
        {
            supported = FilePicker.IsSupported;
            open = FilePicker.PickFile();
            many = FilePicker.PickFiles();
            return Task.CompletedTask;
        }));
        ui.Window.FilePickersSupported = false;

        ui.Window.Click(button);
        Assert.IsFalse(supported);
        Assert.IsEmpty(ui.Window.FilePickers);
        Assert.IsTrue(open!.IsCompletedSuccessfully);
        Assert.IsNull(open.Result);
        Assert.IsEmpty(many!.Result);
    }

    [TestMethod]
    public void DisposingTheAskingScopeCancelsThePickerAndRunsCleanup()
    {
        var shown = new Signal<bool>(true);
        StackLayout button = null!;
        int after = 0;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => button = Stack().Width(50).Height(50).Clickable(async () =>
        {
            try
            {
                _ = await FilePicker.PickFile();
            }
            finally
            {
                after++;
            }
        }))));

        ui.Window.Click(button);
        TestFilePicker picker = ui.Window.FilePickers.Single();
        Assert.IsTrue(picker.IsOpen);
        shown.Value = false;
        ui.Settle();
        Assert.IsTrue(picker.ClosedByToken, "The component went away: the picker closes.");
        Assert.IsFalse(picker.IsOpen);
        Assert.IsTrue(picker.Task.IsCanceled);
        ui.Pump();
        Assert.AreEqual(1, after);
    }

    [TestMethod]
    public void TheCallersTokenClosesThePickerAndCancelsTheTask()
    {
        using var cancel = new CancellationTokenSource();
        Task<FileItem?>? open = null;
        StackLayout button = null!;
        using var ui = Harness.Open(() => button = Stack().Width(50).Height(50).Clickable(() =>
        {
            open = FilePicker.PickFile(null, cancel.Token);
            return Task.CompletedTask;
        }));
        ui.Window.Click(button);
        TestFilePicker picker = ui.Window.FilePickers.Single();
        Assert.IsTrue(picker.Token.CanBeCanceled);
        cancel.Cancel();
        ui.Pump();
        Assert.IsTrue(picker.ClosedByToken);
        Assert.IsTrue(open!.IsCanceled);
    }

    [TestMethod]
    public void OutsideAnyComponentTheOwnerMustBeGiven()
    {
        using var ui = Harness.Open(() => Stack());
        Assert.ThrowsExactly<InvalidOperationException>(() => FilePicker.PickFile());
        Task<FileItem?> open = FilePicker.PickFile(new() { Owner = ui.Host.AppWindow });
        TestFilePicker picker = ui.Window.FilePickers.Single();
        picker.Choose("/a");
        ui.PumpUntil(() => open.IsCompleted);
        Assert.AreEqual("/a", open.Result!.LocalPath);
    }
}
