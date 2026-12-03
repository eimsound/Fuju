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
