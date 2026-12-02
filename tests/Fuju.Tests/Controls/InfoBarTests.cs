using Fuju.Accessibility;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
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
        Assert.IsGreaterThanOrEqualTo(48f, bars[0].Size.Height);
        Assert.IsFalse(ui.All<InfoBarPanel>()[0].IsVertical, "a short message fits beside the title");
        Assert.IsTrue(ui.All<InfoBarPanel>()[1].IsVertical, "a long one goes below");
        Assert.AreEqual(InfoBarSeverity.Warning, bars[0].Severity);

        // The close button calls the application, whose state closes it.
        StackLayout close = (StackLayout)bars[0].Children[0].Children[^1].Children[0];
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
        Assert.AreEqual(292, last.Size.Width, 0.5f, "the toaster's width");
        Assert.AreEqual(600 - 20, last.Position.X + last.Size.Width, 0.5f, "20 px from the end edge");
        Assert.AreEqual(400 - 16, last.Position.Y + last.Size.Height, 0.5f, "16 px from the bottom");
        Assert.AreEqual(16, last.Position.Y - (previous.Position.Y + previous.Size.Height), 0.5f, "16 px between toasts");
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
    public void AToastShowsFluentUIsIconForItsSeverityAndTheInfoBarItsBadge()
    {
        foreach (InfoBarSeverity severity in new[] { InfoBarSeverity.Informational, InfoBarSeverity.Success, InfoBarSeverity.Warning, InfoBarSeverity.Error })
        {
            var toast = new ToastNode(severity, "Saved", null);
            IconNode icon = Find<IconNode>(toast)!;
            Assert.AreSame(ToastNode.ToastGlyph(severity), icon.IconPath, severity.ToString());
            Assert.AreEqual(new Rect(0, 0, 20, 20), icon.IconPath.ViewBox, "Fluent UI's resizable icons are the 20 px drawings");
            var bar = (InfoBarNode)InfoBar(severity, "Title", "Message");
            Assert.AreSame(InfoBarGlyphs.For(severity), Find<IconNode>(bar)!.IconPath, severity.ToString());
        }

        Assert.AreSame(Glyphs.ToastError, ToastNode.ToastGlyph(InfoBarSeverity.Error), "DiamondDismissFilled");
        Assert.AreSame(Glyphs.ErrorBadge, InfoBarGlyphs.For(InfoBarSeverity.Error));

        static T? Find<T>(Node node) where T : Node
        {
            if (node is T found)
                return found;
            foreach (Node child in node.Children)
                if (Find<T>(child) is { } inner)
                    return inner;
            return null;
        }
    }

    [TestMethod]
    public void AToastOpensItsSpaceThenFadesIn()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Go", () => Toast.Show("Saved"))), 600, 400);
        ui.Window.Click(button);
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        ui.Window.Frame(); // The entrance starts at this frame's time.
        for (int i = 0; i < 13; i++)
            ui.Window.Frame(); // 208 ms: the size is done (200 ms), the fade has just begun.
        Assert.IsLessThan(0.01f, toast.GroupOpacity);
        for (int i = 0; i < 12; i++)
            ui.Window.Frame(); // 400 ms: halfway through the 400 ms fade, which is symmetric (curveEasyEase).
        Assert.AreEqual(0.5f, toast.GroupOpacity, 0.05f);
        ui.Window.Wait(TimeSpan.Zero);
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);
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
}
