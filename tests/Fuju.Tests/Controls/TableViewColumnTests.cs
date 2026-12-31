using System.Globalization;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>A table's columns while it is open: added, removed, hidden, moved and resized; and what shows around the rows.</summary>
[TestClass]
public sealed class TableViewColumnTests
{
    private sealed record Item(int Id, string Name, int Amount);

    private static readonly List<Item> s_items = Enumerable.Range(0, 200)
        .Select(i => new Item(i, "Item " + i.ToString(CultureInfo.InvariantCulture), (i * 37) % 101)).ToList();

    private static TableViewColumn<Item> Make(string id, float width = 100) =>
        TableViewColumn(id.ToUpperInvariant(), (Item o) => Text(id + o.Id.ToString(CultureInfo.InvariantCulture)), width).SortBy(o => o.Amount).WithId(id);

    private static (Harness Ui, TableViewNode<Item, int> Table) Open(Func<TableViewNode<Item, int>> create, float width = 402)
    {
        TableViewNode<Item, int> table = null!;
        Harness ui = Harness.Open(() => Column((table = create()).Grow()).AlignItems(Align.Stretch), width, 300);
        return (ui, table);
    }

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

    private static string TextOf(Node node) => string.Concat(All<TextNode>(node).Where(t => t.IsVisible).Select(t => t.Content));

    private static string Headers(TableViewNode table) =>
        string.Join(' ', All<TableHeaderCell>(table).OrderBy(c => c.PointToWindow(default).X).Select(TextOf));

    private static TableRowNode FirstRow(TableViewNode table) => (TableRowNode)table.Body.Materialized.OrderBy(m => m.Index).First().Node;

    private static string FirstCells(TableViewNode table) =>
        string.Join(' ', All<TableCell>(FirstRow(table)).OrderBy(c => c.PointToWindow(default).X).Select(TextOf));

    private static TableHeaderCell Header(TableViewNode table, string text) => All<TableHeaderCell>(table).Single(c => TextOf(c) == text);

    private static void Pointer(Harness ui, PointerEventKind kind, Point at, int clicks = 1) =>
        ui.Window.Events.OnPointer(new PointerEvent(kind, at, PointerButton.Primary) { ClickCount = clicks });

    private static void Drag(Harness ui, Point from, Point to, bool release = true)
    {
        Pointer(ui, PointerEventKind.Down, from);
        Pointer(ui, PointerEventKind.Move, new Point((from.X + to.X) / 2, from.Y));
        Pointer(ui, PointerEventKind.Move, to);
        if (release)
            Pointer(ui, PointerEventKind.Up, to);
        Finish(ui);
    }

    // ---- Columns from a function ----

    [TestMethod]
    public void ColumnsComeGoAndMoveKeepingScrollWidthsSortAndCells()
    {
        var a = Make("a");
        var b = Make("b");
        var c = Make("c");
        var columns = new Signal<List<TableViewColumn<Item>>>([a, b, c]);
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, () => columns.Value).SortRows());
        using (ui)
        {
            table.SetColumnWidth(1, 140);
            Pointer(ui, PointerEventKind.Down, Header(table, "B").PointToWindow(new Point(10, 10)));
            Pointer(ui, PointerEventKind.Up, Header(table, "B").PointToWindow(new Point(10, 10)));
            Finish(ui);
            table.Rows.ScrollTo(0, 1000);
            ui.Settle();
            string before = FirstCells(table);
            TableCell cell = All<TableCell>(FirstRow(table)).Single(x => TextOf(x).StartsWith('b'));

            columns.Value = [Make("d"), b, a];
            ui.Settle();
            Assert.AreEqual("D B A", Headers(table));
            Assert.AreEqual(1000, table.Rows.CurrentOffsetUntracked.Y, "The rows stay where they were.");
            Assert.AreEqual(140, table.ColumnWidth(1), "The user's width stays with its column.");
            Assert.AreEqual(100, table.ColumnWidth(0));
            StringAssert.Contains(FirstCells(table), before.Split(' ')[1]);
            Assert.IsTrue(All<TableCell>(FirstRow(table)).Contains(cell), "A column that stays keeps its cells.");
            Assert.AreEqual("b", table.CurrentSort[0].ColumnId);

            columns.Value = [a];
            ui.Settle();
            Assert.AreEqual("A", Headers(table));
            Assert.AreEqual(0, table.CurrentSort.Count, "A column that leaves takes its sort with it.");

            columns.Value = [a, b];
            ui.Settle();
            Assert.AreEqual(140, table.ColumnWidth(1), "A column that returns under its id has its width again.");

            columns.Value = [];
            ui.Settle();
            Assert.AreEqual("", Headers(table));
            table.Focus(); // No column: the keyboard still moves through the rows.
            PressKey(ui, NamedKey.ArrowDown);
            PressKey(ui, NamedKey.ArrowRight);
            ui.Settle();
        }
    }

    [TestMethod]
    public void AHiddenColumnKeepsItsPlaceWidthAndSort()
    {
        var shows = new Signal<bool>(true);
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a"), Make("b").Visible(() => shows.Value), Make("c")).SortRows());
        using (ui)
        {
            table.SetColumnWidth(1, 60);
            table.MoveCurrent(0, 2);
            ui.Settle();
            shows.Value = false;
            ui.Settle();
            Assert.AreEqual("A C", Headers(table));
            Assert.AreEqual(3, table.ColumnCount, "Hidden columns are counted.");
            Assert.AreEqual(0, table.ColumnWidth(1));
            Assert.AreEqual(60, table.ColumnWidthOverride(1));
            Assert.AreEqual(2, table.CurrentCell.Column, "The current cell stays on its column.");
            shows.Value = true;
            ui.Settle();
            Assert.AreEqual("A B C", Headers(table));
            Assert.AreEqual(60, table.ColumnWidth(1));
            Assert.AreEqual(2, table.CurrentCell.Column);
        }
    }

    [TestMethod]
    public void TwoColumnsWithOneIdAreRefused() =>
        Assert.ThrowsExactly<InvalidOperationException>(() => Open(() => TableView(() => s_items, o => o.Id, () => [Make("a"), Make("a")])).Ui.Dispose());

    // ---- Moving a column ----

    [TestMethod]
    public void DraggingAHeaderMovesItsColumn()
    {
        TableViewColumnReorderedEventArgs? moved = null;
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a"), Make("b"), Make("c")).ReorderColumns(e => moved = e));
        using (ui)
        {
            Point from = Header(table, "A").PointToWindow(new Point(20, 10));
            Drag(ui, from, new Point(from.X + 30, from.Y));
            Assert.IsNull(moved, "The next header's near edge was not passed.");
            Assert.AreEqual(0, table.CurrentSort.Count, "A drag does not sort.");

            Drag(ui, from, new Point(from.X + 190, from.Y));
            Assert.AreEqual("B C A", Headers(table));
            Assert.AreEqual("b0 c0 a0", FirstCells(table));
            Assert.AreEqual((0, 2, "a"), (moved!.OldIndex, moved.NewIndex, moved.ColumnId));
            Assert.AreEqual("A, Moved to position 3 of 3", ui.Window.Accessibility!.Announcements.Single().Message);

            // Back before the others: passed at their far edges from the end.
            from = Header(table, "A").PointToWindow(new Point(20, 10));
            Drag(ui, from, new Point(from.X - 210, from.Y));
            Assert.AreEqual("A B C", Headers(table));
        }
    }

    [TestMethod]
    public void EscapeAndTheFrozenEdgeKeepAColumnInPlace()
    {
        int moves = 0;
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a"), Make("b"), Make("c")).FrozenColumns(1).ReorderColumns(_ => moves++));
        using (ui)
        {
            Point b = Header(table, "B").PointToWindow(new Point(20, 10));
            Drag(ui, b, new Point(5, b.Y));
            Assert.AreEqual(0, moves, "A column does not move into the frozen part.");
            Point a = Header(table, "A").PointToWindow(new Point(20, 10));
            Drag(ui, a, new Point(a.X + 200, a.Y));
            Assert.AreEqual(0, moves, "Nor the only frozen one out of it.");

            table.Focus();
            Drag(ui, b, new Point(b.X + 90, b.Y), release: false);
            PressKey(ui, NamedKey.Escape);
            Pointer(ui, PointerEventKind.Up, new Point(b.X + 90, b.Y));
            Finish(ui);
            Assert.AreEqual(0, moves);
            Assert.AreEqual("A B C", Headers(table));
        }
    }

    [TestMethod]
    public void TheKeyboardMovesAColumnAndASourceIsOnlyTold()
    {
        bool refuses = false;
        var columns = new Signal<List<TableViewColumn<Item>>>([Make("a"), Make("b"), Make("c")]);
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, () => columns.Value).ReorderColumns(e =>
        {
            if (refuses)
                return;
            var next = new List<TableViewColumn<Item>>(columns.Peek());
            TableViewColumn<Item> column = next[e.OldIndex];
            next.RemoveAt(e.OldIndex);
            next.Insert(e.NewIndex, column);
            columns.Value = next;
        }));
        using (ui)
        {
            PressKey(ui, NamedKey.Tab);
            PressKey(ui, NamedKey.ArrowUp);
            PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Control | KeyModifiers.Shift);
            ui.Settle();
            Assert.AreEqual("B A C", Headers(table));
            PressKey(ui, NamedKey.ArrowRight, KeyModifiers.Control | KeyModifiers.Shift);
            ui.Settle();
            Assert.AreEqual("B C A", Headers(table), "The header the keyboard is on goes with its column.");
            Assert.AreEqual("A, Moved to position 2 of 3|A, Moved to position 3 of 3", string.Join('|', ui.Window.Accessibility!.Announcements.Select(a => a.Message)));
            refuses = true;
            PressKey(ui, NamedKey.ArrowLeft, KeyModifiers.Control | KeyModifiers.Shift);
            ui.Settle();
            Assert.AreEqual(2, ui.Window.Accessibility!.Announcements.Count, "a move the application refused is not announced");
            Assert.ThrowsExactly<InvalidOperationException>(() => table.MoveColumn(0, 1));
        }
    }

    [TestMethod]
    public void ASortByIndexFollowsAColumnTheTableMoves()
    {
        var sort = new Signal<TableViewSort>(TableViewSort.By(0));
        TableViewColumn<Item> Plain(string h) => TableViewColumn(h, (Item o) => Text(h), 100).SortBy(o => o.Amount);
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Plain("A"), Plain("B")).SortRows(() => sort.Value, s => sort.Value = s));
        using (ui)
        {
            table.MoveColumn(0, 1);
            ui.Settle();
            Assert.AreEqual("B A", Headers(table));
            Assert.AreEqual(1, sort.Value[0].Column);
        }
    }

    // ---- Widths ----

    [TestMethod]
    public void WidthsAreSetReadAndReported()
    {
        var reported = new List<(string?, float)>();
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a"), Make("b"), Make("c")).OnColumnResized(e => reported.Add((e.ColumnId, e.Width))));
        using (ui)
        {
            Assert.IsTrue(float.IsNaN(table.ColumnWidthOverride(0)));
            table.SetColumnWidth(0, 150);
            ui.Settle();
            Assert.AreEqual(150, table.ColumnWidth(0));
            Assert.IsEmpty(reported, "The application's own change is not reported.");

            Point edge = Header(table, "B").PointToWindow(new Point(97, 10));
            Drag(ui, edge, new Point(edge.X + 25, edge.Y));
            Assert.AreEqual(("b", 125f), reported.Single(), "Once, when the drag ends.");

            Pointer(ui, PointerEventKind.Down, new Point(edge.X + 25, edge.Y), clicks: 2);
            Pointer(ui, PointerEventKind.Up, new Point(edge.X + 25, edge.Y), clicks: 2);
            ui.Settle();
            Assert.HasCount(2, reported);
            Assert.AreEqual(table.ColumnWidth(1), reported[1].Item2);

            table.ResetColumnWidths();
            ui.Settle();
            Assert.AreEqual((100f, 100f), (table.ColumnWidth(0), table.ColumnWidth(1)));
        }
    }

    // ---- Around the rows ----

    [TestMethod]
    public void TheHeaderDensityAndEmptyContentFollowTheirOptions()
    {
        var rows = new Signal<List<Item>>(s_items);
        var header = new Signal<bool>(true);
        TextNode? empty = null;
        var (ui, table) = Open(() => TableView(() => rows.Value, o => o.Id, Make("a"))
            .Density(TableViewDensity.Compact).ShowsHeader(() => header.Value).Empty(() => empty = Text("Nothing here")));
        using (ui)
        {
            Assert.AreEqual(24, FirstRow(table).Size.Height);
            Assert.AreEqual(25, FirstRow(table).PointToWindow(default).Y, "Under the 24 px header and the 1 px border.");
            header.Value = false;
            ui.Settle();
            Assert.AreEqual(1, FirstRow(table).PointToWindow(default).Y);
            Assert.IsNull(empty);
            rows.Value = [];
            ui.Settle();
            Assert.IsTrue(empty!.IsMounted);
            Assert.AreEqual(150, empty.PointToWindow(new Point(0, empty.Size.Height / 2)).Y, 1f);
            rows.Value = s_items;
            ui.Settle();
            Assert.IsFalse(empty.IsMounted);
        }
    }

    private sealed class Recording : TableViewPresenter
    {
        public int ColumnLines;
        public int RowLines;
        public int Alternates;

        public override void PaintColumnLine(PaintContext context, Theme theme, Rect line) => ColumnLines++;

        public override void PaintRow(PaintContext context, Theme theme, in TableViewRowPaint row)
        {
            RowLines += row.HasGridLine ? 1 : 0;
            Alternates += row.AlternateFill is not null ? 1 : 0;
        }
    }

    [TestMethod]
    public void APresenterDrawsTheRowsWithTheLinesAndFillsChosen()
    {
        foreach ((TableViewGridLines lines, bool rowLines, bool columnLines) in new[]
        {
            (TableViewGridLines.All, true, true), (TableViewGridLines.Horizontal, true, false),
            (TableViewGridLines.Vertical, false, true), (TableViewGridLines.None, false, false),
        })
        {
            var look = new Recording();
            var (ui, _) = Open(() => TableView(() => s_items, o => o.Id, Make("a"), Make("b")).GridLines(lines).AlternatingRows(ThemeColors.HoverFill).Presenter(look));
            using (ui)
            {
                Assert.AreEqual(rowLines, look.RowLines > 0, lines + ": under the rows.");
                Assert.AreEqual(columnLines, look.ColumnLines > 0, lines + ": between the columns.");
                Assert.IsGreaterThan(0, look.Alternates);
            }
        }
    }

    [TestMethod]
    public void ARowIsStyledByItsData()
    {
        var marked = new Signal<int>(1);
        Style style = new Style().Background(ThemeColors.Accent);
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a")).RowStyle(o => o.Id == marked.Value ? style : null));
        using (ui)
        {
            TableRowNode Row(int id) => (TableRowNode)table.Body.Materialized.Single(m => m.Index == id).Node;
            Assert.IsGreaterThan(0f, Row(1).StyleDataOrNull!.Current.Background.A);
            marked.Value = 2;
            ui.Settle();
            Assert.AreEqual(0f, Row(1).StyleDataOrNull!.Current.Background.A);
            Assert.IsGreaterThan(0f, Row(2).StyleDataOrNull!.Current.Background.A);
        }
    }

    [TestMethod]
    public void TheSelectionModeFollowsACondition()
    {
        var several = new Signal<bool>(false);
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a")).Selects(() => several.Value, SelectionMode.Multiple, SelectionMode.None));
        using (ui)
        {
            Assert.AreEqual(SelectionMode.None, table.SelectionKind);
            several.Value = true;
            ui.Settle();
            Assert.AreEqual(SelectionMode.Multiple, table.SelectionKind);
        }
    }

    // ---- What a header shows, and what is attached to headers, rows and cells ----

    [TestMethod]
    public void AHeaderShowsTrackedTextOrAnyContentAndIsNamedByIt()
    {
        var word = new Signal<string>("Name");
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id,
            TableViewColumn(Slot(() => word.Value), (Item o) => Text(o.Name), 100),
            TableViewColumn(Slot(() => Icon(Glyphs.Checkmark), "Done"), (Item o) => Text("x"), 100),
            TableViewColumn(Slot(() => Row(Text("Amount"))), (Item o) => Text("y"), 100)));
        using (ui)
        {
            word.Value = "Naam";
            ui.Settle();
            Assert.AreEqual("Naam", table.Columns[0].Header);
            Assert.IsNotNull(Header(table, "Naam"));
            SemanticTree tree = Activate(ui);
            foreach (string name in new[] { "Naam", "Done", "Amount" })
                Assert.IsNotNull(FindElement(tree, SemanticRole.ColumnHeader, name), name);
        }
    }

    [TestMethod]
    public void AMenuOpensOverAWholeRowOrCellAndWithTheMenuKey()
    {
        var asked = new List<string>();
        void Ask(Node node, string who) => node.OnContextRequested(e =>
        {
            asked.Add(who);
            e.Handled = true;
        });
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id,
                Make("a").CellContainer((o, cell) => Ask(cell, "cell " + o.Id)).ItemContainer(header => Ask(header, "header")),
                Make("b"))
            .ItemContainer((o, row) => Ask(row, "row " + o.Id)));
        using (ui)
        {
            Point y = FirstRow(table).PointToWindow(new Point(0, 48));
            void Secondary(float x, float at)
            {
                foreach (PointerEventKind kind in new[] { PointerEventKind.Down, PointerEventKind.Up })
                    ui.Window.Events.OnPointer(new PointerEvent(kind, new Point(x, at), PointerButton.Secondary) { ClickCount = 1 });
                Finish(ui);
            }

            Secondary(95, y.Y); // Beside the text in the first cell.
            Secondary(330, y.Y); // Beyond the last column.
            Secondary(95, 10);
            Assert.AreEqual("cell 1, row 1, header", string.Join(", ", asked));

            asked.Clear();
            table.MoveCurrent(2, 0);
            table.Focus();
            PressKey(ui, NamedKey.ContextMenu);
            PressKey(ui, NamedKey.ArrowRight);
            PressKey(ui, NamedKey.F10, KeyModifiers.Shift);
            Assert.AreEqual("cell 2, row 2", string.Join(", ", asked));
        }
    }

    [TestMethod]
    public void ADisabledRowIsPassedOverAndNotClicked()
    {
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a"))
            .ItemContainer((o, row) => row.Enabled(o.Id != 1)));
        using (ui)
        {
            table.MoveCurrent(0);
            table.Focus();
            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(2, table.CurrentCell.Key);
            Point at = FirstRow(table).PointToWindow(new Point(20, 48));
            Pointer(ui, PointerEventKind.Down, at);
            Pointer(ui, PointerEventKind.Up, at);
            Finish(ui);
            CollectionAssert.AreEqual(new[] { 2 }, table.SelectedKeys.ToArray());
            PressKey(ui, NamedKey.ArrowUp);
            Assert.AreEqual(0, table.CurrentCell.Key);
        }
    }

    [TestMethod]
    public void ACellsToolTipShowsWhenTheKeyboardReachesIt()
    {
        var (ui, table) = Open(() => TableView(() => s_items, o => o.Id, Make("a"), Make("b").CellContainer((o, cell) => cell.ToolTip("Tip " + o.Id))));
        using (ui)
        {
            PressKey(ui, NamedKey.Tab);
            ui.Window.Wait(TimeSpan.FromSeconds(2));
            ui.Pump();
            Assert.IsEmpty(ui.Window.Popups);
            PressKey(ui, NamedKey.ArrowRight);
            ui.Window.Wait(TimeSpan.FromSeconds(2));
            ui.Pump();
            Assert.HasCount(1, ui.Window.Popups);
        }
    }

    // ---- Groups ----

    private static string Lines(TableViewNode table) => string.Join(' ', table.Body.Materialized.OrderBy(m => m.Index).SelectMany(m =>
    {
        var row = (TableGroupedRow)m.Node;
        var lines = new List<string>();
        if (row.Header is { } header)
            lines.Add("[" + TextOf(header) + "]");
        if (row.Row.IsVisible)
            lines.Add(TextOf(row.Row));
        return lines;
    }));

    private static TableGroupHeader Group(TableViewNode table, string group) => All<TableGroupHeader>(table).Single(h => (string)h.Group == group);

    private static readonly Item[] s_few = [new(1, "x", 3), new(2, "y", 5), new(3, "x", 1), new(4, "y", 4), new(5, "z", 2)];

    [TestMethod]
    public void RowsComeInGroupsThatKeepTheirOrderWhenSortedAndFollowTheData()
    {
        var rows = new Signal<Item[]>(s_few);
        var (ui, table) = Open(() => TableView(() => rows.Value, o => o.Id, Make("a")).SortRows().GroupBy(o => o.Name));
        using (ui)
        {
            Assert.AreEqual("[x(2)] a1 a3 [y(2)] a2 a4 [z(1)] a5", Lines(table));
            TableGroupHeader x = Group(table, "x");
            Assert.AreEqual(new Size(400, 32), x.Size, "Across the table.");
            Assert.AreEqual(33, x.PointToWindow(default).Y);
            Assert.AreEqual(65, TableGroupedRow.In(table.Rows.MaterializedNode(0))!.PointToWindow(default).Y);
            Assert.AreEqual(32, TableGroupedRow.In(table.Rows.MaterializedNode(0))!.Size.Height);

            Point header = Header(table, "A").PointToWindow(new Point(10, 10));
            Pointer(ui, PointerEventKind.Down, header);
            Pointer(ui, PointerEventKind.Up, header);
            Finish(ui);
            Assert.AreEqual("[x(2)] a3 a1 [y(2)] a4 a2 [z(1)] a5", Lines(table));

            rows.Value = [new(4, "x", 0), .. s_few.Where(r => r.Id is not 4 and not 5)];
            ui.Settle();
            Assert.AreEqual("[x(3)] a4 a3 a1 [y(1)] a2", Lines(table));
            Assert.AreEqual(3, table.GroupCount("x"));
            rows.Value = [];
            ui.Settle();
            Assert.AreEqual("", Lines(table));
        }
    }

    [TestMethod]
    public void AClickOrTheApplicationCollapsesAndExpandsAGroup()
    {
        var toggled = new List<string>();
        var (ui, table) = Open(() => TableView(() => s_few, o => o.Id, Make("a")).GroupBy(o => o.Name)
            .Selects(SelectionMode.Multiple).OnGroupToggled(e => toggled.Add(e.Group + (e.IsExpanded ? "+" : "-"))));
        using (ui)
        {
            SemanticTree tree = Activate(ui);
            Assert.IsNotNull(FindElement(tree, SemanticRole.Button, "x (2)"));
            Point at = Group(table, "x").PointToWindow(new Point(200, 16));
            Pointer(ui, PointerEventKind.Down, at);
            Pointer(ui, PointerEventKind.Up, at);
            Finish(ui);
            Assert.AreEqual("[x(2)] [y(2)] a2 a4 [z(1)] a5", Lines(table));
            Assert.IsFalse(table.IsGroupExpanded("x"));

            ui.Window.Press(Key.FromCodePoint('a'), ui.Host.Input.PrimaryModifier);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { 2, 4, 5 }, table.SelectedKeys.ToArray(), "The rows that show.");

            table.ExpandGroup("x");
            ui.Settle();
            Assert.AreEqual("[x(2)] a1 a3 [y(2)] a2 a4 [z(1)] a5", Lines(table));
            Assert.AreEqual("x- x+", string.Join(' ', toggled));

            table.CollapseAllGroups();
            ui.Settle();
            Assert.AreEqual("[x(2)] [y(2)] [z(1)]", Lines(table));
            table.ExpandAllGroups();
            ui.Settle();
            Assert.AreEqual(5, table.Rows.Count);
        }
    }

    [TestMethod]
    public void TheKeyboardStopsAtGroupHeadersAndWorksThem()
    {
        var (ui, table) = Open(() => TableView(() => s_few, o => o.Id, Make("a"), Make("b")).GroupBy(o => o.Name).Selects(SelectionMode.Multiple));
        using (ui)
        {
            string Where() => All<TableHeaderCell>(table).Any(h => h.ShowsFocus) ? "columns" : All<TableGroupHeader>(table).FirstOrDefault(h => table.IsGroupFocused(h.Group)) is { } header ? (string)header.Group
                : table.CurrentCell is { HasRow: true } cell ? cell.Key.ToString(CultureInfo.InvariantCulture) : "-";
            void Go(NamedKey key, string expected, KeyModifiers modifiers = KeyModifiers.None)
            {
                PressKey(ui, key, modifiers);
                Assert.AreEqual(expected, Where(), key.ToString());
            }

            PressKey(ui, NamedKey.Tab);
            table.MoveCurrent(3);
            Go(NamedKey.ArrowDown, "y");
            Go(NamedKey.ArrowDown, "2");
            Go(NamedKey.ArrowUp, "y");
            Go(NamedKey.ArrowLeft, "y");
            Assert.AreEqual("[x(2)] a1b1 a3b3 [y(2)] [z(1)] a5b5", Lines(table));
            Go(NamedKey.ArrowDown, "z");
            Go(NamedKey.ArrowUp, "y");
            Go(NamedKey.ArrowUp, "3");
            Go(NamedKey.ArrowDown, "y");
            Go(NamedKey.Enter, "y");
            Assert.IsTrue(table.IsGroupExpanded("y"));
            Go(NamedKey.ArrowDown, "2");
            Go(NamedKey.ArrowRight, "2");
            Assert.AreEqual(1, table.CurrentCell.Column, "In a row the arrows go through its cells.");

            table.CollapseGroup("y");
            ui.Settle();
            Assert.AreEqual("y", Where(), "The keyboard is on the header of the group it was in.");
            table.ExpandGroup("y");
            table.CollapseGroup("z");
            ui.Settle();
            Go(NamedKey.ArrowUp, "3");
            Go(NamedKey.ArrowDown, "y");
            Go(NamedKey.ArrowDown, "2");
            Go(NamedKey.End, "z", ui.Host.Input.PrimaryModifier);
            Go(NamedKey.Home, "1", ui.Host.Input.PrimaryModifier);
            Go(NamedKey.ArrowUp, "x");
            Go(NamedKey.ArrowUp, "columns");
            Go(NamedKey.ArrowDown, "x");
        }
    }

    [TestMethod]
    public void AGroupedTableOfManyRowsMakesOnlyThoseInView()
    {
        List<Item> many = Enumerable.Range(0, 20_000).Select(i => new Item(i, "g" + (i / 100).ToString(CultureInfo.InvariantCulture), i)).ToList();
        var (ui, table) = Open(() => TableView(() => many, o => o.Id, Make("a")).GroupBy(o => o.Name));
        using (ui)
        {
            table.MoveCurrent(15_000);
            ui.Settle();
            Assert.IsLessThan(30, table.Body.MaterializedCount);
            TableRowNode row = TableGroupedRow.In(table.Rows.MaterializedNode(15_000))!;
            float y = row.PointToWindow(default).Y;
            Assert.IsTrue(y >= 33 && y + 32 <= 300, "In view, at " + y.ToString(CultureInfo.InvariantCulture));
        }
    }
}
