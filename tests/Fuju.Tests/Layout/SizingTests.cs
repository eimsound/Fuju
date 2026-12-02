using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class SizingTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static Harness Open(Func<Node> content, bool mirrored = false, float width = 300, float height = 100)
    {
        Harness ui = Harness.Open(content, width, height);
        if (mirrored)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        return ui;
    }

    [TestMethod]
    public void MinimumAndMaximumSizesLimitTheContentSize()
    {
        StackLayout small = Stack(Box(10, 10)).MinWidth(40).MinHeight(30);
        StackLayout large = Stack(Box(100, 100)).MaxWidth(60).MaxHeight(50);
        using var ui = Open(() => Stack(Row(small, large).AlignItems(Align.Start)));
        Assert.AreEqual(new Size(40, 30), small.Size);
        Assert.AreEqual(new Size(60, 50), large.Size);
    }

    [TestMethod]
    public void LimitsWinOverAFixedSizeAndTheParentWinsOverLimits()
    {
        StackLayout narrow = Box(50, 10).MinWidth(80);
        StackLayout wide = Box(200, 10).MaxWidth(120);
        StackLayout stretched = Stack().Height(10).MaxWidth(50);
        using var ui = Open(() => Column(Stack(narrow, wide).AlignItems(Align.Start), stretched).AlignItems(Align.Stretch));
        Assert.AreEqual(80, narrow.Size.Width, "A minimum wins over a smaller fixed width.");
        Assert.AreEqual(120, wide.Size.Width, "A maximum wins over a larger fixed width.");
        Assert.AreEqual(300, stretched.Size.Width, "Tight constraints from stretching win over a maximum.");
    }

    [TestMethod]
    public void AspectRatioTakesTheWidthAndDerivesTheHeight()
    {
        StackLayout box = Stack().AspectRatio(2);
        using var ui = Open(() => Column(box).AlignItems(Align.Stretch), width: 200, height: 300);
        Assert.AreEqual(new Size(200, 100), box.Size);
    }

    [TestMethod]
    public void AspectRatioUsesTheHeightWhenTheWidthIsUnbounded()
    {
        StackLayout box = Stack().AspectRatio(1.5f);
        using var ui = Open(() => Row(box).AlignItems(Align.Start), width: 300, height: 40);
        Assert.AreEqual(new Size(60, 40), box.Size, "In a row the width is unbounded and the height limited.");
    }

    [TestMethod]
    public void AspectRatioIsCorrectedToFitTheLimits()
    {
        StackLayout tall = Stack().AspectRatio(0.5f);
        StackLayout limited = Stack().AspectRatio(4).MinHeight(40);
        using var ui = Open(() => Stack(tall, Column(limited).AlignItems(Align.Stretch)), width: 100, height: 120);
        Assert.AreEqual(new Size(60, 120), tall.Size, "Too tall for the window, so the height limits it.");
        Assert.AreEqual(new Size(100, 40), limited.Size, "The ratio gives 25, below the minimum height.");
    }

    [TestMethod]
    public void AspectRatioFollowsAFixedWidth()
    {
        StackLayout box = Stack().Width(90).AspectRatio(3);
        using var ui = Open(() => Stack(box));
        Assert.AreEqual(new Size(90, 30), box.Size);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AlignSelfOverridesAColumnsAlignment(bool mirrored)
    {
        StackLayout start = Box(40, 10), end = Box(40, 10).AlignSelf(Align.End), stretch = Stack().Height(10).AlignSelf(Align.Stretch);
        using var ui = Open(() => Column(start, end, stretch).AlignItems(Align.Start), mirrored);
        Assert.AreEqual(mirrored ? 260 : 0, start.Position.X);
        Assert.AreEqual(mirrored ? 0 : 260, end.Position.X);
        Assert.AreEqual(300, stretch.Size.Width);
    }

    [TestMethod]
    public void AlignSelfInARowUsesTheVerticalAlignment()
    {
        StackLayout top = Box(10, 10), centred = Box(10, 10).AlignSelf(Align.Center), bottom = Box(10, 10).AlignSelf(Align.Start, Align.End);
        using var ui = Open(() => Row(top, centred, bottom), height: 50);
        Assert.AreEqual(0, top.Position.Y);
        Assert.AreEqual(20, centred.Position.Y);
        Assert.AreEqual(40, bottom.Position.Y);
    }

    [TestMethod]
    public void AlignSelfInAStackUsesBothAxes()
    {
        StackLayout corner = Box(10, 10).AlignSelf(Align.End, Align.Start), centre = Box(10, 10);
        using var ui = Open(() => Stack(corner, centre).AlignItems(Align.Center), width: 100, height: 50);
        Assert.AreEqual(new Point(90, 0), corner.Position);
        Assert.AreEqual(new Point(45, 20), centre.Position);
    }

    [TestMethod]
    [DataRow(false, 270f)]
    [DataRow(true, 0f)]
    public void ASpacerPushesTheRestToTheEnd(bool mirrored, float expectedX)
    {
        StackLayout first = Box(20, 10), last = Box(30, 10);
        SpacerNode spacer = null!;
        using var ui = Open(() => Row(first, spacer = Spacer(), last), mirrored);
        Assert.AreEqual(250, spacer.Size.Width);
        Assert.AreEqual(expectedX, last.Position.X);
    }

    [TestMethod]
    public void GrowingChildrenAreHeldAtTheirMaximum()
    {
        StackLayout capped = Stack().Grow().MaxWidth(50), rest = Stack().Grow();
        using var ui = Open(() => Row(capped, rest));
        Assert.AreEqual(50, capped.Size.Width);
        Assert.AreEqual(250, rest.Size.Width);
        Assert.AreEqual(50, rest.Position.X);
    }

    [TestMethod]
    public void GrowingChildrenAreHeldAtTheirMinimum()
    {
        StackLayout wide = Stack().Grow().MinWidth(200), other = Stack().Grow(), third = Stack().Grow();
        using var ui = Open(() => Row(wide, other, third));
        Assert.AreEqual(200, wide.Size.Width);
        Assert.AreEqual(50, other.Size.Width);
        Assert.AreEqual(50, third.Size.Width);
    }

    [TestMethod]
    public void AGrowingChildWithAFixedSizeKeepsIt()
    {
        StackLayout fixedChild = Stack().Width(40).Grow(), other = Stack().Grow();
        using var ui = Open(() => Column(Row(fixedChild, other)).AlignItems(Align.Stretch));
        Assert.AreEqual(40, fixedChild.Size.Width);
        Assert.AreEqual(260, other.Size.Width);
    }

    [TestMethod]
    public void FixedAndProportionalSizesAreConsistentInRowsAndColumns()
    {
        StackLayout fixedRow = Box(40, 10), growRow = Stack().Grow(2), growRow2 = Stack().Grow(1);
        StackLayout fixedCol = Box(10, 40), growCol = Stack().Grow(2), growCol2 = Stack().Grow(1);
        using var ui = Open(() => Row(Row(fixedRow, growRow, growRow2).Width(130), Column(fixedCol, growCol, growCol2).Height(100)), height: 100);
        Assert.AreEqual(60, growRow.Size.Width);
        Assert.AreEqual(30, growRow2.Size.Width);
        Assert.AreEqual(40, growCol.Size.Height);
        Assert.AreEqual(20, growCol2.Size.Height);
    }

    [TestMethod]
    public void ChangingALimitLaysOutTheParent()
    {
        StackLayout box = Stack().Grow();
        using var ui = Open(() => Row(box, Stack().Grow()));
        Assert.AreEqual(150, box.Size.Width);
        box.MaximumWidth = 100;
        ui.Settle();
        Assert.AreEqual(100, box.Size.Width);
        box.MaxWidth(() => 80);
        ui.Settle();
        Assert.AreEqual(80, box.Size.Width, "The generated tracked form applies the value.");
    }
}
