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
    [DataRow(Justify.Start, 0f, 30f)]
    [DataRow(Justify.Center, 20f, 50f)]
    [DataRow(Justify.End, 40f, 70f)]
    [DataRow(Justify.SpaceBetween, 0f, 70f)]
    public void EachLineIsJustified(Justify justify, float firstX, float secondX)
    {
        StackLayout a = Box(30, 10), b = Box(30, 10), c = Box(80, 10);
        using var ui = Harness.Open(() => Column(Wrap(a, b, c).Justify(justify)).AlignItems(Align.Stretch), width: 100, height: 100);
        Assert.AreEqual(firstX, a.Position.X);
        Assert.AreEqual(secondX, b.Position.X);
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
    public void AHorizontalFlowIsMirrored()
    {
        StackLayout a = Box(40, 10), b = Box(40, 10), c = Box(40, 10);
        using var ui = Harness.Open(() => Column(Wrap(a, b, c).Gap(10)).AlignItems(Align.Stretch), width: 100, height: 100);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(60, a.Position.X);
        Assert.AreEqual(10, b.Position.X);
        Assert.AreEqual(new Point(60, 20), c.Position);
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

    [TestMethod]
    public void AddingAChildLaysTheContainerOutAgain()
    {
        var items = new StateList<int> { 1, 2 };
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Column(wrap = Wrap(For(() => items, i => i, i => Box(40, 10)))).AlignItems(Align.Stretch), width: 100, height: 100);
        Assert.AreEqual(1, wrap.LineCount);
        items.Add(3);
        ui.Settle();
        Assert.AreEqual(2, wrap.LineCount);
    }

    [TestMethod]
    public void VerticalRtlMirrorsColumnsAllocatesNothingOnRelayoutAndReplays()
    {
        var spacing = new Signal<float>(5);
        StackLayout a = Box(20, 40).Background(Color.Rgb(200, 0, 0));
        StackLayout b = Box(30, 40).Background(Color.Rgb(0, 200, 0));
        StackLayout c = Box(20, 40).Background(Color.Rgb(0, 0, 200));
        WrapLayout wrap = null!;
        using var ui = Harness.Open(() => Column(
            wrap = Wrap(a, b, c).Orientation(Orientation.Vertical).Gap(() => spacing.Value).Height(90).Width(100))
            .Direction(LayoutDirection.RightToLeft), width: 120, height: 100);

        Assert.AreEqual(2, wrap.LineCount);
        // Column 1 width = max(20, 30) = 30 against right edge (100): b starts at 100 - 30 = 70, a starts at 100 - 20 = 80.
        Assert.AreEqual(80f, a.Position.X, 0.01f);
        Assert.AreEqual(70f, b.Position.X, 0.01f);
        // Column 2 (width 20) sits left of column 1 with gap 5: x = 100 - 30 - 5 - 20 = 45.
        Assert.AreEqual(45f, c.Position.X, 0.01f);

        void Toggle(float v)
        {
            spacing.Value = v;
            ui.Settle();
        }

        Toggle(10);
        Toggle(5);
        Controls.ControlTestSupport.AssertSameAsFullRepaint(ui, "vertical rtl wrap");

        Toggle(10);
        Toggle(5);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Toggle(10);
        Toggle(5);
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
