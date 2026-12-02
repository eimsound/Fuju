using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// Retained-paint parity (every frame equals a full repaint) and steady-state zero-allocation behaviour for
/// <see cref="Toast"/> and <see cref="SplitPanelNode"/>.
/// </summary>
[TestClass]
public sealed class ToastAndSplitPanelReplayTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void ToastEntranceHoverCloseAndTimeoutReplayMatchFullRepaint()
    {
        StackLayout show = null!, other = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", InfoBarSeverity.Warning, durationMilliseconds: 2000, closable: true)),
            other = Button("Other", () => { })), 600, 400);

        ui.Window.Click(UITest.CenterOf(show));
        SettleComparing(ui, "toast entrance");
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(1, stack.ShownCount);

        // Background activity while the toast is stationary replays the toast subtree cleanly.
        Hover(ui, other);
        (_, int replayed) = AssertSameAsFullRepaint(ui, "hover background button while toast stays visible");
        Assert.IsGreaterThan(0, replayed, "stationary nodes including toast replay");

        Node toast = stack.Children[0];
        Hover(ui, toast);
        AssertSameAsFullRepaint(ui, "hover toast pauses timer");

        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];
        Hover(ui, closeButton);
        AssertSameAsFullRepaint(ui, "hover toast close button");

        ui.Window.Move(new Point(5, 5));
        Finish(ui);
        AssertSameAsFullRepaint(ui, "leave toast");

        // Dismissing through the close button animates out with every frame matching a full repaint.
        ui.Window.Click(UITest.CenterOf(closeButton));
        SettleComparing(ui, "toast dismissed by close button");
        Assert.AreEqual(0, stack.ShownCount);

        // Timeout dismissal from a delayed frame matches a full repaint across the whole exit.
        Toast.Show(show, "Timed", InfoBarSeverity.Success, durationMilliseconds: 2000);
        SettleComparing(ui, "second toast entrance");
        Assert.AreEqual(1, stack.ShownCount);

        ui.Window.RequestFrame();
        ui.Window.Frame(TimeSpan.FromMilliseconds(2100));
        AssertSameAsFullRepaint(ui, "timeout triggers exit");
        SettleComparing(ui, "toast timeout exit");
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void MirroredToastsMatchFullRepaint()
    {
        StackLayout show = null!, other = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => { }),
            other = Button("Other", () => { })).Direction(LayoutDirection.RightToLeft), 600, 400);
        ui.Host.Direction = LayoutDirection.RightToLeft;

        Toast.Show(show, "First", InfoBarSeverity.Informational, durationMilliseconds: 60000, closable: false);
        Toast.Show(show, "Second", InfoBarSeverity.Error, durationMilliseconds: 60000, closable: true);
        SettleComparing(ui, "RTL stacked toast entrance");
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(2, stack.ShownCount);

        Hover(ui, other);
        AssertSameAsFullRepaint(ui, "RTL background hover with stationary toasts");

        Hover(ui, stack.Children[1]);
        AssertSameAsFullRepaint(ui, "RTL toast hover");
    }

    [TestMethod]
    public void ToastSteadyFadeInAndHoverFramesAllocateNothing()
    {
        StackLayout show = null!, other = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => { }),
            other = Button("Other", () => { })), 600, 400);

        Toast.Show(show, "Fading", InfoBarSeverity.Warning, durationMilliseconds: 60000, closable: true);
        // Step past the 200 ms size expansion so GroupOpacity > 0 and only the opacity fade animates.
        Step(ui, 15);
        long fadeBytes = Allocations(() => Assert.AreEqual(1, Step(ui, 1)), warmups: 3);
        Assert.AreEqual(0, fadeBytes, "steady fade-in frame allocates nothing");
        AssertSameAsFullRepaint(ui, "mid fade-in frame matches full repaint");

        Finish(ui);
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        Assert.AreEqual(0, Allocations(() =>
        {
            Hover(ui, other);
            ui.Window.Move(new Point(5, 5));
            Finish(ui);
        }), "background hover while toast sits stationary");

        Assert.AreEqual(0, Allocations(() =>
        {
            Hover(ui, toast);
            Hover(ui, closeButton);
            ui.Window.Move(new Point(5, 5));
            Finish(ui);
        }), "hovering on and off toast and close button");
    }

    [TestMethod]
    public void SplitPanelDragKeyboardFocusAndPaneHoverMatchFullRepaint()
    {
        var position = new Signal<float>(150);
        StackLayout left = null!, right = null!;
        SplitPanelNode panel = null!;
        using var ui = Harness.Open(() => panel = SplitPanel(
            Stack(left = Button("Left", () => { })).Padding(12),
            Stack(right = Button("Right", () => { })).Padding(12),
            Orientation.Horizontal,
            startMinimum: 50,
            endMinimum: 80,
            position: () => position.Value,
            setPosition: v => position.Value = v), 400, 300);

        // Hovering inside one pane repaints only that pane while the divider and end pane replay.
        Hover(ui, left);
        (_, int replayed) = AssertSameAsFullRepaint(ui, "hover start pane");
        Assert.IsGreaterThan(0, replayed, "idle pane and divider replay");

        Hover(ui, right);
        AssertSameAsFullRepaint(ui, "hover end pane");
        ui.Window.Move(new Point(5, 5));
        Finish(ui);

        // Focusing and moving the divider via keyboard.
        panel.Divider.Focus();
        Finish(ui);
        AssertSameAsFullRepaint(ui, "focus divider");
        PressKey(ui, NamedKey.ArrowRight);
        AssertSameAsFullRepaint(ui, "arrow right");
        PressKey(ui, NamedKey.Home);
        AssertSameAsFullRepaint(ui, "home");
        PressKey(ui, NamedKey.End);
        AssertSameAsFullRepaint(ui, "end");

        // Dragging the divider.
        Point c = UITest.CenterOf(panel.Divider);
        ui.Window.Move(c);
        Finish(ui);
        AssertSameAsFullRepaint(ui, "hover divider");
        ui.Window.Down(c);
        Finish(ui);
        AssertSameAsFullRepaint(ui, "press divider");
        ui.Window.Move(new Point(c.X - 20, c.Y));
        Finish(ui);
        AssertSameAsFullRepaint(ui, "drag divider first move");
        ui.Window.Move(new Point(c.X - 60, c.Y));
        Finish(ui);
        AssertSameAsFullRepaint(ui, "drag divider second move");
        ui.Window.Up(new Point(c.X - 60, c.Y));
        Finish(ui);
        AssertSameAsFullRepaint(ui, "drag divider drop");

        // Mirrored right-to-left split panel.
        var rtlPos = new Signal<float>(120);
        SplitPanelNode rtlPanel = null!;
        using Harness rtl = Harness.Open(() => rtlPanel = SplitPanel(
            Stack(Button("Start", () => { })).Padding(12),
            Stack(Button("End", () => { })).Padding(12),
            Orientation.Horizontal,
            startMinimum: 50,
            endMinimum: 80,
            position: () => rtlPos.Value,
            setPosition: v => rtlPos.Value = v).Direction(LayoutDirection.RightToLeft), 400, 300);
        rtlPanel.Divider.Focus();
        PressKey(rtl, NamedKey.ArrowLeft);
        AssertSameAsFullRepaint(rtl, "RTL divider keyboard move");

        // Vertical split panel.
        var vPos = new Signal<float>(120);
        SplitPanelNode vPanel = null!;
        using Harness vertical = Harness.Open(() => vPanel = SplitPanel(
            Stack(Button("Top", () => { })).Padding(12),
            Stack(Button("Bottom", () => { })).Padding(12),
            Orientation.Vertical,
            startMinimum: 50,
            endMinimum: 80,
            position: () => vPos.Value,
            setPosition: v => vPos.Value = v), 400, 300);
        vPanel.Divider.Focus();
        PressKey(vertical, NamedKey.ArrowDown);
        AssertSameAsFullRepaint(vertical, "vertical divider keyboard move");
    }

    [TestMethod]
    public void SplitPanelSteadyDragKeyboardAndPaneHoverAllocateNothing()
    {
        var position = new Signal<float>(150);
        StackLayout left = null!, right = null!;
        SplitPanelNode panel = null!;
        using var ui = Harness.Open(() => panel = SplitPanel(
            Stack(left = Button("Left", () => { })).Padding(12),
            Stack(right = Button("Right", () => { })).Padding(12),
            Orientation.Horizontal,
            startMinimum: 50,
            endMinimum: 80,
            position: () => position.Value,
            setPosition: v => position.Value = v), 400, 300);

        Assert.AreEqual(0, Allocations(() =>
        {
            Hover(ui, left);
            Hover(ui, right);
            ui.Window.Move(new Point(5, 5));
            Finish(ui);
        }), "steady pane hover");

        panel.Divider.Focus();
        Finish(ui);
        Assert.AreEqual(0, Allocations(() =>
        {
            PressKey(ui, NamedKey.ArrowRight);
            PressKey(ui, NamedKey.ArrowLeft);
        }), "steady keyboard resize");

        Assert.AreEqual(0, Allocations(() =>
        {
            Point c = UITest.CenterOf(panel.Divider);
            ui.Window.Down(c);
            ui.Window.Move(new Point(c.X + 10, c.Y));
            ui.Window.Move(new Point(c.X + 40, c.Y));
            ui.Window.Up(new Point(c.X + 40, c.Y));
            Finish(ui);

            c = UITest.CenterOf(panel.Divider);
            ui.Window.Down(c);
            ui.Window.Move(new Point(c.X - 10, c.Y));
            ui.Window.Move(new Point(c.X - 40, c.Y));
            ui.Window.Up(new Point(c.X - 40, c.Y));
            Finish(ui);
        }), "steady pointer drag");
    }
}
