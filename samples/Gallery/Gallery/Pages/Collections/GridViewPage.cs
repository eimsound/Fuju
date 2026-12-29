using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("grid-view", "Grid view", PageGroup.Collections, Icon = nameof(FluentIcons.Grid20Regular),
    Description = "WinUI's GridView: tiles of one size, as many to a row as fit, created only while in view, with selection, groups, context menus and drag reordering.",
    Keywords = "grid view gridview tiles thumbnails photos gallery group reorder size zoom")]
public sealed partial class GridViewPage : Component
{
    protected override Node Build() => Column(
            Example<Grouped>("grid-view-groups", "Groups and tile size",
                "The slider changes the size of the tiles, which stay with their selection. A group's header stays at the top while its tiles scroll."),
            Example<Reorderable>("grid-view-reorder", "Drag-and-drop reordering",
                "Drag a tile to another place; each tile has a context menu."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    private static Node Tile(string name) =>
        Column(Icon(FluentIcons.Image24Regular).Width(24).Height(24), Text(name).MaxLines(1))
            .Gap(8)
            .AlignItems(Align.Center)
            .Justify(Justify.Center)
            .Background(FluentColors.SubtleFillColorSecondary);

    [Example]
    public sealed partial class Grouped : Component
    {
        public sealed record Photo(int Id, string Month);

        private static readonly Photo[] Photos = Enumerable.Range(0, 60)
            .Select(i => new Photo(i + 1, CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(i / 12 + 1)))
            .ToArray();

        [State] public partial double Size { get; set; } = 120;
        [State] public partial IReadOnlySet<int> Selected { get; set; } = new HashSet<int>();

        protected override Node Build() => Column(
                Row(
                    Slider(() => Size, v => Size = v, minimum: 80, maximum: 200, step: 20).Width(240).AccessibleName("Tile size"),
                    Text(() => $"{Selected.Count} selected"))
                    .Gap(12)
                    .AlignItems(Align.Center),
                GridView(() => Photos, p => p.Id, p => Tile("Photo " + p.Id.ToString(CultureInfo.InvariantCulture)))
                    .ItemSize(() => new Size((float)Size, (float)Size * 0.75f))
                    .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
                    .GroupBy(p => p.Month, month => Text(month).TextStyle(FluentTextStyles.BodyStrong))
                    .Height(300)
                    .TestId("grid-view-grouped"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class Reorderable : Component
    {
        private StateList<string> Albums { get; } = ["Harbour", "Forest", "Desert", "City", "Mountains", "Lakes"];

        protected override Node Build() => Column(
                GridView(() => Albums, a => a, Tile)
                    .ItemSize(120, 96)
                    .ItemContainer((album, tile) => tile.ContextMenu(MenuFlyoutItem("Move " + album + " first", () => Albums.Move(Albums.IndexOf(album), 0))))
                    .OnReorder(e => Albums.Move(e.SourceIndex, e.TargetIndex))
                    .Height(220)
                    .TestId("grid-view-albums"),
                Text(() => "Order: " + string.Join(", ", Albums)).Wrap().TextStyle(FluentTextStyles.Caption).TestId("grid-view-order"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }
}
