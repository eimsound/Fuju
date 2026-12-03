using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// The building blocks controls are made of: parts that follow their control's state, styles picked by a function,
/// dragging and tab stops.
/// </summary>
[TestClass]
public sealed class BehaviourTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);
    private static readonly Color Grey = Color.Rgb(128, 128, 128);

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void APartShowsItsControlsHoverAndPressWhileThePointerIsOverAnotherPart()
    {
        StackLayout box = null!;
        TextNode label = null!;
        RowLayout control = null!;
        using var ui = Harness.Open(() =>
        {
            box = Stack().Width(20).Height(20).Background(Red).Hover(s => s.Background(Green)).Pressed(s => s.Background(Blue));
            label = Text("Label");
            control = Row(box, label).Gap(8).Clickable(() => { });
            box.InteractionStateFrom(control);
            return Column(control, Stack().Width(10).Height(10).Background(Grey));
        });

        AssertColor(Red, QuadAt(ui, box).Background);
        Point over = UITest.CenterOf(label);
        ui.Window.Move(over.X, over.Y);
        SettleComparing(ui, "hover over the label");
        AssertColor(Green, QuadAt(ui, box).Background, "the box shows the control's hover");

        ui.Window.Down(over.X, over.Y);
        SettleComparing(ui, "press on the label");
        AssertColor(Blue, QuadAt(ui, box).Background, "and its press");

        ui.Window.Up(over.X, over.Y);
        ui.Window.Move(390, 290);
        SettleComparing(ui, "leave");
        AssertColor(Red, QuadAt(ui, box).Background);
    }

    [TestMethod]
    public void APartFollowsKeyboardPressAndFocusOfItsControl()
    {
        StackLayout box = null!;
        RowLayout control = null!;
        using var ui = Harness.Open(() =>
        {
            box = Stack().Width(20).Height(20).Background(Red)
                .Pressed(s => s.Background(Blue))
                .FocusVisible(s => s.Background(Green));
            control = Row(box, Text("Label")).Clickable(() => { });
            box.InteractionStateFrom(control);
            return Column(control);
        });

        ui.Window.Tab();
        SettleComparing(ui, "keyboard focus");
        AssertColor(Green, QuadAt(ui, box).Background, "focus visible, from the control's focus");

        ui.Window.KeyDown(Key.Space);
        SettleComparing(ui, "space held");
        AssertColor(Green, QuadAt(ui, box).Background, "focus-visible takes precedence over pressed");
        ui.Window.KeyUp(Key.Space);
        ui.Host.Input.ClearFocus();
        SettleComparing(ui, "focus cleared");
        AssertColor(Red, QuadAt(ui, box).Background);
    }

    private static Style Make(Color rest, Color hover)
    {
        Style style = new Style().Background(rest).Hover(s => s.Background(hover));
        style.Freeze();
        return style;
    }

    [TestMethod]
    public void AStylePickedByAFunctionIsReplacedAsAWholeWithItsStateLayers()
    {
        Style off = Make(Red, Green), on = Make(Blue, Grey);
        var isOn = new Signal<bool>(false);
        StackLayout node = null!;
        using var ui = Harness.Open(() => Column(node = Stack().Width(40).Height(20).Style(() => isOn.Value ? on : off)));

        AssertColor(Red, QuadAt(ui, node).Background);
        Hover(ui, node);
        AssertColor(Green, QuadAt(ui, node).Background, "the picked style's hover layer");

        isOn.Value = true;
        SettleComparing(ui, "swap while hovered");
        AssertColor(Grey, QuadAt(ui, node).Background, "the other style's hover layer");

        ui.Window.Move(390, 290);
        Finish(ui);
        AssertColor(Blue, QuadAt(ui, node).Background);
    }

    [TestMethod]
    public void ADragWithoutThresholdStartsAtThePressAndReportsEveryMoveUntilRelease()
    {
        var phases = new List<(DragPhase Phase, Point Position, Point Total)>();
        StackLayout target = null!;
        using var ui = Harness.Open(() => Column(target = Stack().Width(100).Height(40)
            .Draggable(e => phases.Add((e.Phase, e.Position, e.Total)))).Padding(10));
        Point origin = Origin(target);

        ui.Window.Move(origin.X + 5, origin.Y + 5);
        ui.Window.Down(origin.X + 5, origin.Y + 5);
        ui.Window.Move(origin.X + 25, origin.Y + 5);
        ui.Window.Move(origin.X + 300, origin.Y + 200); // Outside the node and the window: still followed.
        ui.Window.Up(origin.X + 300, origin.Y + 200);

        Assert.HasCount(4, phases);
        Assert.AreEqual(DragPhase.Started, phases[0].Phase);
        Assert.AreEqual(new Point(5, 5), phases[0].Position);
        Assert.AreEqual(DragPhase.Moved, phases[1].Phase);
        Assert.AreEqual(new Point(20, 0), phases[1].Total);
        Assert.AreEqual(DragPhase.Moved, phases[2].Phase);
        Assert.AreEqual(DragPhase.Ended, phases[3].Phase);
        Assert.AreEqual(new Point(295, 195), phases[3].Total);
    }

    [TestMethod]
    public void ADragWithAThresholdReplacesTheClickAndAShortPressStillClicks()
    {
        int clicks = 0, drags = 0;
        StackLayout target = null!;
        using var ui = Harness.Open(() => Column(target = Stack().Width(100).Height(40)
            .Clickable(() => clicks++)
            .Draggable(e => { if (e.Phase == DragPhase.Started) drags++; }, threshold: 4)));
        Point c = UITest.CenterOf(target);

        ui.Window.Move(c.X, c.Y);
        ui.Window.Down(c.X, c.Y);
        ui.Window.Move(c.X + 3, c.Y);
        ui.Window.Up(c.X + 3, c.Y);
        Assert.AreEqual((1, 0), (clicks, drags), "below the threshold: a click");

        ui.Window.Down(c.X, c.Y);
        ui.Window.Move(c.X + 5, c.Y);
        ui.Window.Up(c.X + 5, c.Y);
        Assert.AreEqual((1, 1), (clicks, drags), "past it: a drag and no click");
    }

    [TestMethod]
    public void ANodeOutOfTabOrderTakesFocusFromAPressAndTabMovesOnFromIt()
    {
        StackLayout first = null!, skipped = null!, last = null!;
        using var ui = Harness.Open(() => Column(
            first = Button("First", () => { }),
            skipped = Button("Skipped", () => { }).TabStop(false),
            last = Button("Last", () => { })));

        ui.Window.Tab();
        Assert.AreEqual(first, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreEqual(last, ui.Host.FocusedNode, "the skipped button is no stop");

        ui.Window.Click(skipped);
        Assert.AreEqual(skipped, ui.Host.FocusedNode);
        ui.Window.Tab();
        Assert.AreEqual(last, ui.Host.FocusedNode, "Tab goes on from where focus is");
    }
}
