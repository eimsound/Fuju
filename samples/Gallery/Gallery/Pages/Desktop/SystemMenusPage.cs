using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("system-menus", "System menus", PageGroup.Desktop, Icon = nameof(FluentIcons.DesktopMac20Regular),
    Description = "The system's own menus, described with the same entries as the drawn ones: the application's menus in the menu bar at the top of the screen, and a context menu the system shows, beside the drawn one.",
    Keywords = "menu bar system menu native context menu nsmenu popup menu trackpopupmenu right click accelerator key equivalent mac windows")]
public sealed partial class SystemMenusPage : Component
{
    protected override Node Build() => Column(
            Example<MenuBarExample>("system-menus-bar", "The system menu bar",
                "Set puts these menus in the menu bar at the top of the screen, after the application menu; Clear removes them. Where the system has no menu bar, the window draws the same menus."),
            Example<ContextMenusExample>("system-menus-context", "A system context menu beside a drawn one",
                "Right-click (Control-click on a Mac) in each area, or focus it and press Shift+F10. Both menus are described by the same entries."),
            SystemNote("macOS and Windows", OperatingSystem.IsMacOS() || OperatingSystem.IsWindows(),
                "On macOS the menu bar is the screen's, and the left area's menu is an NSMenu. On Windows the left area's menu is the system's popup menu, in the window's light or dark theme, and the menu bar is drawn in the page. On Linux both areas show the drawn menu and the menu bar is drawn in the page."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class MenuBarExample : Component
    {
        [State] public partial string LastChoice { get; set; } = "nothing yet";

        [State] public partial bool IsSet { get; set; }

        [State] public partial bool ShowsRuler { get; set; }

        [State] public partial int Zoom { get; set; } = 100;

        private MenuBarItem[]? _menus;

        // Described once, used both by the system's menu bar and by the drawn one.
        private MenuBarItem[] Menus => _menus ??=
        [
            MenuBarItem("Document",
                MenuFlyoutItem("New", () => LastChoice = "New", accelerator: "Ctrl+N"),
                MenuFlyoutItem("Save", () => LastChoice = "Save", accelerator: "Ctrl+S"),
                MenuFlyoutItem("Save as…", () => LastChoice = "Save as…", accelerator: "Ctrl+Shift+S"),
                MenuFlyoutSeparator(),
                MenuFlyoutItem("Print", () => LastChoice = "Print", accelerator: "Ctrl+P", isEnabled: () => false),
                MenuFlyoutSubItem("Export",
                    MenuFlyoutItem("PDF", () => LastChoice = "Export PDF"),
                    MenuFlyoutItem("HTML", () => LastChoice = "Export HTML"))),
            MenuBarItem("Display",
                ToggleMenuFlyoutItem("Ruler", () => ShowsRuler, v => { ShowsRuler = v; LastChoice = v ? "Ruler on" : "Ruler off"; }, accelerator: "Ctrl+R"),
                MenuFlyoutSeparator(),
                RadioMenuFlyoutItem("100 %", () => Zoom == 100, () => { Zoom = 100; LastChoice = "Zoom 100 %"; }, accelerator: "Ctrl+1"),
                RadioMenuFlyoutItem("200 %", () => Zoom == 200, () => { Zoom = 200; LastChoice = "Zoom 200 %"; }, accelerator: "Ctrl+2")),
        ];

        protected override Node Build() => Column(
                Text(SystemMenuBar.IsSupported
                        ? "This system has a menu bar of its own: SystemMenuBar.IsSupported is true."
                        : "This system has no menu bar of its own: SystemMenuBar.IsSupported is false, so the menus are drawn below.")
                    .Wrap()
                    .TestId("system-menus-supported"),
                Row(
                    Button("Set the menu bar", () =>
                    {
                        SystemMenuBar.Set(Menus);
                        IsSet = true;
                    }).TestId("system-menus-set"),
                    Button("Clear it", () =>
                    {
                        SystemMenuBar.Set();
                        IsSet = false;
                    }).TestId("system-menus-clear"))
                .Gap(8),
                Show(() => !SystemMenuBar.IsSupported, () => MenuBar(Menus).TestId("system-menus-drawn-bar")),
                Text(() => (IsSet ? "Set. " : "Not set. ") + "Last chosen: " + LastChoice).TestId("system-menus-bar-last"))
            .Gap(12);

        protected override void OnUnmount()
        {
            // The bar's actions belong to this example: take them off the menu bar when it goes.
            if (IsSet && SystemMenuBar.IsSupported)
                SystemMenuBar.Set();
            base.OnUnmount();
        }
    }

    [Example]
    public sealed partial class ContextMenusExample : Component
    {
        [State] public partial string LastChoice { get; set; } = "nothing yet";

        [State] public partial bool WordWrap { get; set; }

        [State] public partial int Zoom { get; set; } = 100;

        private MenuEntry[] Entries(string area) =>
        [
            MenuFlyoutItem("Cut", () => LastChoice = "Cut, from the " + area, accelerator: "Ctrl+X"),
            MenuFlyoutItem("Copy", () => LastChoice = "Copy, from the " + area, accelerator: "Ctrl+C"),
            MenuFlyoutItem("Paste", () => LastChoice = "Paste, from the " + area, accelerator: "Ctrl+V", isEnabled: () => false),
            MenuFlyoutSeparator(),
            ToggleMenuFlyoutItem("Word wrap", () => WordWrap, v => { WordWrap = v; LastChoice = (v ? "Word wrap on" : "Word wrap off") + ", from the " + area; }),
            MenuFlyoutSubItem("Zoom",
                RadioMenuFlyoutItem("100 %", () => Zoom == 100, () => { Zoom = 100; LastChoice = "Zoom 100 %, from the " + area; }),
                RadioMenuFlyoutItem("200 %", () => Zoom == 200, () => { Zoom = 200; LastChoice = "Zoom 200 %, from the " + area; })),
        ];

        private static StackLayout Area(string label) =>
            Stack(Text(label).Wrap())
                .Padding(16)
                .MinHeight(96)
                .Grow()
                .Background(FluentColors.SubtleFillColorSecondary)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Focusable(true);

        protected override Node Build() => Column(
                Row(
                    Area("System context menu (.NativeContextMenu)").NativeContextMenu(Entries("system menu's area")).TestId("system-menus-native-area"),
                    Area("Drawn context menu (.ContextMenu)").ContextMenu(Entries("drawn menu's area")).TestId("system-menus-drawn-area"))
                .Gap(12)
                .AlignItems(Align.Stretch),
                Text(() => "Last chosen: " + LastChoice).TestId("system-menus-context-last"))
            .Gap(12);
    }
}
