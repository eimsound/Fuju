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
    public void EachLineAlignsItsChildrenByBaselineAndCentresTheGroupInATallerLine()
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

        Assert.AreEqual(2, wrap.LineCount);

        // The first line: the icon centred on the 14 px letters makes a group 16 high (as in a row), which the 40 px
        // child beside it, aligned otherwise, centres: 12 down.
        Assert.AreEqual(12, icon.Position.Y, 1e-4f);
        Assert.AreEqual(12 + 12.34f - 11.2f, small.Position.Y, 1e-4f, "the text's baseline, 11.2 down it, on the group's");
        Assert.AreEqual(0, tall.Position.Y);

        // The second line is as thick as its own group, the 20 px text's baseline 16 down, the box on its letters.
        Assert.AreEqual(40 + 6, large.Position.Y, 1e-4f);
        Assert.AreEqual(40 + 6 + 1.8f, dot.Position.Y, 1e-4f, "16 - 6.2 - 8 = 1.8");
        Assert.AreEqual(40 + 6 + 20, wrap.Size.Height);
    }

    /// <summary>
    /// A container's width is its children's added up, and what they are given back is that width less the paddings and
    /// gaps: the same length by another sum, which float error must not take for less.
    /// </summary>
    [TestMethod]
    public void WhatIsGivenTheWidthItAskedForFitsInIt()
    {
        for (int i = 0; i < 200; i++)
        {
            float part = 0.1f + (i * 0.37f);
            TextNode text = null!;
            WrapLayout wrap = null!;
            using var ui = Harness.Open(() => Stack(Column(
                Column(Column(text = Text("aa bb cc").FontSize(9.1f + (i * 0.03f)).Wrap()).Padding(part, 0)).Padding(1.1f, 0).AlignSelf(Align.Start),
                Row(wrap = Wrap(Box(part, 5), Box(7.7f, 5), Box(part * 1.3f, 5)).Gap(1.7f, 0)).Padding(part, 0).Width(part + 7.7f + (part * 1.3f) + 3.4f + (2 * part))
                    .AlignSelf(Align.Start)).AlignItems(Align.Start)).AlignItems(Align.Start), width: 1000, height: 200);
            float natural = wrap.Size.Width;
            Assert.AreEqual(1, text.LineCount, "text " + i);
            wrap.Width(natural);
            text.Width(text.Size.Width);
            ui.Settle();
            Assert.AreEqual(1, wrap.LineCount, "wrap " + i);
            Assert.AreEqual(1, text.LineCount, "text at its own width " + i);
        }
    }
}
