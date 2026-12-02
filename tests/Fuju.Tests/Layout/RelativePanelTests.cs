using Fuju.Tests.Controls;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class RelativePanelTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void AllSixPanelAlignmentsPlaceChildrenAtPanelEdgesAndCentres()
    {
        StackLayout startTop = Box(40, 20).AlignStartWithPanel().AlignTopWithPanel();
        StackLayout endBottom = Box(50, 30).AlignEndWithPanel().AlignBottomWithPanel();
        StackLayout centered = Box(60, 40).AlignHorizontalCenterWithPanel().AlignVerticalCenterWithPanel();

        using var ui = Harness.Open(
            () => RelativePanel(startTop, endBottom, centered),
            width: 300, height: 200);

        Assert.AreEqual(new Point(0, 0), startTop.Position);
        Assert.AreEqual(new Point(250, 170), endBottom.Position);
        Assert.AreEqual(new Point(120, 80), centered.Position);
    }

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
    public void PrecedenceFavoursPanelEdgesOverSiblingEdgesOverAdjacencyOverCentre()
    {
        StackLayout a = Box(60, 40).AlignStartWithPanel().AlignTopWithPanel();
        StackLayout b = Box(40, 20).AlignStartWithPanel().AlignStartWith(a).EndOf(a).AlignHorizontalCenterWithPanel();
        StackLayout c = Box(40, 20).AlignStartWith(a).EndOf(a).AlignHorizontalCenterWithPanel();
        StackLayout d = Box(40, 20).EndOf(a).AlignHorizontalCenterWithPanel();

        using var ui = Harness.Open(
            () => RelativePanel(a, b, c, d).ColumnGap(10),
            width: 300, height: 100);

        Assert.AreEqual(0f, b.Position.X, "Panel alignment beats sibling alignment, adjacency, and centre.");
        Assert.AreEqual(0f, c.Position.X, "Sibling alignment beats adjacency and centre.");
        Assert.AreEqual(70f, d.Position.X, "Adjacency beats centre.");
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
    public void UnboundedPanelSizesToIntrinsicContentIncludingEndAnchoredChains()
    {
        StackLayout endItem = Box(80, 30).AlignEndWithPanel().AlignBottomWithPanel();
        StackLayout beforeEnd = Box(50, 20).StartOf(endItem).AlignTopWith(endItem);
        StackLayout aboveEnd = Box(40, 25).Above(endItem).AlignEndWithPanel();
        RelativePanelLayout panel = null!;

        using var ui = Harness.Open(
            () => Row(panel = RelativePanel(endItem, beforeEnd, aboveEnd).Gap(10, 5)),
            width: 500, height: 400);

        // Width needed: 50 + 10 + 80 = 140; Height needed: 25 + 5 + 30 = 60.
        Assert.AreEqual(new Size(140, 60), panel.Size);
        Assert.AreEqual(new Point(60, 30), endItem.Position);
        Assert.AreEqual(new Point(0, 30), beforeEnd.Position);
        Assert.AreEqual(new Point(100, 0), aboveEnd.Position);
    }

    [TestMethod]
    public void CircularAndSelfDependenciesThrowInvalidOperationException()
    {
        StackLayout a = Box(20, 20);
        StackLayout b = Box(20, 20);
        a.EndOf(b);
        b.Below(a);

        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var ui = Harness.Open(() => RelativePanel(a, b));
        });

        StackLayout self = Box(20, 20);
        self.EndOf(self);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var ui = Harness.Open(() => RelativePanel(self));
        });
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

    [TestMethod]
    public void RightToLeftMirrorsStartEndAndAdjacency()
    {
        StackLayout a = Box(60, 20).AlignStartWithPanel();
        StackLayout b = Box(40, 20).EndOf(a);
        StackLayout c = Box(30, 20).AlignEndWithPanel();

        using var ui = Harness.Open(
            () => RelativePanel(a, b, c).ColumnGap(10),
            width: 300, height: 100);

        Assert.AreEqual(0f, a.Position.X);
        Assert.AreEqual(70f, b.Position.X);
        Assert.AreEqual(270f, c.Position.X);

        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(240f, a.Position.X, "Start edge is now on the right.");
        Assert.AreEqual(190f, b.Position.X, "EndOf(a) is now to the left of a.");
        Assert.AreEqual(0f, c.Position.X, "End edge is now on the left.");
    }

    [TestMethod]
    public void RetainedPaintAndSteadyFramesAllocateNothing()
    {
        StackLayout a = Box(60, 20).Background(Color.Hex(0x0078D4)).AlignStartWithPanel();
        StackLayout b = Box(60, 20).Background(Color.Hex(0x107C10)).EndOf(a);
        RelativePanelLayout panel = null!;

        using var ui = Harness.Open(
            () => panel = RelativePanel(a, b).ColumnGap(8),
            width: 300, height: 100);

        ControlTestSupport.AssertSameAsFullRepaint(ui, "initial relative panel");

        panel.ColumnSpacing = 24;
        ui.Settle();
        ControlTestSupport.AssertSameAsFullRepaint(ui, "after column spacing changed");

        long bytes = ControlTestSupport.Allocations(() =>
        {
            panel.ColumnSpacing = panel.ColumnSpacing == 24 ? 12 : 24;
            ui.Settle();
        });
        Assert.AreEqual(0, bytes);
    }
}
