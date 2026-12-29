using Fuju.Input;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("menus", "Menus and context menus", PageGroup.Navigation, Icon = nameof(FluentIcons.TextBulletListSquare20Regular),
    Description = "WinUI's MenuFlyout on a button, and the same menu as a context menu: items with icons and accelerator text, check and radio items, headers, separators, submenus and disabled items.",
    Keywords = "menu menuflyout context menu right click submenu accelerator toggle radio header popup")]
public sealed partial class MenusPage : Component
{
    protected override Node Build() => Column(
            Example<ButtonMenu>("menus-button", "A menu on a button",
                "Click the button, or focus it and press Enter. The arrows move, the arrow towards the end opens a submenu, typing a letter jumps to an item."),
            Example<ViewMenu>("menus-toggles", "Check and radio items under headers",
                "Check items toggle; radio items choose one of a group. The menu shows the state the application keeps. A header names the items after it, up to the next separator; the arrows pass over it."),
            Example<ContextArea>("menus-context", "A context menu",
                "Right-click (Control-click on a Mac, a long press on a touch screen) in the area, or focus it and press the menu key or Shift+F10."),
            Example<Dynamic>("menus-dynamic", "Entries made at each opening, with any content and shortcuts",
                "A function makes the entries each time the menu opens, an entry's text can be any content, and a menu bar runs the shortcuts its entries show."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class ButtonMenu : Component
    {
        [State] public partial string LastCommand { get; set; } = "Nothing chosen yet.";

        [State] public partial bool HasSelection { get; set; }

        protected override Node Build() => Column(
            Row(
                Button("Edit", () => { })
                    .MenuFlyout(
                        MenuFlyoutItem("Cut", () => LastCommand = "Cut", FluentIcons.Cut16Regular, "Ctrl+X", isEnabled: () => HasSelection),
                        MenuFlyoutItem("Copy", () => LastCommand = "Copy", FluentIcons.Copy16Regular, "Ctrl+C", isEnabled: () => HasSelection),
                        MenuFlyoutItem("Paste", () => LastCommand = "Paste", FluentIcons.ClipboardPaste16Regular, "Ctrl+V"),
                        MenuFlyoutSeparator(),
                        MenuFlyoutSubItem("Insert", FluentIcons.Add16Regular,
                            MenuFlyoutItem("Date", () => LastCommand = "Insert the date"),
                            MenuFlyoutItem("Time", () => LastCommand = "Insert the time"),
                            MenuFlyoutSubItem("Symbol",
                                MenuFlyoutItem("Copyright ©", () => LastCommand = "Insert ©"),
                                MenuFlyoutItem("Trademark ™", () => LastCommand = "Insert ™"))),
                        MenuFlyoutSeparator(),
                        MenuFlyoutItem("Select all", () => { HasSelection = true; LastCommand = "Select all"; }, accelerator: "Ctrl+A"))
                    .TestId("menus-edit"),
                CheckBox("Something is selected", () => HasSelection, v => HasSelection = v))
                .Gap(12)
                .AlignItems(Align.Center),
            Text(() => LastCommand).TestId("menus-last"))
            .Gap(12);
    }

    [Example]
    public sealed partial class ViewMenu : Component
    {
        [State] public partial bool ShowsRuler { get; set; }

        [State] public partial bool WrapsLines { get; set; }

        [State] public partial int Zoom { get; set; } = 100;

        protected override Node Build() => Column(
            Button("View", () => { })
                .MenuFlyout(
                    MenuFlyoutHeader("Show"),
                    ToggleMenuFlyoutItem("Ruler", () => ShowsRuler, v => ShowsRuler = v),
                    ToggleMenuFlyoutItem("Wrap lines", () => WrapsLines, v => WrapsLines = v, FluentIcons.TextWrap16Regular),
                    MenuFlyoutSeparator(),
                    MenuFlyoutHeader("Zoom"),
                    RadioMenuFlyoutItem("75 %", () => Zoom == 75, () => Zoom = 75),
                    RadioMenuFlyoutItem("100 %", () => Zoom == 100, () => Zoom = 100),
                    RadioMenuFlyoutItem("150 %", () => Zoom == 150, () => Zoom = 150))
                .TestId("menus-view"),
            Text(() => $"Ruler {(ShowsRuler ? "on" : "off")}, wrapping {(WrapsLines ? "on" : "off")}, zoom {Zoom} %").TestId("menus-view-state"))
            .Gap(12);
    }

    [Example]
    public sealed partial class ContextArea : Component
    {
        [State] public partial string Action { get; set; } = "Right-click the area above.";

        protected override Node Build() => Column(
            Stack(Text("Right-click here").Color(FluentColors.TextFillColorSecondary))
                .AlignItems(Align.Center)
                .Height(120)
                .Background(FluentColors.SubtleFillColorSecondary)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .CornerRadius(FluentMetrics.ControlCornerRadius)
                .Focusable()
                .FocusVisible(s => s.FocusVisual())
                .AccessibleName("Context menu area")
                .ContextMenu(
                    MenuFlyoutItem("Refresh", () => Action = "Refreshed", FluentIcons.ArrowClockwise16Regular, "F5"),
                    MenuFlyoutItem("Rename", () => Action = "Renaming", FluentIcons.Rename16Regular, "F2"),
                    MenuFlyoutItem("Delete", () => Action = "Deleted", FluentIcons.Delete16Regular, "Del"),
                    MenuFlyoutSeparator(),
                    MenuFlyoutSubItem("Sort by",
                        MenuFlyoutItem("Name", () => Action = "Sorted by name"),
                        MenuFlyoutItem("Date", () => Action = "Sorted by date")),
                    MenuFlyoutItem("Properties", () => Action = "Properties", isEnabled: () => false))
                .TestId("menus-context-area"),
            Text(() => Action).TestId("menus-context-action"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Dynamic : Component
    {
        private StateList<string> Recent { get; } = ["plan.md", "notes.txt"];

        [State] public partial string Last { get; set; } = "Nothing chosen yet.";
        [State] public partial int Documents { get; set; }

        protected override Node Build() => Column(
            MenuBar(
                MenuBarItem("File",
                    MenuFlyoutItem("New", () => { Documents++; Recent.Add($"untitled-{Documents}.txt"); }, FluentIcons.Document16Regular)
                        .WithShortcut(new KeyChord('n', KeyModifiers.Primary)),
                    MenuFlyoutSubItem("Recent", () => [.. Recent.Select(name => MenuFlyoutItem(name, () => Last = "Opened " + name))]))),
            Button("Label")
                .MenuFlyout(() =>
                [
                    MenuFlyoutItem(Slot(() => Swatch("Urgent", Color.Hex(0xD13438)), "Urgent"), () => Last = "Labelled urgent"),
                    MenuFlyoutItem(Slot(() => Swatch("Later", Color.Hex(0x0078D4)), "Later"), () => Last = "Labelled for later")
                        .ItemContainer(row => row.ToolTip("Next week")),
                ])
                .TestId("menus-label"),
            Text(() => $"{Last} ({Documents} new)").TestId("menus-dynamic-state"))
            .Gap(12)
            .AlignItems(Align.Start);

        private static Node Swatch(string name, Color color) =>
            Row(Stack().Width(12).Height(12).CornerRadius(6).Background(color), Text(name)).Gap(8).AlignItems(Align.Center);
    }
}
