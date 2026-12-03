using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class LayoutTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    /// <summary>Wraps content in a stack so that it gets loose constraints and takes its natural size.</summary>
    private static Node Loose(Node content) => Stack(content);

    [TestMethod]
    public void ColumnStacksChildrenWithGapAndPadding()
    {
        StackLayout a = Box(40, 10), b = Box(60, 20), c = Box(20, 30);
        ColumnLayout column = null!;
        using var ui = Harness.Open(() => Loose(column = Column(a, b, c).Gap(5).Padding(10, 4)));

        Assert.AreEqual(new Rect(10, 4, 40, 10), a.Bounds);
        Assert.AreEqual(new Rect(10, 19, 60, 20), b.Bounds);
        Assert.AreEqual(new Rect(10, 44, 20, 30), c.Bounds);
        Assert.AreEqual(new Size(80, 78), column.Size, "Widest child plus padding by the sum of heights, gaps and padding.");
    }

    [TestMethod]
    public void RowGivesFreeSpaceToGrowingChildrenInProportion()
    {
        StackLayout a = Box(50, 20), grow1 = Stack().Grow(1), grow3 = Stack().Grow(3), b = Box(30, 10);
        RowLayout row = null!;
        using var ui = Harness.Open(() => row = Row(a, grow1, grow3, b).Gap(10), width: 300, height: 100);

        // 300 wide, minus 80 of fixed children and 30 of gaps, leaves 190: a quarter and three quarters, on whole pixels
        // that still add up to it (the quarter's 47.5 rounds up, and the rest is the remainder).
        Assert.AreEqual(new Size(300, 100), row.Size);
        Assert.AreEqual(0, a.Position.X);
        Assert.AreEqual(new Rect(60, 0, 48, 0), grow1.Bounds);
        Assert.AreEqual(new Rect(118, 0, 142, 0), grow3.Bounds);
        Assert.AreEqual(270, b.Position.X);
    }

    [TestMethod]
    public void GrowingChildrenOnAnUnboundedAxisTakeTheirNaturalSize()
    {
        StackLayout grow = Box(25, 10).Grow();
        RowLayout row = null!;
        using var ui = Harness.Open(() => Row(row = Row(Box(10, 10), grow)).AlignItems(Align.Start));

        // The inner row sits in a row, whose children are unbounded along the axis.
        Assert.AreEqual(25, grow.Size.Width);
        Assert.AreEqual(35, row.Size.Width);
    }

    [TestMethod]
    [DataRow(Align.Start, 0f, 0f)]
    [DataRow(Align.Center, 80f, 70f)]
    [DataRow(Align.End, 160f, 140f)]
    public void ColumnAlignsChildrenAcrossItsAxis(Align alignment, float firstX, float secondX)
    {
        StackLayout a = Box(40, 10), b = Box(60, 10);
        using var ui = Harness.Open(() => Column(a, b).AlignItems(alignment), width: 200, height: 100);
        Assert.AreEqual(firstX, a.Position.X);
        Assert.AreEqual(secondX, b.Position.X);
    }

    [TestMethod]
    public void StretchForcesChildrenToTheCrossSize()
    {
        StackLayout a = Stack().Height(10), b = Box(60, 10);
        using var ui = Harness.Open(() => Column(a, b).AlignItems(Align.Stretch).Padding(5), width: 200, height: 100);
        Assert.AreEqual(new Rect(5, 5, 190, 10), a.Bounds);
        Assert.AreEqual(new Size(190, 10), b.Size, "Tight constraints from stretching win over a fixed width.");
    }

    [TestMethod]
    [DataRow(Justify.Start, 0f, 30f)]
    [DataRow(Justify.Center, 70f, 100f)]
    [DataRow(Justify.End, 140f, 170f)]
    [DataRow(Justify.SpaceBetween, 0f, 170f)]
    public void RowJustifiesAlongItsAxis(Justify justify, float firstX, float secondX)
    {
        StackLayout a = Box(30, 10), b = Box(30, 10);
        using var ui = Harness.Open(() => Row(a, b).Justify(justify), width: 200, height: 50);
        Assert.AreEqual(firstX, a.Position.X);
        Assert.AreEqual(secondX, b.Position.X);
    }

    [TestMethod]
    public void StackCentresChildrenOnBothAxes()
    {
        StackLayout small = Box(20, 10), large = Box(60, 40);
        StackLayout stack = null!;
        using var ui = Harness.Open(() => Loose(stack = Stack(small, large).AlignItems(Align.Center)));
        Assert.AreEqual(new Size(60, 40), stack.Size);
        Assert.AreEqual(new Point(20, 15), small.Position);
        Assert.AreEqual(new Point(0, 0), large.Position);
    }

    [TestMethod]
    public void TextMeasuresFromItsShapedLine()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Loose(text = Text("Hello").FontSize(20).Padding(2)));

        // Five glyphs of half the size each; ascent plus descent is the size.
        Assert.AreEqual(new Size(54, 24), text.Size);
        Assert.AreEqual(1, ui.Text.ShapeCalls);
    }

    [TestMethod]
    public void TextIsShapedAgainOnlyWhenAnInputChanges()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Loose(text = Text("abc")));
        Assert.AreEqual(1, ui.Text.ShapeCalls);

        text.TextColor = Color.White;
        ui.Settle();
        Assert.AreEqual(1, ui.Text.ShapeCalls, "A colour change only repaints.");

        text.Content = "abcd";
        ui.Settle();
        Assert.AreEqual(2, ui.Text.ShapeCalls);
        Assert.AreEqual(4 * 7, text.Size.Width);

        text.TextSize = 20;
        ui.Settle();
        Assert.AreEqual(3, ui.Text.ShapeCalls);
        Assert.AreEqual(40, text.Size.Width);
    }

    [TestMethod]
    public void HiddenChildrenTakeNoSpaceAndNoGap()
    {
        var shown = new Signal<bool>(false);
        StackLayout a = Box(10, 10), hidden = Box(10, 50), c = Box(10, 10);
        ColumnLayout column = null!;
        using var ui = Harness.Open(() => Loose(column = Column(a, hidden.Visible(() => shown.Value), c).Gap(4)));
        Assert.AreEqual(24, column.Size.Height);
        Assert.AreEqual(14, c.Position.Y);

        shown.Value = true;
        ui.Settle();
        Assert.AreEqual(78, column.Size.Height);
        Assert.AreEqual(68, c.Position.Y);
    }

    [TestMethod]
    public void ShowAndForContentIsLaidOutByTheEnclosingContainer()
    {
        var items = new StateList<int> { 1, 2 };
        var flag = new Signal<bool>(true);
        ColumnLayout column = null!;
        using var ui = Harness.Open(() => Loose(column = Column(
            Box(10, 10),
            For(() => items, i => i, i => Box(10, i * 10)),
            Show(() => flag.Value, () => Box(10, 5)))));

        Assert.AreEqual(45, column.Size.Height, "The items and the shown box are children of the column for layout.");
        Node[] boxes = ui.All<StackLayout>().Skip(2).ToArray();
        Assert.AreEqual(10, boxes[0].Position.Y);
        Assert.AreEqual(20, boxes[1].Position.Y);
        Assert.AreEqual(40, boxes[2].Position.Y);

        items.Add(3);
        flag.Value = false;
        ui.Settle();
        Assert.AreEqual(70, column.Size.Height);
    }

    [TestMethod]
    public void AChangeInsideAFixedSizeNodeLaysOutOnlyThatSubtree()
    {
        TextNode inside = null!;
        CountingLayout root = null!, sibling = null!, boundary = null!;
        using var ui = Harness.Open(() => root = new CountingLayout(
            sibling = new CountingLayout(Text("sibling")),
            boundary = new CountingLayout(inside = Text("a")).Width(100).Height(40)));
        int rootArranges = root.Arranges, siblingArranges = sibling.Arranges, boundaryArranges = boundary.Arranges;

        inside.Content = "abc";
        ui.Settle();
        Assert.AreEqual(rootArranges, root.Arranges, "The change cannot alter the fixed-size node's size, so its parent is not laid out.");
        Assert.AreEqual(siblingArranges, sibling.Arranges);
        Assert.AreEqual(boundaryArranges + 1, boundary.Arranges);
        Assert.AreEqual(21, inside.Size.Width);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ARowAlignedByBaselineLinesUpFirstLinesAndCentresTheRestOnTheLetters(bool mirrored)
    {
        // The test text system: baseline at 0.8 of the size, the letters' middle 0.31 of the size above it.
        TextNode small = null!, large = null!, wrapped = null!;
        StackLayout padded = null!, cell = null!, atTop = null!;
        RowLayout row = null!;
        using var ui = Harness.Open(() => Loose(row = Row(
            small = Text("a"),
            large = Text("b").FontSize(20),
            padded = Stack(Text("c")).Padding(top: 4),
            cell = Box(16, 32),
            wrapped = Text("aa bb").Wrap().Width(30),
            atTop = Box(10, 20).AlignSelf(Align.Start)).AlignItems(Align.Baseline)), width: 300, height: 100);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        // The cell's centre goes on the middle of the tallest letters (20 px: 6.2 above the baseline), which puts the
        // shared baseline 16 + 6.2 down, rounded to the pixel: 22. Every first line sits on it, each baseline a whole
        // pixel down its text (a 14 px text's ascent of 11.2 is 11, a 20 px one's 16).
        Assert.AreEqual(0, cell.Position.Y, 1e-4f);
        Assert.AreEqual(22 - 11, small.Position.Y, 1e-4f);
        Assert.AreEqual(22 - 16, large.Position.Y, 1e-4f);
        Assert.AreEqual(22 - 4 - 11, padded.Position.Y, 1e-4f, "a stack forwards its text's line, below its padding");
        Assert.AreEqual(2, wrapped.LineCount);
        Assert.AreEqual(22 - 11, wrapped.Position.Y, 1e-4f, "a wrapped text aligns by its first line and grows downwards");
        Assert.AreEqual(0, atTop.Position.Y, "a child aligned otherwise is placed as before");
        Assert.AreEqual(11 + 28, row.Size.Height, 1e-4f, "as tall as the group: down to the wrapped text's last line");
        Assert.AreEqual(mirrored ? row.Size.Width - 7 : 0, small.Position.X, "the row flows from its start edge");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ARowTallerThanItsBaselineGroupCentresTheGroupAsAWhole(bool mirrored)
    {
        StackLayout fitIcon = null!, fixedIcon = null!, tallerIcon = null!, taller = null!;
        TextNode fitText = null!, fixedText = null!, tallerText = null!;
        RowLayout fit = null!, fixedRow = null!, tallerRow = null!;
        using var ui = Harness.Open(() => Column(
            fit = Row(fitIcon = Box(16, 16), fitText = Text("a")).AlignItems(Align.Baseline),
            fixedRow = Row(fixedIcon = Box(16, 16), fixedText = Text("a")).AlignItems(Align.Baseline).Height(41),
            tallerRow = Row(tallerIcon = Box(16, 16), tallerText = Text("a"), taller = Box(20, 40).AlignSelf(Align.Start))
                .AlignItems(Align.Baseline)).AlignItems(Align.Start), width: 300, height: 200);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        // As tall as the group, the row has it at the top: the icon's centre on the letters' middle (4.34 above the
        // 11 px baseline) puts the shared baseline at 12.34, rounded to 12, and the group's bottom at 16.
        Assert.AreEqual(16, fit.Size.Height);
        Assert.AreEqual(0, fitIcon.Position.Y);
        float iconToText = fitText.Position.Y - fitIcon.Position.Y;

        // A fixed height and a taller child both leave free space: half of it, rounded once, above the whole group.
        Assert.AreEqual(13, fixedIcon.Position.Y, "(41 - 16) / 2 = 12.5 rounds to 13");
        Assert.AreEqual(12, tallerIcon.Position.Y, "(40 - 16) / 2");
        Assert.AreEqual(0, taller.Position.Y, "a child aligned otherwise is placed as before");
        Assert.AreEqual(iconToText, fixedText.Position.Y - fixedIcon.Position.Y, "distances inside the group do not change");
        Assert.AreEqual(iconToText, tallerText.Position.Y - tallerIcon.Position.Y);
        Assert.AreEqual(tallerText.Position.Y + tallerText.FirstLine.Baseline, tallerRow.FirstLine.Baseline, "the row reports its text where it is placed");
        Assert.AreEqual(mirrored ? fixedRow.Size.Width - 16 : 0, fixedIcon.Position.X, "the row flows from its start edge");
    }

    [TestMethod]
    public void WithoutTextBaselineAlignedChildrenAreCentredOnEachOtherAtTheTop()
    {
        StackLayout cell = null!, dot = null!;
        ScrollViewNode scroller = null!;
        RowLayout row = null!;
        using var ui = Harness.Open(() => Loose(row = Row(
            cell = Box(20, 32),
            dot = Box(8, 8),
            scroller = ScrollView(Text("scrolls")).Width(40).Height(12)).AlignItems(Align.Baseline)), width: 300, height: 100);

        Assert.AreEqual(0, cell.Position.Y);
        Assert.AreEqual(12, dot.Position.Y);
        Assert.AreEqual(10, scroller.Position.Y, "a scrolling container has no line of its own: its text moves");
        Assert.AreEqual(32, row.Size.Height);
    }

    [TestMethod]
    public void ARowAlignedByBaselineFollowsAFontChangeInsideAFixedSizeChild()
    {
        TextNode inside = null!, beside = null!;
        StackLayout box = null!;
        using var ui = Harness.Open(() => Loose(Row(
            box = Stack(inside = Text("a")).Width(40).Height(40),
            beside = Text("b")).AlignItems(Align.Baseline)), width: 300, height: 100);
        Assert.AreEqual(0, beside.Position.Y);

        // The box's size cannot change, so it is a relayout boundary; its first line can, and the row read it.
        inside.FontSize(28);
        ui.Settle();
        Assert.AreEqual(0, box.Position.Y);
        Assert.AreEqual(22 - 11, beside.Position.Y, 1e-4f, "the baselines, a whole pixel down each text: 22.4 rounds to 22 and 11.2 to 11");

        inside.FontSize(14);
        ui.Settle();
        Assert.AreEqual(0, beside.Position.Y, 1e-4f, "the row read the line again and follows the next change too");
    }

    [TestMethod]
    public void AChangeThatResizesANodeLaysOutItsAncestorsButNotCleanSiblings()
    {
        TextNode inside = null!;
        CountingLayout root = null!, sibling = null!, changed = null!;
        using var ui = Harness.Open(() => Loose(root = new CountingLayout(
            sibling = new CountingLayout(Text("sibling")),
            changed = new CountingLayout(inside = Text("a")))));
        int rootArranges = root.Arranges, siblingArranges = sibling.Arranges;

        inside.Content = "abc";
        ui.Settle();
        Assert.AreEqual(rootArranges + 1, root.Arranges);
        Assert.AreEqual(siblingArranges, sibling.Arranges, "A clean child under unchanged constraints keeps its layout.");
        Assert.AreEqual(21, changed.Size.Width);
        Assert.AreEqual(49, root.Size.Width, "The root follows the wider of its children.");
    }

    /// <summary>A column that counts how often it is arranged.</summary>
    private sealed class CountingLayout : Fuju.Layout
    {
        public CountingLayout(params ReadOnlySpan<Node> children)
        {
            foreach (Node child in children)
                AddChild(child);
        }

        public int Arranges { get; private set; }

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Arranges++;
            float width = 0;
            float y = 0;
            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                Size size = child.Measure(constraints.Loosen() with { MaxHeight = float.PositiveInfinity });
                child.Place(0, y);
                y += size.Height;
                width = MathF.Max(width, size.Width);
            }

            return new Size(width, y);
        }
    }
}
