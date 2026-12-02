using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class AbsoluteLayoutTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void StartTopEndBottomAtAndNegativeCoordinatesPlaceChildren()
    {
        StackLayout a = Box(40, 20).Start(15).Top(25);
        StackLayout b = Box(50, 30).End(10).Bottom(20);
        StackLayout c = Box(30, 15).At(-12, 80);
        StackLayout d = Box(25, 25).At(new Point(90, 60));
        StackLayout unset = Box(20, 10);

        using var ui = Harness.Open(
            () => Absolute(a, b, c, d, unset),
            width: 300, height: 200);

        Assert.AreEqual(new Point(15, 25), a.Position);
        Assert.AreEqual(new Point(240, 150), b.Position);
        Assert.AreEqual(new Point(-12, 80), c.Position);
        Assert.AreEqual(new Point(90, 60), d.Position);
        Assert.AreEqual(new Point(0, 0), unset.Position);
    }

    [TestMethod]
    public void OpposingEdgesStretchFlexibleChildAndKeepFixedSizeChild()
    {
        StackLayout stretched = Stack().Start(20).End(30).Top(10).Bottom(40);
        StackLayout fixedBox = Box(60, 25).Start(20).End(30).Top(10).Bottom(40);

        using var ui = Harness.Open(
            () => Absolute(stretched, fixedBox),
            width: 300, height: 200);

        Assert.AreEqual(new Point(20, 10), stretched.Position);
        Assert.AreEqual(new Size(250, 150), stretched.Size);

        Assert.AreEqual(new Point(20, 10), fixedBox.Position);
        Assert.AreEqual(new Size(60, 25), fixedBox.Size);
    }

    [TestMethod]
    public void UnboundedContainerSizesToChildrenIncludingEndAndBottomOffsets()
    {
        StackLayout a = Box(40, 20).Start(30).Top(10);
        StackLayout b = Box(50, 30).Start(100).End(20).Bottom(15);
        AbsoluteLayout canvas = null!;

        using var ui = Harness.Open(
            () => Row(canvas = Absolute(a, b)),
            width: 400, height: 300);

        // Max width: 100 + 50 + 20 = 170; Max height: 30 + 15 = 45.
        Assert.AreEqual(new Size(170, 45), canvas.Size);
        Assert.AreEqual(new Point(30, 10), a.Position);
        Assert.AreEqual(new Point(100, 0), b.Position);
    }

    [TestMethod]
    public void RightToLeftMirrorsStartAndEndPlacement()
    {
        StackLayout a = Box(40, 20).Start(15).Top(10);
        StackLayout b = Box(50, 20).End(25).Top(50);

        using var ui = Harness.Open(
            () => Absolute(a, b).Direction(LayoutDirection.RightToLeft),
            width: 300, height: 200);

        Assert.AreEqual(new Point(245, 10), a.Position);
        Assert.AreEqual(new Point(25, 50), b.Position);
    }

    [TestMethod]
    public void ZIndexControlsPaintAndHitTestOrderPreservingEqualZTreeOrder()
    {
        string? clicked = null;
        Color red = Color.Hex(0xFF0000);
        Color blue = Color.Hex(0x0000FF);
        Color green = Color.Hex(0x00FF00);
        StackLayout back = Box(80, 80).At(20, 20).Background(red).ZIndex(10);
        StackLayout front = Box(80, 80).At(20, 20).Background(blue).ZIndex(10);
        StackLayout topmost = Box(80, 80).At(20, 20).Background(green).ZIndex(20);
        back.Clickable(() => clicked = "back");
        front.Clickable(() => clicked = "front");
        topmost.Clickable(() => clicked = "topmost");

        using var ui = Harness.Open(
            () => Absolute(topmost, back, front),
            width: 200, height: 200);

        int redIdx = -1, blueIdx = -1, greenIdx = -1;
        for (int i = 0; i < ui.Scene.Quads.Length; i++)
        {
            Color bg = ui.Scene.Quads[i].Background;
            if (bg == red) redIdx = i;
            else if (bg == blue) blueIdx = i;
            else if (bg == green) greenIdx = i;
        }

        Assert.IsGreaterThanOrEqualTo(0, redIdx);
        Assert.IsLessThan(blueIdx, redIdx, "Equal ZIndex preserves tree order: back before front.");
        Assert.IsLessThan(greenIdx, blueIdx, "Higher ZIndex draws last.");

        ui.Window.Click(50, 50);
        Assert.AreEqual("topmost", clicked);

        // Moving back above topmost updates both paint and hit-testing.
        back.AbsoluteZIndex = 30;
        ui.Settle();
        AssertSameAsFullRepaint(ui, "zindex-changed");

        ui.Window.Click(50, 50);
        Assert.AreEqual("back", clicked);
    }

    [TestMethod]
    public void ReactiveModifiersMoveChildAndSteadyFramesAllocateNothing()
    {
        var x = new Signal<float>(10f);
        var z = new Signal<int>(0);
        StackLayout moved = null!;
        StackLayout other = null!;

        using var ui = Harness.Open(() => Absolute(
            moved = Box(40, 20).Start(() => x.Value).Top(10).ZIndex(() => z.Value),
            other = Box(40, 20).At(100, 100)),
            width: 300, height: 200);

        Assert.AreEqual(10f, moved.Position.X);

        void Round()
        {
            x.Value = x.Value == 10f ? 60f : 10f;
            z.Value = z.Value == 0 ? 5 : 0;
            ui.Settle();
        }

        long bytes = Allocations(Round);
        Assert.AreEqual(0, bytes);
    }
}
