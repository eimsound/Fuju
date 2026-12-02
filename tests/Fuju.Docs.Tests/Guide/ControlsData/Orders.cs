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
