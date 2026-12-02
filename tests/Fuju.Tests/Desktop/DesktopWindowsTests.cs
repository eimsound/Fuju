using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>File dialogs and drag and drop with popups and secondary windows: who owns a dialog, where a drop goes. Dialogs from
/// light-dismissed popups and menus are in <see cref="PopupDialogTests"/>.</summary>
[TestClass]
public sealed class DesktopWindowsTests
{
    private static TestDragData Files(string path) =>
        new TestDragData().With(DataFormat.Files, new[] { new FileItem(path) });

    [TestMethod]
    public void ADialogAskedForInASecondaryWindowBelongsToThatWindow()
    {
        Node button = null!;
        FileItem? chosen = null;
        using var ui = Harness.Open(() => Column(ShowWindow(() => true, new Window("Second", new Size(200, 100),
            () => button = Column().Width(50).Height(50).Clickable(async () => chosen = await FileDialog.Open())))));
        ui.Pump();
        TestWindow second = ui.Platform.Windows[1];
        second.Click(button);
        Assert.IsEmpty(ui.Window.FileDialogs);
        TestFileDialog dialog = second.FileDialogs.Single();
        dialog.Choose("/tmp/a.png");
        ui.PumpUntil(() => chosen is not null);
        Assert.AreEqual("/tmp/a.png", chosen!.Path);
    }

    [TestMethod]
    public void ADialogAskedForInAPopupBelongsToTheWindowThatOpenedIt()
    {
        var open = new Signal<bool>(false);
        Node item = null!;
        FileItem? chosen = null;
        using var ui = Harness.Open(() => Column(ShowPopup(() => open.Value,
            () => item = Column().Width(80).Height(30).Clickable(async () => chosen = await FileDialog.Open()),
            new PopupOptions { LightDismiss = false })));
        open.Value = true;
        ui.Pump();
        TestPopup popup = ui.Window.Popups.Single();
        popup.Click(item);
        Assert.IsEmpty(popup.FileDialogs, "A popup owns no dialog.");
        TestFileDialog dialog = ui.Window.FileDialogs.Single();
        dialog.Choose("/tmp/b.png");
        ui.PumpUntil(() => chosen is not null);
        Assert.AreEqual("/tmp/b.png", chosen!.Path);
    }

    [TestMethod]
    public void AnExplicitPopupOwnerAlsoMeansItsWindow()
    {
        var open = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(ShowPopup(() => open.Value, () => Column().Width(80).Height(30),
            new PopupOptions { LightDismiss = false })));
        open.Value = true;
        ui.Pump();
        WindowHost popup = ui.Host.OpenPopupHosts.Single();
        _ = FileDialog.Open(new() { Owner = popup.AppWindow });
        Assert.HasCount(1, ui.Window.FileDialogs);
        ui.Window.FileDialogs[0].Cancel();
        ui.Pump();
    }

    [TestMethod]
    public void ADropOverAPopupGoesToThePopupsTree()
    {
        var open = new Signal<bool>(false);
        var log = new List<string>();
        using var ui = Harness.Open(() => Column(
            Column().Width(400).Height(300).OnDrop(_ => log.Add("window")),
            ShowPopup(() => open.Value, () => Column().Width(80).Height(30).OnDrop(e => log.Add("popup " + e.Host.IsPopup)),
                new PopupOptions { LightDismiss = false })));
        open.Value = true;
        ui.Pump();
        TestPopup popup = ui.Window.Popups.Single();

        Assert.AreEqual(DragEffects.Copy, popup.DragEnter(Files("/a"), 10, 10));
        Assert.AreEqual(DragEffects.Copy, popup.DropAt(10, 10));
        CollectionAssert.AreEqual(new[] { "popup True" }, log, "The popup's own surface routes into its tree.");

        ui.Window.DragEnter(Files("/b"), 10, 10);
        ui.Window.DropAt(10, 10);
        CollectionAssert.AreEqual(new[] { "popup True", "window" }, log, "The window's surface routes into the window's tree.");
    }
}
