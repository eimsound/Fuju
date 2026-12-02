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

    private static TableRowNode? HitRowAncestor(Node? node)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n is TableRowNode row)
                return row;
        }

        return null;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AlwaysBesideReservesHorizontalBarSpaceWithoutVerticalOverflow(bool rightToLeft)
    {
        // 400x300 table -> 398 inner width, 266 list height under 32 px header and 1 px outer border.
        // 5 rows (160 px) fit vertically; 5 x 120 px columns (600 px) overflow horizontally.
        List<RowItem> rows = MakeRows(5);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id, FixedColumns(5, 120)), rightToLeft, ScrollBarMode.AutoHide);
        using (ui)
        {
            ScrollBar vBar = table.Rows.VerticalBar!;
            ScrollBar hBar = table.Rows.HorizontalBar!;
            Assert.IsFalse(vBar.IsVisible);
            Assert.IsTrue(hBar.IsVisible);
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(202, 0), table.Rows.MaxScrollOffset);

            SetMode(ui, ScrollBarMode.AlwaysBeside);
            Assert.IsFalse(vBar.IsVisible, "vertical bar remains hidden");
            Assert.IsTrue(hBar.IsVisible && hBar.IsAlwaysShown && hBar.IsExpanded);
            Assert.AreEqual(new Size(398, 266 - Space), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(202, 0), table.Rows.MaxScrollOffset);
            Assert.AreEqual(new Size(398 - (2 * ScrollBar.EdgeMargin), ScrollBar.DefaultThickness), hBar.Bounds.Size);
            Assert.AreEqual(new Point(ScrollBar.EdgeMargin, 266 - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness), hBar.Bounds.Origin);
            Assert.AreEqual(398f, HeaderOf(table).Bounds.Width, 0.01f);

            SetMode(ui, ScrollBarMode.AlwaysShown);
            Assert.IsTrue(hBar.IsVisible && hBar.IsAlwaysShown && hBar.IsExpanded);
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);

            SetMode(ui, ScrollBarMode.AutoHide);
            Assert.IsFalse(hBar.IsAlwaysShown);
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);
        }
    }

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

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void StarColumnsShrinkWithoutFalseOverflowUnlessMinimumExceedsNarrowedWidth(bool withMinimum)
    {
        List<RowItem> rows = MakeRows(20);
        GridTrack track = withMinimum ? Star.AtLeast(195) : Star;
        var (ui, table) = Open(
            () => TableView(() => rows, r => r.Id,
                TableViewColumn("A", (RowItem r) => Text(r.Name), track),
                TableViewColumn("B", (RowItem r) => Text(r.Id.ToString(CultureInfo.InvariantCulture)), track)),
            rightToLeft: false,
            mode: ScrollBarMode.AlwaysBeside);

        using (ui)
        {
            Assert.IsTrue(table.Rows.VerticalBar!.IsVisible);
            if (withMinimum)
            {
                Assert.IsTrue(table.Rows.HorizontalBar!.IsVisible, "2 x 195 = 390 > 384 once vertical bar reserves space");
                Assert.AreEqual(new Size(398 - Space, 266 - Space), table.Rows.ViewportSize);
                Assert.AreEqual(new Point(390 - (398 - Space), (20 * 32) - (266 - Space)), table.Rows.MaxScrollOffset);
            }
            else
            {
                Assert.IsFalse(table.Rows.HorizontalBar!.IsVisible, "unconstrained Star columns shrink to 384 without horizontal overflow");
                Assert.AreEqual(new Size(398 - Space, 266), table.Rows.ViewportSize);
                Assert.AreEqual(0f, table.Rows.MaxScrollOffset.X, 0.01f);
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RowsNeverDrawOrHitTestUnderneathHorizontalBarOrCornerGap(bool rightToLeft)
    {
        Color bgColor = Color.Rgb(0x10, 0x30, 0x60);
        Color cellColor = Color.Rgb(0xD0, 0x20, 0x20);
        List<RowItem> rows = MakeRows(20);
        TableViewNode<RowItem, int> table = null!;
        AppTheme.ScrollBars = ScrollBarMode.AlwaysBeside;

        using var ui = Harness.Open(
            () => Column(
                    (table = TableView(() => rows, r => r.Id,
                        Enumerable.Range(0, 6).Select(c =>
                            TableViewColumn("C" + c.ToString(CultureInfo.InvariantCulture),
                                (RowItem _) => Stack().Height(32).Background(cellColor), 120)
                            .AlignCells(Align.Stretch)).ToArray()))
                    .Grow())
                .AlignItems(Align.Stretch)
                .Background(bgColor)
                .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight),
            width: 400,
            height: 300);

        // Scroll vertically by 10 px so row 8 sits at [246, 278), spanning directly across the [252, 266) reserved bar strip.
        table.Rows.ScrollTo(0, 10);
        ui.Settle();

        ScrollBar vBar = table.Rows.VerticalBar!;
        ScrollBar hBar = table.Rows.HorizontalBar!;
        Assert.IsTrue(vBar.IsVisible && hBar.IsVisible);

        TableRowNode row8 = RowOf(table, 8);
        TableCell cell = RowCellOf(row8, 0);
        Point cellOrigin = Origin(cell);
        Point hOrigin = Origin(hBar);
        Point vOrigin = Origin(vBar);
        int cellCenterX = (int)(cellOrigin.X + (cell.Bounds.Width / 2));

        Image image = ui.Renderer.Capture();
        Pixel expectedBg = Pixel.Of(bgColor);
        Pixel expectedCell = Pixel.Of(cellColor);

        // Just above the 1 px top EdgeMargin of the horizontal bar, row 8's visible slice [246, 252) draws cellColor.
        int visibleRowY = (int)hOrigin.Y - 3;
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedCell, image[cellCenterX, visibleRowY]),
            "visible part of straddling row draws cell fill");

        // Top 1 px EdgeMargin above the horizontal bar and bottom 1 px EdgeMargin below it must not show row content.
        int topMarginY = (int)hOrigin.Y - 1;
        int bottomMarginY = (int)(hOrigin.Y + hBar.Bounds.Height);
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedBg, image[cellCenterX, topMarginY]),
            "top edge margin above horizontal bar shows background, not clipped row");
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedBg, image[cellCenterX, bottomMarginY]),
            "bottom edge margin below horizontal bar shows background, not row overflow");

        // Corner gap between vertical and horizontal bars shows background.
        int cornerX = (int)vOrigin.X + 4;
        int cornerY = (int)hOrigin.Y + 4;
        Assert.IsLessThanOrEqualTo(1, Pixel.Distance(expectedBg, image[cornerX, cornerY]),
            "corner gap shows background");

        // Hit-testing in the top/bottom EdgeMargin strips and corner gap never hits a row.
        Assert.IsNull(HitRowAncestor(ui.Host.HitTest(new Point(cellCenterX, topMarginY + 0.5f))));
        Assert.IsNull(HitRowAncestor(ui.Host.HitTest(new Point(cellCenterX, bottomMarginY + 0.5f))));
        Assert.IsNull(HitRowAncestor(ui.Host.HitTest(new Point(cornerX, cornerY))));

        // Clicking inside the visible part of row 8 hits and selects row 8.
        Assert.AreSame(row8, HitRowAncestor(ui.Host.HitTest(new Point(cellCenterX, visibleRowY + 0.5f))));
        ui.Window.Click(cellCenterX, visibleRowY + 0.5f);
        Finish(ui);
        CollectionAssert.AreEquivalent(new[] { 8 }, table.SelectedKeys.ToArray());

        // Clicking the bottom margin below the horizontal bar does not change selection.
        ui.Window.Click(cellCenterX, bottomMarginY + 0.5f);
        Finish(ui);
        CollectionAssert.AreEquivalent(new[] { 8 }, table.SelectedKeys.ToArray());
    }

    [TestMethod]
    [DataRow(ScrollBarMode.AutoHide)]
    [DataRow(ScrollBarMode.AlwaysShown)]
    public void AutoHideAndAlwaysShownDoNotReserveHorizontalSpace(ScrollBarMode mode)
    {
        List<RowItem> rows = MakeRows(20);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id, FixedColumns(6, 120)), rightToLeft: false, mode: mode);
        using (ui)
        {
            ScrollBar vBar = table.Rows.VerticalBar!;
            ScrollBar hBar = table.Rows.HorizontalBar!;
            Assert.IsTrue(vBar.IsVisible);
            Assert.IsTrue(hBar.IsVisible);
            Assert.AreEqual(mode == ScrollBarMode.AlwaysShown, vBar.IsAlwaysShown);
            Assert.AreEqual(mode == ScrollBarMode.AlwaysShown, hBar.IsAlwaysShown);

            // Overlay bars keep full 398x266 viewport and full header width.
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);
            Assert.AreEqual(new Point(720 - 398, (20 * 32) - 266), table.Rows.MaxScrollOffset);
            Assert.AreEqual(398f, HeaderOf(table).Bounds.Width, 0.01f);
            Assert.AreEqual(266 - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, hBar.Bounds.Y, 0.01f);
            Assert.AreEqual(398 - ScrollBar.EdgeMargin - ScrollBar.DefaultThickness, vBar.Bounds.X, 0.01f);

            // Switching to AlwaysBeside reserves both bars; switching back restores overlay sizes.
            SetMode(ui, ScrollBarMode.AlwaysBeside);
            Assert.AreEqual(new Size(398 - Space, 266 - Space), table.Rows.ViewportSize);
            SetMode(ui, mode);
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RetainedPaintMatchesFullRepaintAcrossAlwaysBesideScrollingAndModeChanges(bool rightToLeft)
    {
        List<RowItem> rows = MakeRows(100);
        var (ui, table) = Open(
            () => TableView(() => rows, r => r.Id, FixedColumns(12, 100)).FrozenColumns(1).Selects(SelectionMode.Multiple),
            rightToLeft,
            ScrollBarMode.AlwaysBeside);

        using (ui)
        {
            AssertSameAsFullRepaint(ui, "initial AlwaysBeside layout");

            // Vertical scroll moves rows across the clipped bottom viewport edge.
            ui.Window.Scroll(200, 200, 0, 10);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "vertical scroll straddling bottom edge");

            ui.Window.Scroll(200, 200, 0, 40);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "vertical scroll across rows");

            // Horizontal scroll with frozen column under AlwaysBeside.
            ui.Window.Scroll(200, 200, rightToLeft ? -35 : 35, 0);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "horizontal scroll within cells");

            ui.Window.Scroll(200, 200, rightToLeft ? -250 : 250, 0);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "horizontal scroll to new cells");

            // Scroll all the way to the bottom and select the last row.
            table.Rows.ScrollTo(0, float.PositiveInfinity);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "scrolled to bottom");

            TableRowNode lastRow = RowOf(table, 99);
            Point lastCenter = new(Origin(lastRow).X + 40, Origin(lastRow).Y + (lastRow.Bounds.Height / 2));
            ui.Window.Click(lastCenter.X, lastCenter.Y);
            Finish(ui);
            AssertSameAsFullRepaint(ui, "selected last row at bottom");

            // Live mode switching matches full repaint.
            SetMode(ui, ScrollBarMode.AutoHide);
            AssertSameAsFullRepaint(ui, "switched to AutoHide");
            SetMode(ui, ScrollBarMode.AlwaysBeside);
            AssertSameAsFullRepaint(ui, "switched back to AlwaysBeside");
        }
    }

    [TestMethod]
    public void DynamicRowAdditionsAndShowsScrollBarsCoordinateCleanly()
    {
        var rows = new StateList<RowItem>();
        for (int i = 0; i < 4; i++)
            rows.Add(new RowItem(i, "Row " + i.ToString(CultureInfo.InvariantCulture)));

        var (ui, table) = Open(() => TableView(() => rows, r => r.Id, FixedColumns(6, 120)), rightToLeft: false, mode: ScrollBarMode.AlwaysBeside);
        using (ui)
        {
            Assert.IsFalse(table.Rows.VerticalBar!.IsVisible, "4 rows fit in 252 px");
            Assert.IsTrue(table.Rows.HorizontalBar!.IsVisible);
            Assert.AreEqual(new Size(398, 266 - Space), table.Rows.ViewportSize);
            Assert.AreEqual(398f, HeaderOf(table).Bounds.Width, 0.01f);

            for (int i = 4; i < 20; i++)
                rows.Add(new RowItem(i, "Row " + i.ToString(CultureInfo.InvariantCulture)));
            ui.Settle();

            Assert.IsTrue(table.Rows.VerticalBar.IsVisible, "added rows trigger vertical bar");
            Assert.IsTrue(table.Rows.HorizontalBar.IsVisible);
            Assert.AreEqual(new Size(398 - Space, 266 - Space), table.Rows.ViewportSize);
            Assert.AreEqual(398 - Space, HeaderOf(table).Bounds.Width, 0.01f);

            table.Rows.ShowsScrollBars = false;
            ui.Settle();
            Assert.IsFalse(table.Rows.VerticalBar.IsVisible);
            Assert.IsFalse(table.Rows.HorizontalBar.IsVisible);
            Assert.AreEqual(new Size(398, 266), table.Rows.ViewportSize);
            Assert.AreEqual(398f, HeaderOf(table).Bounds.Width, 0.01f);

            table.Rows.ShowsScrollBars = true;
            ui.Settle();
            Assert.IsTrue(table.Rows.VerticalBar.IsVisible);
            Assert.IsTrue(table.Rows.HorizontalBar.IsVisible);
            Assert.AreEqual(new Size(398 - Space, 266 - Space), table.Rows.ViewportSize);
            Assert.AreEqual(398 - Space, HeaderOf(table).Bounds.Width, 0.01f);
        }
    }

    [TestMethod]
    public void SteadyScrollingInAlwaysBesideAllocatesNothing()
    {
        List<RowItem> rows = MakeRows(10_000);
        var (ui, table) = Open(
            () => TableView(() => rows, r => r.Id, FixedColumns(20, 100)).FrozenColumns(1),
            rightToLeft: false,
            mode: ScrollBarMode.AlwaysBeside);

        using (ui)
        {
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
            ui.Window.Scroll(200, 200, 35, 0);
            Finish(ui);

            long bytes = Allocations(() =>
            {
                for (int i = 0; i < 20; i++)
                    Cycle();
            }, warmups: 10);
            Assert.AreEqual(0, bytes, "steady vertical and horizontal scrolling under AlwaysBeside allocates nothing");
        }
    }
}
