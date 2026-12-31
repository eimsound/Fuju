using System.Globalization;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TableViewTests
{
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

    // ---- Column widths ----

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
            Assert.AreEqual(80, table.ColumnWidth(0), "\"Order 10\" is the widest of the rows in view.");
            table.Rows.ScrollToIndex(500);
            Finish(ui);
            Assert.AreEqual((18 * 7) + 24, table.ColumnWidth(0));
            table.Rows.ScrollToIndex(0);
            Finish(ui);
            Assert.AreEqual((18 * 7) + 24, table.ColumnWidth(0), "An Auto column does not shrink back.");
        }
    }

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

            at = Window(All<ResizeGrip>(table).First(), 4, 10);
            float before = table.ColumnWidth(0);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, at, PointerButton.Primary) { ClickCount = 1 });
            ui.Window.Move(at.X + 60, at.Y);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, at, PointerButton.Primary));
            ui.Settle();
            Assert.AreEqual(before, table.ColumnWidth(0), "A drag that is cancelled changes nothing.");

            ClickAt(ui, Window(All<ResizeGrip>(table).First(), 4, 10), clicks: 2);
            Assert.AreEqual(73, table.ColumnWidth(0), "Fitted to the widest cell in view: \"Order 0\" and its padding, not " + table.ColumnWidth(0).ToString(CultureInfo.InvariantCulture));
        }
    }

    [TestMethod]
    public void TheLineUnderTheHeaderShowsUnderACellWithAFill()
    {
        List<Order> orders = Orders(3);
        TableViewNode<Order, int> table = null!;
        using Harness ui = Harness.Open(() => Column((table = TableView(() => orders, o => o.Id,
            TableViewColumn("Name", (Order o) => Text(o.Name), 150).Sortable())).Grow()).AlignItems(Align.Stretch), 400, 300,
            configure: p => p.Appearance = new SystemAppearance(IsDark: false, IsHighContrast: true));
        Color line = ui.Host.Theme.Get(TableViewStyles.Divider);
        Quad[] quads = ui.Scene.Quads.ToArray();
        TableHeaderCell cell = All<TableHeaderCell>(table).Single();
        float bottom = Window(table.HeaderLine, 0, table.HeaderLine.Size.Height).Y;
        Assert.IsTrue(quads.Any(q => q.Background == line && q.Bounds.Height == 1 && q.Bounds.Bottom == bottom));
        Color fill = ui.Host.Theme.Get(TableViewStyles.HeaderBackground.Rest);
        Assert.AreEqual(bottom - 1, quads.Single(q => q.Background == fill && q.Bounds.Width == cell.Size.Width && q.Bounds.Height > 20).Bounds.Bottom, "the opaque fill ends above the line");
    }

    // ---- Sorting ----

    [TestMethod]
    public void TheTableCanSortInMemoryStably()
    {
        List<Order> orders = Orders(1000);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id,
                TableViewColumn("Name", (Order o) => Text(o.Name), 150),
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
            Assert.AreEqual(1, table.Rows[1].Id, "Unsorted: the source's order.");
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

    [TestMethod]
    public void InToggleModeAClickAndSpaceAddOrRemoveARowAndTheArrowsOnlyMove()
    {
        List<Order> orders = Orders(20);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(2)).Selects(SelectionMode.Toggle));
        using (ui)
        {
            ClickRow(ui, table, 1);
            ClickRow(ui, table, 3);
            CollectionAssert.AreEquivalent(new[] { 1, 3 }, table.SelectedKeys.ToArray());
            ClickRow(ui, table, 1);
            CollectionAssert.AreEquivalent(new[] { 3 }, table.SelectedKeys.ToArray());
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(2, table.CurrentCell.Key);
            CollectionAssert.AreEquivalent(new[] { 3 }, table.SelectedKeys.ToArray());
            ui.Window.Press(Key.Space);
            Finish(ui);
            PressKey(ui, NamedKey.ArrowDown);
            PressKey(ui, NamedKey.ArrowDown);
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 2, 3, 4, 5 }, table.SelectedKeys.ToArray(), "A range from where the keyboard was, added.");
        }
    }

    [TestMethod]
    public void OnlyThePlatformsPrimaryModifierTogglesARow()
    {
        List<Order> orders = Orders(20);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(2)).Selects(SelectionMode.Multiple));
        using (ui)
        {
            KeyModifiers primary = ui.Host.Input.PrimaryModifier;
            KeyModifiers other = primary == KeyModifiers.Control ? KeyModifiers.Meta : KeyModifiers.Control;
            ClickRow(ui, table, 0);
            ClickRow(ui, table, 1, primary);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, table.SelectedKeys.ToArray());
            ClickRow(ui, table, 2, other);
            CollectionAssert.AreEquivalent(new[] { 2 }, table.SelectedKeys.ToArray());
        }
    }

    [TestMethod]
    public void RangesAndTheArrowsGoOnFromOneGroupToTheNext()
    {
        List<Order> orders = Orders(12); // Regions 0, 1 and 2 of four rows each: 0 3 6 9, 1 4 7 10, 2 5 8 11.
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(2))
            .GroupBy(o => o.Region).Selects(SelectionMode.Multiple), height: 600);
        using (ui)
        {
            void Click(int id, KeyModifiers modifiers = KeyModifiers.None) =>
                ClickAt(ui, Window(All<TableRowNode>(table).Single(r => ((Order)r.Item).Id == id), 30, 20), modifiers);

            Click(9);
            PressKey(ui, NamedKey.ArrowDown);
            Assert.IsFalse(table.CurrentCell.HasRow, "On the next group's header.");
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual((true, 1, 0), table.CurrentCell);

            Click(6);
            Click(4, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 6, 9, 1, 4 }, table.SelectedKeys.ToArray());

            Click(9);
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            PressKey(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 9, 1, 4 }, table.SelectedKeys.ToArray());

            table.CollapseGroup(1);
            ui.Settle();
            Click(9);
            Click(2, KeyModifiers.Shift);
            CollectionAssert.AreEquivalent(new[] { 9, 2 }, table.SelectedKeys.ToArray(), "A collapsed group's rows are passed over.");

            table.CollapseAllGroups();
            ui.Settle();
            PressKey(ui, NamedKey.Home, ui.Host.Input.PrimaryModifier);
            PressKey(ui, NamedKey.ArrowDown);
            PressKey(ui, NamedKey.ArrowRight);
            Assert.IsTrue(table.IsGroupExpanded(1), "The keyboard goes over the headers alone.");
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
            PressKey(ui, NamedKey.ArrowDown);
            Assert.IsFalse(amount.ShowsFocus);
            Assert.AreEqual(1, table.CurrentCell.Column);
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

    [TestMethod]
    public void RowsThatCanBeDraggedAreClickedAndTakeTheSelectionAlong()
    {
        List<Order> orders = Orders(6);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, TableViewColumn("Name", (Order o) => Text(o.Name)))
            .Selects(SelectionMode.Multiple)
            .DragItems(rows => new DragContent { Text = () => string.Join(' ', rows.Select(r => r.Id)) }));
        using (ui)
        {
            void Click(int id, KeyModifiers modifiers)
            {
                Point at = UITest.CenterOf(RowOf(table, id));
                ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, at, PointerButton.Primary) { Modifiers = modifiers, ClickCount = 1 });
                ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, at, PointerButton.Primary) { Modifiers = modifiers, ClickCount = 1 });
                Finish(ui);
            }

            string Dragged(int id)
            {
                Point at = UITest.CenterOf(RowOf(table, id));
                ui.Window.Move(at);
                ui.Window.Down(at);
                ui.Window.Move(new Point(at.X + ui.Window.DragThreshold + 4, at.Y));
                Finish(ui);
                string text = (string)ui.Window.ActiveDrag!.Provide(DataFormat.Text)!;
                ui.Window.EndDrag(DragEffects.None);
                Finish(ui);
                return text;
            }

            Click(4, KeyModifiers.None);
            Click(2, ui.Host.Input.PrimaryModifier);
            CollectionAssert.AreEquivalent(new[] { 2, 4 }, table.SelectedKeys.ToArray());
            Assert.AreEqual("2 4", Dragged(4));
            CollectionAssert.AreEquivalent(new[] { 2, 4 }, table.SelectedKeys.ToArray(), "a drag selects nothing");
            Assert.AreEqual("3", Dragged(3));
        }
    }

    [TestMethod]
    public void DensityAndGridLinesFollowState()
    {
        var dense = new Signal<bool>(false);
        List<Order> orders = Orders(6);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(3))
            .Density(() => dense.Value, TableViewDensity.Compact, TableViewDensity.Standard)
            .GridLines(() => dense.Value, TableViewGridLines.None, TableViewGridLines.All));
        using (ui)
        {
            Finish(ui);
            Color divider = ui.Host.Theme.Get(TableViewStyles.Divider);
            int Lines() => ui.Scene.Quads.ToArray().Count(q => q.Background == divider);
            int all = Lines();
            Assert.AreEqual(32f, RowOf(table, 1).Size.Height);
            dense.Value = true;
            Finish(ui);
            Assert.AreEqual(24f, RowOf(table, 1).Size.Height);
            Assert.IsLessThan(all, Lines());
        }
    }

    [TestMethod]
    public void OneSelectedRowIsBoundAsItsKeyOrNull()
    {
        var chosen = new Signal<int?>(null);
        List<Order> orders = Orders(6);
        var (ui, table) = Open(() => TableView(() => orders, o => o.Id, WideColumns(2)).Selects(() => chosen.Value, k => chosen.Value = k));
        using (ui)
        {
            Assert.IsEmpty(table.SelectedKeys, "none is not the row whose key is 0");
            void Click(KeyModifiers modifiers)
            {
                Point at = UITest.CenterOf(RowOf(table, 0));
                foreach (PointerEventKind kind in new[] { PointerEventKind.Down, PointerEventKind.Up })
                    ui.Window.Events.OnPointer(new PointerEvent(kind, at, PointerButton.Primary) { Modifiers = modifiers, ClickCount = 1 });
                Finish(ui);
            }

            Click(KeyModifiers.None);
            Assert.AreEqual(0, chosen.Value);
            Click(ui.Host.Input.PrimaryModifier);
            Assert.IsNull(chosen.Value);
            chosen.Value = 3;
            CollectionAssert.AreEqual(new[] { 3 }, table.SelectedKeys.ToArray());
        }
    }
}
