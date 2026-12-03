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

}
