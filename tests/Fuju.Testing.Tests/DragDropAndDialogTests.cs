using Fuju.Input;
using Fuju.Platform;
using static Fuju.UI;

namespace Fuju.Testing.Tests;

/// <summary>A small file list, as an application would write it: files open from a dialog or dropped in, cards dragged to a bin.</summary>
internal sealed partial class FileList : Component
{
    [State] public partial string? Status { get; set; }

    [State] public partial int Removed { get; set; }

    protected override Node Build() =>
        Column(
            Text(() => Status ?? "").TestId("status"),
            Button("Open", async () => Status = (await FilePicker.PickFile(new() { Types = [new("Text", "txt")] }))?.Name ?? "cancelled").TestId("open"),
            Stack(Text("Drop files here")).Padding(16).TestId("drop")
                .DropTarget(DragEffects.Copy, DataFormat.Files)
                .OnDrop(async e => Status = (await e.Data.GetFilesAsync())?.Length + " dropped"),
            Text("Card").TestId("card")
                .DragSource(() => new DragContent { Text = () => "card", AllowedEffects = DragEffects.Move }, result =>
                {
                    if (result.Effect == DragEffects.Move)
                        Removed++;
                }),
            Stack(Text("Bin")).Padding(16).TestId("bin")
                .DropTarget(DragEffects.Move, DataFormat.Text)
                .OnDrop(e => Status = "binned")
        ).Gap(8);
}

[TestClass]
public sealed class DragDropAndDialogTests
{
    [TestMethod]
    public void AFilePickerIsAnsweredOrCancelledByIntent()
    {
        using var ui = UITest.Mount(() => new FileList(), new Size(320, 400));
        ui.Click(ui.FindByTestId("open"));
        TestFilePicker dialog = ui.AnswerFilePicker("/home/notes.txt");
        Assert.AreEqual(FilePickerKind.Open, dialog.Kind);
        Assert.AreEqual("txt", dialog.Request.Types[0].Extensions[0]);
        Assert.AreEqual("notes.txt", ui.FindByTestId<TextNode>("status").Content);
        Assert.IsNull(ui.OpenFilePicker);

        ui.Click(ui.FindByTestId("open"));
        ui.CancelFilePicker();
        Assert.AreEqual("cancelled", ui.FindByTestId<TextNode>("status").Content);
        Assert.ThrowsExactly<UITestException>(() => ui.AnswerFilePicker("/x"));
    }

    [TestMethod]
    public void FilesDroppedFromAnotherApplicationReachTheTarget()
    {
        using var ui = UITest.Mount(() => new FileList(), new Size(320, 400));
        Assert.AreEqual(DragEffects.Copy, ui.DropFiles(ui.FindByTestId("drop"), "/a.txt", "/b.txt"));
        Assert.AreEqual("2 dropped", ui.FindByTestId<TextNode>("status").Content);
        Assert.AreEqual(DragEffects.None, ui.DropText(ui.FindByTestId("drop"), "not files"), "The target takes files only.");
    }

    [TestMethod]
    public void ADragSourceIsDraggedOntoATargetAndToldWhatTheDropDid()
    {
        using var ui = UITest.Mount(() => new FileList(), new Size(320, 400));
        var list = ui.Find<FileList>();
        Assert.AreEqual(DragEffects.Move, ui.DragAndDrop(ui.FindByTestId("card"), ui.FindByTestId("bin")));
        Assert.AreEqual("binned", ui.FindByTestId<TextNode>("status").Content);
        Assert.AreEqual(1, list.Removed, "A move asks the source to remove what it dragged.");

        Assert.AreEqual(DragEffects.None, ui.DragAndDrop(ui.FindByTestId("card"), ui.FindByTestId("drop")), "Text is not files.");
        Assert.AreEqual(1, list.Removed);
        Assert.ThrowsExactly<UITestException>(() => ui.DragAndDrop(ui.FindByTestId("bin"), ui.FindByTestId("drop")), "The bin is no drag source.");
    }
}
