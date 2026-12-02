using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;
using static Gallery.Pages.LayoutSwatch;

namespace Gallery.Pages;

[GalleryPage("grid", "Grid", PageGroup.Layout, Icon = nameof(FluentIcons.Grid20Regular), Order = 1,
    Description = "Grid places children in columns and rows: fixed tracks, Auto tracks that fit their content, Star tracks that share what is left by weight, each limited with AtLeast and AtMost; children by Cell and Span, or in order. Every child is measured once.",
    Keywords = "grid track star auto fixed cell span column row gap form")]
public sealed partial class GridPage : Component
{
    protected override Node Build() => Column(
            Example<Tracks>("grid-tracks", "Kinds of track", "A fixed 80, an Auto that fits its widest child, then Star and 2 * Star sharing the rest one to two."),
            Example<Placement>("grid-placement", "Cells and spans", "Explicit cells are placed first, the rest fill the free cells row by row."),
            Example<Form>("grid-form", "A form", "Labels in an Auto column, fields in a Star column limited to between 160 and 360."),
            Example<Limits>("grid-limits", "Limits", "Drag to change the grid's width: the Star column never goes below 120 or above 240."),
            Example<Gaps>("grid-gaps", "Gaps per axis", "ColumnGap and RowGap set the two gaps apart."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Gaps : Component
    {
        protected override Node Build() =>
            Grid([Star, Star, Star],
                Box("1"), Box("2"), Box("3"), Box("4", 1), Box("5", 1), Box("6", 1))
            .ColumnGap(24)
            .RowGap(4)
            .Area();
    }

    [Example]
    public sealed partial class Tracks : Component
    {
        protected override Node Build() =>
            Grid([80, Auto, Star, 2 * Star],
                Box("80"), Box("Auto, wide"), Box("Star"), Box("2 * Star"),
                Box("A", 1), Box("B", 1), Box("C", 1), Box("D", 1))
            .Gap(8)
            .Area();
    }

    [Example]
    public sealed partial class Placement : Component
    {
        protected override Node Build() =>
            Grid([Star, Star, Star], [48, 48, 48],
                Box("Span 2 x 2").Cell(0, 0).Span(2, 2),
                Box("Cell 2, 2", 1).Cell(2, 2),
                Box("1", 2), Box("2", 2), Box("3", 2))
            .Gap(8)
            .AlignItems(Align.Stretch)
            .Area();
    }

    [Example]
    public sealed partial class Form : Component
    {
        [State] public partial string Name { get; set; } = "";
        [State] public partial string Email { get; set; } = "";

        protected override Node Build() =>
            Grid([Auto, Star.AtLeast(160).AtMost(360)],
                Text("Name").AlignSelf(Align.End, Align.Center), TextField(() => Name, v => Name = v).AccessibleName("Name"),
                Text("Email address").AlignSelf(Align.End, Align.Center), TextField(() => Email, v => Email = v).AccessibleName("Email address"),
                Spacer(), Row(AccentButton("Submit", () => { }), Button("Cancel", () => { })).Gap(8))
            .Gap(12, 8);
    }

    [Example]
    public sealed partial class Limits : Component
    {
        [State] public partial double Width { get; set; } = 400;

        protected override Node Build() => Column(
            Slider(() => Width, v => Width = v, 200, 600).Width(240).AccessibleName("Grid width"),
            Grid([Star.AtLeast(120).AtMost(240), Star],
                Box("120 to 240"), Box("The rest", 1))
                .Gap(8)
                .Width(() => (float)Width)
                .Area())
            .Gap(12);
    }
}
