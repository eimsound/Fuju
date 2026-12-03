using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class RelativePanelTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void SiblingAdjacencyAndAlignmentWithColumnAndRowSpacing()
    {
        StackLayout anchor = Box(80, 40).AlignHorizontalCenterWithPanel().AlignVerticalCenterWithPanel();
        StackLayout left = Box(30, 20).StartOf(anchor).AlignTopWith(anchor);
        StackLayout right = Box(30, 20).EndOf(anchor).AlignBottomWith(anchor);
        StackLayout above = Box(40, 20).Above(anchor).AlignStartWith(anchor);
        StackLayout below = Box(40, 20).Below(anchor).AlignEndWith(anchor);
        StackLayout hMatch = Box(20, 10).Below(below).AlignHorizontalCenterWith(anchor);
        StackLayout vMatch = Box(10, 20).EndOf(right).AlignVerticalCenterWith(anchor);

        using var ui = Harness.Open(
            () => RelativePanel(anchor, left, right, above, below, hMatch, vMatch).Gap(10, 6),
            width: 400, height: 300);

        // Anchor at (160, 130)..(240, 170), center (200, 150).
        Assert.AreEqual(new Point(160, 130), anchor.Position);
        Assert.AreEqual(new Point(120, 130), left.Position);
        Assert.AreEqual(new Point(250, 150), right.Position);
        Assert.AreEqual(new Point(160, 104), above.Position);
        Assert.AreEqual(new Point(200, 176), below.Position);
        Assert.AreEqual(new Point(190, 202), hMatch.Position);
        Assert.AreEqual(new Point(290, 140), vMatch.Position);
    }

    [TestMethod]
    public void BothEdgesConstrainedStretchesFlexibleChildAndCentresFixedOrNonStretchChild()
    {
        StackLayout left = Box(50, 30).AlignStartWithPanel().AlignTopWithPanel();
        StackLayout right = Box(60, 30).AlignEndWithPanel().AlignTopWithPanel();
        StackLayout stretched = Stack().Height(20).EndOf(left).StartOf(right).AlignTopWithPanel();
        StackLayout fixedCentered = Box(40, 20).EndOf(left).StartOf(right).Below(stretched);
        StackLayout selfStart = Box(40, 20).EndOf(left).StartOf(right).Below(fixedCentered).AlignSelf(Align.Start);

        using var ui = Harness.Open(
            () => RelativePanel(left, right, stretched, fixedCentered, selfStart).Gap(10, 5),
            width: 300, height: 200);

        // Slot between left (0..50) + 10 and right (240..300) - 10 is [60, 230], width 170.
        Assert.AreEqual(new Point(60, 0), stretched.Position);
        Assert.AreEqual(new Size(170, 20), stretched.Size);

        Assert.AreEqual(new Point(60 + (170 - 40) / 2f, 25), fixedCentered.Position);
        Assert.AreEqual(new Size(40, 20), fixedCentered.Size);

        Assert.AreEqual(new Point(60, 50), selfStart.Position);
    }

    [TestMethod]
    public void HiddenSiblingsAreIgnoredGracefully()
    {
        var showAnchor = new Signal<bool>(false);
        StackLayout anchor = Box(80, 30).AlignStartWithPanel();
        StackLayout follower = Box(40, 20).EndOf(anchor);

        using var ui = Harness.Open(
            () => RelativePanel(Show(() => showAnchor.Value, () => anchor), follower).ColumnGap(12),
            width: 300, height: 100);

        Assert.AreEqual(0f, follower.Position.X, "Hidden sibling dependency is treated as unset.");

        showAnchor.Value = true;
        ui.Settle();
        Assert.AreEqual(92f, follower.Position.X);
    }
}
