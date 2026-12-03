using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// Focus-within and window-blur pausing plus keyboard dismissal (<c>Delete</c>/<c>Escape</c>) for <see cref="Toast"/>.
/// </summary>
[TestClass]
public sealed class ToastFocusPauseTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void HoverAndFocusCombineWithoutResumingUntilBothLeave()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: true)),
            outside = Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];
        Point toastCenter = UITest.CenterOf(toast);

        // Hover first, then add focus.
        ui.Window.Move(toastCenter);
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "paused by hover");

        Assert.IsTrue(closeButton.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "still paused with both hover and focus");

        // Unhover while focus remains inside.
        ui.Window.Move(new Point(5, 5));
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "unhovering while focused keeps toast paused");

        // Re-hover, then move focus out while pointer remains over the toast.
        ui.Window.Move(toastCenter);
        Finish(ui);
        Assert.IsTrue(outside.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "unfocusing while hovered keeps toast paused");

        // Leave both: timer resumes with the remaining ~900 ms.
        ui.Window.Move(new Point(5, 5));
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        Assert.AreEqual(1, stack.ShownCount, "remaining time still active after both leave");

        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, stack.ShownCount, "dismissed once remaining time elapses");
    }

    [TestMethod]
    public void WindowBlurCountsIdleTimeBeforeBlurAndCombinesWithHoverAndFocusWithin()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 3000, closable: true)),
            outside = Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.Zero); // Finish entrance.
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        // Idle time before blur (~2500 ms) is counted; ~500 ms left.
        ui.Window.Wait(TimeSpan.FromMilliseconds(2500));
        ui.Window.SetFocused(false);
        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused even without a prior manual frame");

        // Leaving hover while blurred stays paused.
        ui.Window.Move(UITest.CenterOf(toast));
        ui.Window.Wait(TimeSpan.FromMilliseconds(2000));
        ui.Window.Move(new Point(5, 5));
        ui.Window.Wait(TimeSpan.FromMilliseconds(2000));
        Assert.AreEqual(1, stack.ShownCount, "unhovering while window is blurred keeps toast paused");

        // Regaining window focus while a toast child holds focus keeps the toast paused.
        Assert.IsTrue(closeButton.Focus());
        ui.Window.SetFocused(true);
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "regaining window focus while focus is inside toast keeps toast paused");

        Assert.IsTrue(outside.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(1, stack.ShownCount, "about 484 ms remained");
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(0, stack.ShownCount, "dismissed after remaining time, not a full 3000 ms");
    }

    [TestMethod]
    public void DeleteKeyDismissesOnlyFocusedToastAndRestoresFocus()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () =>
            {
                Toast.Show("First", durationMilliseconds: 10000, closable: true);
                Toast.Show("Second", durationMilliseconds: 10000, closable: true);
                Toast.Show("Third", durationMilliseconds: 10000, closable: true);
                Toast.Show("Fourth", durationMilliseconds: 10000, closable: true);
                Toast.Show("Queued", durationMilliseconds: 10000, closable: true);
            }),
            outside = Button("Outside", () => { })), 600, 400);

        outside.Focus();
        ui.Window.Click(show);
        Finish(ui);
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(4, stack.ShownCount);
        Assert.AreEqual(1, stack.WaitingCount);

        Node secondClose = ((RowLayout)stack.Children[1].Children[0]).Children[2].Children[0];
        Assert.IsTrue(secondClose.Focus());
        Finish(ui);

        // Modified Delete does not dismiss.
        Assert.IsFalse(ui.Window.Press(Key.Delete, KeyModifiers.Shift));
        Assert.IsFalse(ui.Window.Press(Key.Delete, KeyModifiers.Control));
        Finish(ui);
        Assert.AreEqual(4, stack.ShownCount);

        // Plain Delete dismisses only the focused toast, restores focus outside, and frees a slot for the queued one.
        Assert.IsTrue(ui.Window.Press(Key.Delete));
        Assert.AreSame(show, ui.Host.FocusedNode, "focus returns outside the dismissed toast immediately");
        SettleComparing(ui, "Delete key dismisses single toast and promotes queued toast");

        Assert.AreEqual(4, stack.ShownCount);
        Assert.AreEqual(0, stack.WaitingCount);
        Assert.AreEqual("First", ((ToastNode)stack.Children[0]).Message);
        Assert.AreEqual("Third", ((ToastNode)stack.Children[1]).Message);
        Assert.AreEqual("Fourth", ((ToastNode)stack.Children[2]).Message);
        Assert.AreEqual("Queued", ((ToastNode)stack.Children[3]).Message);

        // Dismissing two focused toasts consecutively while the first is still leaving never returns focus to the exiting toast.
        Node firstClose = ((RowLayout)stack.Children[0].Children[0]).Children[2].Children[0];
        Node thirdClose = ((RowLayout)stack.Children[1].Children[0]).Children[2].Children[0];
        Assert.IsTrue(firstClose.Focus());
        Assert.IsTrue(thirdClose.Focus());
        Finish(ui);

        Assert.IsTrue(ui.Window.Press(Key.Delete));
        Assert.AreSame(firstClose, ui.Host.FocusedNode);
        Step(ui, 5); // Third is still leaving.

        Assert.IsTrue(ui.Window.Press(Key.Delete));
        Assert.AreSame(show, ui.Host.FocusedNode, "focus skips already-leaving toast and returns to window");
        Finish(ui);

        Assert.AreEqual(2, stack.ShownCount);
        Assert.AreEqual("Fourth", ((ToastNode)stack.Children[0]).Message);
        Assert.AreEqual("Queued", ((ToastNode)stack.Children[1]).Message);
    }

    [TestMethod]
    public void DeleteAndEscapeOutsideToastsDoNotDismissAndLeaveEventUnhandled()
    {
        StackLayout show = null!, outside = null!;
        int outsideKeys = 0;
        bool lastHandledInParent = false;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 10000, closable: true)),
            outside = Button("Outside", () => { }))
            .OnKeyDown(e =>
            {
                outsideKeys++;
                lastHandledInParent = e.Handled;
            }), 600, 400);

        ui.Window.Click(show);
        Finish(ui);
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(1, stack.ShownCount);

        Assert.IsTrue(outside.Focus());
        Finish(ui);

        Assert.IsFalse(ui.Window.Press(Key.Delete), "Delete outside toast is unhandled");
        Assert.IsFalse(ui.Window.Press(Key.Escape), "Escape outside toast is unhandled");
        Finish(ui);
        Assert.AreEqual(2, outsideKeys);
        Assert.IsFalse(lastHandledInParent);
        Assert.AreEqual(1, stack.ShownCount, "toast remains shown when focus is outside");

        // With no focused node at all, Delete and Escape do not reach toasts either.
        ui.Window.Click(new Point(500, 150));
        Finish(ui);
        Assert.IsNull(ui.Host.FocusedNode);
        Assert.IsFalse(ui.Window.Press(Key.Delete));
        Assert.IsFalse(ui.Window.Press(Key.Escape));
        Finish(ui);
        Assert.AreEqual(1, stack.ShownCount);

        // Inside a TextField in a toast, Delete edits text instead of dismissing; Escape bubbles to dismiss.
        Node toast = stack.Children[0];
        var row = (RowLayout)toast.Children[0];
        TextEditorNode field = TextField("ab");
        row.Add(field);
        Finish(ui);

        Assert.IsTrue(field.Focus());
        field.Select(0, 0);
        Assert.IsTrue(ui.Window.Press(Key.Delete));
        Finish(ui);
        Assert.AreEqual("b", field.Text, "TextField handles Delete before ToastNode");
        Assert.AreEqual(1, stack.ShownCount, "handled Delete did not dismiss toast");

        Assert.IsTrue(ui.Window.Press(Key.Escape));
        Finish(ui);
        Assert.AreEqual(0, stack.ShownCount);
    }
}
