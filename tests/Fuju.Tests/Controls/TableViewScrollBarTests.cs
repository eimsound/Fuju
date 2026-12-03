using System.Globalization;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// A <see cref="TableViewNode"/>'s horizontal and vertical scroll bars under <see cref="ScrollBarMode.AlwaysBeside"/>,
/// <see cref="ScrollBarMode.AutoHide"/> and <see cref="ScrollBarMode.AlwaysShown"/>: bottom reservation, mutual
/// dependency convergence, corner gap, header alignment, scrolling to the last row, clipping, hit testing, live mode
/// changes, retained paint parity and zero-allocation scrolling.
/// </summary>
[TestClass]
public sealed class TableViewScrollBarTests
{
    private const float Space = ScrollBar.DefaultThickness + (2 * ScrollBar.EdgeMargin);

    private sealed record RowItem(int Id, string Name);

    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static List<RowItem> MakeRows(int count)
    {
        var items = new List<RowItem>(count);
        for (int i = 0; i < count; i++)
            items.Add(new RowItem(i, "Row " + i.ToString(CultureInfo.InvariantCulture)));
        return items;
    }

    private static TableViewColumn<RowItem>[] FixedColumns(int count, float width)
    {
        var columns = new TableViewColumn<RowItem>[count];
        for (int c = 0; c < count; c++)
        {
            int column = c;
            columns[c] = TableViewColumn("C" + c.ToString(CultureInfo.InvariantCulture),
                (RowItem r) => Text((r.Id + column).ToString(CultureInfo.InvariantCulture)), width);
        }

        return columns;
    }

    private static (Harness Ui, TableViewNode<RowItem, int> Table) Open(
        Func<TableViewNode<RowItem, int>> create,
        bool rightToLeft = false,
        ScrollBarMode mode = ScrollBarMode.AutoHide,
        float width = 400,
        float height = 300)
    {
        TableViewNode<RowItem, int> table = null!;
        Harness ui = Harness.Open(
            () => Column((table = create()).Grow())
                .AlignItems(Align.Stretch)
                .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight),
            width: width,
            height: height,
            configure: p => p.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = mode });
        return (ui, table);
    }

    private static void SetMode(Harness ui, ScrollBarMode mode)
    {
        ui.Platform.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = mode };
        ui.Settle();
    }

    private static List<TableRowNode> Rows(TableViewNode table) =>
        table.Body.Materialized.Select(m => (TableRowNode)m.Node).ToList();

    private static TableRowNode RowOf(TableViewNode<RowItem, int> table, int id) =>
        Rows(table).Single(r => ((RowItem)r.Item).Id == id);

    private static TableHeaderRow HeaderOf(TableViewNode table) =>
        Find<TableHeaderRow>(table);

    private static TableHeaderCell HeaderCellOf(TableViewNode table, int column) =>
        HeaderOf(table).CellAt(column) as TableHeaderCell
            ?? throw new AssertFailedException("Missing header cell " + column);

    private static TableCell RowCellOf(TableRowNode row, int column) =>
        row.CellAt(column) as TableCell
            ?? throw new AssertFailedException("Missing row cell " + column);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AlwaysBesideReservesBothBarsWithCornerGapAndAlignedHeader(bool rightToLeft)
    {
        List<RowItem> rows = MakeRows(40);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id, FixedColumns(6, 120)), rightToLeft, ScrollBarMode.AlwaysBeside);
        using (ui)
        {
            ScrollBar vBar = table.Rows.VerticalBar!;
            ScrollBar hBar = table.Rows.HorizontalBar!;
            Assert.IsTrue(vBar.IsVisible && vBar.IsAlwaysShown && vBar.IsExpanded);
            Assert.IsTrue(hBar.IsVisible && hBar.IsAlwaysShown && hBar.IsExpanded);

            float expectedW = 398 - Space;
            float expectedH = 266 - Space;
            Assert.AreEqual(new Size(expectedW, expectedH), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(720 - expectedW, (40 * 32) - expectedH), table.Rows.MaxScrollOffset);

            // Vertical bar ends above the reserved bottom strip (including its 1 px top edge margin).
            float corner = ScrollBar.DefaultThickness + ScrollBar.EdgeMargin;
            Assert.AreEqual(266 - (2 * ScrollBar.EdgeMargin) - corner, vBar.Bounds.Height, 0.01f);
            Assert.IsLessThanOrEqualTo(hBar.Bounds.Y - ScrollBar.EdgeMargin + 0.01f, vBar.Bounds.Bottom);

            // Horizontal bar stops before the reserved trailing vertical bar zone in both LTR and RTL.
            Assert.AreEqual(398 - (2 * ScrollBar.EdgeMargin) - corner, hBar.Bounds.Width, 0.01f);
            if (rightToLeft)
            {
                Assert.AreEqual(ScrollBar.EdgeMargin, vBar.Bounds.X, 0.01f);
                Assert.AreEqual(ScrollBar.EdgeMargin + corner, hBar.Bounds.X, 0.01f);
                Assert.IsGreaterThanOrEqualTo(vBar.Bounds.Right + ScrollBar.EdgeMargin - 0.01f, hBar.Bounds.X);
            }
            else
            {
                Assert.AreEqual(398 - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, vBar.Bounds.X, 0.01f);
                Assert.AreEqual(ScrollBar.EdgeMargin, hBar.Bounds.X, 0.01f);
                Assert.IsLessThanOrEqualTo(vBar.Bounds.X - ScrollBar.EdgeMargin + 0.01f, hBar.Bounds.Right);
            }

            // Header narrows to match the rows viewport and stays aligned across horizontal scrolling.
            TableHeaderRow header = HeaderOf(table);
            TableRowNode firstRow = RowOf(table, 0);
            Assert.AreEqual(expectedW, header.Bounds.Width, 0.01f);
            Assert.AreEqual(Origin(firstRow).X, Origin(header).X, 0.01f);
            Assert.AreEqual(Origin(RowCellOf(firstRow, 0)).X, Origin(HeaderCellOf(table, 0)).X, 0.01f);

            table.Rows.ScrollBy(150, 0);
            ui.Settle();
            firstRow = RowOf(table, 0);
            Assert.AreEqual(Origin(RowCellOf(firstRow, 2)).X, Origin(HeaderCellOf(table, 2)).X, 0.01f);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void VerticalOverflowNarrowsTableJustEnoughToTriggerHorizontalOverflow(bool rightToLeft)
    {
        // 3 columns x 130 px = 390 px: fits in 398 px without a vertical bar, but overflows 384 px once vertical AlwaysBeside reserves 14 px.
        List<RowItem> rows = MakeRows(20);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id, FixedColumns(3, 130)), rightToLeft, ScrollBarMode.AlwaysBeside);
        using (ui)
        {
            ScrollBar vBar = table.Rows.VerticalBar!;
            ScrollBar hBar = table.Rows.HorizontalBar!;
            Assert.IsTrue(vBar.IsVisible, "20 rows overflow vertically");
            Assert.IsTrue(hBar.IsVisible, "vertical bar narrows 398 -> 384, making 390 px columns overflow");
            Assert.AreEqual(new Size(398 - Space, 266 - Space), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(390 - (398 - Space), (20 * 32) - (266 - Space)), table.Rows.MaxScrollOffset);
            Assert.AreEqual(398 - Space, HeaderOf(table).Bounds.Width, 0.01f);
            Assert.AreEqual(Origin(RowOf(table, 0)).X, Origin(HeaderOf(table)).X, 0.01f);

            // Switching to AutoHide restores full width and removes the horizontal overflow.
            SetMode(ui, ScrollBarMode.AutoHide);
            Assert.IsTrue(vBar.IsVisible);
            Assert.IsFalse(hBar.IsVisible, "390 px fits inside full 398 px width");
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(0, (20 * 32) - 266), table.Rows.MaxScrollOffset);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HorizontalOverflowShortensViewportJustEnoughToTriggerVerticalOverflow(bool rightToLeft)
    {
        // 8 rows x 32 px = 256 px: fits in 266 px without a horizontal bar, but overflows 252 px once AlwaysBeside reserves bottom bar height.
        // Start with 3 x 130 px columns (390 px <= 398 px, neither bar), then widen column 0 to 154 px (414 px > 398 px):
        // horizontal overflow -> bottom bar -> vertical overflow -> vertical bar -> re-layout columns/header at 384 px.
        List<RowItem> rows = MakeRows(8);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id, FixedColumns(3, 130)), rightToLeft, ScrollBarMode.AlwaysBeside);
        using (ui)
        {
            ScrollBar vBar = table.Rows.VerticalBar!;
            ScrollBar hBar = table.Rows.HorizontalBar!;
            Assert.IsFalse(vBar.IsVisible, "8 rows fit in 266 px");
            Assert.IsFalse(hBar.IsVisible, "390 px fits in 398 px");
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);

            table.Focus();
            ui.Settle();
            // Alt + forward arrow grows column 0 by ResizeStep (8 px) per press; 3 presses -> 154 px (total 414 px > 398 px).
            NamedKey growKey = rightToLeft ? NamedKey.ArrowLeft : NamedKey.ArrowRight;
            PressKey(ui, growKey, KeyModifiers.Alt);
            PressKey(ui, growKey, KeyModifiers.Alt);
            PressKey(ui, growKey, KeyModifiers.Alt);

            Assert.IsTrue(hBar.IsVisible, "widened columns trigger horizontal bar");
            Assert.IsTrue(vBar.IsVisible, "reserved bottom height triggers vertical overflow (256 > 252)");
            Assert.AreEqual(new Size(398 - Space, 266 - Space), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(414 - (398 - Space), 256 - (266 - Space)), table.Rows.MaxScrollOffset);
            Assert.AreEqual(398 - Space, HeaderOf(table).Bounds.Width, 0.01f);
            Assert.AreEqual(Origin(RowOf(table, 0)).X, Origin(HeaderOf(table)).X, 0.01f);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ScrollingToBottomShowsCompleteLastRowAboveHorizontalBar(bool variableRowHeight)
    {
        List<RowItem> rows = MakeRows(20);
        var (ui, table) = Open(() =>
        {
            TableViewNode<RowItem, int> t = TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (RowItem r) => Stack(Text(r.Name)).Height(variableRowHeight ? (r.Id % 2 == 0 ? 30 : 44) : 32), 160),
                TableViewColumn("A", (RowItem r) => Text(r.Id.ToString(CultureInfo.InvariantCulture)), 160),
                TableViewColumn("B", (RowItem r) => Text(r.Name), 160),
                TableViewColumn("C", (RowItem r) => Text(r.Name), 160));
            return variableRowHeight ? t.RowHeight(float.NaN) : t;
        }, rightToLeft: false, mode: ScrollBarMode.AlwaysBeside);

        using (ui)
        {
            ScrollBar hBar = table.Rows.HorizontalBar!;
            Assert.IsTrue(table.Rows.VerticalBar!.IsVisible);
            Assert.IsTrue(hBar.IsVisible);

            table.Rows.ScrollTo(0, float.PositiveInfinity);
            ui.Settle();

            Assert.AreEqual(19, table.Rows.LastVisibleIndex);
            TableRowNode lastRow = RowOf(table, 19);
            float viewportBottom = table.Rows.ViewportSize.Height;
            Assert.AreEqual(266 - Space, viewportBottom, 0.01f);
            Assert.IsGreaterThanOrEqualTo(0f, lastRow.Bounds.Y);
            Assert.IsLessThanOrEqualTo(viewportBottom + 0.01f, lastRow.Bounds.Bottom);
            Assert.IsLessThanOrEqualTo(Origin(hBar).Y - ScrollBar.EdgeMargin + 0.01f, Origin(lastRow).Y + lastRow.Bounds.Height);

            // Clicking near the bottom edge of the last row hits and selects it cleanly.
            Point lastRowOrigin = Origin(lastRow);
            ui.Window.Click(lastRowOrigin.X + 40, lastRowOrigin.Y + lastRow.Bounds.Height - 2);
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { 19 }, table.SelectedKeys.ToArray());

            // Scrolling back to top and jumping to bottom via Ctrl+End also clears the horizontal bar.
            table.Rows.ScrollTo(0, 0);
            table.Focus();
            ui.Settle();
            PressKey(ui, NamedKey.End, ui.Host.Input.PrimaryModifier);
            lastRow = RowOf(table, 19);
            Assert.IsLessThanOrEqualTo(viewportBottom + 0.01f, lastRow.Bounds.Bottom);
            Assert.IsLessThanOrEqualTo(Origin(hBar).Y - ScrollBar.EdgeMargin + 0.01f, Origin(lastRow).Y + lastRow.Bounds.Height);
        }
    }
}
