using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>Children that stretch in a size only their siblings decide: a grid's Auto tracks, a wrapping container's lines.</summary>
[TestClass]
public sealed class StretchedTrackTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    /// <summary>A container that counts how often it is laid out; as large as asked, and at least a size.</summary>
    private sealed class Probe(float width, float height) : Fuju.Layout
    {
        private float _height = height;

        public int Layouts;

        public void Grow(float height)
        {
            _height = height;
            InvalidateLayout();
        }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Layouts++;
            return new Size(width, _height);
        }
    }

    /// <summary>A container 40 wide by itself and half as tall as it is wide.</summary>
    private sealed class HalfAsTall : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            float width = constraints.Constrain(new Size(40, 0)).Width;
            return new Size(width, width / 2);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ChildrenStretchAcrossTheAutoTracksTheirSiblingsSize(bool rightToLeft)
    {
        Node small = null!, tall = null!, wide = null!, start = null!, fixedSize = null!, ratio = null!, spanning = null!;
        using var ui = Harness.Open(() => Column(Grid([Auto, Auto],
                small = Stack(Box(10, 10)),
                tall = Stack(Box(30, 50)),
                wide = Stack(Box(80, 10)),
                start = Stack(Box(10, 10)).AlignSelf(Align.Start),
                fixedSize = Box(20, 5),
                ratio = Stack().Width(10).AspectRatio(1),
                spanning = Stack(Box(10, 10)).Span(columns: 2)).Gap(4)).AlignItems(Align.Start)
            .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight), width: 300, height: 300);

        Assert.AreEqual(new Size(80, 50), small.Size, "as wide as its column and as tall as its row");
        Assert.AreEqual(new Size(30, 50), tall.Size);
        Assert.AreEqual(new Size(80, 10), wide.Size);
        Assert.AreEqual(new Size(10, 10), start.Size);
        Assert.AreEqual(new Size(20, 5), fixedSize.Size);
        Assert.AreEqual(new Size(10, 10), ratio.Size);
        Assert.AreEqual(new Size(114, 10), spanning.Size);
        Assert.AreEqual(rightToLeft ? 34f : 0f, small.Position.X);
        Assert.AreEqual(rightToLeft ? 0f : 84f, tall.Position.X);
        Assert.AreEqual(rightToLeft ? 20f : 84f, start.Position.X);
    }

    [TestMethod]
    public void ARowIsAsTallAsItsChildrenAreAtTheirFinalWidths()
    {
        // At its own width the content is 20 high; across the 80 wide column it is 40.
        Node content = null!;
        GridLayout grid = null!;
        using var ui = Harness.Open(() => Column(grid = Grid([Auto],
            content = new HalfAsTall(),
            Box(80, 10))).AlignItems(Align.Start), width: 300, height: 300);
        Assert.AreEqual(new Size(80, 40), content.Size);
        Assert.AreEqual(40f, grid.RowSizes[0]);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AChangeInsideAStretchedChildResizesItsTrack(bool wrap)
    {
        // The probe grows into its stretched card, whose size is fixed by the row: the row must still hear of the change.
        Probe probe = null!, other = null!;
        Node card = null!, sibling = null!;
        using var ui = Harness.Open(() =>
        {
            card = Column(Column(probe = new Probe(20, 10)).AlignItems(Align.Stretch).Grow()).AlignItems(Align.Stretch).Width(60);
            sibling = Stack(other = new Probe(20, 40)).Width(60);
            return Column(wrap ? Wrap(card, sibling).AlignItems(Align.Stretch) : Grid([Star, Star], card, sibling)).AlignItems(Align.Stretch);
        }, width: 300, height: 300);
        Assert.AreEqual(40f, card.Size.Height);

        probe.Grow(70);
        ui.Settle();
        Assert.AreEqual(70f, card.Size.Height);
        Assert.AreEqual(70f, sibling.Size.Height);

        probe.Grow(15);
        ui.Settle();
        Assert.AreEqual(40f, card.Size.Height, "the row shrinks back to its tallest child");
        Assert.AreEqual(40f, sibling.Size.Height);

        // A change that leaves the row as it is lays out nothing beside it.
        int before = other.Layouts;
        probe.Grow(20);
        ui.Settle();
        Assert.AreEqual(before, other.Layouts);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LayingOutStretchedChildrenAgainAllocatesNothing(bool wrap)
    {
        Probe probe = null!;
        using var ui = Harness.Open(() =>
        {
            Node a = Column(probe = new Probe(20, 10)).Grow(), b = Stack(new Probe(20, 40)), c = Stack(new Probe(200, 5));
            return Column(wrap ? Wrap(a, b, c).AlignItems(Align.Stretch) : Grid([Auto, Star], a, b, c)).AlignItems(Align.Stretch);
        }, width: 230, height: 300);
        Allocations.AssertNone(4, i =>
        {
            probe.Grow(i % 2 == 0 ? 60 : 50);
            ui.Settle();
        }, "layouts of a grid or wrap with stretched children");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GrowingChildrenOfALineShareItsFreeSpaceOverTheirOwnSizes(bool rightToLeft)
    {
        WrapLayout wrap = null!;
        Node a = null!, b = null!, c = null!, d = null!, capped = null!;
        using var ui = Harness.Open(() => Column(wrap = Wrap(
                a = Stack(Box(40, 10)).Grow(),
                b = Stack(Box(50, 20)).Grow(3),
                c = Box(60, 10),
                d = Stack(Box(100, 10)).Grow(),
                capped = Stack(Box(30, 10)).Grow().MaxWidth(40)).Gap(10, 5).AlignItems(Align.Stretch)).AlignItems(Align.Start)
            .Direction(rightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight), width: 210, height: 300);

        // 40 + 50 + 60 and two gaps are 170 of 210: the 40 left go 1 : 3.
        Assert.AreEqual(2, wrap.LineCount);
        Assert.AreEqual(new Size(50, 20), a.Size, "grown along the line and stretched across it");
        Assert.AreEqual(new Size(80, 20), b.Size);
        Assert.AreEqual(new Size(60, 10), c.Size, "a fixed size is kept");
        Assert.AreEqual(rightToLeft ? 0f : 150f, c.Position.X);

        // The last line grows too; what a child's maximum leaves goes to the other.
        Assert.AreEqual(40f, capped.Size.Width);
        Assert.AreEqual(160f, d.Size.Width);
        Assert.AreEqual(rightToLeft ? 50f : 0f, d.Position.X);
        Assert.AreEqual(210f, wrap.Size.Width);
        Assert.AreEqual(35f, wrap.Size.Height);
    }

    [TestMethod]
    public void AGrownChildDecidesItsLinesThicknessAndAnUnboundedLineDoesNotGrow()
    {
        WrapLayout wrap = null!, free = null!;
        Node picture = null!, beside = null!, unbounded = null!;
        using var ui = Harness.Open(() => Column(
            wrap = Wrap(picture = new HalfAsTall().Grow(), beside = Stack(Box(20, 10)).AlignSelf(Align.Stretch)),
            Row(free = Wrap(unbounded = Stack(Box(20, 10)).Grow()))).AlignItems(Align.Start), width: 100, height: 300);
        Assert.AreEqual(new Size(80, 40), picture.Size);
        Assert.AreEqual(new Size(20, 40), beside.Size);
        Assert.AreEqual(40f, wrap.Size.Height);
        Assert.AreEqual(20f, unbounded.Size.Width);
        Assert.AreEqual(20f, free.Size.Width);
    }

    [TestMethod]
    public void AVerticalFlowGrowsDownAndStretchesAcrossItsLine()
    {
        Node a = null!, b = null!;
        using var ui = Harness.Open(() => Row(Wrap(a = Stack(Box(10, 20)).Grow(), b = Stack(Box(30, 20)))
            .Orientation(Orientation.Vertical).AlignItems(Align.Stretch).Height(100)).AlignItems(Align.Start), width: 200, height: 200);
        Assert.AreEqual(new Size(30, 80), a.Size);
        Assert.AreEqual(new Size(30, 20), b.Size);
    }

    /// <summary>What is around the leaf at each level of a nested layout.</summary>
    private static Node Nest(string kind, int level, Node inner)
    {
        Node beside = Stack().Width(20 + level).Height(30 + level);
        bool wrap = kind switch { "wrap" => true, "grid" or "scrolled" => false, _ => level % 2 == 1 };
        Node content = kind == "spaced" ? Stack(Column(Row(inner).Padding(3)).AlignItems(Align.Stretch)).Padding(2, 5) : inner;
        if (wrap)
            return Wrap(content.Grow(level % 3 == 0 ? 1 : 0), beside).Gap(3).AlignItems(Align.Stretch);
        return Grid([Auto, Auto], content, beside, Stack().Width(40 + level).Height(5)).Gap(3);
    }

    [TestMethod]
    [DataRow("grid")]
    [DataRow("wrap")]
    [DataRow("mixed")]
    [DataRow("spaced")]
    [DataRow("scrolled")]
    [DataRow("baseline")]
    public void NestingDoesNotMultiplyHowOftenAChildIsLaidOut(string kind)
    {
        foreach (int depth in (ReadOnlySpan<int>)[1, 4, 12])
        {
            Probe leaf = null!;
            using var ui = Harness.Open(() =>
            {
                Node node = leaf = new Probe(10, 10);
                for (int i = 0; i < depth; i++)
                    node = kind == "baseline" ? Row(Nest("grid", i, node), Text("x")).AlignItems(Align.Baseline) : Nest(kind, i, node);
                return kind == "scrolled" ? ScrollView(node) : Column(node).AlignItems(Align.Start);
            }, width: 2000, height: 2000);
            int first = leaf.Layouts;
            int most = kind == "baseline" ? 4 + (4 * depth) : 8; // A line read at every level is read from a finished layout.
            Assert.IsLessThanOrEqualTo(most, first, $"{kind}, {depth} deep");

            leaf.Grow(35);
            ui.Settle();
            Assert.IsLessThanOrEqualTo(most, leaf.Layouts - first, $"{kind}, {depth} deep, after a change");
        }
    }

    [TestMethod]
    public void LayingOutNestedStretchedChildrenAgainAllocatesNothing()
    {
        Probe leaf = null!;
        using var ui = Harness.Open(() =>
        {
            Node node = leaf = new Probe(10, 10);
            for (int i = 0; i < 6; i++)
                node = Nest("mixed", i, node);
            return Column(node).AlignItems(Align.Start);
        }, width: 600, height: 600);
        Allocations.AssertNone(4, i =>
        {
            leaf.Grow(i % 2 == 0 ? 60 : 50);
            ui.Settle();
        }, "layouts of nested grids and wraps");
    }

    [TestMethod]
    [DataRow("grid")]
    [DataRow("mixed")]
    [DataRow("spaced")]
    [DataRow("baseline")]
    public void ANestedLayoutAfterChangesIsTheOneAFreshWindowMakes(string kind)
    {
        (List<Node> Nodes, Probe Leaf, Harness Ui) Open(float height, float width)
        {
            var nodes = new List<Node>();
            Probe leaf = null!;
            Harness ui = Harness.Open(() =>
            {
                Node node = leaf = new Probe(12, height);
                for (int i = 0; i < 5; i++)
                    node = kind == "baseline" ? Row(Nest("grid", i, Stack(node, Text("in"))), Text("x")).AlignItems(Align.Baseline) : Nest(kind, i, node);
                return Column(node).AlignItems(Align.Start);
            }, width: width, height: 600);
            Collect(ui.Host.Root!, nodes);
            return (nodes, leaf, ui);
        }

        static void Collect(Node node, List<Node> into)
        {
            into.Add(node);
            foreach (Node child in node.Children)
                Collect(child, into);
        }

        var changed = Open(10, 600);
        using (changed.Ui)
        {
            foreach (float height in (ReadOnlySpan<float>)[80, 33, 10, 120, 45])
            {
                changed.Leaf.Grow(height);
                changed.Ui.Settle();
                var fresh = Open(height, 600);
                using (fresh.Ui)
                {
                    Assert.HasCount(fresh.Nodes.Count, changed.Nodes);
                    for (int i = 0; i < fresh.Nodes.Count; i++)
                        Assert.AreEqual(fresh.Nodes[i].Bounds, changed.Nodes[i].Bounds, $"node {i}, leaf {height} high");
                }
            }
        }
    }
}
