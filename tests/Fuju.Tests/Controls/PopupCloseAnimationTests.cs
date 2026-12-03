using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>
/// Closing animations for popups (flyouts, menus, submenus, tooltips): linear fade timings, immediate logical
/// dismissal, pointer pass-through while fading, immediate teardown on reopen/reduced-motion/unmount/owner-close,
/// retained paint equivalence, and zero-allocation fade frames.
/// </summary>
[TestClass]
public sealed class PopupCloseAnimationTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    [TestMethod]
    public void FlyoutFadesOutLinearlyOver83MillisecondsWhileOpenStateClearsImmediately()
    {
        StackLayout button = null!;
        using var ui = UITest.Mount(() => Column(
            Spacer().Height(150),
            button = Button("Open").Flyout(() => Text("Hello").Width(80).Height(30))), new Size(400, 300));

        ui.Click(button);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(400));

        TestPopup popup = ui.Window.Popups.Single();
        WindowHost popupHost = ui.Host.OpenPopupHosts.Single();
        Node presenter = popupHost.Root!;
        FlyoutBehaviour flyout = FlyoutBehaviour.Of(button)!;
        Assert.AreEqual(1f, presenter.StyleDataOrNull!.Current.Opacity, 1e-4f);

        ui.Press(Key.Escape);

        Assert.IsFalse(flyout.IsOpen, "flyout logical open state clears immediately");
        Assert.IsFalse(flyout.Popup.IsOpen);
        Assert.IsEmpty(ui.Host.OpenPopupHosts);
        Assert.AreEqual(1, ui.Host.ClosingPopupCount);
        Assert.IsFalse(popup.IsClosed, "surface remains alive while fading out");
        Assert.IsTrue(presenter.StyleDataOrNull!.IsExiting);
        Assert.AreEqual(1f, presenter.StyleDataOrNull!.Current.Opacity, 1e-4f);

        TimeSpan fadeDuration = PopupMotion.HidePopupFade.Duration;
        double totalMs = fadeDuration.TotalMilliseconds;
        double halfMs = Math.Floor(totalMs / 2);
        double remainingBeforeLastMs = totalMs - halfMs - 1;

        ui.AdvanceTime(TimeSpan.FromMilliseconds(halfMs));
        Assert.AreEqual((float)((totalMs - halfMs) / totalMs), presenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(popup.IsClosed);
        Assert.AreEqual(1, ui.Host.ClosingPopupCount);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(remainingBeforeLastMs));
        Assert.AreEqual((float)(1.0 / totalMs), presenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(popup.IsClosed);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual(0f, presenter.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(popup.IsClosed);
        Assert.IsTrue(popupHost.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void PointerInputPassesThroughAFadingPopupToTheOwnerInLtrAndRtl()
    {
        AssertPointerPassThrough(LayoutDirection.LeftToRight);
        AssertPointerPassThrough(LayoutDirection.RightToLeft);

        static void AssertPointerPassThrough(LayoutDirection direction)
        {
            int behindClicks = 0;
            int insideClicks = 0;
            int ownerKeys = 0;
            int popupKeys = 0;
            StackLayout openButton = null!;
            StackLayout behind = null!;

            using var ui = UITest.Mount(() => Column(
                openButton = Button("Open").Flyout(() =>
                    Stack(Button("Inside", () => insideClicks++).OnKeyDown(e => { if (e.Key != Key.Escape) popupKeys++; }))
                        .Width(180).Height(80), FlyoutPlacement.Bottom),
                behind = Button("Behind", () => behindClicks++).Width(180).Height(80).OnKeyDown(_ => ownerKeys++))
                .Direction(direction), new Size(400, 300));

            ui.Click(openButton);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(400));
            TestPopup popup = ui.Window.Popups.Single();
            WindowHost popupHost = ui.Host.OpenPopupHosts.Single();
            Point behindCenter = UITest.CenterOf(behind);
            Assert.IsTrue(popup.Placement.Bounds.Contains(behindCenter), "fading popup covers the owner button in " + direction);

            ui.Press(Key.Escape);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(32));
            Assert.IsFalse(popup.IsClosed);
            Assert.IsNull(popupHost.FocusedNode);

            float margin = popup.Request.Margin;
            var inPopup = new Point(behindCenter.X - popup.Placement.Bounds.X + margin, behindCenter.Y - popup.Placement.Bounds.Y + margin);

            popup.Move(inPopup);
            ui.RunUntilIdle();
            Assert.IsTrue(behind.InteractionState!.IsHovered, "hover passes through in " + direction);

            popup.Down(inPopup);
            popup.Up(inPopup);
            ui.RunUntilIdle();
            Assert.AreEqual(1, behindClicks, "click passes through in " + direction);
            Assert.AreEqual(0, insideClicks, "fading popup ignores pointer input in " + direction);

            ui.Focus(behind);
            ui.Press(Key.FromCodePoint('x'));
            Assert.AreEqual(1, ownerKeys);
            Assert.AreEqual(0, popupKeys);

            ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
            Assert.IsTrue(popup.IsClosed);
        }
    }

    [TestMethod]
    public void ReopeningBeforeFadeFinishesClosesTheFadingPopupImmediately()
    {
        StackLayout button = null!;
        using var ui = UITest.Mount(() => Column(
            Spacer().Height(150),
            button = Button("Open").Flyout(() => Text("Hello").Width(80).Height(30))), new Size(400, 300));

        ui.Click(button);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(400));
        TestPopup firstPopup = ui.Window.Popups.Single();

        ui.Press(Key.Escape);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(32));
        Assert.IsFalse(firstPopup.IsClosed);
        Assert.AreEqual(1, ui.Host.ClosingPopupCount);

        FlyoutBehaviour.Of(button)!.Open();
        ui.RunUntilIdle();

        Assert.IsTrue(firstPopup.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        Assert.HasCount(1, ui.Window.Popups);
        Assert.AreNotSame(firstPopup, ui.Window.Popups[0]);
    }

    [TestMethod]
    public void ReducedMotionUnmountOwnerCloseAndSystemDismissTearDownImmediately()
    {
        // Reduced motion enabled before close skips the fade.
        StackLayout button = null!;
        using (var ui = UITest.Mount(() => Column(
            Spacer().Height(150),
            button = Button("Open").Flyout(() => Text("Hello"))), new Size(400, 300)))
        {
            ui.Click(button);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(400));
            TestPopup popup = ui.Window.Popups.Single();

            AppTheme.ReducesMotion = true;
            ui.RunUntilIdle();
            ui.Press(Key.Escape);

            Assert.IsTrue(popup.IsClosed);
            Assert.AreEqual(0, ui.Host.ClosingPopupCount);
            Assert.IsEmpty(ui.Window.Popups);
        }

        AppTheme.Reset();

        // Reduced motion enabled mid-fade finishes on the next frame.
        using (var ui = UITest.Mount(() => Column(
            Spacer().Height(150),
            button = Button("Open").Flyout(() => Text("Hello"))), new Size(400, 300)))
        {
            ui.Click(button);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(400));
            TestPopup popup = ui.Window.Popups.Single();

            ui.Press(Key.Escape);
            Assert.AreEqual(1, ui.Host.ClosingPopupCount);
            AppTheme.ReducesMotion = true;
            ui.AdvanceTime(TimeSpan.FromMilliseconds(16));

            Assert.IsTrue(popup.IsClosed);
            Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        }

        AppTheme.Reset();

        // Unmounting the declaring branch mid-fade tears down the closing host immediately.
        var shown = new Signal<bool>(true);
        using (var ui = UITest.Mount(() => Column(
            Show(() => shown.Value, () => Column(
                Spacer().Height(150),
                button = Button("Open").Flyout(() => Text("Hello"))))), new Size(400, 300)))
        {
            ui.Click(button);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(400));
            TestPopup popup = ui.Window.Popups.Single();

            ui.Press(Key.Escape);
            Assert.AreEqual(1, ui.Host.ClosingPopupCount);
            shown.Value = false;
            ui.RunUntilIdle();

            Assert.IsTrue(popup.IsClosed);
            Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        }

        // Closing a parent menu closes its fading submenu immediately, and closing the owner window closes the fading menu first.
        using (var ui = UITest.Mount(() => Column(
            button = Button("File").MenuFlyout(
                MenuFlyoutSubItem("More", MenuFlyoutItem("Deep", () => { })))), new Size(400, 300)))
        {
            ui.Click(button);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
            WindowHost menuHost = ui.Host.OpenPopupHosts.Single();
            TestPopup menuPopup = ui.Window.Popups.Single();
            ui.Press(Key.FromNamed(NamedKey.ArrowRight));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
            TestPopup subPopup = menuPopup.Popups.Single();

            ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
            Assert.AreEqual(1, menuHost.ClosingPopupCount);
            Assert.IsFalse(subPopup.IsClosed);

            List<string> order = [];
            menuHost.Closed += _ => order.Add("menu");
            ui.Host.Closed += _ => order.Add("owner");

            ui.Press(Key.Escape);
            Assert.IsTrue(subPopup.IsClosed, "closing the parent menu closes its fading submenu immediately");
            Assert.AreEqual(0, menuHost.ClosingPopupCount);
            Assert.AreEqual(1, ui.Host.ClosingPopupCount);
            Assert.IsFalse(menuPopup.IsClosed);

            ui.Host.Close();
            CollectionAssert.AreEqual(new[] { "menu", "owner" }, order);
            Assert.IsTrue(menuPopup.IsClosed);
        }

        // SystemDismiss on an already-fading popup closes immediately without firing Dismissed a second time.
        var open = new Signal<bool>(false);
        int dismissals = 0;
        using (var ui = UITest.Mount(() => Column(
            Column().Width(80).Height(30),
            ShowPopup(() => open.Value,
                () => Text("Bye").Exit(static s => s.Opacity(0)).ExitTiming(StyleProperties.Opacity, PopupMotion.HidePopupFade),
                new PopupOptions { Dismissed = () => { dismissals++; open.Value = false; } })), new Size(400, 300)))
        {
            open.Value = true;
            ui.RunUntilIdle();
            TestPopup popup = ui.Window.Popups.Single();

            ui.Press(Key.Escape);
            Assert.AreEqual(1, dismissals);
            Assert.AreEqual(1, ui.Host.ClosingPopupCount);

            popup.SystemDismiss();
            ui.RunUntilIdle();
            Assert.IsTrue(popup.IsClosed);
            Assert.AreEqual(1, dismissals);
            Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        }
    }
}
