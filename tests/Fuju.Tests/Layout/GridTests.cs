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
