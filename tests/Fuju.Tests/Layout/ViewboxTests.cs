using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Tests.Controls;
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
        Assert.AreEqual(new Point(0, 12.5f), child.Position);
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
    public void UnboundedBothAxesKeepsNaturalSize()
    {
        StackLayout child = Box(80, 40);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(() => ScrollView(vb = Viewbox(child), ScrollAxes.Both), width: 400, height: 400);

        Assert.AreEqual(1f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Size(80, 40), vb.Size);
    }

    [TestMethod]
    public void PaddingAndRightToLeftAlignmentMirror()
    {
        StackLayout child = Box(50, 50);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(
            () => Stack(vb = Viewbox(child).AlignItems(Align.Start, Align.End).Padding(10).Width(220).Height(120)),
            width: 300, height: 300);

        // Content box is 200x100; uniform scale is min(200/50, 100/50) = 2 -> scaled child is 100x100.
        Assert.AreEqual(2f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Point(10, 10), child.Position, "Start in LTR is at left padding.");

        vb.FixedWidth = 220;
        vb.FixedHeight = 220; // Content box is 200x200; child scaled? 4x -> 200x200, use child 50x25 instead for slack.
        vb.Child = child = Box(50, 25);
        ui.Settle();
        // Content box is 200x200, scale = 4 -> scaled child is 200x100.
        Assert.AreEqual(new Point(10, 110), child.Position, "End vertically sits at bottom.");

        vb.FixedHeight = 120; // Content box 200x100, scale = 4 -> 200x100; shrink child to 25x25 -> scale = 4 -> 100x100.
        vb.Child = child = Box(25, 25);
        ui.Settle();
        // Content box 200x100, scaled child 100x100, Start -> left 10.
        Assert.AreEqual(new Point(10, 10), child.Position);

        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(new Point(110, 10), child.Position, "Start in RTL sits at right edge of content box.");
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

    [TestMethod]
    public void UniformToFillClipsPaintingAndHitTesting()
    {
        int clicks = 0;
        Color red = Color.Rgb(220, 40, 40);
        Color white = Color.Rgb(255, 255, 255);
        StackLayout button = Box(100, 100).Background(red).Clickable(() => clicks++);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(
            () => Column(vb = Viewbox(button).Stretch(Stretch.UniformToFill).Width(200).Height(50))
                .AlignItems(Align.Start).Background(white),
            width: 300, height: 300);

        Assert.AreEqual(2f, vb.AppliedScale, 0.001f);
        Assert.AreEqual(new Size(200, 50), vb.Size);
        Assert.AreEqual(new Point(0, -75), button.Position);
        Assert.IsGreaterThan(0, ui.Scene.Clips.Length, "UniformToFill clips overflow");
        ControlTestSupport.AssertSameAsFullRepaint(ui, "UniformToFill clipped at 2x");

        Fuju.Testing.Image capture = ui.Renderer.Capture();
        Assert.AreEqual(Pixel.Of(red), capture[100, 25], "inside clipped bounds is painted");
        Assert.AreEqual(Pixel.Of(white), capture[100, 60], "below clipped bounds stays background");

        ui.Window.Click(100, 25);
        ui.Settle();
        Assert.AreEqual(1, clicks);
        Assert.AreSame(button, ui.Host.HitTest(new Point(100, 25)));
        ui.Window.Click(100, 60);
        ui.Settle();
        Assert.AreEqual(1, clicks);
        Assert.AreNotSame(button, ui.Host.HitTest(new Point(100, 60)));
    }

    [TestMethod]
    public void ShowChildScalesAndUpdatesWhenShown()
    {
        var shown = new Signal<bool>(false);
        ViewboxNode vb = null!;
        using var ui = Harness.Open(
            () => Stack(vb = Viewbox(Show(() => shown.Value, () => Box(50, 25))).Width(200).Height(200)),
            width: 300, height: 300);

        Assert.AreEqual(1f, vb.AppliedScale, 0.001f);

        shown.Value = true;
        ui.Settle();
        Assert.AreEqual(4f, vb.AppliedScale, 0.001f);
    }

    [TestMethod]
    public void ScaleChangeMatchesFullRepaintAndIdleFramesAllocateNothing()
    {
        StackLayout child = Box(100, 50).Background(Color.Hex(0x0078D4));
        ViewboxNode vb = null!;
        using var ui = Harness.Open(() => Stack(vb = Viewbox(child).Width(200).Height(100)), width: 400, height: 400);

        Assert.AreEqual(2f, vb.AppliedScale, 0.001f);
        ControlTestSupport.AssertSameAsFullRepaint(ui, "scaled 2x");

        vb.FixedWidth = 100;
        vb.FixedHeight = 50;
        ui.Settle();
        Assert.AreEqual(1f, vb.AppliedScale, 0.001f);
        ControlTestSupport.AssertSameAsFullRepaint(ui, "returned to 1x");

        long bytes = ControlTestSupport.Allocations(() =>
        {
            vb.FixedWidth = 200;
            vb.FixedHeight = 100;
            ui.Settle();
            vb.FixedWidth = 100;
            vb.FixedHeight = 50;
            ui.Settle();
        });
        Assert.AreEqual(0, bytes);
    }
}
