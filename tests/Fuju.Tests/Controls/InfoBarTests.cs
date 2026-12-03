using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The info bar and toasts: layout, closing through the application's state, timing, queueing, pass-through.</summary>
[TestClass]
public sealed class InfoBarTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void TheBarLaysTitleAndMessageInARowWhenTheyFitAndStacksThemWhenNot()
    {
        var open = new Signal<bool>(true);
        int closes = 0;
        using var ui = Harness.Open(() => Column(
            InfoBar(InfoBarSeverity.Warning, "Title", "A short message", () => open.Value, () => { closes++; open.Value = false; }),
            InfoBar(InfoBarSeverity.Error, "Title", new string('x', 200))), 600, 400);
        List<InfoBarNode> bars = ui.All<InfoBarNode>();
        Assert.HasCount(2, bars);
        Assert.IsFalse(ui.All<InfoBarPanel>()[0].IsVertical, "a short message fits beside the title");
        Assert.IsTrue(ui.All<InfoBarPanel>()[1].IsVertical, "a long one goes below");
        Assert.AreEqual(InfoBarSeverity.Warning, bars[0].Severity);

        // The close button calls the application, whose state closes it.
        StackLayout close = Find<StackLayout>(bars[0], n => n.InteractionState?.Click is not null);
        ui.Window.Click(close);
        ui.Pump();
        Assert.AreEqual(1, closes);
        Assert.HasCount(1, ui.All<InfoBarNode>());
    }

    [TestMethod]
    public void ToastsShowAtTheBottomEndQueueBeyondFourAndGoAfterSevenSeconds()
    {
        StackLayout button = null!, behind = null!;
        int behindClicks = 0;
        using var ui = Harness.Open(() => Column(
            button = Button("Go", () =>
            {
                for (int i = 0; i < 5; i++)
                    Toast.Show("Saved " + i, i == 4 ? InfoBarSeverity.Error : InfoBarSeverity.Informational);
            }),
            behind = Button("Behind", () => behindClicks++)), 600, 400);
        ui.Window.Click(button);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700)); // The 600 ms entrance.
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(4, stack.ShownCount, "at most four (Fluent 2's guidance)");
        Assert.AreEqual(1, stack.WaitingCount);
        ToastNode last = (ToastNode)stack.Children[^1], previous = (ToastNode)stack.Children[^2];
        Assert.AreEqual("Saved 3", last.Message, "the newest is at the edge");
        Assert.IsGreaterThan(0f, last.Size.Width);
        Assert.IsGreaterThan(300f, last.Position.X + (last.Size.Width / 2f), "anchored toward the end edge");
        Assert.IsLessThan(last.Position.X, 600f - (last.Position.X + last.Size.Width), "closer to the end edge than the start edge");
        Assert.IsLessThan(600f, last.Position.X + last.Size.Width);
        Assert.IsGreaterThan(previous.Position.Y + previous.Size.Height, last.Position.Y, "newest stacked below previous");
        Assert.IsLessThan(400f, last.Position.Y + last.Size.Height);
        Assert.AreEqual(1f, last.GroupOpacity, 0.001f);

        ui.Window.Click(behind);
        ui.Pump();
        Assert.AreEqual(1, behindClicks, "a toast's layer lets presses beside it through");

        // Waiting runs every animation that starts to its end: the entrance ended about 600 ms after the click, and the
        // clock is now 700 ms past that.
        ui.Window.Wait(TimeSpan.FromMilliseconds(6100));
        Assert.AreEqual(4, stack.ShownCount, "seven seconds from the end of the entrance (Fluent 2's guidance)");
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(1, stack.ShownCount, "the first four went; the waiting one is shown");
        Assert.AreEqual(0, stack.WaitingCount);
        Assert.IsTrue(((ToastStack.Item)stack.Children[0].Interaction.Semantics!).IsAssertive, "errors are assertive");
        ui.Window.Wait(TimeSpan.FromMilliseconds(8000));
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void AToastWaitsWhileThePointerIsOverItAndKeepsTheTimeItHadLeft()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Go", () => Toast.Show("Saved", durationMilliseconds: 1000))), 600, 400);
        ui.Window.Click(button);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100)); // The entrance runs to its end, then 100 ms of the second pass.
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        ui.Window.Move(new Point(toast.Position.X + 10, toast.Position.Y + 10));
        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused under the pointer");
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);
        ui.Window.Move(new Point(5, 380));
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        Assert.AreEqual(1, stack.ShownCount, "about 900 ms were left");
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void TheTimeLeftUnderThePointerCountsTheIdleTimeBeforeIt()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Go", () => Toast.Show("Saved", durationMilliseconds: 3000))), 600, 400);
        ui.Window.Click(button);
        ui.Window.Wait(TimeSpan.Zero); // The entrance runs to its end.
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        ui.Window.Wait(TimeSpan.FromMilliseconds(2500)); // No frames meanwhile.
        ui.Window.Move(new Point(toast.Position.X + 10, toast.Position.Y + 10));
        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused");
        ui.Window.Move(new Point(5, 380));
        ui.Window.Wait(TimeSpan.FromMilliseconds(350));
        Assert.AreEqual(1, stack.ShownCount, "about 500 ms were left");
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(0, stack.ShownCount, "gone after them, not after the whole 3 s again");
    }

    [TestMethod]
    public void TheCloseButtonIsAButtonNamedClose()
    {
        int closes = 0;
        using UITest ui = UITest.Mount(() => InfoBar(InfoBarSeverity.Warning, "Title", "Message", closed: () => closes++), new Size(400, 120));
        AccessibleElement close = ui.FindAccessible(SemanticRole.Button, "Close");
        Assert.IsTrue(ui.PerformAccessibilityAction(close, SemanticAction.Click));
        Assert.AreEqual(1, closes);
    }

    [TestMethod]
    public void ABarWithAnActionOpensAgainAndAgain()
    {
        var open = new Signal<bool>(true);
        int retries = 0;
        Node action = null!;
        using UITest ui = UITest.Mount(() => InfoBar(InfoBarSeverity.Warning, "Title", "Message", () => open.Value, () => open.Value = false,
            action = Button("Retry", () => retries++)), new Size(400, 120));
        for (int i = 0; i < 3; i++)
        {
            open.Value = false;
            ui.RunUntilIdle();
            Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Retry" }));
            open.Value = true;
            ui.RunUntilIdle();
            ui.Click(ui.FindByText("Retry"));
        }

        Assert.AreEqual(3, retries, "the same action, in each new bar");
        Assert.HasCount(1, ui.FindAll(n => n is InfoBarNode));
        Assert.IsInstanceOfType<InfoBarPanel>(action.Parent);
    }

    [TestMethod]
    public void InfoBarMirrorsInRtlAndReplaysCleanlyAcrossSingleRowAndWrappedLayouts()
    {
        using (var ui = Harness.Open(() => InfoBar(
            InfoBarSeverity.Warning, "Heads up", "Short message",
            action: Button("Undo", () => { })).Direction(LayoutDirection.RightToLeft), 600, 140))
        {
            Node title = Find<TextNode>(ui.Root, t => t.Content == "Heads up");
            Node action = Find<TextNode>(ui.Root, t => t.Content == "Undo");
            Assert.IsGreaterThan(action.BoundsInWindow.Left, title.BoundsInWindow.Left, "action precedes title visually in RTL");
            AssertSameAsFullRepaint(ui, "InfoBar RTL single-row initial");
        }

        // Wrapped layout (narrow width with long message and action button) replays identically to full repaint.
        var open = new Signal<bool>(true);
        using (var ui = Harness.Open(() => Column(
            InfoBar(InfoBarSeverity.Error, "Network error",
                "The synchronization service could not reach the remote endpoint because the gateway timed out.",
                () => open.Value, () => open.Value = false, action: Button("Details", () => { }))).Padding(8), 300, 220))
        {
            AssertSameAsFullRepaint(ui, "InfoBar wrapped initial");
            ui.Window.Move(UITest.CenterOf(Find<TextNode>(ui.Root, t => t.Content == "Details")));
            Finish(ui);
            AssertSameAsFullRepaint(ui, "InfoBar wrapped hovered action");
        }
    }
}
