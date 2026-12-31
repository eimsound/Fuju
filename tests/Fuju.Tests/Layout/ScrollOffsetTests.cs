using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>The offset bound to state on the scrolling containers that find it by laying out: a lazy list, a table, a text area.</summary>
[TestClass]
public sealed class ScrollOffsetTests
{
    private static readonly int[] s_rows = [.. Enumerable.Range(0, 100)];

    [TestMethod]
    [DataRow(100f, 0f)]
    [DataRow(100f, 30f)] // The rows are of several sizes.
    [DataRow(10f, 0f)]
    public void AListOpensWhereItWasLeftWhateverItsEstimateAndReportsWhereItIs(float height, float spread)
    {
        var place = new Signal<Point>(default);
        ListNode<int, int> Build() => List(() => s_rows, static i => i, i => Stack().Height(height + (i % 3 * spread)))
            .ScrollOffset(() => place.Value, at => place.Value = at);

        int first;
        float start;
        using (var ui = UITest.Mount(Build, new Size(300, 200)))
        {
            var list = (ListNode<int, int>)ui.Root;
            place.Value = new Point(0, 370);
            ui.RunUntilIdle();
            ui.Window.Scroll(new Point(60, 60), 0, 135);
            ui.RunUntilIdle();
            Assert.AreEqual(list.ScrollOffset, place.Value);
            (first, start) = (list.FirstVisibleIndex, list.ViewportStartOf(list.FirstVisibleIndex)!.Value);
            Assert.IsGreaterThan(0, first);
        }

        Point left = place.Value;
        using (var ui = UITest.Mount(Build, new Size(300, 200)))
        {
            var list = (ListNode<int, int>)ui.Root;
            if (spread == 0)
            {
                Assert.AreEqual(left, place.Value, "Where it opens is what the state knows.");
                Assert.AreEqual(start, list.ViewportStartOf(first)!.Value, 0.01f);
            }

            Assert.AreEqual(first, list.FirstVisibleIndex, 1);
        }
    }

    [TestMethod]
    public void ATableOpensWhereItWasLeftAlongBothAxes()
    {
        var place = new Signal<Point>(new Point(150, 640));
        TableViewNode<int, int> table = TableView(() => s_rows, static i => i,
                TableViewColumn<int>("A", static _ => Text("a"), 400), TableViewColumn<int>("B", static _ => Text("b"), 400))
            .ScrollOffset(() => place.Value, at => place.Value = at);
        using var ui = UITest.Mount(() => table, new Size(300, 200));
        Assert.AreEqual(new Point(150, 640), table.Rows.ScrollOffset);
        Assert.AreEqual(new Point(150, 640), place.Value);
    }

    [TestMethod]
    public void ATextAreaOpensWhereItWasLeftAndReportsWhereItIs()
    {
        var place = new Signal<Point>(new Point(0, 200));
        TextEditorNode area = TextArea(string.Join('\n', s_rows)).ScrollOffset(() => place.Value, at => place.Value = at);
        using var ui = UITest.Mount(() => area, new Size(300, 200));
        Assert.AreEqual(200, area.ScrollOffset.Y);
        ui.Window.Scroll(new Point(60, 60), 0, 50);
        ui.RunUntilIdle();
        Assert.AreEqual(250, area.ScrollOffset.Y);
        Assert.AreEqual(250, place.Value.Y);
    }
}
