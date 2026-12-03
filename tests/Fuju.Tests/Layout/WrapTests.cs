using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class WrapTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void ChildrenWrapOntoNewLinesWithGaps()
    {
        StackLayout a = Box(40, 10), b = Box(40, 20), c = Box(40, 10), d = Box(90, 10);
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Column(wrap = Wrap(a, b, c, d).Gap(10, 5)).AlignItems(Align.Stretch), width: 100, height: 200);

        Assert.AreEqual(3, wrap.LineCount);
        Assert.AreEqual(new Point(0, 0), a.Position);
        Assert.AreEqual(new Point(50, 0), b.Position);
        Assert.AreEqual(new Point(0, 25), c.Position, "The first line is as thick as b.");
        Assert.AreEqual(new Point(0, 40), d.Position, "90 does not fit after c, so it starts a line.");
        Assert.AreEqual(new Size(100, 50), wrap.Size);
    }

    [TestMethod]
    public void AChildTooLongForAnyLineGetsALineOfItsOwn()
    {
        StackLayout wide = Box(150, 10), small = Box(10, 10);
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Stack(wrap = Wrap(small, wide, Box(10, 10))), width: 100, height: 200);
        Assert.AreEqual(3, wrap.LineCount);
        Assert.AreEqual(100, wide.Size.Width, "Measured with at most the container's width.");
    }

    [TestMethod]
    public void WithAnUnboundedAxisEverythingIsOnOneLine()
    {
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Row(wrap = Wrap(Box(80, 10), Box(80, 10), Box(80, 10))), width: 100, height: 50);
        Assert.AreEqual(1, wrap.LineCount);
        Assert.AreEqual(240, wrap.Size.Width);
    }

    [TestMethod]
    public void ChildrenAreAlignedAcrossTheirLine()
    {
        StackLayout small = Box(10, 10), tall = Box(10, 30), bottom = Box(10, 10).AlignSelf(Align.End);
        using var ui = Harness.Open(() => Stack(Wrap(small, tall, bottom).AlignItems(Align.Center)), width: 100, height: 100);
        Assert.AreEqual(10, small.Position.Y);
        Assert.AreEqual(0, tall.Position.Y);
        Assert.AreEqual(20, bottom.Position.Y);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EachLineAlignsItsChildrenByBaselineAndCentresTheGroupInATallerLine(bool mirrored)
    {
        StackLayout icon = null!, tall = null!, dot = null!;
        TextNode small = null!, large = null!;
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Stack(wrap = Wrap(
            icon = Box(16, 16),
            small = Text("a"),
            tall = Box(20, 40).AlignSelf(Align.Start),
            large = Text("b").FontSize(20),
            dot = Box(16, 16)).Gap(4, 6).AlignItems(Align.Baseline).Width(60)), width: 100, height: 100);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        Assert.AreEqual(2, wrap.LineCount);

        // The first line: the icon centred on the 14 px letters makes a group 16 high (as in a row), which the 40 px
        // child beside it, aligned otherwise, centres: 12 down.
        Assert.AreEqual(12, icon.Position.Y);
        Assert.AreEqual(12 + 1, small.Position.Y, 1e-4f, "the text's 11 px baseline on the group's 12");
        Assert.AreEqual(0, tall.Position.Y);

        // The second line is as thick as its own group, the 20 px text's baseline 16 down, the box on its letters.
        Assert.AreEqual(40 + 6, large.Position.Y, 1e-4f);
        Assert.AreEqual(40 + 6 + 2, dot.Position.Y, "16 - 6.2 - 8 = 1.8, to the pixel");
        Assert.AreEqual(40 + 6 + 20, wrap.Size.Height);
        Assert.AreEqual(mirrored ? 60 - 16 : 0, icon.Position.X, "the flow starts at the start edge");
    }

    [TestMethod]
    public void AVerticalFlowWrapsIntoColumns()
    {
        StackLayout a = Box(20, 40), b = Box(30, 40), c = Box(20, 40);
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Stack(wrap = Wrap(a, b, c).Orientation(Orientation.Vertical).Gap(5)), width: 200, height: 90);
        Assert.AreEqual(2, wrap.LineCount);
        Assert.AreEqual(new Point(0, 45), b.Position);
        Assert.AreEqual(new Point(35, 0), c.Position, "The first column is as wide as b.");
        Assert.AreEqual(new Size(55, 85), wrap.Size);
    }
}
