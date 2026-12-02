using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>
/// A file dialog asked for from a light-dismissed popup outlives the popup: the dialog taking the focus dismisses the
/// popup, and the dialog stays until the user answers or the window closes. Menu actions run in the scope of the code
/// that attached the menu, so "Open…" in a menu gets its answer; code still in a popup that has gone does not resume.
/// </summary>
[TestClass]
public sealed partial class PopupDialogTests
{
    /// <summary>A window's component with a File menu whose "Open…" opens a dialog, as an application writes it.</summary>
    private sealed partial class Editor : Component
    {
        public Node FileButton = null!;

        [State] public partial string? Document { get; set; }

        protected override Node Build() =>
            Column(FileButton = Button("File").MenuFlyout(
                MenuFlyoutItem("Open…", () => _ = OpenAsync()),
                MenuFlyoutItem("Close", () => Document = "")));

        private async Task OpenAsync()
        {
            FileItem? file = await FileDialog.Open();
            Document = file?.Path ?? "cancelled";
        }
    }

    private static Node MenuItemNamed(WindowHost menu, string text)
    {
        var level = (MenuLevel)menu.Root!.InteractionState!.Semantics!;
        Assert.AreEqual("Open…", text, "the tests use the first item");
        return level.Items[0];
    }

    [TestMethod]
    public void OpenInAMenuShowsADialogOnTheWindowThatOutlivesTheMenuAndDeliversTheFile()
    {
        Editor editor = null!;
        using var ui = Harness.Open(() => editor = new Editor(), 400, 300);
        ui.Window.Click(editor.FileButton);
        ui.Pump();
        TestPopup popup = ui.Window.Popups.Single();
        popup.Click(MenuItemNamed(ui.Host.OpenPopupHosts[0], "Open…"));
        ui.Pump();

        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        Assert.IsTrue(popup.IsClosed, "invoking the item closed the menu");
        ui.Window.Events.OnFocusChanged(false); // The dialog takes the focus.
        ui.Pump();
        Assert.IsFalse(dialog.Token.IsCancellationRequested, "the dialog outlives the menu");

        dialog.Choose("/home/report.txt");
        ui.PumpUntil(() => editor.Document is not null);
        Assert.AreEqual("/home/report.txt", editor.Document, "the menu's action resumes in the editor's scope");
    }

    [TestMethod]
    public void TheDialogOfAMenuItemClosesWithTheComponentThatAttachedTheMenu()
    {
        var shown = new Signal<bool>(true);
        Editor editor = null!;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => editor = new Editor())), 400, 300);
        ui.Window.Click(editor.FileButton);
        ui.Pump();
        ui.Window.Popups.Single().Click(MenuItemNamed(ui.Host.OpenPopupHosts[0], "Open…"));
        ui.Pump();
        TestFileDialog dialog = ui.Window.FileDialogs.Single();

        shown.Value = false;
        ui.Pump();
        Assert.IsTrue(dialog.Token.IsCancellationRequested, "its scope is the editor's");
    }

    [TestMethod]
    public void ADialogFromALightDismissedPopupStaysAfterThePopupGoesAndItsTaskCompletes()
    {
        var open = new Signal<bool>(false);
        Node item = null!;
        bool resumed = false;
        Task<FileItem?>? task = null;
        using var ui = Harness.Open(() => Column(ShowPopup(() => open.Value,
            () => item = Column().Width(80).Height(30).Clickable(async () =>
            {
                task = FileDialog.Open();
                await task;
                resumed = true;
            }),
            new PopupOptions { Dismissed = () => open.Value = false })));
        open.Value = true;
        ui.Pump();
        TestPopup popup = ui.Window.Popups.Single();
        popup.Click(item);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();

        // The dialog takes the focus from the window, which light-dismisses the popup and disposes its scope.
        ui.Window.Events.OnFocusChanged(false);
        ui.Pump();
        Assert.IsTrue(popup.IsClosed);
        Assert.IsFalse(dialog.Token.IsCancellationRequested, "the dialog belongs to the window now");

        dialog.Choose("/tmp/c.png");
        ui.Pump();
        Assert.IsFalse(resumed, "nothing after the await runs in the popup's disposed scope");
        Assert.IsTrue(task!.IsCompletedSuccessfully, "but the dialog's task completes, for code that outlives the popup");
        Assert.AreEqual("/tmp/c.png", task.Result!.Path);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WithACallersTokenOrAnExplicitOwnerTheTaskStillCompletesAfterThePopupGoes(bool explicitOwner)
    {
        var open = new Signal<bool>(false);
        Node item = null!;
        Task<FileItem?>? task = null;
        using var cancellation = new CancellationTokenSource();
        WindowHost host = null!;
        using var ui = Harness.Open(() => Column(ShowPopup(() => open.Value,
            () => item = Column().Width(80).Height(30).Clickable(async () =>
            {
                task = explicitOwner ? FileDialog.Open(new() { Owner = host.AppWindow }) : FileDialog.Open(cancellationToken: cancellation.Token);
                await task;
            }),
            new PopupOptions { Dismissed = () => open.Value = false })));
        host = ui.Host;
        open.Value = true;
        ui.Pump();
        ui.Window.Popups.Single().Click(item);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        ui.Window.Events.OnFocusChanged(false);
        ui.Pump();
        Assert.IsFalse(dialog.Token.IsCancellationRequested);
        dialog.Choose("/tmp/d.png");
        ui.Pump();
        Assert.IsTrue(task!.IsCompletedSuccessfully);
        Assert.AreEqual("/tmp/d.png", task.Result!.Path);
    }

    [TestMethod]
    public void ADialogFromALightDismissedPopupClosesWithTheWindow()
    {
        var open = new Signal<bool>(false);
        Node item = null!;
        using var ui = Harness.Open(() => Column(ShowPopup(() => open.Value,
            () => item = Column().Width(80).Height(30).Clickable(async () => await FileDialog.Open()),
            new PopupOptions { Dismissed = () => open.Value = false })));
        open.Value = true;
        ui.Pump();
        ui.Window.Popups.Single().Click(item);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        ui.Window.Events.OnFocusChanged(false);
        ui.Pump();
        ui.Host.Close();
        Assert.IsTrue(dialog.Token.IsCancellationRequested);
    }

    [TestMethod]
    public void ADialogFromAPopupThatIsNotLightDismissedStillClosesWithIt()
    {
        var open = new Signal<bool>(false);
        Node item = null!;
        using var ui = Harness.Open(() => Column(ShowPopup(() => open.Value,
            () => item = Column().Width(80).Height(30).Clickable(async () => await FileDialog.Open()),
            new PopupOptions { LightDismiss = false })));
        open.Value = true;
        ui.Pump();
        ui.Window.Popups.Single().Click(item);
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        open.Value = false;
        ui.Pump();
        Assert.IsTrue(dialog.Token.IsCancellationRequested, "the application closed that popup on purpose");
    }

    [TestMethod]
    public void AKeyboardInvokedMenuItemRunsInTheSameScope()
    {
        Editor editor = null!;
        using var ui = Harness.Open(() => editor = new Editor(), 400, 300);
        ui.Window.Click(editor.FileButton);
        ui.Pump();
        ui.Window.Press(Key.FromNamed(NamedKey.Enter)); // The first item, "Open…", has focus.
        ui.Pump();
        ui.Window.FileDialogs.Single().Cancel();
        ui.PumpUntil(() => editor.Document is not null);
        Assert.AreEqual("cancelled", editor.Document);
    }
}
