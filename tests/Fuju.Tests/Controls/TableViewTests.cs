using System.Globalization;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TableViewTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    internal sealed record Order(int Id, string Name, int Amount, int Region);

    private static List<Order> Orders(int count)
    {
        var orders = new List<Order>(count);
        for (int i = 0; i < count; i++)
            orders.Add(new Order(i, "Order " + i.ToString(CultureInfo.InvariantCulture), (i * 37) % 101, i % 3));
        return orders;
    }

    private static TableViewColumn<Order>[] WideColumns(int count)
    {
        var columns = new TableViewColumn<Order>[count];
        for (int c = 0; c < count; c++)
        {
            int column = c;
            columns[c] = TableViewColumn("C" + c.ToString(CultureInfo.InvariantCulture),
                (Order o) => Text((o.Id + column).ToString(CultureInfo.InvariantCulture)), 100);
        }

        return columns;
    }

    private static (Harness Ui, TableViewNode<Order, int> Table) Open(Func<TableViewNode<Order, int>> create, float width = 400, float height = 300)
    {
        TableViewNode<Order, int> table = null!;
        Harness ui = Harness.Open(() => Column((table = create()).Grow()).AlignItems(Align.Stretch), width, height);
        return (ui, table);
    }

    private static List<TableRowNode> Rows(TableViewNode table) =>
        table.Body.Materialized.Select(m => (TableRowNode)m.Node).ToList();

    private static TableRowNode RowOf(TableViewNode<Order, int> table, int id) =>
        Rows(table).Single(r => ((Order)r.Item).Id == id);

    private static int[] CellColumns(TableLine line) =>
        All<TableCell>(line).Select(c => c.Column).OrderBy(c => c).ToArray();

    private static List<T> All<T>(Node root)
        where T : Node
    {
        var found = new List<T>();
        void Walk(Node node)
        {
            if (node is T t)
                found.Add(t);
            foreach (Node child in node.Children)
                Walk(child);
        }

        Walk(root);
        return found;
    }

    private static Point Window(Node node, float x, float y)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static void ClickAt(Harness ui, Point p, KeyModifiers modifiers = KeyModifiers.None, int clicks = 1)
    {
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, p, PointerButton.Primary) { Modifiers = modifiers, ClickCount = clicks });
        ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, p, PointerButton.Primary) { Modifiers = modifiers, ClickCount = clicks });
        Finish(ui);
    }

    private static void ClickRow(Harness ui, TableViewNode<Order, int> table, int id, KeyModifiers modifiers = KeyModifiers.None, int clicks = 1) =>
        ClickAt(ui, Window(RowOf(table, id), 30, 20), modifiers, clicks);

    // ---- Virtualisation ----

    [TestMethod]
    public void OnlyTheRowsAndCellsInViewAreCreated()
    {
        List<Order> orders = Orders(100_000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(20)));
        using (ui)
        {
            // 266 px of rows inside the 1 px border and under the 32 px header, 32 px each (WinUI's standard density),
            // plus 120 px of overscan below: rows 0 to 12.
            Assert.AreEqual(13, table.Body.MaterializedCount);
            Assert.AreEqual(2000, table.Body.ContentSize.Width);
            Assert.AreEqual(100_000 * 32, table.Body.ContentSize.Height);

            // 398 px of columns 100 px wide, with no overscan across: columns 0 to 3.
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, CellColumns(Rows(table)[0]));
            Assert.AreEqual(20, CellColumns(All<TableHeaderRow>(table)[0]).Length, "The header has every column.");

            table.Rows.ScrollBy(950, 0);
            ui.Settle();
            CollectionAssert.AreEqual(new[] { 9, 10, 11, 12, 13 }, CellColumns(Rows(table)[0]));
            TableCell cell = All<TableCell>(Rows(table)[0]).Single(c => c.Column == 10);
            Assert.AreEqual(51, Window(cell, 0, 0).X, "Column 10 starts at 1000, scrolled by 950, inside the 1 px border.");
            TableHeaderCell header = All<TableHeaderCell>(table).Single(c => c.Column == 10);
            Assert.AreEqual(51, Window(header, 0, 0).X, "The header scrolls with the rows.");

            table.Rows.ScrollTo(950, 2_000_000);
            ui.Settle();
            Assert.AreEqual(62_500, table.Rows.FirstVisibleIndex);
            Assert.IsLessThan(18, table.Body.MaterializedCount, "Four rows of overscan above, nine in view, four below.");
        }
    }

    [TestMethod]
    public void FrozenColumnsStayWhileTheOthersScroll()
    {
        List<Order> orders = Orders(100);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(10)).FrozenColumns(1));
        using (ui)
        {
            table.Rows.ScrollBy(250, 0);
            ui.Settle();
            TableRowNode row = Rows(table)[0];
            Assert.AreEqual(1, Window(All<TableCell>(row).Single(c => c.Column == 0), 0, 0).X, "Inside the 1 px border.");
            Assert.AreEqual(151, Window(All<TableCell>(row).Single(c => c.Column == 4), 0, 0).X,
                "Column 4 starts at 400, 300 into the scrolling strip, which is 100 from the edge and scrolled by 250.");
            Assert.AreEqual(602, table.Rows.MaxScrollOffset.X, "900 px of scrolling columns in 298 px beside the frozen one.");
        }
    }

    [TestMethod]
    public void TheTableIsMirroredInRightToLeftLayout()
    {
        List<Order> orders = Orders(100);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(10)).FrozenColumns(1));
        using (ui)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
            TableRowNode row = Rows(table)[0];
            Assert.AreEqual(299, Window(All<TableCell>(row).Single(c => c.Column == 0), 0, 0).X, "The frozen column is at the right edge, inside the border.");
            Assert.AreEqual(199, Window(All<TableCell>(row).Single(c => c.Column == 1), 0, 0).X);
            table.Rows.ScrollBy(150, 0);
            ui.Settle();
            Assert.AreEqual(249, Window(All<TableCell>(row).Single(c => c.Column == 2), 0, 0).X, "Column 2 starts 200 from the right edge, scrolled by 150.");
            Assert.AreEqual(299, Window(All<TableHeaderCell>(table).Single(c => c.Column == 0), 0, 0).X);
        }
    }

    [TestMethod]
    public void RowsCanBeAsHighAsTheirContent()
    {
        List<Order> orders = Orders(1000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => Stack(Text(o.Name)).Height(o.Id % 2 == 0 ? 30 : 60), 150)).RowHeight(float.NaN));
        using (ui)
        {
            Assert.IsTrue(float.IsNaN(table.Rows.FixedItemExtent), "The measured path.");
            Assert.AreEqual(30, RowOf(table, 0).Size.Height);
            Assert.AreEqual(60, RowOf(table, 1).Size.Height);
            Assert.AreEqual(30, Window(RowOf(table, 1), 0, 0).Y - 33, "Row 1 starts after row 0, below the border and the header.");
            table.Rows.ScrollToIndex(500);
            Finish(ui);
            Assert.AreEqual(500, table.Rows.FirstVisibleIndex);
        }
    }

    // ---- Column widths ----

    [TestMethod]
    public void ColumnsAreFixedAutoOrAShare()
    {
        List<Order> orders = Orders(5);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Id", (Order o) => Text(o.Id.ToString(CultureInfo.InvariantCulture)), 60),
            TableViewColumn("Name", (Order o) => Text(o.Name)),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), Star),
            TableViewColumn("Region", (Order o) => Text(o.Region.ToString(CultureInfo.InvariantCulture)), 2 * Star)));
        using (ui)
        {
            Settle(ui);
            Assert.AreEqual(60, table.ColumnWidth(0));
            // "Order 4" is 7 characters of 7 px, with 12 px of padding on each side; the header "Name" is narrower.
            Assert.AreEqual(73, table.ColumnWidth(1));
            Assert.AreEqual((398 - 60 - 73) / 3f, table.ColumnWidth(2), 0.01f);
            Assert.AreEqual(2 * (398 - 60 - 73) / 3f, table.ColumnWidth(3), 0.01f);
        }
    }

    [TestMethod]
    public void AnAutoColumnGrowsWhenWiderContentScrollsIntoView()
    {
        var orders = Orders(1000);
        orders[500] = orders[500] with { Name = "A much longer name" };
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => Text(o.Name)),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), Star)));
        using (ui)
        {
            Settle(ui);
            Assert.AreEqual(80, table.ColumnWidth(0), "\"Order 10\" is the widest of the rows in view.");
            table.Rows.ScrollToIndex(500);
            Settle(ui);
            Assert.AreEqual((18 * 7) + 24, table.ColumnWidth(0));
            table.Rows.ScrollToIndex(0);
            Settle(ui);
            Assert.AreEqual((18 * 7) + 24, table.ColumnWidth(0), "An Auto column does not shrink back.");
        }
    }

    private static void Settle(Harness ui) => Finish(ui);

    [TestMethod]
    public void DraggingAHeaderEdgeResizesAndDoubleClickingFits()
    {
        List<Order> orders = Orders(10);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => Text(o.Name), 150),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), Star)));
        using (ui)
        {
            ResizeGrip grip = All<ResizeGrip>(table).First();
            Point at = Window(grip, 4, 10);
            Assert.AreEqual(1 + 150 - 4, at.X, "The 8 px gripper lies inside the cell at the column's end edge.");
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, at, PointerButton.Primary) { ClickCount = 1 });
            ui.Window.Move(at.X + 30, at.Y);
            ui.Settle();
            Assert.AreEqual(180, table.ColumnWidth(0));
            Assert.AreEqual(218, table.ColumnWidth(1), "The share takes what is left.");
            ui.Window.Move(at.X - 500, at.Y);
            ui.Window.Up(at.X - 500, at.Y);
            ui.Settle();
            Assert.AreEqual(TableViewColumn<Order>.DefaultMinimumWidth, table.ColumnWidth(0), "Not below the minimum.");

            ClickAt(ui, Window(All<ResizeGrip>(table).First(), 4, 10), clicks: 2);
            Assert.AreEqual(73, table.ColumnWidth(0), "Fitted to the widest cell in view: \"Order 0\" and its padding, not " + table.ColumnWidth(0).ToString(CultureInfo.InvariantCulture));
        }
    }

    [TestMethod]
    public void ADisabledTableNeitherResizesNorSortsNorSelects()
    {
        List<Order> orders = Orders(10);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => Text(o.Name), 150).SortBy(o => o.Name),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), Star)).SortRows().Enabled(false));
        using (ui)
        {
            ResizeGrip grip = All<ResizeGrip>(table).First();
            Point at = Window(grip, 4, 10);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, at, PointerButton.Primary) { ClickCount = 1 });
            ui.Window.Move(at.X + 30, at.Y);
            ui.Window.Up(at.X + 30, at.Y);
            Finish(ui);
            Assert.AreEqual(150, table.ColumnWidth(0));
            Click(ui, All<TableHeaderCell>(table).Single(c => c.Column == 0));
            Assert.AreEqual(TableViewSort.None, table.CurrentSort);
            ClickRow(ui, table, 2);
            Assert.AreEqual(0, table.SelectedKeys.Count);
        }
    }

    [TestMethod]
    public void VerticalScrollingLeavesTheHeaderAlone()
    {
        List<Order> orders = Orders(1000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(6)));
        using (ui)
        {
            ui.Window.Scroll(200, 200, 0, 15);
            Finish(ui);
            TableHeaderRow header = All<TableHeaderRow>(table).Single();
            Point before = Window(header.CellAt(0)!, 0, 0);
            ui.Window.Scroll(200, 200, 0, 15);
            ui.Window.Frame();
            Assert.IsFalse(header.NeedsLayout);
            Assert.AreEqual(before, Window(header.CellAt(0)!, 0, 0));
            AssertSameAsFullRepaint(ui, "scrolled down");
        }
    }

    [TestMethod]
    public void AltWithTheArrowsResizesTheCurrentColumn()
    {
        List<Order> orders = Orders(10);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(3)));
        using (ui)
        {
            table.Focus();
            ui.Settle();
            // WinUI's ResizeGripper: 8 px a step, four times that with Shift.
            PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Alt);
            Assert.AreEqual(108, table.ColumnWidth(0));
            PressKey(ui, NamedKey.ArrowLeft, KeyModifiers.Alt | KeyModifiers.Shift);
            Assert.AreEqual(76, table.ColumnWidth(0));
        }
    }

    // ---- Sorting ----

    [TestMethod]
    public void AHeaderClickReportsTheSortAndTheApplicationSorts()
    {
        List<Order> orders = Orders(10);
        var sort = new Signal<TableViewSort>(TableViewSort.None);
        var (ui, table) = Open(() => TableView(() => sort.Value.Count == 0 ? orders : orders.OrderByDescending(o => o.Amount), o => o.Id,
                TableViewColumn("Name", (Order o) => Text(o.Name), 150).Sortable(),
                TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), 150).Sortable())
            .Sort(() => sort.Value, s => sort.Value = s));
        using (ui)
        {
            TableHeaderCell amount = All<TableHeaderCell>(table).Single(c => c.Column == 1);
            Click(ui, amount);
            Assert.AreEqual(TableViewSort.By(1), sort.Value);
            Assert.AreEqual(0, amount.SortState, "First in the sort, ascending, alone.");
            Click(ui, amount);
            Assert.AreEqual(TableViewSort.By(1, descending: true), sort.Value);
            Assert.AreEqual(2, amount.SortState);
            Click(ui, amount);
            Assert.AreEqual(TableViewSort.None, sort.Value);
            Assert.AreEqual(-1, amount.SortState);

            Click(ui, amount);
            ClickAt(ui, UITest.CenterOf(All<TableHeaderCell>(table).Single(c => c.Column == 0)), KeyModifiers.Shift);
            Assert.AreEqual(TableViewSort.By(1).ThenBy(0), sort.Value, "Shift adds a column.");
            Assert.AreEqual(1, amount.SortState, "First of several.");
            Assert.AreEqual((1 << 2) | 1, All<TableHeaderCell>(table).Single(c => c.Column == 0).SortState);
        }
    }

    [TestMethod]
    public void TheTableCanSortInMemoryStably()
    {
        List<Order> orders = Orders(1000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
                TableViewColumn("Name", (Order o) => Text(o.Name), 150).SortBy(o => o.Name, StringComparer.Ordinal),
                TableViewColumn("Region", (Order o) => Text(o.Region.ToString(CultureInfo.InvariantCulture)), 100).SortBy(o => o.Region),
                TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), 100).SortBy(o => o.Amount))
            .SortRows());
        using (ui)
        {
            Click(ui, All<TableHeaderCell>(table).Single(c => c.Column == 1));
            Assert.AreEqual(1000, table.Rows.Count);
            int[] ids = Enumerable.Range(0, 1000).Select(i => table.Rows[i].Id).ToArray();
            CollectionAssert.AreEqual(orders.OrderBy(o => o.Region).Select(o => o.Id).ToArray(), ids, "Stable: within a region, the source's order.");

            ClickAt(ui, UITest.CenterOf(All<TableHeaderCell>(table).Single(c => c.Column == 2)), KeyModifiers.Shift);
            ClickAt(ui, UITest.CenterOf(All<TableHeaderCell>(table).Single(c => c.Column == 2)), KeyModifiers.Shift);
            ids = Enumerable.Range(0, 1000).Select(i => table.Rows[i].Id).ToArray();
            CollectionAssert.AreEqual(orders.OrderBy(o => o.Region).ThenByDescending(o => o.Amount).Select(o => o.Id).ToArray(), ids);

            Click(ui, All<TableHeaderCell>(table).Single(c => c.Column == 1));
            Click(ui, All<TableHeaderCell>(table).Single(c => c.Column == 1));
            Click(ui, All<TableHeaderCell>(table).Single(c => c.Column == 1));
            Assert.AreEqual(TableViewSort.None, table.CurrentSort);
            Assert.AreEqual(0, table.Rows[0].Id, "Unsorted: the source's order.");
        }
    }

    // ---- Selection ----

    [TestMethod]
    public void ClicksSelectWithControlAndShiftRanges()
    {
        List<Order> orders = Orders(100);
        var selected = new Signal<IReadOnlySet<int>>(new HashSet<int>());
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(2))
            .Selects(SelectionMode.Multiple, () => selected.Value, s => selected.Value = s));
        using (ui)
        {
            ClickRow(ui, table, 2);
            CollectionAssert.AreEquivalent(new[] { 2 }, selected.Value.ToArray());
            Assert.IsTrue(RowOf(table, 2).IsSelected);
            ClickRow(ui, table, 4, ui.Host.Input.PrimaryModifier);
            CollectionAssert.AreEquivalent(new[] { 2, 4 }, selected.Value.ToArray());
            ClickRow(ui, table, 6, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 4, 5, 6 }, selected.Value.ToArray(), "From the anchor, the last item clicked without Shift.");
            ClickRow(ui, table, 1, KeyModifiers.Shift | ui.Host.Input.PrimaryModifier);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4, 5, 6 }, selected.Value.ToArray(), "With Control as well it adds the range.");
            ClickRow(ui, table, 2, ui.Host.Input.PrimaryModifier);
            Assert.IsFalse(selected.Value.Contains(2));
            ClickRow(ui, table, 3);
            CollectionAssert.AreEquivalent(new[] { 3 }, selected.Value.ToArray());
            Assert.IsFalse(RowOf(table, 4).IsSelected);
        }
    }

    [TestMethod]
    public void SingleAndNoSelection()
    {
        List<Order> orders = Orders(100);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(2)));
        using (ui)
        {
            ClickRow(ui, table, 2);
            ClickRow(ui, table, 4, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 4 }, table.SelectedKeys.ToArray(), "Single by default: a range selects the one.");
            table.SelectionKind = SelectionMode.None;
            ClickRow(ui, table, 5);
            CollectionAssert.AreEquivalent(new[] { 4 }, table.SelectedKeys.ToArray());
            Assert.AreEqual(5, table.CurrentCell.Key, "The click still moves the current row.");
        }
    }

    [TestMethod]
    public void TheKeyboardMovesByRowAndByCellAndSelects()
    {
        List<Order> orders = Orders(1000);
        T? Invoked = null;
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(10))
            .Selects(SelectionMode.Multiple).OnRowInvoked(o => Invoked = new T(o.Id)));
        using (ui)
        {
            ui.Window.Tab();
            Finish(ui);
            Assert.IsTrue(table.IsFocused);
            Assert.AreEqual((true, 0, 0), table.CurrentCell);
            Assert.AreEqual(0, All<TableCell>(RowOf(table, 0)).Single(c => c.ShowsFocus).Column, "Keyboard focus shows on the current cell.");

            PressKey(ui, NamedKey.ArrowDown);
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(2, table.CurrentCell.Key);
            CollectionAssert.AreEquivalent(new[] { 2 }, table.SelectedKeys.ToArray(), "The arrows select.");
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 2, 3, 4 }, table.SelectedKeys.ToArray());
            PressKey(ui, NamedKey.ArrowDown, ui.Host.Input.PrimaryModifier);
            Assert.AreEqual(5, table.CurrentCell.Key);
            CollectionAssert.AreEquivalent(new[] { 2, 3, 4 }, table.SelectedKeys.ToArray(), "Control only moves.");
            ui.Window.Press(Key.Space, ui.Host.Input.PrimaryModifier);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { 2, 3, 4, 5 }, table.SelectedKeys.ToArray());

            for (int i = 0; i < 6; i++)
                PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(6, table.CurrentCell.Column);
            Assert.AreEqual(302, table.Rows.ScrollOffset.X, "Column 6 (600 to 700) is revealed at the end of the 398 px inside the border.");
            Assert.IsTrue(All<TableCell>(RowOf(table, 5)).Single(c => c.Column == 6).ShowsFocus);
            PressKey(ui, NamedKey.Home);
            Assert.AreEqual(0, table.CurrentCell.Column);
            Assert.AreEqual(0, table.Rows.ScrollOffset.X);

            PressKey(ui, NamedKey.End, ui.Host.Input.PrimaryModifier);
            Assert.AreEqual(999, table.CurrentCell.Key);
            Assert.AreEqual(999, table.Rows.LastVisibleIndex, "The last row is scrolled into view.");
            PressKey(ui, NamedKey.Enter);
            Assert.AreEqual(999, Invoked?.Id);

            ui.Window.Press(Key.FromCodePoint('a'), ui.Host.Input.PrimaryModifier);
            Finish(ui);
            Assert.AreEqual(1000, table.SelectedKeys.Count);
        }
    }

    private sealed record T(int Id);

    [TestMethod]
    public void TheHeaderIsReachedByTheKeyboardAndSorts()
    {
        List<Order> orders = Orders(10);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => Text(o.Name), 150).SortBy(o => o.Name),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), 150).SortBy(o => o.Amount)).SortRows());
        using (ui)
        {
            ui.Window.Tab();
            Finish(ui);
            PressKey(ui, NamedKey.ArrowUp);
            PressKey(ui, NamedKey.ArrowRight);
            TableHeaderCell amount = All<TableHeaderCell>(table).Single(c => c.Column == 1);
            Assert.IsTrue(amount.ShowsFocus);
            PressKey(ui, NamedKey.Enter);
            Assert.AreEqual(TableViewSort.By(1), table.CurrentSort);
            Assert.AreEqual(0, table.Rows[0].Amount);
            PressKey(ui, NamedKey.ArrowDown);
            Assert.IsFalse(amount.ShowsFocus);
            Assert.AreEqual(1, table.CurrentCell.Column);
        }
    }

    [TestMethod]
    public void TheColumnMenuIsAnExtensionPoint()
    {
        List<Order> orders = Orders(10);
        TableViewColumnMenuEventArgs? asked = null;
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(3)).OnColumnMenu(e => asked = e));
        using (ui)
        {
            ui.Window.Tab();
            PressKey(ui, NamedKey.ArrowUp);
            PressKey(ui, NamedKey.ArrowRight);
            PressKey(ui, NamedKey.F10, KeyModifiers.Shift);
            Assert.AreEqual(1, asked?.Column);
            Assert.IsTrue(asked!.ByKeyboard);
            Assert.IsInstanceOfType<TableHeaderCell>(asked.Header);

            // A secondary click on a header asks too, for that column, not by keyboard.
            asked = null;
            TableHeaderCell header = ui.All<TableHeaderCell>().Single(c => c.Column == 2);
            SecondaryClick(ui, header);
            Assert.AreEqual(2, asked?.Column);
            Assert.IsFalse(asked!.ByKeyboard);
            Assert.AreSame(header, asked.Header);
        }

        // Without a handler, a secondary click on a header is left to whatever else wants it.
        bool context = false;
        List<Order> few = Orders(3);
        var (ui2, _) = Open(() => TableView(() => few, o => o.Id, WideColumns(3)).OnContextRequested(_ => context = true));
        using (ui2)
        {
            SecondaryClick(ui2, ui2.All<TableHeaderCell>()[0]);
            Assert.IsTrue(context);
        }
    }

    private static void SecondaryClick(Harness ui, Node node)
    {
        Point p = UITest.CenterOf(node);
        ui.Window.Move(p);
        ui.Window.Down(p, PointerButton.Secondary);
        ui.Window.Up(p, PointerButton.Secondary);
        ui.Pump();
    }

    [TestMethod]
    public void ACellCanHoldATextFieldThatKeepsItsFocusWhileScrolledAway()
    {
        List<Order> orders = Orders(1000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => TextField(o.Name), 150),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), 150)));
        using (ui)
        {
            TextEditorNode field = All<TextEditorNode>(RowOf(table, 1)).Single();
            ui.Window.Click(field);
            Step(ui, 3);
            Assert.IsTrue(field.IsFocused);
            table.Rows.ScrollToIndex(500);
            Step(ui, 3);
            Assert.IsTrue(field.IsMounted, "The row holding focus stays.");
            Assert.IsTrue(field.IsFocused);
        }
    }

    [TestMethod]
    public void ATextFieldInACellKeepsItsKeysAndTheTableKeepsItsNavigation()
    {
        List<Order> orders = Orders(50);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => TextField(o.Name), 150),
            TableViewColumn("Amount", (Order o) => Text(o.Amount.ToString(CultureInfo.InvariantCulture)), 150)));
        using (ui)
        {
            TextEditorNode field = All<TextEditorNode>(RowOf(table, 1)).Single();
            ui.Window.Click(field);
            Step(ui, 3);
            int caret = field.Selection.Caret;
            Assert.IsFalse(ui.Window.KeyDown('b'), "a typed character stops at the field, for the platform to make text of it (no type-ahead)");
            Assert.IsTrue(ui.Window.KeyDown(NamedKey.Home), "Home is the field's");
            Assert.AreEqual(0, field.Selection.Caret);
            Assert.IsTrue(field.IsFocused, "the table did not take focus or navigate");
            Assert.AreNotEqual(0, caret);
        }
    }

    // ---- Paint and allocation ----

    [TestMethod]
    public void ScrollingReplaysTheSameFramesAsAFullRepaint()
    {
        List<Order> orders = Orders(10_000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(12)).FrozenColumns(1).Selects(SelectionMode.Multiple));
        using (ui)
        {
            ClickRow(ui, table, 3);
            AssertSameAsFullRepaint(ui, "after a click");
            ui.Window.Scroll(200, 200, 0, 30);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "scrolled down");
            ui.Window.Scroll(200, 200, 37, 0);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "scrolled across within the cells");
            ui.Window.Scroll(200, 200, 300, 0);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "scrolled across to new cells");
            ui.Host.Direction = LayoutDirection.RightToLeft;
            Finish(ui);
            ui.Window.Scroll(200, 200, -40, 25);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "mirrored");
            Hover(ui, RowOf(table, 3));
            AssertSameAsFullRepaint(ui, "hovered");
        }
    }

    [TestMethod]
    public void ScrollingATableAllocatesNothingOnceWarm()
    {
        List<Order> orders = Orders(100_000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(20)).FrozenColumns(1));
        using (ui)
        {
            // Within the materialised rows and cells: down and back by 10 px, across and back by 10 px.
            void Cycle()
            {
                ui.Window.Scroll(200, 200, 0, 10);
                ui.Window.Frame();
                ui.Window.Scroll(200, 200, 0, -10);
                ui.Window.Frame();
                ui.Window.Scroll(200, 200, 10, 0);
                ui.Window.Frame();
                ui.Window.Scroll(200, 200, -10, 0);
                ui.Window.Frame();
            }

            ui.Window.Scroll(200, 200, 0, 15);
            ui.Window.Scroll(200, 200, 15, 0);
            Finish(ui);
            long bytes = Allocations(() =>
            {
                for (int i = 0; i < 20; i++)
                    Cycle();
            }, warmups: 10);
            Assert.AreEqual(0, bytes);
        }
    }
}
