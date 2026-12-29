using Fuju;
using Fuju.Fluent;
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
