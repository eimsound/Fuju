using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class GridViewTests
{
    private sealed record TileItem(int Id, string Name);

    private static List<TileItem> MakeItems(int count) =>
        Enumerable.Range(0, count).Select(i => new TileItem(i, $"Tile {i}")).ToList();

    private static int CountTextNodes(Node node)
    {
        int count = node is TextNode ? 1 : 0;
        foreach (Node child in node.Children)
            count += CountTextNodes(child);
        return count;
    }

    [TestMethod]
    public void VirtualizationOnlyMaterializesVisibleBandAndScrollUpdatesRealizedTiles()
    {
        List<TileItem> items = MakeItems(120);
        GridViewNode<TileItem, int> grid = null!;

        using var ui = Harness.Open(() => Column(
            grid = GridView(
                () => items,
                x => x.Id,
                x => Text(x.Name),
                itemWidth: 100,
                itemHeight: 60,
                spacing: 10).Grow()).AlignItems(Align.Stretch), 340, 200);

        Assert.AreEqual(3, grid.ColumnCount);
        int realizedTop = CountTextNodes(ui.Root);
        Assert.IsLessThan(25, realizedTop, "only visible rows plus buffer are materialized");
        Assert.IsNotNull(TryFind<TextNode>(ui.Root, t => t.Content == "Tile 0"));
        Assert.IsNull(TryFind<TextNode>(ui.Root, t => t.Content == "Tile 90"));

        grid.Scroll.ScrollTo(0, 1400, animate: false);
        Finish(ui);
        Assert.IsNull(TryFind<TextNode>(ui.Root, t => t.Content == "Tile 0"));
        Assert.IsNotNull(TryFind<TextNode>(ui.Root, t => t.Content == "Tile 60"));
        AssertSameAsFullRepaint(ui, "GridView after virtualized scroll");
    }

    [TestMethod]
    public void TwoDimensionalKeyboardNavigationSelectionInvocationAndRtlWorkCorrectly()
    {
        List<TileItem> items = MakeItems(24);
        var selected = new Signal<IReadOnlySet<int>>(new HashSet<int>());
        TileItem? invoked = null;
        GridViewNode<TileItem, int> grid = null!;

        using (var ui = Harness.Open(() => Column(
            grid = GridView(
                () => items,
                x => x.Id,
                x => Text(x.Name),
                itemWidth: 100,
                itemHeight: 50,
                spacing: 10,
                selectionMode: SelectionMode.Multiple,
                selectedKeys: () => selected.Value,
                setSelectedKeys: s => selected.Value = s,
                onItemInvoked: x => invoked = x).Grow()).AlignItems(Align.Stretch), 340, 200))
        {
            Assert.AreEqual(3, grid.ColumnCount);
            grid.Focus();
            Finish(ui);

            PressKey(ui, NamedKey.ArrowRight);
            Assert.IsTrue(selected.Value.Contains(1));
            PressKey(ui, NamedKey.ArrowDown);
            Assert.IsTrue(selected.Value.Contains(4));
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.IsTrue(selected.Value.Contains(3));
            PressKey(ui, NamedKey.ArrowUp);
            Assert.IsTrue(selected.Value.Contains(0));

            // PageDown / PageUp / End / Home
            PressKey(ui, NamedKey.PageDown);
            Assert.IsGreaterThan(0, selected.Value.First());
            PressKey(ui, NamedKey.End);
            Assert.IsTrue(selected.Value.Contains(23));
            PressKey(ui, NamedKey.Home);
            Assert.IsTrue(selected.Value.Contains(0));

            // Enter invokes the current item; Ctrl+A selects all in Multiple mode.
            PressKey(ui, NamedKey.Enter);
            Assert.AreEqual(0, invoked?.Id);

            ui.Window.Press(Fuju.Key.FromCodePoint('a'), KeyModifiers.Control);
            Finish(ui);
            Assert.HasCount(24, selected.Value);

            // Semantics contract.
            ui.Host.Semantics!.Activate();
            Finish(ui);
            SemanticRecord gridRecord = Fuju.Tests.Accessibility.SemanticTreeTests.FindElement(ui.Host.Semantics!, SemanticRole.Grid);
            Assert.IsTrue((gridRecord.Properties.Flags & SemanticFlags.Multiselectable) != 0);
            Assert.IsNotEmpty(ui.Host.ReadAccessibility()!.DescendantsAndSelf().Where(e => e.Role == SemanticRole.GridCell));
        }

        // RTL mirrors column placement and ArrowLeft/ArrowRight navigation.
        var rtlSelected = new Signal<IReadOnlySet<int>>(new HashSet<int>());
        GridViewNode<TileItem, int> rtlGrid = null!;
        using (var ui = Harness.Open(() => Column(
            rtlGrid = GridView(
                () => items,
                x => x.Id,
                x => Text(x.Name),
                itemWidth: 100,
                itemHeight: 50,
                spacing: 10,
                selectionMode: SelectionMode.Single,
                selectedKeys: () => rtlSelected.Value,
                setSelectedKeys: s => rtlSelected.Value = s).Grow()).AlignItems(Align.Stretch).Direction(LayoutDirection.RightToLeft), 340, 200))
        {
            Node t0 = Find<TextNode>(ui.Root, t => t.Content == "Tile 0");
            Node t1 = Find<TextNode>(ui.Root, t => t.Content == "Tile 1");
            Assert.IsGreaterThan(t1.BoundsInWindow.Left, t0.BoundsInWindow.Left, "first column sits on right edge in RTL");

            rtlGrid.Focus();
            Finish(ui);
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.IsTrue(rtlSelected.Value.Contains(1), "ArrowLeft advances in RTL");
            PressKey(ui, NamedKey.ArrowRight);
            Assert.IsTrue(rtlSelected.Value.Contains(0), "ArrowRight moves back in RTL");
        }
    }

    [TestMethod]
    public void SteadyStateScrollingAllocatesNothing()
    {
        List<TileItem> items = MakeItems(60);
        GridViewNode<TileItem, int> grid = null!;

        using var ui = Harness.Open(() => Column(
            grid = GridView(() => items, x => x.Id, x => Text(x.Name), itemWidth: 100, itemHeight: 50, spacing: 8).Grow())
            .AlignItems(Align.Stretch), 340, 200);

        for (int i = 0; i < 4; i++)
        {
            grid.Scroll.ScrollTo(0, 180 + i * 2, animate: false);
            ui.Window.Frame();
        }

        // Scroll within the already-realized rows (3..6) so steady scrolling allocates nothing.
        float offset = 180;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 6; i++)
        {
            offset = offset == 180 ? 190 : 180;
            grid.Scroll.ScrollTo(0, offset, animate: false);
            ui.Window.Frame();
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, allocated, $"Steady GridView scroll allocated {allocated} B");
    }
}
