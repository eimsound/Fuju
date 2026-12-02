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
    public void FocusOnCloseButtonPausesTimeoutAndResumesRemainingTime()
    {
        StackLayout show = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: true)),
            Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100)); // Entrance finishes, then 100 ms elapses (~900 ms left).
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        Assert.IsTrue(closeButton.Focus());
        Finish(ui);
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "timeout wait cancelled while focused");

        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused while focus is inside the toast");
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);

        // Tabbing moves focus out of the toast to the window's content.
        Assert.IsTrue(ui.Window.Tab());
        Assert.AreSame(show, ui.Host.FocusedNode);
        Finish(ui);
        Assert.AreEqual(1, ui.Host.Delays.SleeperCount, "remaining wait scheduled once focus leaves");

        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        Assert.AreEqual(1, stack.ShownCount, "about 900 ms remained when focus left");
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);

        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, stack.ShownCount, "dismissed after remaining time");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount);
    }

    [TestMethod]
    public void TimeLeftWhileFocusedCountsIdleTimeBeforeFocus()
    {
        StackLayout show = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 3000, closable: true)),
            Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.Zero); // Finish entrance.
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        ui.Window.Wait(TimeSpan.FromMilliseconds(2500)); // No frames meanwhile; ~500 ms left.
        Assert.IsTrue(closeButton.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused even without a prior manual frame");

        Assert.IsTrue(ui.Window.Tab());
        ui.Window.Wait(TimeSpan.FromMilliseconds(350));
        Assert.AreEqual(1, stack.ShownCount, "about 500 ms remained");

        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(0, stack.ShownCount, "dismissed after remaining time, not a full 3000 ms");
    }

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
    public void MovingFocusBetweenActionAndCloseButtonInsideSameToastKeepsTimerPaused()
    {
        StackLayout show = null!, outside = null!;
        int actionClicks = 0;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: true)),
            outside = Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.Zero); // Finish entrance.
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        var row = (RowLayout)toast.Children[0];
        Node closeButton = row.Children[2].Children[0];

        // Add an action button inside the same toast and immediately focus it before the next layout pass.
        StackLayout actionButton = Button("Action", () => actionClicks++);
        row.Add(actionButton);
        Assert.IsTrue(actionButton.Focus());

        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "focusing newly added action button pauses toast");

        // Activate the action button with keyboard while focused.
        ui.Window.Press(Key.Enter);
        Finish(ui);
        Assert.AreEqual(1, actionClicks, "action button activates while focused");
        Assert.AreEqual(1, stack.ShownCount, "toast remains open and paused");

        // Move focus directly between action button and close button inside the same toast.
        var item = (ToastStack.Item)toast.Interaction.Semantics!;
        Assert.IsTrue(closeButton.Focus());
        Assert.IsTrue(item.FocusWithin, "focus-within remains true when moving to close button");
        Assert.IsTrue(item.TimerPaused, "timer stays paused without resetting");

        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "still paused after moving to close button");

        Assert.IsTrue(actionButton.Focus());
        Assert.IsTrue(item.FocusWithin, "focus-within remains true when moving back to action button");
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount);

        // Move focus out of the toast; the full remaining ~1000 ms resumes cleanly.
        Assert.IsTrue(outside.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(700));
        Assert.AreEqual(1, stack.ShownCount, "remaining time not reset");
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void FocusOnFocusableToastNodeItselfPausesAndResumes()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: false)),
            outside = Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        toast.Focusable();

        Assert.IsTrue(toast.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused while toast node itself holds focus");

        Assert.IsTrue(outside.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        Assert.AreEqual(1, stack.ShownCount);
        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void FocusDuringEntranceKeepsToastPausedOnceShownUntilFocusLeaves()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: true)),
            outside = Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        Step(ui, 10); // Still entering (160 ms into the 600 ms entrance).
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        Assert.IsTrue(closeButton.Focus());
        Finish(ui); // Complete entrance while focused.
        Assert.AreEqual(1, stack.ShownCount);
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "no dismiss timer scheduled while focused after entrance");

        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "stays paused after entrance completes");

        Assert.IsTrue(outside.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(800));
        Assert.AreEqual(1, stack.ShownCount, "full 1000 ms duration counts after focus leaves");
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void ActivatingFocusedCloseButtonDismissesAndCleansUpTimerAndFocus()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: true)),
            outside = Button("Outside", () => { })), 600, 400);

        // Space activation on focused close button.
        outside.Focus();
        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        Assert.IsTrue(closeButton.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount);

        Space(ui);
        Assert.AreEqual(0, stack.ShownCount, "Space on focused close button finishes dismissal");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "no lingering delay timer after dismiss");
        Assert.IsFalse(ui.Host.Clock.IsRunning, "animation clock is idle after dismiss");
        Assert.AreSame(show, ui.Host.FocusedNode, "focus restored cleanly out of dismissed toast");

        // Enter activation on focused close button.
        outside.Focus();
        Toast.Show(show, "Second", durationMilliseconds: 1000, closable: true);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        toast = stack.Children[0];
        closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        Assert.IsTrue(closeButton.Focus());
        PressKey(ui, NamedKey.Enter);
        Assert.AreEqual(0, stack.ShownCount, "Enter on focused close button finishes dismissal");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.AreSame(outside, ui.Host.FocusedNode);
    }

    [TestMethod]
    public void RightToLeftFocusPauseAndSteadyFramesMatchFullRepaintAndAllocateNothing()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => { }),
            outside = Button("Outside", () => { })).Direction(LayoutDirection.RightToLeft), 600, 400);
        ui.Host.Direction = LayoutDirection.RightToLeft;

        Toast.Show(show, "Mirrored", InfoBarSeverity.Warning, durationMilliseconds: 2000, closable: true);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        var row = (RowLayout)toast.Children[0];
        Node closeButton = row.Children[2].Children[0];
        StackLayout actionButton = Button("Action", () => { });
        row.Add(actionButton);
        Finish(ui);

        Assert.IsTrue(closeButton.Focus());
        Finish(ui);
        AssertSameAsFullRepaint(ui, "RTL focused toast matches full repaint");

        ui.Window.Wait(TimeSpan.FromMilliseconds(3000));
        Assert.AreEqual(1, stack.ShownCount, "RTL toast stays paused while focused");

        // Steady focus transitions inside the toast and between the toast and window allocate nothing.
        long bytes = Allocations(() =>
        {
            actionButton.Focus();
            Finish(ui);
            closeButton.Focus();
            Finish(ui);
            outside.Focus();
            Finish(ui);
            closeButton.Focus();
            Finish(ui);
        });
        Assert.AreEqual(0, bytes, "focus-within pause and intra-toast focus moves allocate nothing");

        Assert.IsTrue(outside.Focus());
        ui.Window.Wait(TimeSpan.FromMilliseconds(1500));
        Assert.AreEqual(1, stack.ShownCount);
        ui.Window.Wait(TimeSpan.FromMilliseconds(500));
        Assert.AreEqual(0, stack.ShownCount);
    }

    [TestMethod]
    public void WindowBlurPausesTimeoutAndFocusRegainResumesRemainingTime()
    {
        StackLayout show = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: true)),
            Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100)); // Entrance finishes, then 100 ms elapses (~900 ms left).
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];

        ui.Window.SetFocused(false);
        Finish(ui);
        Assert.IsFalse(ui.Host.IsFocused);
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "timeout wait cancelled while window is blurred");
        AssertSameAsFullRepaint(ui, "blurred window with paused toast matches full repaint");

        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "paused while host window is blurred");
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);

        ui.Window.SetFocused(true);
        Finish(ui);
        Assert.IsTrue(ui.Host.IsFocused);
        Assert.AreEqual(1, ui.Host.Delays.SleeperCount, "remaining wait scheduled once window regains focus");
        AssertSameAsFullRepaint(ui, "refocused window with resumed toast matches full repaint");

        ui.Window.Wait(TimeSpan.FromMilliseconds(600));
        Assert.AreEqual(1, stack.ShownCount, "about 900 ms remained when focus returned");
        Assert.AreEqual(1f, toast.GroupOpacity, 0.001f);

        ui.Window.Wait(TimeSpan.FromMilliseconds(400));
        Assert.AreEqual(0, stack.ShownCount, "dismissed after remaining time");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount);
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
    public void ToastShownOrEnteringWhileWindowBlurredWaitsForFocusThenRunsFullDuration()
    {
        StackLayout show = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => Toast.Show("Saved", durationMilliseconds: 1000, closable: false))), 600, 400);

        // Window already blurred before ToastStack is created.
        ui.Window.SetFocused(false);
        Finish(ui);
        Toast.Show(show, "Early", durationMilliseconds: 1000, closable: false);
        Finish(ui);
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(1, stack.ShownCount);
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "no timer scheduled when stack opens in blurred window");

        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount);

        ui.Window.SetFocused(true);
        ui.Window.Wait(TimeSpan.FromMilliseconds(800));
        Assert.AreEqual(1, stack.ShownCount, "full 1000 ms duration counts once window focuses");
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(0, stack.ShownCount);

        // Window blurs mid-entrance.
        ui.Window.Click(show);
        Step(ui, 10); // ~160 ms into the 600 ms entrance.
        ui.Window.SetFocused(false);
        Finish(ui);
        Assert.AreEqual(1, stack.ShownCount);
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "no timer scheduled after entrance completes while blurred");

        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount);

        ui.Window.SetFocused(true);
        Finish(ui);
        Assert.AreEqual(1, ui.Host.Delays.SleeperCount);
        ui.Window.Wait(TimeSpan.FromMilliseconds(800));
        Assert.AreEqual(1, stack.ShownCount);
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(0, stack.ShownCount);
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
    public void EscapeKeyDismissesAllShownAndQueuedToastsAndRestoresFocus()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () =>
            {
                Toast.Show("First", durationMilliseconds: 10000, closable: true);
                Toast.Show("Second", durationMilliseconds: 10000, closable: false);
                Toast.Show("Third", durationMilliseconds: 10000, closable: true);
                Toast.Show("Fourth", durationMilliseconds: 10000, closable: true);
                Toast.Show("Queued", durationMilliseconds: 10000, closable: true);
            }),
            outside = Button("Outside", () => { })), 600, 400);

        ui.Window.Click(show);
        Finish(ui);
        var stack = ToastStack.Find(ui.Host)!;
        Assert.AreEqual(4, stack.ShownCount);
        Assert.AreEqual(1, stack.WaitingCount);

        Node firstClose = ((RowLayout)stack.Children[0].Children[0]).Children[2].Children[0];
        Node thirdClose = ((RowLayout)stack.Children[2].Children[0]).Children[2].Children[0];
        Assert.IsTrue(firstClose.Focus());
        Assert.IsTrue(thirdClose.Focus());
        Finish(ui);

        // Modified Escape does not dismiss.
        Assert.IsFalse(ui.Window.Press(Key.Escape, KeyModifiers.Alt));
        Assert.IsFalse(ui.Window.Press(Key.Escape, KeyModifiers.Shift));
        Finish(ui);
        Assert.AreEqual(4, stack.ShownCount);
        Assert.AreEqual(1, stack.WaitingCount);

        // Plain Escape dismisses all shown toasts (closable and non-closable) and drops queued ones.
        Assert.IsTrue(ui.Window.Press(Key.Escape));
        Assert.AreSame(show, ui.Host.FocusedNode, "focus restores outside all leaving toasts");
        Assert.AreEqual(0, stack.WaitingCount, "queued toasts cleared immediately");
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount, "all dismiss timers cancelled");

        SettleComparing(ui, "Escape key dismisses all toasts");
        Assert.AreEqual(0, stack.ShownCount);
        Assert.AreEqual(0, stack.WaitingCount);
        Assert.AreEqual(0, ui.Host.Delays.SleeperCount);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
        Assert.AreSame(show, ui.Host.FocusedNode);

        // Focus on a focusable non-closable toast node itself also supports Escape dismissal.
        Toast.Show(outside, "Standalone", durationMilliseconds: 10000, closable: false);
        Finish(ui);
        Node standalone = stack.Children[0];
        standalone.Focusable();
        Assert.IsTrue(outside.Focus());
        Assert.IsTrue(standalone.Focus());
        Finish(ui);
        Assert.IsTrue(ui.Window.Press(Key.Escape));
        Finish(ui);
        Assert.AreEqual(0, stack.ShownCount);
        Assert.AreSame(outside, ui.Host.FocusedNode);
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

    [TestMethod]
    public void WindowBlurAndKeyboardDismissalWorkInRightToLeftAndAllocateNothing()
    {
        StackLayout show = null!, outside = null!;
        using var ui = Harness.Open(() => Column(
            show = Button("Show", () => { }),
            outside = Button("Outside", () => { })).Direction(LayoutDirection.RightToLeft), 600, 400);
        ui.Host.Direction = LayoutDirection.RightToLeft;

        Toast.Show(show, "Mirrored", InfoBarSeverity.Warning, durationMilliseconds: 5000, closable: true);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        var stack = ToastStack.Find(ui.Host)!;
        Node toast = stack.Children[0];
        Node closeButton = ((RowLayout)toast.Children[0]).Children[2].Children[0];

        Assert.IsTrue(outside.Focus());
        Finish(ui);

        long bytes = Allocations(() =>
        {
            ui.Window.SetFocused(false);
            Finish(ui);
            ui.Window.SetFocused(true);
            Finish(ui);
        });
        Assert.AreEqual(0, bytes, "window blur and focus pause/resume allocate nothing");

        ui.Window.SetFocused(false);
        Finish(ui);
        AssertSameAsFullRepaint(ui, "RTL blurred window with paused toast");
        ui.Window.Wait(TimeSpan.FromMilliseconds(5000));
        Assert.AreEqual(1, stack.ShownCount, "RTL toast stays paused while window is blurred");

        ui.Window.SetFocused(true);
        Finish(ui);
        AssertSameAsFullRepaint(ui, "RTL refocused window with resumed toast");

        Assert.IsTrue(closeButton.Focus());
        Finish(ui);
        Assert.IsTrue(ui.Window.Press(Key.Delete));
        Assert.AreSame(outside, ui.Host.FocusedNode);
        SettleComparing(ui, "RTL Delete dismisses focused toast");
        Assert.AreEqual(0, stack.ShownCount);
    }
}
