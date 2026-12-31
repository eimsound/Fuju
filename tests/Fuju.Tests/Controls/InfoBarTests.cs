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
    public void AToastsHandleDismissesItShownOrWaitingAndChangesItsSeverity()
    {
        var handles = new List<ToastHandle>();
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Go", () =>
        {
            for (int i = 0; i < 5; i++)
                handles.Add(Toast.Show("Upload " + i));
        })), 600, 400);
        ui.Window.Click(button);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        var stack = ToastStack.Find(ui.Host)!;

        handles[4].Dismiss();
        Assert.AreEqual((4, 0), (stack.ShownCount, stack.WaitingCount), "out of the queue");

        handles[0].Severity = InfoBarSeverity.Error;
        ui.Pump();
        var first = (ToastNode)stack.Children[0];
        Assert.AreEqual(InfoBarSeverity.Error, first.Severity);
        Assert.IsTrue(((ToastStack.Item)first.Interaction.Semantics!).IsAssertive);

        handles[0].Dismiss();
        Assert.IsTrue(handles[0].IsDismissed);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        Assert.AreEqual(3, stack.ShownCount);
        handles[0].Dismiss();
        Assert.IsFalse(handles[1].IsDismissed);
    }

    [TestMethod]
    public void ToastsGoWhereTheyAreToldAsManyAsAllowedAndReadAsWhereTheyWereShownFrom()
    {
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(Stack(button = Button("Go", () =>
        {
            Toast.Show("One");
            Toast.Show("Two");
        })).Direction(LayoutDirection.RightToLeft).Provide(UiLocale.Key, () => new UiLocale("he-IL"))), 600, 400);
        Toast.Position = ToastPosition.TopStart;
        Toast.Limit = 1;
        try
        {
            ui.Window.Click(button);
            ui.Window.Wait(TimeSpan.FromMilliseconds(700));
            var stack = ToastStack.Find(ui.Host)!;
            Assert.AreEqual((1, 1), (stack.ShownCount, stack.WaitingCount));
            var toast = (ToastNode)stack.Children[0];
            Assert.AreEqual(new Point(20, 16), toast.Position);
            Assert.IsTrue(toast.IsRightToLeft);
            Assert.AreEqual("he-IL", UiLocale.At(toast).Language);
        }
        finally
        {
            Toast.Position = ToastPosition.BottomEnd;
            Toast.Limit = Toast.MaxShown;
        }
    }

    [TestMethod]
    public void AToastWithAPlaceOfItsOwnStacksThereApartFromTheOthers()
    {
        using var ui = Harness.Open(() => Column(Button("Go", () =>
        {
            Toast.Show("Saved");
            Toast.Show("Copied", ToastPosition.TopStart);
            Toast.Show("Pasted", ToastPosition.TopStart, InfoBarSeverity.Success);
        })), 600, 400);
        ui.Window.Click(ui.All<StackLayout>()[0]);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        var stack = ToastStack.Find(ui.Host)!;
        Node saved = stack.Children[0], copied = stack.Children[1], pasted = stack.Children[2];
        Assert.AreEqual(400 - 16, saved.Bounds.Bottom, 0.01f, "at the application's place, by the edge");
        Assert.AreEqual(new Point(20, 16), pasted.Position, "the newest by its edge");
        Assert.AreEqual(new Point(20, pasted.Bounds.Bottom + 16), copied.Position);
    }

    [TestMethod]
    public void TheBarsTextsAndSeverityFollowStateWhileShownAndWhenShownAgain()
    {
        var error = new Signal<string>("Disk full");
        var failed = new Signal<bool>(true);
        var open = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(
            InfoBar(() => failed.Value, InfoBarSeverity.Error, InfoBarSeverity.Success, "Upload", Slot(() => error.Value), () => open.Value)), 600, 400);
        InfoBarNode bar = ui.All<InfoBarNode>()[0];
        Assert.AreEqual(InfoBarSeverity.Error, bar.Severity);

        error.Value = "Done";
        failed.Value = false;
        ui.Settle();
        Assert.AreEqual("Done", ui.All<TextNode>()[1].Content);
        Assert.AreEqual(InfoBarSeverity.Success, bar.Severity);
        Assert.AreEqual(Theme.Light.Get(InfoBarStyles.SuccessBackground), bar.ResolvedColors.Background);

        open.Value = false;
        ui.Settle();
        error.Value = "Offline";
        open.Value = true;
        ui.Settle();
        Assert.AreEqual("Offline", ui.All<TextNode>()[1].Content);
    }

    [TestMethod]
    public void AToastsFooterActsAndDismissesItAndItsTextsFollowState()
    {
        var name = new Signal<string>("report.pdf");
        ToastHandle handle = null!;
        StackLayout button = null!, undo = null!;
        int undone = 0;
        using var ui = Harness.Open(() => Column(button = Button("Delete", () => handle = Toast.Show("Deleted",
            body: Slot(() => name.Value),
            footer: Slot(() => undo = Button("Undo", () =>
            {
                undone++;
                handle.Dismiss();
            }))))), 600, 400);
        ui.Window.Click(button);
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        name.Value = "notes.txt";
        ui.Pump();
        var toast = (ToastNode)ToastStack.Find(ui.Host)!.Children[0];
        Assert.IsNotNull(Find<TextNode>(toast, t => t.Content == "notes.txt"));

        ui.Window.Click(undo);
        ui.Pump();
        Assert.AreEqual(1, undone);
        Assert.IsTrue(handle.IsDismissed);
    }
}
