using Fuju;
using static Fuju.UI;

namespace DesktopIntegration;

// snippet: menu-bar
public static class NoteMenus
{
    public static readonly Signal<bool> WordWrap = new(false);
    public static readonly Signal<int> Saved = new(0);

    public static MenuBarItem[] Bar() =>
    [
        MenuBarItem("File",
            MenuFlyoutItem("Save", () => Saved.Value++, accelerator: "Ctrl+S"),
            MenuFlyoutSeparator(),
            MenuFlyoutSubItem("Export",
                MenuFlyoutItem("PDF…", () => { }),
                MenuFlyoutItem("HTML…", () => { }))),
        MenuBarItem("View",
            ToggleMenuFlyoutItem("Word wrap", () => WordWrap.Value, v => WordWrap.Value = v, accelerator: "Ctrl+Alt+W")),
    ];
}

public sealed class MenuNotesApp : App
{
    private readonly MenuBarItem[] _menus = NoteMenus.Bar(); // Described once, used both ways.

    protected override Window MainWindow() => new("Notes", () =>
        Column(
            // Where the system has no menu bar (Windows, Linux), the window draws the same menus.
            Show(() => !SystemMenuBar.IsSupported, () => MenuBar(_menus)),
            Text(() => $"Saved {NoteMenus.Saved.Value} times").TestId("saved")));

    // Runs in the main window's scope: so do the menus' actions.
    protected override void OnStarted() => SystemMenuBar.Set(_menus);
}
// endsnippet: menu-bar
