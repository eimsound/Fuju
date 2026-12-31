using Fuju;
using Fuju.Fluent;
using Fuju.Input;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace ControlsOverlays;

// snippet: flyout
public sealed partial class Toolbar : Component
{
    [State] public partial bool ShowHidden { get; set; }

    protected override Node Build() =>
        Row(
            Button("View").Flyout(() =>
                CheckBox("Show hidden files", () => ShowHidden, v => ShowHidden = v), FlyoutPlacement.Bottom),
            Button("Refresh", Refresh)
        ).Gap(8);

    public int Refreshes { get; private set; }

    private void Refresh() => Refreshes++;
}
// endsnippet: flyout

// snippet: combobox
public sealed partial class FruitPicker : Component
{
    [State] public partial string? Fruit { get; set; }

    protected override Node Build() =>
        ComboBox(() => Fruit, v => Fruit = v, ["Apple", "Banana", "Cherry"], placeholder: "Pick a fruit");
}
// endsnippet: combobox

// snippet: combobox-editable
public sealed partial class FontSizePicker : Component
{
    [State] public partial string? Size { get; set; } = "14";

    protected override Node Build() =>
        EditableComboBox(() => Size, v => Size = v, ["10", "12", "14", "18", "24"]).Header("Font size");
}
// endsnippet: combobox-editable

// snippet: combobox-items
public sealed record Plan(string Name, string Price, bool IsAvailable = true);

public sealed partial class PlanPicker : Component
{
    private static readonly Plan[] Plans = [new("Free", "0"), new("Team", "8"), new("Company", "20", IsAvailable: false)];

    [State] public partial Plan? Chosen { get; set; }

    protected override Node Build() =>
        ComboBox(() => Chosen, v => Chosen = v, () => Plans, p => p.Name, p => p.Name,
                placeholder: Slot(() => Row(Icon(Glyphs.Add), Text("Pick a plan")).Gap(8), "Pick a plan"))
            .ItemTemplate(p => Column(Text(p.Name), Text($"{p.Price} a month").Foreground(FluentColors.TextFillColorSecondary)))
            .SelectionTemplate(p => Text($"{p.Name} ({p.Price})"))
            .ItemContainer((p, row) => row.TestId("plan-" + p.Name).Enabled(p.IsAvailable));
}
// endsnippet: combobox-items

// snippet: combobox-validation
public sealed partial class Delivery : Component
{
    [State] public partial string? Day { get; set; }

    protected override Node Build() =>
        ComboBox(() => Day, v => Day = v, ["Monday", "Friday"], placeholder: "Pick a day")
            .Validation(() => Day is null ? Validation.Error("Pick a delivery day.") : Validation.None);
}
// endsnippet: combobox-validation

// snippet: menus
public sealed partial class Editor : Component
{
    [State] public partial bool WordWrap { get; set; }
    [State] public partial int Zoom { get; set; } = 100;
    [State] public partial int Deleted { get; set; }

    protected override Node Build() =>
        Column(
            Button("Edit").MenuFlyout(
                MenuFlyoutItem("Copy", Copy, accelerator: "Ctrl+C"),
                MenuFlyoutSeparator(),
                MenuFlyoutHeader("View"),
                ToggleMenuFlyoutItem("Word wrap", () => WordWrap, v => WordWrap = v),
                MenuFlyoutSubItem("Zoom",
                    RadioMenuFlyoutItem("100 %", () => Zoom == 100, () => Zoom = 100),
                    RadioMenuFlyoutItem("200 %", () => Zoom == 200, () => Zoom = 200))),
            Text("A line of the document").ContextMenu(
                MenuFlyoutItem("Delete line", () => Deleted++))
        ).Gap(8);

    private static void Copy() { }
}
// endsnippet: menus

// snippet: command-bar-flyout
public sealed partial class SelectionToolbar : Component
{
    [State] public partial bool Bold { get; set; }
    [State] public partial int Copies { get; set; }
    [State] public partial int Deletes { get; set; }

    protected override Node Build() =>
        Button("Actions").CommandBarFlyout(
            [
                AppBarToggleButton("Bold", () => Bold, v => Bold = v, Glyphs.Checkmark),
                AppBarButton("Copy", () => Copies++, Glyphs.Clock),
            ],
            [
                AppBarButton("Delete", () => Deletes++),
            ],
            placement: FlyoutPlacement.BottomStart,
            showMode: CommandBarFlyoutShowMode.Transient);
}
// endsnippet: command-bar-flyout

// snippet: native-context-menu
public sealed partial class Track : Component
{
    [State] public partial int Removed { get; set; }
    [State] public partial bool Repeat { get; set; }

    protected override Node Build() =>
        Text("Track 1").NativeContextMenu(
            MenuFlyoutItem("Remove", () => Removed++, accelerator: "Ctrl+Delete"),
            MenuFlyoutSeparator(),
            ToggleMenuFlyoutItem("Repeat", () => Repeat, v => Repeat = v));
}
// endsnippet: native-context-menu

// snippet: popup
public sealed partial class Suggestions : Component
{
    [State] public partial bool IsOpen { get; set; }

    protected override Node Build()
    {
        Node button = Button("Suggest", () => IsOpen = true);
        return Column(
            button,
            ShowPopup(() => IsOpen,
                () => Column(Text("apple"), Text("apricot")).Style(FlyoutStyles.Presenter).Padding(8),
                new PopupOptions
                {
                    Anchor = button,
                    Direction = PopupDirection.Below,
                    Gap = 4,
                    Margin = FlyoutStyles.SurfaceMargin, // Room for the shadow.
                    Dismissed = () => IsOpen = false,
                }));
    }
}
// endsnippet: popup

// snippet: menus-by-function
public sealed partial class Board : Component
{
    [State] public partial string Picked { get; set; } = "";

    public List<string> Recent { get; } = ["plan.md"];

    protected override Node Build() =>
        Column(
            MenuBar(
                MenuBarItem("File",
                    MenuFlyoutItem("New", () => Picked = "new").WithShortcut(new KeyChord('n', KeyModifiers.Primary)),
                    MenuFlyoutSubItem("Recent", () => [.. Recent.Select(name => MenuFlyoutItem(name, () => Picked = name))]))),
            Stack().Width(300).Height(200).ContextMenu(e => e.Position is { X: < 150 }
                ? [MenuFlyoutItem("Edit the card", () => Picked = "card")]
                : [])
        ).ContextMenu(MenuFlyoutItem("Board settings", () => Picked = "settings"));
}
// endsnippet: menus-by-function

// snippet: menu-content
public sealed partial class Labels : Component
{
    [State] public partial string Label { get; set; } = "";
    [State] public partial bool Chinese { get; set; }

    protected override Node Build() =>
        Button("Label").MenuFlyout(
            MenuFlyoutItem(Slot(() => Chinese ? "无" : "None"), () => Label = ""),
            MenuFlyoutItem(Slot(() => Stack().Width(48).Height(12).Background(Color.Hex(0xD13438)), "Red"), () => Label = "Red")
                .ItemContainer(row => row.ToolTip("Urgent")));
}
// endsnippet: menu-content

// snippet: split-buttons
public sealed partial class Clipboard : Component
{
    [State] public partial string Done { get; set; } = "";

    public List<string> Folders { get; } = ["Inbox", "Archive"];

    protected override Node Build() =>
        Row(
            SplitButton("Paste", () => Done = "Paste", MenuFlyoutItem("Paste as text", () => Done = "Paste as text")),
            DropDownButton("Move to", () => [.. Folders.Select(folder => MenuFlyoutItem(folder, () => Done = folder))])
        ).Gap(8);
}
// endsnippet: split-buttons
