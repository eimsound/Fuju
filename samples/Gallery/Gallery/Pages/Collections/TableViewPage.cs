using System.Globalization;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("table-view", "Table view", PageGroup.Collections, Icon = nameof(FluentIcons.Table20Regular),
    Description = "WinUI's TableView: rows from a keyed source under a header of columns, created only while in or near view. Sorting by one or several columns, single and multiple selection, frozen and resizable columns, invoking a row, the column menu.",
    Keywords = "table grid data rows columns sort selection freeze resize datagrid tableview")]
public sealed partial class TableViewPage : Component
{
    protected override Node Build() => Column(
            Example<SortedTable>("table-sorting", "A thousand orders, sorted by the table",
                "Click a header to sort it ascending, descending, then not at all; Shift+click adds a column to the sort. Double-click or Enter invokes a row."),
            Example<WideTable>("table-wide", "Multiple selection, frozen and resizable columns",
                "Ctrl or Cmd+click and Shift+click select several rows; the first column stays while the table scrolls across. Drag a header's edge to resize; double-click it to fit."),
            Example<ApplicationSort>("table-app-sort", "The application sorts, and a menu on each header",
                "The table only reports the requested sort; the application orders the rows. Right-click a header, or focus it (Up from the first row) and press the menu key or Shift+F10."),
            Example<ChangingColumns>("table-columns", "Changing columns, groups, grid lines and density",
                "The columns come from a function, so they follow the application's state. Drag a header to move its column; a click on a group's header collapses it."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    /// <summary>An order: the rows of the examples.</summary>
    public sealed record Order(int Id, string Customer, string City, decimal Total, DateOnly Date, bool Shipped);

    /// <summary>A thousand orders, the same every run.</summary>
    public static Order[] Orders(int count)
    {
        string[] customers = ["Ada", "Grace", "Linus", "Margaret", "Ken", "Barbara", "Edsger", "Frances", "Alan", "Radia", "Donald", "Hedy"];
        string[] cities = ["Amsterdam", "Berlin", "Cairo", "Dublin", "Edinburgh", "Florence", "Geneva", "Hanoi", "Istanbul", "Jakarta", "Kyoto", "Lima"];
        var random = new Random(7);
        var orders = new Order[count];
        for (int i = 0; i < count; i++)
        {
            orders[i] = new Order(1000 + i, customers[random.Next(customers.Length)], cities[random.Next(cities.Length)],
                Math.Round((decimal)(random.NextDouble() * 900 + 10), 2), new DateOnly(2026, 1, 1).AddDays(random.Next(330)), random.Next(3) > 0);
        }

        return orders;
    }

    [Example]
    public sealed partial class SortedTable : Component
    {
        private readonly Order[] _orders = Orders(1000);

        [State] public partial string Invoked { get; set; } = "Nothing invoked yet.";

        protected override Node Build() => Column(
            TableView(() => _orders, o => o.Id,
                    TableViewColumn("Order", (Order o) => Text(o.Id.ToString(CultureInfo.InvariantCulture)), 80).SortBy(o => o.Id),
                    TableViewColumn("Customer", (Order o) => Text(o.Customer), Star).SortBy(o => o.Customer, StringComparer.Ordinal),
                    TableViewColumn("City", (Order o) => Text(o.City), Star).SortBy(o => o.City, StringComparer.Ordinal),
                    TableViewColumn("Total", (Order o) => Text(o.Total.ToString("N2", CultureInfo.InvariantCulture)), 100).SortBy(o => o.Total).AlignCells(Align.End))
                .SortRows()
                .OnRowInvoked(o => Invoked = $"Invoked order {o.Id} for {o.Customer}.")
                .Height(320)
                .TestId("table-orders"),
            Text(() => Invoked).TestId("table-invoked"))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class WideTable : Component
    {
        private readonly Order[] _orders = Orders(200);

        [State] public partial IReadOnlySet<int> Selected { get; set; } = new HashSet<int>();

        protected override Node Build() => Column(
            TableView(() => _orders, o => o.Id,
                    TableViewColumn("Order", (Order o) => Text(o.Id.ToString(CultureInfo.InvariantCulture)), 80).Resizable(false),
                    TableViewColumn("Customer", (Order o) => Text(o.Customer), 160),
                    TableViewColumn("City", (Order o) => Text(o.City), 160),
                    TableViewColumn("Date", (Order o) => Text(o.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), 140),
                    TableViewColumn("Total", (Order o) => Text(o.Total.ToString("N2", CultureInfo.InvariantCulture)), 120).AlignCells(Align.End),
                    TableViewColumn("Shipped", (Order o) => Text(o.Shipped ? "Yes" : "No"), 100),
                    TableViewColumn("Notes", (Order o) => Text("Leave at the door"), Auto))
                .Selects(SelectionMode.Multiple, () => Selected, s => Selected = s)
                .FrozenColumns(1)
                .Height(280)
                .TestId("table-wide-table"),
            Row(
                Text(() => Selected.Count == 0 ? "No rows selected." : $"{Selected.Count} rows selected, totalling {_orders.Where(o => Selected.Contains(o.Id)).Sum(o => o.Total).ToString("N2", CultureInfo.InvariantCulture)}.")
                    .TestId("table-selected"),
                Button("Clear the selection", () => Selected = new HashSet<int>()).Enabled(() => Selected.Count > 0))
                .Gap(12)
                .AlignItems(Align.Center))
            .Gap(12)
            .AlignItems(Align.Stretch);
    }

    [Example]
    public sealed partial class ApplicationSort : Component
    {
        private readonly Order[] _orders = Orders(50);

        [State] public partial TableViewSort Sort { get; set; } = TableViewSort.None;

        private static readonly string[] Headers = ["Customer", "City", "Total"];

        private IEnumerable<Order> Sorted()
        {
            if (Sort.Count == 0)
                return _orders;
            IOrderedEnumerable<Order>? ordered = null;
            for (int i = 0; i < Sort.Count; i++)
            {
                TableViewSortColumn by = Sort[i];
                Func<Order, IComparable> key = by.Column switch { 0 => o => o.Customer, 1 => o => o.City, _ => o => o.Total };
                ordered = ordered is null
                    ? (by.Descending ? _orders.OrderByDescending(key) : _orders.OrderBy(key))
                    : (by.Descending ? ordered.ThenByDescending(key) : ordered.ThenBy(key));
            }

            return ordered!;
        }

        protected override Node Build() => Column(
                TableView(Sorted, o => o.Id,
                        SortColumn(0, TableViewColumn("Customer", (Order o) => Text(o.Customer), Star)),
                        SortColumn(1, TableViewColumn("City", (Order o) => Text(o.City), Star)),
                        SortColumn(2, TableViewColumn("Total", (Order o) => Text(o.Total.ToString("N2", CultureInfo.InvariantCulture)), 100).AlignCells(Align.End)))
                    .Sort(() => Sort, s => Sort = s)
                    .Height(240)
                    .TestId("table-app"),
                Text(() => Sort.Count == 0 ? "Unsorted." : "Sorted by " + string.Join(", then ", Enumerable.Range(0, Sort.Count).Select(i => Headers[Sort[i].Column] + (Sort[i].Descending ? " (descending)" : ""))) + ".")
                    .TestId("table-sort"))
            .Gap(12)
            .AlignItems(Align.Stretch);

        /// <summary>A sortable column whose header has a menu of its own.</summary>
        private TableViewColumn<Order> SortColumn(int index, TableViewColumn<Order> column) =>
            column.Sortable().ItemContainer(header => header.ContextMenu(
                MenuFlyoutHeader(Headers[index]),
                MenuFlyoutItem("Sort ascending", () => Sort = TableViewSort.By(index)),
                MenuFlyoutItem("Sort descending", () => Sort = TableViewSort.By(index, descending: true)),
                MenuFlyoutItem("Clear the sort", () => Sort = TableViewSort.None)));
    }

    [Example]
    public sealed partial class ChangingColumns : Component
    {
        private readonly Order[] _orders = Orders(40);

        /// <summary>The columns' order, by id: the table asks the application to move them.</summary>
        private readonly StateList<string> _columns = ["id", "customer", "date", "total"];

        [State] public partial bool ShowsDate { get; set; } = true;
        [State] public partial int Density { get; set; } = 1;

        private TableViewColumn<Order> Make(string id) => id switch
        {
            "id" => TableViewColumn("Order", (Order o) => Text(o.Id.ToString(CultureInfo.InvariantCulture)), 80).WithId(id),
            "customer" => TableViewColumn("Customer", (Order o) => Text(o.Customer), Star).WithId(id)
                .CellContainer((o, cell) => cell.ToolTip("Ships to " + o.City)),
            "date" => TableViewColumn("Date", (Order o) => Text(o.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), 140).WithId(id)
                .Visible(() => ShowsDate),
            _ => TableViewColumn(Slot(() => Row(Icon(FluentIcons.Money16Regular), Text("Total")).Gap(6).AlignItems(Align.Center), "Total"),
                (Order o) => Text(o.Total.ToString("N2", CultureInfo.InvariantCulture)), 120).WithId(id).AlignCells(Align.End),
        };

        protected override Node Build()
        {
            TableViewNode<Order, int> table = TableView(() => _orders, o => o.Id, () => _columns.Select(Make))
                .ReorderColumns(e => _columns.Move(e.OldIndex, e.NewIndex))
                .GroupBy(o => o.City)
                .GridLines(TableViewGridLines.Horizontal)
                .Height(280)
                .TestId("table-changing");

            return Column(
                    Row(
                        CheckBox("Date column", () => ShowsDate, v => ShowsDate = v),
                        Segmented(() => Density, i =>
                        {
                            Density = i;
                            table.Density(i switch { 0 => TableViewDensity.Compact, 2 => TableViewDensity.Comfortable, _ => TableViewDensity.Standard });
                        },
                            SegmentedItem("Compact"), SegmentedItem("Standard"), SegmentedItem("Comfortable")),
                        Button("Collapse all groups", () => table.CollapseAllGroups()),
                        Button("Expand all groups", () => table.ExpandAllGroups()))
                        .Gap(12)
                        .AlignItems(Align.Center),
                    table)
                .Gap(12)
                .AlignItems(Align.Stretch);
        }
    }
}
