using static Fuju.UI;

namespace Fuju.Testing.Tests;

/// <summary>An editor with a File menu whose "Open…" asks for a file, as an application writes it.</summary>
internal sealed partial class MenuEditor : Component
{
    [State] public partial string? Document { get; set; }

    protected override Node Build() =>
        Column(
            Button("File", () => { }).TestId("file").MenuFlyout(MenuFlyoutItem("Open…", () => _ = OpenAsync())),
            Text(() => Document ?? "").TestId("document"));

    private async Task OpenAsync() => Document = (await FilePicker.PickFile())?.Name ?? "cancelled";
}

[TestClass]
public sealed class MenuDialogTests
{
    [TestMethod]
    public void OpenInAMenuGetsTheAnswerAfterTheMenuHasClosed()
    {
        using var ui = UITest.Mount(() => new MenuEditor(), new Size(320, 240));
        ui.Click(ui.FindByTestId("file"));
        ui.Click(ui.FindByText("Open…"));
        ui.AnswerFilePicker("/home/notes.txt");
        Assert.AreEqual("notes.txt", ui.FindByTestId<TextNode>("document").Content);

        ui.Click(ui.FindByTestId("file"));
        ui.Click(ui.FindByText("Open…"));
        ui.CancelFilePicker();
        Assert.AreEqual("cancelled", ui.FindByTestId<TextNode>("document").Content);
    }
}
