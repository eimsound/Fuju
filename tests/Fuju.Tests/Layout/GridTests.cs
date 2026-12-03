using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class GridTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static float[] Columns(GridLayout grid) => grid.ColumnSizes.ToArray();

    private static float[] Rows(GridLayout grid) => grid.RowSizes.ToArray();

    [TestMethod]
    public void TheTypedTrackSyntaxSizesFixedAutoAndStarColumns()
    {
        StackLayout label = Box(40, 10);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid(columns: [Auto, Star, 2 * Star, 120], label), width: 400, height: 100);

        // 400 less the auto column's 40 and the fixed 120 leaves 240: one share and two shares.
        CollectionAssert.AreEqual(new[] { 40f, 80f, 160f, 120f }, Columns(grid));
        Assert.AreEqual(new Size(400, 100), grid.Size);
    }

    [TestMethod]
    public void ChildrenFillFreeCellsRowByRowAroundExplicitCells()
    {
        StackLayout fixedCell = Box(10, 10).Cell(1, 0), a = Box(10, 10), b = Box(10, 10), c = Box(10, 10), wide = Box(10, 10).Span(columns: 2);
        using var ui = Harness.Open(() => Grid([30, 30, 30], fixedCell, a, b, c, wide), width: 300, height: 100);
        Assert.AreEqual(new Point(30, 0), fixedCell.Position);
        Assert.AreEqual(new Point(0, 0), a.Position);
        Assert.AreEqual(new Point(60, 0), b.Position);
        Assert.AreEqual(new Point(0, 10), c.Position);
        Assert.AreEqual(new Point(30, 10), wide.Position, "The span fits after c in the second row.");
        Assert.AreEqual(new Size(60, 10), wide.Size, "Stretched across both fixed columns.");
    }

    [TestMethod]
    public void AutoTracksGrowEvenlyForSpanningChildren()
    {
        StackLayout a = Box(40, 10).Cell(0, 0), b = Box(20, 10).Cell(1, 0), wide = Box(100, 10).Cell(0, 1).Span(columns: 2);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Stack(grid = Grid([Auto, Auto], a, b, wide)), width: 300, height: 100);

        // The single spans give 40 and 20; the span of two needs 40 more, split evenly.
        CollectionAssert.AreEqual(new[] { 60f, 40f }, Columns(grid));
        Assert.AreEqual(100, grid.Size.Width);
    }

    [TestMethod]
    public void AutoTracksRespectTheirMaximumAndSpreadTheRestToOthers()
    {
        StackLayout wide = Box(100, 10).Span(columns: 2);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Stack(grid = Grid([Auto.AtMost(30), Auto], wide)), width: 300, height: 100);
        CollectionAssert.AreEqual(new[] { 30f, 70f }, Columns(grid));
    }

    [TestMethod]
    public void ChildrenInAnAutoTrackAreMeasuredWithinItsMaximum()
    {
        TextNode text = Text("abcdefghij"); // 70 wide at 14 px
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Stack(grid = Grid([Auto.AtMost(50)], text)), width: 300, height: 100);
        Assert.AreEqual(50, text.Size.Width);
        CollectionAssert.AreEqual(new[] { 50f }, Columns(grid));
    }

    [TestMethod]
    public void StarTracksAreHeldAtTheirLimitsAndTheRestIsSharedAgain()
    {
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Star.AtMost(50), Star, Star.AtLeast(200)]), width: 300, height: 100);

        // Equal thirds of 300 break both limits; the minimum outweighs, so it is held first, then the
        // maximum is met exactly by the next sharing.
        CollectionAssert.AreEqual(new[] { 50f, 50f, 200f }, Columns(grid));
    }

    [TestMethod]
    public void WithAnUnboundedWidthStarTracksSizeToContentInProportion()
    {
        StackLayout a = Box(30, 10), b = Box(20, 10);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Row(grid = Grid([Star, 2 * Star], a, b)), width: 300, height: 100);

        // The widest need per weight is 30 (a); 2 * Star gets 60.
        CollectionAssert.AreEqual(new[] { 30f, 60f }, Columns(grid));
        Assert.AreEqual(30, a.Size.Width);
        Assert.AreEqual(20, b.Size.Width, "Measured before its column was known, so it keeps its own width.");
    }

    [TestMethod]
    public void ChildrenStretchAcrossFinalTracksAndKeepTheirSizeInAutoTracks()
    {
        StackLayout inAuto = Stack(Box(40, 10)), inStar = Stack(Box(20, 30));
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Auto, Star], inAuto, inStar), width: 300, height: 100);
        Assert.AreEqual(new Size(40, 10), inAuto.Size, "Neither the auto column nor the auto row was final when it was measured.");
        Assert.AreEqual(new Size(260, 30), inStar.Size, "The star column was final; the auto row was not.");
        CollectionAssert.AreEqual(new[] { 30f }, Rows(grid));
    }

    [TestMethod]
    public void StarRowsShareTheHeightAndTheirChildrenStretch()
    {
        StackLayout header = Box(10, 20), body = Stack(), footer = Stack();
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Star], [Auto, Star, 50], header, body, footer).RowGap(5), width: 100, height: 300);
        CollectionAssert.AreEqual(new[] { 20f, 220f, 50f }, Rows(grid));
        Assert.AreEqual(new Rect(0, 25, 100, 220), body.Bounds);
        Assert.AreEqual(new Rect(0, 250, 100, 50), footer.Bounds);
    }

    [TestMethod]
    public void RowSpansAndCellAlignment()
    {
        StackLayout tall = Box(10, 10).Cell(0, 0).Span(rows: 2).AlignSelf(Align.Center), corner = Box(10, 10).Cell(1, 1).AlignSelf(Align.End, Align.Start);
        using var ui = Harness.Open(() => Grid([50, 50], [40, 40], tall, corner), width: 300, height: 200);
        Assert.AreEqual(new Point(20, 35), tall.Position, "Centred in a 50 by 80 area.");
        Assert.AreEqual(new Point(90, 40), corner.Position);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EachRowAlignsItsChildrenByBaselineSizedAndCentredAsAGroup(bool mirrored)
    {
        TextNode label = null!, letter = null!, spanning = null!, beside = null!;
        StackLayout field = null!, icon = null!, below = null!;
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Stack(grid = Grid([Auto, Star], [Auto, 40],
            label = Text("Name").Cell(0, 0),
            field = Stack(Text("Ada").FontSize(20)).Padding(top: 6, bottom: 6).Cell(1, 0),
            icon = Box(16, 16).Cell(0, 1),
            letter = Text("a").Cell(1, 1),
            spanning = Text("s").FontSize(20).Cell(0, 2).Span(rows: 2),
            beside = Text("t").Cell(1, 2),
            below = Box(10, 10).Cell(1, 3).AlignSelf(Align.Start)).Gap(12, 8).AlignItems(Align.Start, Align.Baseline).Width(200)),
            width: 300, height: 300);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        // A form row: the label's 11 px baseline on the field's text, 6 + 16 down; the Auto row as tall as the group.
        float[] rows = Rows(grid);
        Assert.AreEqual(32, rows[0]);
        Assert.AreEqual(0, field.Position.Y);
        Assert.AreEqual(22 - 11, label.Position.Y, 1e-4f);

        // A fixed row taller than its group (the icon on the letters, 16 high) centres it: (40 - 16) / 2 down.
        Assert.AreEqual(40 + 12, icon.Position.Y);
        Assert.AreEqual(40 + 12 + 1, letter.Position.Y, 1e-4f);

        // A child spanning two rows shares the baseline of its first; that row is as tall as the members that end in it.
        Assert.AreEqual(88, spanning.Position.Y, 1e-4f);
        Assert.AreEqual(88 + 16 - 11, beside.Position.Y, 1e-4f);
        Assert.AreEqual(16 - 11 + 14, rows[2]);
        Assert.AreEqual(88 + 19 + 8, below.Position.Y);
        Assert.AreEqual(mirrored ? 200 - 28 : 0, label.Position.X, "columns start at the start edge; horizontally Baseline is Start");
    }

    [TestMethod]
    public void EveryChildIsMeasuredOnce()
    {
        GridLayout grid = null!;
        Node a = null!, b = null!, c = null!, d = null!, e = null!;
        // The debug check throws on a second measurement; this mixes every kind of track and span.
        using var ui = Harness.Open(
            () => grid = Grid([Auto, Star, 40], [Auto, Star],
                a = Box(10, 10),
                b = Box(20, 20).Span(columns: 2),
                c = Text("x").Span(columns: 3),
                d = Box(5, 5).Cell(2, 1),
                e = Stack().Cell(0, 1).Span(rows: 2)),
            width: 300, height: 200);
        CollectionAssert.AreEqual(new[] { 10f, 250f, 40f }, Columns(grid));
        float[] rows = Rows(grid);
        Assert.AreEqual(20f, rows[0]);
        Assert.AreEqual(200f, rows.Sum(), 0.5f);
        Assert.AreEqual(new Size(300, 200), grid.Size);
        Assert.AreEqual(new Size(10, 10), a.Size);
        Assert.AreEqual(new Size(290, 20), b.Size);
        Assert.AreEqual(new Point(10, 0), b.Position);
        Assert.AreEqual(300f, c.Size.Width);
        Assert.AreEqual(new Point(260, rows[0]), d.Position);
        Assert.AreEqual(new Point(0, rows[0]), e.Position);
    }
}
