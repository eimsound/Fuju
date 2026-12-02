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
        Table(() => all, o => o.Id,
                TableColumn("Customer", (Order o) => Text(o.Customer), Star)
                    .SortBy(o => o.Customer, StringComparer.CurrentCulture),
                TableColumn("Quantity", (Order o) => Text($"{o.Quantity}"), 120)
                    .SortBy(o => o.Quantity)
                    .AlignCells(Align.End))
            .SortRows()
            .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
            .OnRowInvoked(o => Opened = o.Customer)
            .Grow();
}
// endsnippet: table
