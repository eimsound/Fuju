using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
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

    private static (Quad[] Quads, MonoSprite[] Sprites, ShadowPrimitive[] Shadows, LayerComposite[] Composites, Batch[] Batches, LayerInfo[] Layers) Snapshot(Scene scene) =>
        (scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.Shadows.ToArray(), scene.LayerComposites.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());

    private static void AssertSameAsFullRepaint(TestWindow window, WindowHost host, string what)
    {
        var retained = Snapshot(window.TestRenderer.LastScene!);
        host.InvalidatePaint();
        Assert.IsTrue(window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        var full = Snapshot(window.TestRenderer.LastScene!);
        CollectionAssert.AreEqual(full.Quads, retained.Quads, what + ": quads");
        CollectionAssert.AreEqual(full.Sprites, retained.Sprites, what + ": sprites");
        CollectionAssert.AreEqual(full.Shadows, retained.Shadows, what + ": shadows");
        CollectionAssert.AreEqual(full.Composites, retained.Composites, what + ": composites");
        CollectionAssert.AreEqual(full.Batches, retained.Batches, what + ": batches");
        CollectionAssert.AreEqual(full.Layers, retained.Layers, what + ": layers");
    }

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

        ui.AdvanceTime(TimeSpan.FromMilliseconds(41));
        Assert.AreEqual(42f / 83f, presenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(popup.IsClosed);
        Assert.AreEqual(1, ui.Host.ClosingPopupCount);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(41));
        Assert.AreEqual(1f / 83f, presenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(popup.IsClosed);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual(0f, presenter.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(popup.IsClosed);
        Assert.IsTrue(popupHost.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void MenuAndSubmenuFadeOutLinearlyOver83Milliseconds()
    {
        StackLayout button = null!;
        using var ui = UITest.Mount(() => Column(
            button = Button("File").MenuFlyout(
                MenuFlyoutItem("One", () => { }),
                MenuFlyoutSubItem("More", MenuFlyoutItem("Deep", () => { })),
                MenuFlyoutItem("Two", () => { }))), new Size(400, 300));

        ui.Click(button);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
        WindowHost menuHost = ui.Host.OpenPopupHosts.Single();
        TestPopup menuPopup = ui.Window.Popups.Single();

        ui.Press(Key.FromNamed(NamedKey.ArrowDown));
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
        WindowHost subHost = menuHost.OpenPopupHosts.Single();
        TestPopup subPopup = menuPopup.Popups.Single();
        Node subPresenter = subHost.Root!;

        ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
        Assert.IsEmpty(menuHost.OpenPopupHosts);
        Assert.AreEqual(1, menuHost.ClosingPopupCount);
        Assert.IsFalse(subPopup.IsClosed);
        Assert.IsFalse(menuPopup.IsClosed);
        Assert.AreEqual(1f, subPresenter.StyleDataOrNull!.Current.Opacity, 1e-4f);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(41));
        Assert.AreEqual(42f / 83f, subPresenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(subPopup.IsClosed);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(42));
        Assert.IsTrue(subPopup.IsClosed);
        Assert.AreEqual(0, menuHost.ClosingPopupCount);
        Assert.IsFalse(menuPopup.IsClosed, "parent menu stays open");

        Node menuPresenter = menuHost.Root!;
        ui.Press(Key.Escape);
        Assert.IsEmpty(ui.Host.OpenPopupHosts);
        Assert.AreEqual(1, ui.Host.ClosingPopupCount);
        Assert.IsFalse(menuPopup.IsClosed);
        Assert.AreEqual(1f, menuPresenter.StyleDataOrNull!.Current.Opacity, 1e-4f);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(41));
        Assert.AreEqual(42f / 83f, menuPresenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(menuPopup.IsClosed);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(42));
        Assert.IsTrue(menuPopup.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void ToolTipFadesOutLinearlyOver167Milliseconds()
    {
        StackLayout button = null!;
        using var ui = UITest.Mount(() => Column(
            Spacer().Height(100),
            button = Button("Tip", () => { }).ToolTip("Helpful words")), new Size(400, 300));

        ui.Hover(button);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(850));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(200));

        TestPopup tipPopup = ui.Window.Popups.Single();
        WindowHost tipHost = ui.Host.OpenPopupHosts.Single();
        Node tipPresenter = tipHost.Root!;
        Assert.AreEqual(1f, tipPresenter.StyleDataOrNull!.Current.Opacity, 1e-4f);

        ui.Unhover();
        Assert.IsFalse(ToolTipBehaviour.Of(button)!.IsOpen);
        Assert.IsEmpty(ui.Host.OpenPopupHosts);
        Assert.AreEqual(1, ui.Host.ClosingPopupCount);
        Assert.IsFalse(tipPopup.IsClosed);
        Assert.AreEqual(1f, tipPresenter.StyleDataOrNull!.Current.Opacity, 1e-4f);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(83));
        Assert.AreEqual(84f / 167f, tipPresenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(tipPopup.IsClosed);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(83));
        Assert.AreEqual(1f / 167f, tipPresenter.StyleDataOrNull!.Current.Opacity, 1e-3f);
        Assert.IsFalse(tipPopup.IsClosed);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(1));
        Assert.AreEqual(0f, tipPresenter.StyleDataOrNull!.Current.Opacity, 1e-4f);
        Assert.IsTrue(tipPopup.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        Assert.IsEmpty(ui.Window.Popups);
    }

    [TestMethod]
    public void ComboBoxStillClosesImmediatelyWithoutAFadingHost()
    {
        var selected = new Signal<string?>("A");
        ComboBoxNode<string, string> box = null!;
        using var ui = UITest.Mount(() => Column(
            box = ComboBox(() => selected.Value, v => selected.Value = v, ["A", "B"]).Width(140)), new Size(400, 300));

        ui.Click(box);
        Assert.HasCount(1, ui.Window.Popups);

        ui.Press(Key.Escape);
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

    [TestMethod]
    public void ClosingPopupWhileStillEnteringFadesFromCurrentOpacity()
    {
        StackLayout button = null!;
        using var ui = UITest.Mount(() => Column(
            Spacer().Height(150),
            button = Button("Open").Flyout(() => Text("Hello").Width(80).Height(30))), new Size(400, 300));

        ui.Click(button);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(120));

        TestPopup popup = ui.Window.Popups.Single();
        Node presenter = ui.Host.OpenPopupHosts.Single().Root!;
        float beforeClose = presenter.StyleDataOrNull!.Current.Opacity;
        Assert.IsGreaterThan(0f, beforeClose);
        Assert.IsLessThan(1f, beforeClose);

        ui.Press(Key.Escape);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(41));
        float midFade = presenter.StyleDataOrNull!.Current.Opacity;
        Assert.IsGreaterThan(0f, midFade);
        Assert.IsLessThan(beforeClose, midFade);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
        Assert.IsTrue(popup.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
    }

    [TestMethod]
    public void ClosingBeforeFirstFrameTearsDownImmediately()
    {
        var open = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            Column().Width(80).Height(30),
            ShowPopup(() => open.Value,
                () => Text("Instant").Exit(static s => s.Opacity(0)).ExitTiming(StyleProperties.Opacity, PopupMotion.HidePopupFade))), 400, 300);

        open.Value = true;
        ui.Platform.DrainPosted();
        Assert.IsTrue(ui.Window.Frame());
        TestPopup popup = ui.Window.Popups.Single();
        Assert.AreEqual(0, ui.Host.OpenPopupHosts[0].RenderedFrames);

        open.Value = false;
        ui.Platform.DrainPosted();
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(popup.IsClosed);
        Assert.AreEqual(0, ui.Host.ClosingPopupCount);
    }

    [TestMethod]
    public void RetainedPaintAndMaterialOpacityMatchFullRepaintAndAllocateNothing()
    {
        // Flyout with material: retained paint matches full repaint and material opacity follows fade.
        StackLayout flyoutButton = null!;
        using (var ui = Harness.Open(() => Column(
            Spacer().Height(150),
            flyoutButton = Button("Open").Flyout(() => Text("Hello").Width(80).Height(30))),
            400, 300, configure: p => p.MaterialSupport = MaterialSupport.Full))
        {
            ui.Window.Click(flyoutButton);
            ui.Pump();
            TestPopup popup = ui.Window.Popups.Single();
            WindowHost popupHost = ui.Host.OpenPopupHosts.Single();
            Node presenter = popupHost.Root!;

            FlyoutBehaviour.Of(flyoutButton)!.Close();
            ui.Platform.DrainPosted();
            Assert.IsTrue(ui.Window.Frame());
            Assert.IsTrue(popup.Frame()); // t_close = 0: opacity 1
            AssertSameAsFullRepaint(popup, popupHost, "flyout close start");

            Assert.IsTrue(popup.Frame()); // +16 ms
            float opacity16 = presenter.StyleDataOrNull!.Current.Opacity;
            Assert.IsGreaterThan(0f, opacity16);
            Assert.IsLessThan(1f, opacity16);
            Assert.AreEqual(opacity16, popup.Material.Opacity, 1e-4f);
            AssertSameAsFullRepaint(popup, popupHost, "flyout close 16 ms");

            Assert.IsTrue(popup.Frame()); // +32 ms
            float opacity32 = presenter.StyleDataOrNull!.Current.Opacity;
            Assert.IsLessThan(opacity16, opacity32);
            Assert.AreEqual(opacity32, popup.Material.Opacity, 1e-4f);
            AssertSameAsFullRepaint(popup, popupHost, "flyout close 32 ms");

            ui.Pump();
            Assert.IsTrue(popup.IsClosed);
            Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        }

        // ToolTip fade-out frames allocate nothing once warmed.
        StackLayout tipButton = null!;
        using (var ui = Harness.Open(() => Column(
            Spacer().Height(100),
            tipButton = Button("Tip", () => { }).ToolTip("Helpful words")),
            400, 300, configure: p => p.MaterialSupport = MaterialSupport.Full))
        {
            Point center = UITest.CenterOf(tipButton);
            ui.Window.Move(center.X, center.Y);
            ui.Window.Wait(TimeSpan.FromMilliseconds(900));
            ui.Pump();
            TestPopup tipPopup = ui.Window.Popups.Single();

            ui.Window.Move(390, 290);
            ui.Platform.DrainPosted();
            Assert.IsTrue(ui.Window.Frame());
            // Warm up close start and first two fade frames (layer + material + tick).
            Assert.IsTrue(tipPopup.Frame(TimeSpan.FromMilliseconds(1)));
            Assert.IsTrue(tipPopup.Frame(TimeSpan.FromMilliseconds(1)));
            Assert.IsTrue(tipPopup.Frame(TimeSpan.FromMilliseconds(1)));

            long bytes = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 20; i++)
                    tipPopup.Frame(TimeSpan.FromMilliseconds(1));
                bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            }

            Assert.AreEqual(0, bytes, "popup closing fade frames allocate nothing");
            ui.Pump();
            Assert.IsTrue(tipPopup.IsClosed);
            Assert.AreEqual(0, ui.Host.ClosingPopupCount);
        }
    }
}
