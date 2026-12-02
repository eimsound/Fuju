using System.Globalization;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// WinUI <c>TableView</c> visual fidelity details on <see cref="TableViewNode"/>: the 83 ms linear selection indicator
/// fade-in, terminal grid line suppression on the last row at the bottom edge, and 4 px top outer corner radii on
/// header cells, including RTL mirroring, retained-paint parity and zero-allocation animation frames.
/// </summary>
[TestClass]
public sealed class TableViewFidelityTests
{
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

    private static (Harness Ui, TableViewNode<RowItem, int> Table) Open(
        Func<TableViewNode<RowItem, int>> create,
        float width = 400,
        float height = 300,
        float scale = 1,
        LayoutDirection direction = LayoutDirection.Inherit,
        ScrollBarMode scrollBars = ScrollBarMode.AutoHide)
    {
        TableViewNode<RowItem, int> table = null!;
        Harness ui = Harness.Open(
            () => Column((table = create()).Grow())
                .AlignItems(Align.Stretch)
                .Direction(direction),
            width: width,
            height: height,
            scale: scale,
            configure: p => p.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = scrollBars });
        return (ui, table);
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

    private static Rect SnapRect(Rect bounds, float scale)
    {
        float left = MathF.Floor((bounds.X * scale) + 0.5f);
        float top = MathF.Floor((bounds.Y * scale) + 0.5f);
        float right = MathF.Floor(((bounds.X + bounds.Width) * scale) + 0.5f);
        float bottom = MathF.Floor(((bounds.Y + bounds.Height) * scale) + 0.5f);
        return new Rect(left, top, right - left, bottom - top);
    }

    private static bool Close(Rect a, Rect b) =>
        MathF.Abs(a.X - b.X) <= 1.1f && MathF.Abs(a.Y - b.Y) <= 1.1f &&
        MathF.Abs(a.Width - b.Width) <= 1.1f && MathF.Abs(a.Height - b.Height) <= 1.1f;

    private static Quad PlateQuadOf(Harness ui, TableRowNode row)
    {
        Point origin = Origin(row);
        Rect expected = SnapRect(new Rect(origin.X + 3, origin.Y + 2, row.Size.Width - 6, row.Size.Height - 5), ui.Host.Scale);
        foreach (Quad quad in ui.Scene.Quads)
        {
            if (Close(quad.Bounds, expected))
                return quad;
        }

        throw new AssertFailedException($"No plate quad at {expected.X}, {expected.Y} size {expected.Width} x {expected.Height}.");
    }

    private static Quad? TryBottomDividerQuadOf(Harness ui, TableRowNode row)
    {
        Point origin = Origin(row);
        Rect expected = SnapRect(new Rect(origin.X, origin.Y + row.Size.Height - 1, row.Size.Width, 1), ui.Host.Scale);
        Color divider = ui.Host.Theme.Get(TableViewStyles.Divider);
        foreach (Quad quad in ui.Scene.Quads)
        {
            if (Close(quad.Bounds, expected) && quad.Background == divider)
                return quad;
        }

        return null;
    }

    // ---- 1. Selection indicator 83 ms linear fade-in ----

    [TestMethod]
    public void SelectionIndicatorFadesInLinearlyOver83MsOnNewlySelectedRow()
    {
        List<RowItem> rows = MakeRows(5);
        var selected = new Signal<IReadOnlySet<int>>(new HashSet<int> { 1 });
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (RowItem r) => Text(r.Name), Star))
            .Selects(SelectionMode.Multiple, () => selected.Value, s => selected.Value = s),
            scrollBars: ScrollBarMode.AlwaysBeside);

        using (ui)
        {
            // Initially selected row shows its indicator immediately at full opacity without animating.
            TableRowNode row0 = RowOf(table, 0);
            TableRowNode row1 = RowOf(table, 1);
            TableRowNode row2 = RowOf(table, 2);
            TableRowNode row3 = RowOf(table, 3);
            Assert.IsFalse(ui.Host.Clock.IsRunning);
            Assert.AreEqual(0f, row0.SelectionIndicatorOpacity);
            Assert.AreEqual(1f, row1.SelectionIndicatorOpacity);
            Color indicator = Light(FluentColors.AccentFillColorDefault);
            AssertColor(indicator, PlateQuadOf(ui, row1).BorderColor, "initial selection outline");

            // Click row 2 and move the pointer away so hover state does not overlap.
            ui.Window.Click(row2);
            ui.Window.Move(1000, 1000);

            // Frame 1 flushes the selection binding and starts the 83 ms fade-in at 0.
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(ui.Host.Clock.IsRunning);
            Assert.AreEqual(0f, row2.SelectionIndicatorOpacity, 1e-4f);
            Quad startPlate = PlateQuadOf(ui, row2);
            AssertColor(Light(FluentColors.SubtleFillColorSecondary), startPlate.Background, "selected backplate shows at once");
            Assert.AreEqual(default(Edges), startPlate.BorderWidths, "outline is absent at opacity 0");

            // First clock tick anchors the tween start timestamp at 0.
            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(16)));
            Assert.AreEqual(0f, row2.SelectionIndicatorOpacity, 1e-4f);

            // Halfway (41.5 ms of 83 ms) and three-quarters (62.25 ms) advance linearly.
            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(41.5)));
            Assert.AreEqual(0.5f, row2.SelectionIndicatorOpacity, 1e-4f);
            AssertColor(indicator.Faded(0.5f), PlateQuadOf(ui, row2).BorderColor, "halfway outline alpha");

            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(20.75)));
            Assert.AreEqual(0.75f, row2.SelectionIndicatorOpacity, 1e-4f);
            AssertColor(indicator.Faded(0.75f), PlateQuadOf(ui, row2).BorderColor, "three-quarter outline alpha");

            // At 83 ms the tween finishes cleanly at 1.0 and stops requesting frames.
            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(20.75)));
            Assert.AreEqual(1f, row2.SelectionIndicatorOpacity, 1e-4f);
            AssertColor(indicator, PlateQuadOf(ui, row2).BorderColor, "completed outline alpha");
            Assert.IsFalse(ui.Host.Clock.IsRunning);
            Assert.IsFalse(ui.Window.FramePending);

            // Deselecting mid-fade stops the clock and resets opacity to 0 immediately.
            selected.Value = new HashSet<int> { 3 };
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(16)));
            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(20.75)));
            Assert.AreEqual(0.25f, row3.SelectionIndicatorOpacity, 1e-4f);
            Assert.IsTrue(ui.Host.Clock.IsRunning);

            selected.Value = new HashSet<int>();
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsFalse(ui.Host.Clock.IsRunning);
            Assert.AreEqual(0f, row3.SelectionIndicatorOpacity);
        }
    }

    [TestMethod]
    public void SelectionFadeRespectsReducedMotionVirtualizationAndUnmount()
    {
        List<RowItem> rows = MakeRows(200);
        var selected = new Signal<IReadOnlySet<int>>(new HashSet<int> { 150 });
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (RowItem r) => Text(r.Name), Star))
            .Selects(SelectionMode.Multiple, () => selected.Value, s => selected.Value = s),
            scrollBars: ScrollBarMode.AlwaysBeside);

        using (ui)
        {
            // Scrolling an already-selected row into view materializes it at full indicator opacity without animating.
            table.Rows.ScrollToIndex(150);
            Assert.IsTrue(ui.Window.Frame());
            TableRowNode row150 = RowOf(table, 150);
            Assert.AreEqual(1f, row150.SelectionIndicatorOpacity);
            Assert.IsFalse(ui.Host.Clock.IsRunning);

            // Reduced motion snaps newly selected rows immediately to 1.0.
            AppTheme.ReducesMotion = true;
            selected.Value = new HashSet<int> { 149, 150 };
            Assert.IsTrue(ui.Window.Frame());
            TableRowNode row149 = RowOf(table, 149);
            Assert.AreEqual(1f, row149.SelectionIndicatorOpacity);
            Assert.IsFalse(ui.Host.Clock.IsRunning);

            // Unmounting a row mid-fade removes its animator from the clock.
            AppTheme.ReducesMotion = false;
            selected.Value = new HashSet<int> { 148 };
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(16)));
            Assert.IsTrue(ui.Host.Clock.IsRunning);

            table.Rows.ScrollToIndex(0);
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsFalse(ui.Host.Clock.IsRunning, "unmounting the fading row detached its animator");
        }
    }

    [TestMethod]
    [DataRow(false, 1f)]
    [DataRow(true, 1.5f)]
    public void SelectionFadeMatchesFullRepaintInBothDirectionsAndHighContrast(bool rightToLeft, float scale)
    {
        List<RowItem> rows = MakeRows(6);
        var selected = new Signal<IReadOnlySet<int>>(new HashSet<int>());
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (RowItem r) => Text(r.Name), Star))
            .Selects(SelectionMode.Multiple, () => selected.Value, s => selected.Value = s),
            scale: scale,
            direction: rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight);

        using (ui)
        {
            selected.Value = new HashSet<int> { 2 };
            SettleComparing(ui, "selection fade-in");
            Assert.AreEqual(1f, RowOf(table, 2).SelectionIndicatorOpacity);

            // High-contrast hover on an unselected row keeps RowOutline intact (not faded by _selectionFade).
            AppTheme.Mode = ThemeMode.HighContrast;
            Finish(ui);
            TableRowNode row1 = RowOf(table, 1);
            Hover(ui, row1);
            HighContrastColors hc = ui.Host.Theme.HighContrastColors;
            AssertColor(hc.Highlight, PlateQuadOf(ui, row1).BorderColor, "HC hover outline on unselected row is full opacity");
            AssertSameAsFullRepaint(ui, "high-contrast hover");

            selected.Value = new HashSet<int> { 1, 2 };
            SettleComparing(ui, "high-contrast selection fade-in");
            AssertColor(hc.ButtonText, PlateQuadOf(ui, row1).BorderColor, "HC selected+hovered outline");
        }
    }

    [TestMethod]
    public void SelectionFadeAllocatesNothingOnceWarm()
    {
        List<RowItem> rows = MakeRows(6);
        IReadOnlySet<int> empty = new HashSet<int>();
        IReadOnlySet<int> one = new HashSet<int> { 1 };
        var selected = new Signal<IReadOnlySet<int>>(empty);
        var (ui, _) = Open(() => TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (RowItem r) => Text(r.Name), Star))
            .Selects(SelectionMode.Single, () => selected.Value, s => selected.Value = s));

        using (ui)
        {
            void Cycle()
            {
                selected.Value = one;
                Finish(ui);
                selected.Value = empty;
                Finish(ui);
            }

            long bytes = Allocations(Cycle, warmups: 5);
            Assert.AreEqual(0, bytes);
        }
    }

    // ---- 2. Terminal grid line suppression ----

    [TestMethod]
    public void TerminalGridLineIsSuppressedOnlyWhenLastRowMeetsTableBottom()
    {
        // Fewer rows than viewport (3 * 32 = 96 < 266): last row leaves space below and keeps its bottom line.
        List<RowItem> few = MakeRows(3);
        var (uiFew, tableFew) = Open(() => TableView(() => few, r => r.Id,
            TableViewColumn("Name", (RowItem r) => Text(r.Name), Star)));
        using (uiFew)
        {
            for (int i = 0; i < 3; i++)
            {
                TableRowNode row = RowOf(tableFew, i);
                Assert.IsFalse(row.SuppressesBottomGridLine);
                Assert.IsNotNull(TryBottomDividerQuadOf(uiFew, row));
            }
        }

        // Exact fit (5 * 32 = 160 in 1 + 32 + 160 + 1 = 194 table height): last row suppresses its bottom line.
        List<RowItem> exact = MakeRows(5);
        var (uiExact, tableExact) = Open(() => TableView(() => exact, r => r.Id,
            TableViewColumn("Name", (RowItem r) => Text(r.Name), Star)), height: 194);
        using (uiExact)
        {
            for (int i = 0; i < 4; i++)
            {
                TableRowNode row = RowOf(tableExact, i);
                Assert.IsFalse(row.SuppressesBottomGridLine);
                Assert.IsNotNull(TryBottomDividerQuadOf(uiExact, row));
            }

            TableRowNode last = RowOf(tableExact, 4);
            Assert.IsTrue(last.SuppressesBottomGridLine);
            Assert.IsNull(TryBottomDividerQuadOf(uiExact, last));
            AssertSameAsFullRepaint(uiExact, "exact-fit suppressed last grid line");
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TerminalGridLineFollowsScrollingDynamicMutationsAndVariableHeights(bool rightToLeft)
    {
        // 9 rows (288 px > 266 px viewport): scroll to bottom -> row 8 suppresses bottom line; add row -> row 8 restores it.
        var rows = new StateList<RowItem>();
        for (int i = 0; i < 9; i++)
            rows.Add(new RowItem(i, "Row " + i.ToString(CultureInfo.InvariantCulture)));

        var (ui, table) = Open(() => TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (RowItem r) => Text(r.Name), Star)),
            direction: rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight);

        using (ui)
        {
            table.Rows.ScrollTo(0, float.PositiveInfinity);
            Finish(ui);
            TableRowNode row8 = RowOf(table, 8);
            Assert.IsTrue(row8.SuppressesBottomGridLine);
            Assert.IsNull(TryBottomDividerQuadOf(ui, row8));
            Assert.IsFalse(RowOf(table, 7).SuppressesBottomGridLine);
            AssertSameAsFullRepaint(ui, "scrolled to bottom");

            // Adding a row makes row 8 non-last while keeping it anchored at the bottom: its bottom line returns.
            rows.Add(new RowItem(9, "Row 9"));
            Finish(ui);
            Assert.IsFalse(RowOf(table, 8).SuppressesBottomGridLine);
            Assert.IsNotNull(TryBottomDividerQuadOf(ui, RowOf(table, 8)));
            AssertSameAsFullRepaint(ui, "appended row restores previous last row divider");

            // Scrolling to new last row 9 suppresses row 9's bottom line; scrolling back up drops suppression.
            table.Rows.ScrollTo(0, float.PositiveInfinity);
            Finish(ui);
            Assert.IsTrue(RowOf(table, 9).SuppressesBottomGridLine);
            Assert.IsNull(TryBottomDividerQuadOf(ui, RowOf(table, 9)));

            table.Rows.ScrollTo(0, 0);
            Finish(ui);
            Assert.IsFalse(RowOf(table, 0).SuppressesBottomGridLine);
            AssertSameAsFullRepaint(ui, "scrolled back to top");

            // Removing rows until content is shorter than the viewport leaves the new last row unsuppressed.
            for (int i = 9; i >= 4; i--)
                rows.RemoveAt(i);
            Finish(ui);
            Assert.IsFalse(RowOf(table, 3).SuppressesBottomGridLine);
            Assert.IsNotNull(TryBottomDividerQuadOf(ui, RowOf(table, 3)));
            AssertSameAsFullRepaint(ui, "short list restores bottom divider");
        }

        // Variable row heights (RowHeight(float.NaN)) also suppress only at the bottom edge.
        List<RowItem> variable = MakeRows(15);
        var (uiVar, tableVar) = Open(() => TableView(() => variable, r => r.Id,
            TableViewColumn("Name", (RowItem r) => Stack(Text(r.Name)).Height(r.Id % 2 == 0 ? 30 : 50), Star)).RowHeight(float.NaN));
        using (uiVar)
        {
            tableVar.Rows.ScrollTo(0, float.PositiveInfinity);
            Finish(uiVar);
            TableRowNode lastVar = RowOf(tableVar, 14);
            Assert.IsTrue(lastVar.SuppressesBottomGridLine);
            Assert.IsNull(TryBottomDividerQuadOf(uiVar, lastVar));
            AssertSameAsFullRepaint(uiVar, "variable height last row suppressed");
        }
    }

    [TestMethod]
    public void TerminalGridLineStaysAboveHorizontalAlwaysBesideBarUntilAutoHide()
    {
        List<RowItem> rows = MakeRows(20);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id,
                Enumerable.Range(0, 6).Select(c => TableViewColumn("C" + c.ToString(CultureInfo.InvariantCulture),
                    (RowItem r) => Text(r.Name), 120)).ToArray()),
            scrollBars: ScrollBarMode.AlwaysBeside);

        using (ui)
        {
            table.Rows.ScrollTo(0, float.PositiveInfinity);
            Finish(ui);
            TableRowNode lastRow = RowOf(table, 19);
            Assert.IsFalse(lastRow.SuppressesBottomGridLine, "horizontal bar sits between last row and bottom outer border");
            Assert.IsNotNull(TryBottomDividerQuadOf(ui, lastRow));

            ui.Platform.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = ScrollBarMode.AutoHide };
            Finish(ui);
            table.Rows.ScrollTo(0, float.PositiveInfinity);
            Finish(ui);
            lastRow = RowOf(table, 19);
            Assert.IsTrue(lastRow.SuppressesBottomGridLine, "in AutoHide the last row meets the bottom outer border");
            Assert.IsNull(TryBottomDividerQuadOf(ui, lastRow));
            AssertSameAsFullRepaint(ui, "AlwaysBeside to AutoHide suppression");
        }
    }

    // ---- 3. Header 4 px top corner radii ----

    [TestMethod]
    public void HeaderRoundsTopOuterCornersWhenColumnsFillWidthAndMirrorsInRtl()
    {
        List<RowItem> rows = MakeRows(5);
        var (ui, table) = Open(() => TableView(() => rows, r => r.Id,
            TableViewColumn("A", (RowItem r) => Text(r.Name), 100).Sortable(),
            TableViewColumn("B", (RowItem r) => Text(r.Name), Star).Sortable(),
            TableViewColumn("C", (RowItem r) => Text(r.Name), 100).Sortable()));

        using (ui)
        {
            TableHeaderCell h0 = HeaderCellOf(table, 0);
            TableHeaderCell h1 = HeaderCellOf(table, 1);
            TableHeaderCell h2 = HeaderCellOf(table, 2);

            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), h0.CornerRadii);
            Assert.AreEqual(default(CornerRadii), h1.CornerRadii);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), h2.CornerRadii);

            // In High Contrast, sortable headers paint an opaque fill whose quad carries the top corner radii.
            AppTheme.Mode = ThemeMode.HighContrast;
            Finish(ui);
            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), QuadAt(ui, h0).CornerRadii);
            Assert.AreEqual(default(CornerRadii), QuadAt(ui, h1).CornerRadii);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), QuadAt(ui, h2).CornerRadii);

            // Pressed state in Light mode also paints a rounded quad on the first/last column.
            AppTheme.Mode = ThemeMode.Light;
            Finish(ui);
            ui.Window.Move(UITest.CenterOf(h2));
            ui.Window.Down(UITest.CenterOf(h2));
            Finish(ui);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), QuadAt(ui, h2).CornerRadii);
            ui.Window.Up(UITest.CenterOf(h2));
            Finish(ui);

            // RTL mirrors top-start to top-right and top-end to top-left.
            ui.Host.Direction = LayoutDirection.RightToLeft;
            Finish(ui);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), h0.CornerRadii);
            Assert.AreEqual(default(CornerRadii), h1.CornerRadii);
            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), h2.CornerRadii);
            AssertSameAsFullRepaint(ui, "RTL header corners");

            AppTheme.Mode = ThemeMode.HighContrast;
            Finish(ui);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), QuadAt(ui, h0).CornerRadii);
            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), QuadAt(ui, h2).CornerRadii);
            AssertSameAsFullRepaint(ui, "RTL high-contrast header corners");
        }
    }

    [TestMethod]
    public void HeaderCornerRadiiHandleSingleColumnFixedShortfallResizeHorizontalOverflowAndAlwaysBeside()
    {
        List<RowItem> rows = MakeRows(30);

        // Single full-width column rounds both top corners in LTR and RTL.
        var (uiSingle, tableSingle) = Open(() => TableView(() => rows, r => r.Id,
            TableViewColumn("Only", (RowItem r) => Text(r.Name), Star)));
        using (uiSingle)
        {
            Assert.AreEqual(new CornerRadii(4, 4, 0, 0), HeaderCellOf(tableSingle, 0).CornerRadii);
            uiSingle.Host.Direction = LayoutDirection.RightToLeft;
            Finish(uiSingle);
            Assert.AreEqual(new CornerRadii(4, 4, 0, 0), HeaderCellOf(tableSingle, 0).CornerRadii);
        }

        // Narrow fixed columns leave top-end square until resized to fill table width.
        var (uiFixed, tableFixed) = Open(() => TableView(() => rows, r => r.Id,
            TableViewColumn("A", (RowItem r) => Text(r.Name), 100),
            TableViewColumn("B", (RowItem r) => Text(r.Name), 100)));
        using (uiFixed)
        {
            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), HeaderCellOf(tableFixed, 0).CornerRadii);
            Assert.AreEqual(default(CornerRadii), HeaderCellOf(tableFixed, 1).CornerRadii);

            tableFixed.SetColumnWidth(1, 298);
            Finish(uiFixed);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), HeaderCellOf(tableFixed, 1).CornerRadii);
            AssertSameAsFullRepaint(uiFixed, "resized to full width");

            tableFixed.SetColumnWidth(1, 150);
            Finish(uiFixed);
            Assert.AreEqual(default(CornerRadii), HeaderCellOf(tableFixed, 1).CornerRadii);
            AssertSameAsFullRepaint(uiFixed, "resized narrower than table");
        }

        // AlwaysBeside vertical scrollbar occupies the top-end corner, keeping the last header square until AutoHide.
        var (uiBeside, tableBeside) = Open(() => TableView(() => rows, r => r.Id,
                TableViewColumn("A", (RowItem r) => Text(r.Name), Star),
                TableViewColumn("B", (RowItem r) => Text(r.Name), Star)),
            scrollBars: ScrollBarMode.AlwaysBeside);
        using (uiBeside)
        {
            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), HeaderCellOf(tableBeside, 0).CornerRadii);
            Assert.AreEqual(default(CornerRadii), HeaderCellOf(tableBeside, 1).CornerRadii);

            uiBeside.Platform.Appearance = new SystemAppearance(IsDark: false) { ScrollBars = ScrollBarMode.AutoHide };
            Finish(uiBeside);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), HeaderCellOf(tableBeside, 1).CornerRadii);
            AssertSameAsFullRepaint(uiBeside, "AlwaysBeside to AutoHide header end corner");
        }

        // Horizontally overflowing columns with frozen first column round first top-start and last top-end.
        var (uiWide, tableWide) = Open(() => TableView(() => rows, r => r.Id,
            Enumerable.Range(0, 6).Select(c => TableViewColumn("C" + c.ToString(CultureInfo.InvariantCulture),
                (RowItem r) => Text(r.Name), 120)).ToArray()).FrozenColumns(1));
        using (uiWide)
        {
            Assert.AreEqual(new CornerRadii(4, 0, 0, 0), HeaderCellOf(tableWide, 0).CornerRadii);
            Assert.AreEqual(default(CornerRadii), HeaderCellOf(tableWide, 1).CornerRadii);
            Assert.AreEqual(new CornerRadii(0, 4, 0, 0), HeaderCellOf(tableWide, 5).CornerRadii);
        }
    }
}
