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
    public void RowGivesFreeSpaceToGrowingChildrenInProportion()
    {
        StackLayout natural = Stack(Box(50, 20)).Grow();
        RowLayout a = Row(natural);
        StackLayout grow1 = Stack().Grow(1), grow3 = Stack().Grow(3), b = Box(30, 10);
        RowLayout row = null!;
        using var ui = Harness.Open(() => row = Row(a, grow1, grow3, b).Gap(10), width: 300, height: 100);

        // 300 wide, minus 80 of fixed children and 30 of gaps, leaves 190: a quarter and three quarters, on whole pixels
        // that still add up to it (the quarter's 47.5 rounds up, and the rest is the remainder).
        Assert.AreEqual(new Size(300, 100), row.Size);
        Assert.AreEqual(50, natural.Size.Width, "The nested row is unbounded, so its growing child keeps its natural width.");
        Assert.AreEqual(new Rect(60, 0, 48, 0), grow1.Bounds);
        Assert.AreEqual(new Rect(118, 0, 142, 0), grow3.Bounds);
        Assert.AreEqual(270, b.Position.X);
    }

    [TestMethod]
    public void AChildOfFixedSizeAlongTheAxisDoesNotMakeItsContainerFillIt()
    {
        StackLayout divider = Box(40, 1).Grow();
        ColumnLayout column = null!;
        using var ui = Harness.Open(() => Loose(column = Column(Box(40, 20), divider, Box(40, 30)).MaxHeight(200)), width: 300, height: 400);

        // The divider has a grow factor and one height: it cannot take the 149 the column could still be given.
        Assert.AreEqual(1, divider.Size.Height);
        Assert.AreEqual(51, column.Size.Height);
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
    public void ARowAlignedByBaselineLinesUpFirstLinesAndCentresTheRestOnTheLetters()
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
    }

    [TestMethod]
    public void ARowTallerThanItsBaselineGroupCentresTheGroupAsAWhole()
    {
        StackLayout fitIcon = null!, fixedIcon = null!, tallerIcon = null!, taller = null!;
        TextNode fitText = null!, fixedText = null!, tallerText = null!;
        RowLayout fit = null!, tallerRow = null!;
        using var ui = Harness.Open(() => Column(
            fit = Row(fitIcon = Box(16, 16), fitText = Text("a")).AlignItems(Align.Baseline),
            Row(fixedIcon = Box(16, 16), fixedText = Text("a")).AlignItems(Align.Baseline).Height(41),
            tallerRow = Row(tallerIcon = Box(16, 16), tallerText = Text("a"), taller = Box(20, 40).AlignSelf(Align.Start))
                .AlignItems(Align.Baseline)).AlignItems(Align.Start), width: 300, height: 200);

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
    }

    [TestMethod]
    public void AChildAlignedByItsLastLineSharesTheBaselineOfTheFirstLinesBesideIt()
    {
        TextNode lines = null!, total = null!, inGrid = null!, gridTotal = null!, inWrap = null!, wrapTotal = null!;
        StackLayout padded = null!, icon = null!, inColumn = null!;
        ScrollViewNode scroller = null!;
        TextEditorNode area = null!, tall = null!, field = null!;
        RowLayout row = null!;
        using var ui = Harness.Open(() => Column(
            row = Row(
                padded = Stack(lines = Text("a\nb\nc")).Padding(top: 4, bottom: 6).AlignSelf(Align.LastBaseline),
                total = Text("3").FontSize(20),
                icon = Box(10, 10)).AlignItems(Align.Baseline),
            Grid([GridTrack.Auto, GridTrack.Auto], inGrid = Text("a\nb").AlignSelf(Align.Start, Align.LastBaseline), gridTotal = Text("2").FontSize(20).Cell(1, 0))
                .AlignItems(Align.Start, Align.Baseline),
            Wrap(inWrap = Text("a\nb"), wrapTotal = Text("2").FontSize(20)).AlignItems(Align.LastBaseline),
            Column(inColumn = Box(10, 10).AlignSelf(Align.LastBaseline)).Width(100),
            scroller = ScrollView(Text("x")).Height(20),
            area = TextArea("a\nb").Height(100),
            tall = TextArea("a\nb\nc\nd\ne\nf").Height(50),
            field = TextField("a")), 400, 700);

        // Lines of 14 px text are 14 high with the baseline 11 down.
        Assert.AreEqual(4 + 11, padded.FirstLine.Baseline);
        Assert.AreEqual(4 + 28 + 11, padded.LastLine.Baseline);
        Assert.AreEqual(lines.LastLine.LetterMiddle, padded.LastLine.LetterMiddle);
        float shared = padded.Position.Y + padded.LastLine.Baseline;
        Assert.AreEqual(shared, total.Position.Y + total.FirstLine.Baseline);
        Assert.IsGreaterThan(icon.Position.Y, shared);
        Assert.AreEqual(4 + 42 + 6, row.Size.Height, "as tall as the padded text, which reaches lowest");
        Assert.AreEqual(inGrid.Position.Y + inGrid.LastLine.Baseline, gridTotal.Position.Y + gridTotal.FirstLine.Baseline);
        Assert.AreEqual(inWrap.Position.Y + inWrap.LastLine.Baseline, wrapTotal.Position.Y + wrapTotal.LastLine.Baseline);
        Assert.AreEqual(90, inColumn.Position.X, "across a column it is End");
        Assert.IsTrue(scroller.LastLine.IsNone);
        Assert.AreEqual(area.FirstLine.Baseline + 14, area.LastLine.Baseline, "the text is all in view");
        Assert.IsTrue(tall.LastLine.IsNone, "it scrolls");
        Assert.AreEqual(field.FirstLine, field.LastLine);

        // One line more: the row is laid out again, though the text is in a box of its own.
        lines.Content = "a\nb\nc\nd";
        ui.Settle();
        Assert.AreEqual(4 + 42 + 11, padded.LastLine.Baseline);
        Assert.AreEqual(padded.Position.Y + padded.LastLine.Baseline, total.Position.Y + total.FirstLine.Baseline);
        lines.MaxLines(2);
        ui.Settle();
        Assert.AreEqual(4 + 14 + 11, padded.LastLine.Baseline, "the last line shown");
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

        inside.Content = "abcdefgh";
        ui.Settle();
        Assert.AreEqual(rootArranges + 1, root.Arranges);
        Assert.AreEqual(siblingArranges, sibling.Arranges, "A clean child under unchanged constraints keeps its layout.");
        Assert.AreEqual(56, changed.Size.Width);
        Assert.AreEqual(56, root.Size.Width, "The root follows the wider of its children.");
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
