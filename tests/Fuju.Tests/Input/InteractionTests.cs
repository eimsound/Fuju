using Fuju.Testing;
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
    public void HiddenNodesAndContentOutsideClipsAreNotHit()
    {
        StackLayout overflow = Box(100, 20);
        StackLayout hidden = Box(100, 100);
        using var ui = Harness.Open(() => Stack(Row(overflow).Clip().Width(50).Height(20), hidden));
        Assert.AreSame(hidden, ui.Host.HitTest(new Point(80, 80)));
        hidden.IsVisible = false;
        ui.Settle();

        Assert.AreSame(overflow, ui.Host.HitTest(new Point(10, 10)));
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(80, 10)), "The overflowing part is clipped away.");
        Assert.AreSame(ui.Root, ui.Host.HitTest(new Point(80, 80)), "The hidden node is not hit.");
        Assert.AreEqual(100, overflow.Size.Width);
    }

    [TestMethod]
    public void AHandlerIsToldWhenThePointerComesAndWhenItOrTheNodeGoes()
    {
        var told = new List<string>();
        Node outer = null!;
        var shown = new Signal<bool>(true);
        void Outer(bool over) => told.Add(over ? "outer in" : "outer out");
        using var ui = Harness.Open(() => Column((outer = Column(
            Show(() => shown.Value, () => Box(50, 50).OnHoverChanged(over => told.Add(over ? "inner in" : "inner out"))),
            Box(50, 50))).OnHoverChanged(Outer)));

        ui.Window.Move(10, 10);
        ui.Window.Move(20, 20);
        ui.Window.Move(20, 70);
        Assert.AreEqual("inner in, outer in, inner out", string.Join(", ", told));
        told.Clear();
        ui.Window.Move(10, 10);
        shown.Value = false;
        ui.Settle();
        Assert.AreEqual("inner in, inner out", string.Join(", ", told), "the node went from under the pointer");
        told.Clear();
        outer.RemoveHoverChanged(Outer);
        ui.Window.Leave();
        Assert.IsEmpty(told);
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
    public void HoverFollowsContentThatMovesUnderAStationaryPointer()
    {
        // The wheel scrolls the content under a pointer that does not move: what is under it now is hovered and what
        // left it is not, so a tooltip the pointer opened closes, as WinUI's does.
        StackLayout first = Box(200, 50).Clickable(() => { }).ToolTip("Tip");
        StackLayout second = Box(200, 50).Clickable(() => { });
        var above = new Signal<bool>(false);
        using UITest ui = UITest.Mount(() => ScrollView(Column(Show(() => above.Value, () => Box(200, 50)), first, second, Box(200, 400))).Height(150),
            new Size(400, 300));
        ui.Hover(first);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        Assert.IsTrue(ToolTipBehaviour.Of(first)!.IsOpen);

        ui.Window.Scroll(UITest.CenterOf(first), 0, 50);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(-50, first.BoundsInWindow.Y, 0.001f, "the content scrolled");
        Assert.IsFalse(first.IsHovered, "the node that left the pointer is not hovered");
        Assert.IsTrue(second.IsHovered, "the node now under the pointer is");
        Assert.IsFalse(ToolTipBehaviour.Of(first)!.IsOpen, "the tooltip closed");

        // A layout moves the content too: a node shown above pushes the first node back under the pointer.
        above.Value = true;
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(0, first.BoundsInWindow.Y, 0.001f, "the content moved down");
        Assert.IsTrue(first.IsHovered && !second.IsHovered, "hover moved with it");
        above.Value = false;

        // A pointer that has left the window hovers nothing, wherever it was last.
        ui.Unhover();
        ui.Find<ScrollViewNode>().ScrollTo(0, 0);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(0, first.BoundsInWindow.Y, 0.001f, "the content moved back");
        Assert.IsFalse(first.IsHovered || second.IsHovered, "nothing is hovered");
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
}
