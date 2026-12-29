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
