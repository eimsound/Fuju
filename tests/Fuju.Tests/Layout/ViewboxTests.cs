using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

[TestClass]
public sealed class ViewboxTests
{
    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void UniformScalesDownAndUpKeepingAspectRatio()
    {
        StackLayout child = Box(100, 50);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(() => Stack(vb = Viewbox(child).Width(100).Height(100)), width: 500, height: 300);

        Assert.AreEqual(1f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Size(100, 100), vb.Size);
        Assert.AreEqual(new Size(100, 50), child.Size, "Child keeps its natural layout size.");
        Assert.AreEqual(new Point(0, 25), child.Position, "Centred vertically.");

        vb.FixedWidth = 400;
        vb.FixedHeight = 100;
        ui.Settle();
        Assert.AreEqual(2f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Point(100, 0), child.Position, "Centred horizontally.");

        vb.FixedWidth = 50;
        vb.FixedHeight = 50;
        ui.Settle();
        Assert.AreEqual(0.5f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Point(0, 13), child.Position, "12.5 down, rounded to the pixel (halfway goes down)");
    }

    [TestMethod]
    public void StretchNoneAndRejectingFill()
    {
        StackLayout child = Box(100, 50);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(() => Stack(vb = Viewbox(child).Stretch(Stretch.None).Width(200).Height(200)), width: 300, height: 300);

        Assert.AreEqual(1f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Point(50, 75), child.Position);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => vb.StretchMode = Stretch.Fill);
    }

    [TestMethod]
    public void StretchDirectionsConstrainScaling()
    {
        StackLayout child = Box(100, 50);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(() => Stack(vb = Viewbox(child).StretchDirection(StretchDirection.UpOnly).Width(50).Height(50)), width: 300, height: 300);

        Assert.AreEqual(1f, vb.AppliedScale, 0.001f, "UpOnly refuses to shrink below natural size.");
        vb.StretchDirectionMode = StretchDirection.DownOnly;
        vb.FixedWidth = 400;
        vb.FixedHeight = 400;
        ui.Settle();
        Assert.AreEqual(1f, vb.AppliedScale, 0.001f, "DownOnly refuses to grow above natural size.");

        vb.FixedWidth = 50;
        vb.FixedHeight = 50;
        ui.Settle();
        Assert.AreEqual(0.5f, vb.AppliedScale, 0.001f);
    }

    [TestMethod]
    public void SingleAxisBoundedAndUnboundedAndZeroSizedChild()
    {
        StackLayout child = Box(100, 50);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(() => Column(vb = Viewbox(child).Width(200)), width: 400, height: 400);

        Assert.AreEqual(2f, vb.AppliedScale, 0.001f, "Column leaves height unbounded, so width bounds scale.");
        Assert.AreEqual(new Size(200, 100), vb.Size);

        vb.Child = Box(0, 0);
        ui.Settle();
        Assert.AreEqual(1f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Size(200, 0), vb.Size);
    }

    [TestMethod]
    public void HitTestingPointerTrackingBoundsAndAccessibilityReflectScale()
    {
        int clicks = 0;
        Point localOnPress = default;
        StackLayout button = Stack()
            .Width(50).Height(20)
            .Clickable(() => clicks++)
            .OnPointerPressed(e => localOnPress = e.Position);
        StackLayout content = Stack(button).Padding(10, 5).Width(100).Height(50);
        ViewboxNode vb = null!;

        using var ui = Harness.Open(
            () => Row(vb = Viewbox(content).Width(200).Height(100)).Padding(20),
            width: 400, height: 300);

        Assert.AreEqual(2f, vb.AppliedScale, 0.001f);

        // Button's unscaled position inside content is (10, 5), size (50, 20).
        // Scaled 2x inside Viewbox at (20, 20): window rect is (20 + 20, 20 + 10, 100, 40) = (40, 30, 100, 40).
        Rect expectedBounds = new(40, 30, 100, 40);
        Assert.AreEqual(expectedBounds, button.BoundsInWindow);

        // Click near the bottom-right inside the scaled button (120, 60): local unscaled is ((120-40)/2, (60-30)/2) = (40, 15).
        ui.Window.Move(120, 60);
        ui.Window.Down(120, 60);
        ui.Window.Up(120, 60);
        ui.Settle();
        Assert.AreEqual(1, clicks);
        Assert.AreEqual(40f, localOnPress.X, 0.01f);
        Assert.AreEqual(15f, localOnPress.Y, 0.01f);

        // Accessibility semantic tree reports the scaled window rectangle.
        SemanticTree tree = ui.Host.Semantics!;
        tree.Activate();
        ui.Settle();
        SemanticRecord? found = FindSemanticButton(tree.Root!);

        Assert.IsNotNull(found);
        Assert.AreEqual(expectedBounds.X, found.X, 0.01f);
        Assert.AreEqual(expectedBounds.Y, found.Y, 0.01f);
        Assert.AreEqual(2f, found.Scale, 0.01f);
        Assert.AreEqual(50f, found.Width, 0.01f);
        Assert.AreEqual(20f, found.Height, 0.01f);
    }

    [TestMethod]
    public void ScrollingANodeIntoViewGoesThroughTheScale()
    {
        // The Viewbox shows its 100 by 50 content at twice its size, 300 down a scroll 200 high: the button, at
        // (10, 5, 50, 20) in the content, is at 310 to 350 in the scrolled content, not at 305 to 325.
        StackLayout button = Stack().Width(50).Height(20).Clickable(() => { });
        ScrollViewNode scroll = null!;
        using var ui = Harness.Open(
            () => Column(scroll = ScrollView(Column(Box(200, 300), Viewbox(Stack(button).Padding(10, 5).Width(100).Height(50)).Width(200).Height(100)).AlignItems(Align.Start)).Height(200)),
            width: 400, height: 300);

        Scroller.BringIntoView(button);
        ui.Settle();
        Assert.AreEqual(150f, scroll.ScrollOffset.Y, 0.01f, "the scaled button's bottom edge at the viewport's");
        Assert.AreEqual(new Rect(20, 160, 100, 40), button.BoundsInWindow);
    }

    private static SemanticRecord? FindSemanticButton(SemanticRecord record)
    {
        if (record.Properties.Role == SemanticRole.Button)
            return record;
        for (int i = 0; i < record.ChildCount; i++)
        {
            if (FindSemanticButton(record.Children[i]) is { } inside)
                return inside;
        }

        return null;
    }
}
