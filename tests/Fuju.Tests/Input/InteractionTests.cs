using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Input;

[TestClass]
public sealed class InteractionTests
{
    private static readonly Color Normal = Color.Rgb(10, 10, 10);
    private static readonly Color Hovered = Color.Rgb(20, 20, 20);
    private static readonly Color Down = Color.Rgb(30, 30, 30);

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    [TestMethod]
    public void HitTestingFindsTheDeepestNodeInReversePaintOrder()
    {
        StackLayout back = Box(100, 100), front = Box(50, 50), inner = Box(10, 10);
        using var ui = Harness.Open(() => Stack(back, Stack(front, inner)));

        Assert.AreSame(inner, ui.Host.HitTest(new Point(5, 5)), "The later sibling is in front.");
        Assert.AreSame(front, ui.Host.HitTest(new Point(30, 30)));
        Assert.AreSame(back, ui.Host.HitTest(new Point(80, 80)));
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(300, 200)), "The root fills the window.");
        Assert.IsNull(ui.Host.HitTest(new Point(500, 5)));
    }

    [TestMethod]
    public void HiddenNodesAndContentOutsideClipsAreNotHit()
    {
        StackLayout overflow = Box(100, 20);
        StackLayout hidden = Box(100, 100).Visible(false);
        RowLayout clip = null!;
        using var ui = Harness.Open(() => Stack(clip = Row(overflow).Clip().Width(50).Height(20), hidden));

        Assert.AreSame(overflow, ui.Host.HitTest(new Point(10, 10)));
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(80, 10)), "The overflowing part is clipped away.");
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(80, 80)), "The hidden node is not hit.");
        Assert.AreEqual(100, overflow.Size.Width);
        _ = clip;
    }

    [TestMethod]
    public void HoverAppliesTheStateStyleAndOnlyRepaints()
    {
        StackLayout box = Box(50, 50).Background(Normal).Hover(s => s.Background(Hovered));
        TextNode label = Text("x");
        using var ui = Harness.Open(() => Column(box, label));
        int shapes = ui.Text.ShapeCalls;
        int renders = ui.Renderer.RenderCount;

        ui.Window.Move(10, 10);
        Assert.IsTrue(ui.Window.FramePending);
        ui.Settle();
        Assert.AreEqual(Hovered, ui.Scene.Quads[0].Background);
        Assert.AreEqual(renders + 1, ui.Renderer.RenderCount);
        Assert.AreEqual(shapes, ui.Text.ShapeCalls);

        ui.Window.Move(20, 20);
        Assert.IsFalse(ui.Window.FramePending, "Moving within the hovered node changes nothing.");

        ui.Window.Move(300, 200);
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);

        ui.Window.Move(10, 10);
        ui.Settle();
        ui.Window.Leave();
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background, "Leaving the window ends hover.");
    }

    [TestMethod]
    public void PressAndReleaseOnTheSameNodeIsAClick()
    {
        int clicks = 0;
        StackLayout box = Box(50, 50).Background(Normal).Pressed(s => s.Background(Down)).Clickable(() => clicks++);
        using var ui = Harness.Open(() => Stack(box));

        ui.Window.Move(10, 10);
        ui.Window.Down(10, 10);
        ui.Settle();
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background);
        Assert.AreEqual(0, clicks, "A press alone is not a click.");

        ui.Window.Up(12, 12);
        ui.Settle();
        Assert.AreEqual(1, clicks);
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);
    }

    [TestMethod]
    public void TheCapturedNodeIsPressedOnlyWhileThePointerIsOverIt()
    {
        int clicks = 0;
        StackLayout box = Box(50, 50).Background(Normal).Pressed(s => s.Background(Down)).Clickable(() => clicks++);
        using var ui = Harness.Open(() => Stack(box));

        ui.Window.Down(10, 10);
        ui.Window.Move(200, 200);
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background, "Dragged out: no longer pressed.");

        ui.Window.Move(20, 20);
        ui.Settle();
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background, "Back over it while still held: pressed again.");

        ui.Window.Move(200, 200);
        ui.Window.Up(200, 200);
        ui.Settle();
        Assert.AreEqual(0, clicks, "Released elsewhere: no click.");
    }

    [TestMethod]
    public void OnlyTheInnermostClickableIsClicked()
    {
        int outer = 0, inner = 0;
        StackLayout innerBox = Box(20, 20).Clickable(() => inner++);
        using var ui = Harness.Open(() => Stack(Stack(innerBox).Padding(10).Clickable(() => outer++)));

        ui.Window.Click(15, 15);
        Assert.AreEqual(1, inner);
        Assert.AreEqual(0, outer);

        ui.Window.Click(5, 5);
        Assert.AreEqual(1, outer);
    }

    [TestMethod]
    public void DisabledNodesIgnoreClicksAndShowTheirDisabledStyle()
    {
        var enabled = new Signal<bool>(false);
        int clicks = 0;
        StackLayout box = Box(50, 50).Background(Normal)
            .Hover(s => s.Background(Hovered))
            .Disabled(s => s.Background(Down))
            .Clickable(() => clicks++);
        using var ui = Harness.Open(() => Stack(box).Enabled(() => enabled.Value));
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background, "Disabled through an ancestor.");

        ui.Window.Click(10, 10);
        ui.Settle();
        Assert.AreEqual(0, clicks);
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background, "The disabled style wins over hover.");

        enabled.Value = true;
        ui.Settle();
        Assert.AreEqual(Hovered, ui.Scene.Quads[0].Background);
        ui.Window.Click(10, 10);
        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void RemovingTheHoveredSubtreeMovesHoverToWhatRemains()
    {
        var shown = new Signal<bool>(true);
        StackLayout outer = null!;
        using var ui = Harness.Open(() => outer = Stack(
            Show(() => shown.Value, () => Box(50, 50).Hover(s => s.Background(Hovered))))
            .Background(Normal).Hover(s => s.Background(Down)));

        ui.Window.Move(10, 10);
        ui.Settle();
        Assert.AreEqual(Hovered, ui.Scene.Quads[1].Background);

        shown.Value = false;
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.Quads.Length);
        Assert.AreEqual(Down, ui.Scene.Quads[0].Background, "The ancestor stays hovered.");

        ui.Window.Move(20, 20);
        ui.Window.Leave();
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);
        _ = outer;
    }

    [TestMethod]
    public void AClickThatRemovesItsOwnButtonIsSafe()
    {
        var shown = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => Button("Close", () => shown.Value = false))));
        ui.Window.Click(ui.One<StackLayout>());
        ui.Settle();
        Assert.IsEmpty(ui.All<StackLayout>());
        ui.Window.Move(5, 5);
        ui.Window.Click(5, 5);
        ui.Settle();
    }
}
