using Fuju;
using static Fuju.UI;

namespace ControlsData;

// snippet: table
public sealed class Order(int id, string customer, int quantity)
{
    public int Id { get; } = id;
    public string Customer { get; } = customer;
    public int Quantity { get; } = quantity;
}

public sealed partial class Orders(List<Order> all) : Component
{
    [State] public partial IReadOnlySet<int> Selected { get; set; } = new HashSet<int>();
    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        TableView(() => all, o => o.Id,
                TableViewColumn("Customer", (Order o) => Text(o.Customer), Star)
                    .SortBy(o => o.Customer, StringComparer.CurrentCulture),
                TableViewColumn("Quantity", (Order o) => Text($"{o.Quantity}"), 120)
                    .SortBy(o => o.Quantity)
                    .AlignCells(Align.End))
            .SortRows()
            .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
            .OnRowInvoked(o => Opened = o.Customer)
            .Grow();
}
// endsnippet: table

// snippet: table-columns
public sealed partial class OrderColumns(List<Order> all, Dictionary<string, float> savedWidths) : Component
{
    [State] public partial bool ShowsQuantity { get; set; } = true;
    [State] public partial string Deleted { get; set; } = "";

    protected override Node Build()
    {
        TableViewNode<Order, int> table = TableView(() => all, o => o.Id,
                TableViewColumn(Slot(() => ShowsQuantity ? "Customer" : "Customer only"), (Order o) => Text(o.Customer), Star)
                    .WithId("customer")
                    .CellContainer((o, cell) => cell.ToolTip($"Order {o.Id}")),
                TableViewColumn(Slot(() => Icon(Glyphs.More), "Quantity"), (Order o) => Text($"{o.Quantity}"), 120)
                    .WithId("quantity")
                    .Visible(() => ShowsQuantity)
                    .ItemContainer(header => header.ToolTip("Quantity")))
            .ReorderColumns()
            .OnColumnResized(e => savedWidths[e.ColumnId!] = e.Width)
            .ItemContainer((o, row) => row.ContextMenu(MenuFlyoutItem("Delete", () => Deleted = o.Customer)))
            .Empty(() => Text("No orders"));
        foreach ((string id, float width) in savedWidths)
            table.SetColumnWidth(table.IndexOfColumn(id), width);
        return table.Grow();
    }
}
// endsnippet: table-columns

// snippet: table-groups
public sealed class OrdersByCustomer(List<Order> all) : Component
{
    protected override Node Build() =>
        TableView(() => all, o => o.Id,
                TableViewColumn("Order", (Order o) => Text($"{o.Id}"), Star),
                TableViewColumn("Quantity", (Order o) => Text($"{o.Quantity}"), 120).SortBy(o => o.Quantity))
            .SortRows()
            .GroupBy(o => o.Customer)
            .Grow();
}
// endsnippet: table-groups

// snippet: gridview
public sealed record Photo(int Id, string Name, DateOnly Day);

public sealed partial class Album(StateList<Photo> photos) : Component
{
    [State] public partial float Zoom { get; set; } = 1;
    [State] public partial bool Choosing { get; set; }
    [State] public partial string Opened { get; set; } = "";

    protected override Node Build() =>
        GridView(() => photos, p => p.Id, p => Text(p.Name), onItemInvoked: p => Opened = p.Name)
            .ItemSize(() => new Size(160 * Zoom, 120 * Zoom))
            .Selects(() => Choosing, SelectionMode.Multiple, SelectionMode.None)
            .GroupBy(p => p.Day, day => Text($"{day:D}"))
            .ItemContainer((p, tile) => tile
                .ToolTip(p.Name)
                .ContextMenu(MenuFlyoutItem("Delete", () => photos.Remove(p))))
            .TypeAheadText(p => p.Name)
            .Grow();
}
// endsnippet: gridview

// snippet: listview
public sealed partial class Playlist(StateList<string> tracks) : Component
{
    [State] public partial IReadOnlySet<string> Selected { get; set; } = new HashSet<string>();
    [State] public partial string Playing { get; set; } = "";

    protected override Node Build() =>
        ListView(() => tracks, t => t, t => Text(t))
            .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
            .OnItemInvoked(t => Playing = t)
            .OnReorder(e =>
            {
                tracks.RemoveAt(e.SourceIndex);
                tracks.Insert(e.TargetIndex, e.Item);
            })
            .Grow();
}
// endsnippet: listview

// snippet: semantic-zoom
public sealed class GroupedContacts : Component
{
    private static readonly (string Letter, string[] Members)[] Groups =
    [
        ("A", ["Aaron", "Alice", "Amber"]),
        ("B", ["Bella", "Ben", "Brian"]),
        ("C", ["Caleb", "Clara", "Colin"]),
    ];

    protected override Node Build()
    {
        ScrollViewNode scroller = null!;
        var anchors = new Dictionary<string, Node>();

        return SemanticZoom(
                zoom =>
                {
                    var rows = Column().Gap(4).Padding(12).AlignItems(Align.Stretch);
                    foreach ((string letter, string[] members) in Groups)
                    {
                        string key = letter;
                        Node header = Row(Text($"Group {key}"))
                            .Style(SemanticZoomStyles.GroupHeader)
                            .Clickable(() => zoom.ZoomOut(key));
                        anchors[key] = header;
                        rows.Add(header);
                        foreach (string member in members)
                            rows.Add(Text(member).Padding(new Insets(12, 6)));
                    }

                    return scroller = ScrollView(rows).Grow();
                },
                zoom =>
                {
                    var tiles = Wrap().Gap(8).Padding(12);
                    foreach ((string letter, _) in Groups)
                    {
                        string key = letter;
                        tiles.Add(
                            Row(Text(key))
                                .Width(56)
                                .Height(48)
                                .AlignItems(Align.Center)
                                .Justify(Justify.Center)
                                .Style(SemanticZoomStyles.GroupTile)
                                .Clickable(() => zoom.ZoomIn(key)));
                    }

                    return tiles;
                })
            .GroupAt(request =>
            {
                if (!request.IsSourceZoomedInView)
                    return null;
                // The group of the last header at or above where the user is.
                float y = scroller.PointToWindow(request.Position ?? default).Y;
                return Groups.LastOrDefault(g => anchors[g.Letter].BoundsInWindow.Y <= y).Letter;
            })
            .OnViewChanged(e =>
            {
                if (!e.IsSourceZoomedInView && e.Group is string key && anchors.TryGetValue(key, out Node? header))
                    scroller.ScrollIntoView(header, ScrollAlignment.Start);
            })
            .Grow();
    }
}
// endsnippet: semantic-zoom
