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
}
