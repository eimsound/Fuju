using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class AbsoluteLayoutTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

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
}
