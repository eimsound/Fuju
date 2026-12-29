using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("combo-box", "Combo box", PageGroup.Overlays, Icon = nameof(FluentIcons.TextBulletListSquare20Regular),
    Description = "A drop-down selection: WinUI's ComboBox. The list opens over the box with the selected item on it; arrows change the selection while it is closed, and typing selects by the first letters.",
    Keywords = "combo box drop down dropdown select picker list choice")]
public sealed partial class ComboBoxPage : Component
{
    protected override Node Build() => Column(
            Example<Strings>("combo-strings", "Strings", "The simplest form: an array of strings, bound to the selected one."),
            Example<Typed>("combo-typed", "Items of your own type", "Any type, with a key that identifies an item and the text shown for it."),
            Example<States>("combo-states", "Placeholder and disabled", "A placeholder while nothing is selected; a disabled box does not open."),
            Example<Long>("combo-long", "A long list", "Ten thousand items: only the rows in view are built. The list opens below the box and scrolls; type a number to jump to it."),
            Example<Templates>("combo-templates", "Rows and a box of your own",
                "ItemTemplate shows its content in the list and the box, SelectionTemplate something else in the box; ItemContainer reaches a row, here to disable one."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Strings : Component
    {
        private static readonly string[] Colours = ["Blue", "Green", "Red", "Yellow"];

        [State] public partial string? Colour { get; set; } = "Green";

        protected override Node Build() => Row(
                ComboBox(() => Colour, v => Colour = v, Colours).Width(200).AccessibleName("Colour"),
                Text(() => "You chose " + Colour))
            .Gap(12)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class Typed : Component
    {
        public sealed record Font(int Id, string Name, float Size);

        private static readonly Font[] Fonts = [new(1, "Caption", 12), new(2, "Body", 14), new(3, "Subtitle", 20), new(4, "Title", 28)];

        [State] public partial Font? Selected { get; set; }

        protected override Node Build() => Column(
                ComboBox(() => Selected, f => Selected = f, () => Fonts, f => f.Id, f => f.Name, placeholder: "Pick a size").Width(200).AccessibleName("Size"),
                Text(() => Selected is null ? "No size selected" : "The quick brown fox").FontSize(() => Selected?.Size ?? 14))
            .Gap(12);
    }

    [Example]
    public sealed partial class States : Component
    {
        [State] public partial string? Choice { get; set; }

        protected override Node Build() => Row(
                ComboBox(() => Choice, v => Choice = v, ["One", "Two", "Three"], placeholder: "Choose one").Width(160).AccessibleName("Choice"),
                ComboBox(() => "Disabled", _ => { }, ["Disabled"]).Width(160).Enabled(false).AccessibleName("Disabled choice"))
            .Gap(12);
    }

    [Example]
    public sealed partial class Long : Component
    {
        private static readonly string[] Numbers = Enumerable.Range(1, 10_000).Select(i => "Item " + i.ToString(CultureInfo.InvariantCulture)).ToArray();

        [State] public partial string? Item { get; set; } = "Item 5000";

        protected override Node Build() => ComboBox(() => Item, v => Item = v, Numbers).Width(200).AccessibleName("Item").TestId("combo-long-box");
    }

    [Example]
    public sealed partial class Templates : Component
    {
        public sealed record Plan(string Name, string Price, bool IsAvailable = true);

        private static readonly Plan[] Plans = [new("Free", "0"), new("Team", "8"), new("Company", "20", IsAvailable: false)];

        [State] public partial Plan? Chosen { get; set; } = Plans[0];

        protected override Node Build() =>
            ComboBox(() => Chosen, v => Chosen = v, () => Plans, p => p.Name, p => p.Name)
                .ItemTemplate(p => Column(Text(p.Name), Text(p.Price + " a month").TextStyle(FluentTextStyles.Caption).Color(FluentColors.TextFillColorSecondary)))
                .SelectionTemplate(p => Text($"{p.Name} ({p.Price})"))
                .ItemContainer((p, row) => row.TestId("combo-plan-" + p.Name).Enabled(p.IsAvailable))
                .Width(220)
                .AccessibleName("Plan")
                .TestId("combo-plan");
    }
}
