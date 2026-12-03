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
    public void ASpanThatAlreadyFitsDoesNotGrowItsTracks()
    {
        StackLayout a = Box(40, 10).Cell(0, 0), b = Box(70, 10).Cell(1, 0), wide = Box(100, 10).Cell(0, 1).Span(columns: 2);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Stack(grid = Grid([Auto, Auto], a, b, wide).ColumnGap(10)), width: 300, height: 100);
        CollectionAssert.AreEqual(new[] { 40f, 70f }, Columns(grid));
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
    public void StarTracksShareWhatFixedAndAutoTracksAndGapsLeave()
    {
        StackLayout auto = Box(30, 10);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Auto, 2 * Star, 50, Star], auto).ColumnGap(10), width: 260, height: 100);
        CollectionAssert.AreEqual(new[] { 30f, 100f, 50f, 50f }, Columns(grid));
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
    public void GridAlignmentAppliesToEveryCell()
    {
        StackLayout a = Box(10, 10), b = Box(10, 10);
        using var ui = Harness.Open(() => Grid([50, 50], [30], a, b).AlignItems(Align.Center, Align.End), width: 300, height: 200);
        Assert.AreEqual(new Point(20, 20), a.Position);
        Assert.AreEqual(new Point(70, 20), b.Position);
    }

    [TestMethod]
    public void ColumnsStartAtTheStartEdgeInMirroredLayout()
    {
        StackLayout first = Box(10, 10), second = Box(10, 10).AlignSelf(Align.Start);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Star, 60], first, second).Gap(10), width: 200, height: 100);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 130f, 60f }, Columns(grid));
        Assert.AreEqual(new Rect(70, 0, 130, 10), first.Bounds, "The first column is on the right, stretched.");
        Assert.AreEqual(50, second.Position.X, "Start alignment in the second column is its right edge.");
    }

    [TestMethod]
    public void ChangingACellLaysTheGridOutAgain()
    {
        StackLayout box = Box(10, 10);
        using var ui = Harness.Open(() => Grid([40, 40, 40], box), width: 300, height: 100);
        Assert.AreEqual(0, box.Position.X);
        box.Cell(2, 1);
        ui.Settle();
        Assert.AreEqual(new Point(80, 0), box.Position, "Row 0 is an empty auto row.");
    }

    [TestMethod]
    public void ChangingTracksLaysTheGridOutAgain()
    {
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Star, Star]), width: 300, height: 100);
        grid.SetColumns([100, Star]);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 100f, 200f }, Columns(grid));
    }

    [TestMethod]
    public void HiddenChildrenTakeNoCell()
    {
        StackLayout hidden = Box(10, 10).Visible(false), shown = Box(10, 10);
        using var ui = Harness.Open(() => Grid([30, 30], hidden, shown), width: 300, height: 100);
        Assert.AreEqual(0, shown.Position.X);
    }

    [TestMethod]
    public void AGridWithoutChildrenIsTheSizeOfItsFixedTracks()
    {
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Stack(grid = Grid([20, 30], [10, 10]).Gap(5)), width: 300, height: 100);
        Assert.AreEqual(new Size(55, 25), grid.Size);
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

    [TestMethod]
    public void SteadyStateRelayoutAllocatesNothingAndMatchesFullRepaint()
    {
        var gap = new Signal<float>(4);
        GridLayout grid = null!;
        using var ui = Harness.Open(() => grid = Grid([Star, 2 * Star, Auto], [Auto, Star],
                Box(20, 10).Background(Color.Rgb(10, 20, 30)),
                Box(30, 15).Background(Color.Rgb(20, 40, 60)),
                Box(40, 20).Background(Color.Rgb(30, 60, 90)),
                Box(15, 25).Cell(0, 1).Span(columns: 2).Background(Color.Rgb(40, 80, 120)))
            .Gap(() => gap.Value), width: 300, height: 120);

        void Toggle(float value)
        {
            gap.Value = value;
            ui.Settle();
        }

        Toggle(8);
        Toggle(4);
        Toggle(8);
        Toggle(4);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Toggle(8);
        Toggle(4);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);

        grid.SetColumns([80, Star, Auto]);
        ui.Settle();
        Controls.ControlTestSupport.AssertSameAsFullRepaint(ui, "grid track/gap change");
    }
}
