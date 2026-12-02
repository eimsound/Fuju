using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("menus", "Menus and context menus", PageGroup.Navigation, Icon = nameof(FluentIcons.TextBulletListSquare20Regular),
    Description = "WinUI's MenuFlyout on a button, and the same menu as a context menu: items with icons and accelerator text, check and radio items, separators, submenus and disabled items.",
    Keywords = "menu menuflyout context menu right click submenu accelerator toggle radio popup")]
public sealed partial class MenusPage : Component
{
    protected override Node Build() => Column(
            Example<ButtonMenu>("menus-button", "A menu on a button",
                "Click the button, or focus it and press Enter. The arrows move, the arrow towards the end opens a submenu, typing a letter jumps to an item."),
            Example<ViewMenu>("menus-toggles", "Check and radio items",
                "Check items toggle; radio items choose one of a group. The menu shows the state the application keeps."),
            Example<ContextArea>("menus-context", "A context menu",
                "Right-click (Control-click on a Mac, a long press on a touch screen) in the area, or focus it and press the menu key or Shift+F10."))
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
                        MenuItem("Cut", () => LastCommand = "Cut", FluentIcons.Cut16Regular, "Ctrl+X", isEnabled: () => HasSelection),
                        MenuItem("Copy", () => LastCommand = "Copy", FluentIcons.Copy16Regular, "Ctrl+C", isEnabled: () => HasSelection),
                        MenuItem("Paste", () => LastCommand = "Paste", FluentIcons.ClipboardPaste16Regular, "Ctrl+V"),
                        MenuSeparator(),
                        SubMenu("Insert", FluentIcons.Add16Regular,
                            MenuItem("Date", () => LastCommand = "Insert the date"),
                            MenuItem("Time", () => LastCommand = "Insert the time"),
                            SubMenu("Symbol",
                                MenuItem("Copyright ©", () => LastCommand = "Insert ©"),
                                MenuItem("Trademark ™", () => LastCommand = "Insert ™"))),
                        MenuSeparator(),
                        MenuItem("Select all", () => { HasSelection = true; LastCommand = "Select all"; }, accelerator: "Ctrl+A"))
                    .TestId("menus-edit"),
                Checkbox("Something is selected", () => HasSelection, v => HasSelection = v))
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
                    ToggleMenuItem("Ruler", () => ShowsRuler, v => ShowsRuler = v),
                    ToggleMenuItem("Wrap lines", () => WrapsLines, v => WrapsLines = v, FluentIcons.TextWrap16Regular),
                    MenuSeparator(),
                    RadioMenuItem("75 %", () => Zoom == 75, () => Zoom = 75),
                    RadioMenuItem("100 %", () => Zoom == 100, () => Zoom = 100),
                    RadioMenuItem("150 %", () => Zoom == 150, () => Zoom = 150))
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
                    MenuItem("Refresh", () => Action = "Refreshed", FluentIcons.ArrowClockwise16Regular, "F5"),
                    MenuItem("Rename", () => Action = "Renaming", FluentIcons.Rename16Regular, "F2"),
                    MenuItem("Delete", () => Action = "Deleted", FluentIcons.Delete16Regular, "Del"),
                    MenuSeparator(),
                    SubMenu("Sort by",
                        MenuItem("Name", () => Action = "Sorted by name"),
                        MenuItem("Date", () => Action = "Sorted by date")),
                    MenuItem("Properties", () => Action = "Properties", isEnabled: () => false))
                .TestId("menus-context-area"),
            Text(() => Action).TestId("menus-context-action"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }
}
