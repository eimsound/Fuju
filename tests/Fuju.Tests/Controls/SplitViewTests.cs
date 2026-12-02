using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.Tests.Styling.StyleTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SplitViewTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private static bool IsEffectivelyVisible(Node node) =>
        node.IsVisible && node.Bounds.Size.Width > 0.1f && node.Bounds.Size.Height > 0.1f;

    [TestMethod]
    public void OverlayModeHidesClosedPaneAndOverlaysOpenPaneWithoutShrinkingContent()
    {
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v,
            Text("Pane"), Text("Main content"),
            displayMode: SplitViewDisplayMode.Overlay, openPaneLength: 200), 600, 400);
        Assert.IsFalse(view.PaneHost.IsVisible);
        Assert.AreEqual(new Rect(0, 0, 600, 400), view.ContentHost.Bounds);

        open.Value = true;
        Finish(ui);

        Assert.IsTrue(IsEffectivelyVisible(view.PaneHost));
        Assert.AreEqual(new Rect(0, 0, 200, 400), view.PaneHost.Bounds);
        Assert.AreEqual(new Rect(0, 0, 600, 400), view.ContentHost.Bounds);
    }

    [TestMethod]
    public void InlineModePushesContentAsideWhenOpen()
    {
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v,
            Text("Pane"), Text("Content"),
            displayMode: SplitViewDisplayMode.Inline, openPaneLength: 200), 600, 400);
        Assert.IsFalse(view.PaneHost.IsVisible);
        Assert.AreEqual(new Rect(0, 0, 600, 400), view.ContentHost.Bounds);

        open.Value = true;
        Finish(ui);

        Assert.IsTrue(IsEffectivelyVisible(view.PaneHost));
        Assert.AreEqual(new Rect(0, 0, 200, 400), view.PaneHost.Bounds);
        Assert.AreEqual(new Rect(200, 0, 400, 400), view.ContentHost.Bounds);
    }

    [TestMethod]
    public void CompactOverlayReservesCompactWidthAndExpandsOverContent()
    {
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v,
            Text("Pane"), Text("Content"),
            displayMode: SplitViewDisplayMode.CompactOverlay, openPaneLength: 240, compactPaneLength: 48), 600, 400);
        Assert.IsTrue(view.PaneHost.IsVisible);
        Assert.AreEqual(new Rect(0, 0, 48, 400), view.PaneHost.Bounds);
        Assert.AreEqual(new Rect(48, 0, 552, 400), view.ContentHost.Bounds);

        open.Value = true;
        Finish(ui);

        Assert.AreEqual(new Rect(0, 0, 240, 400), view.PaneHost.Bounds);
        Assert.AreEqual(new Rect(48, 0, 552, 400), view.ContentHost.Bounds);
    }

    [TestMethod]
    public void CompactInlineReservesCompactWidthClosedAndFullWidthOpen()
    {
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v,
            Text("Pane"), Text("Content"),
            displayMode: SplitViewDisplayMode.CompactInline, openPaneLength: 220, compactPaneLength: 50), 600, 400);
        Assert.AreEqual(new Rect(0, 0, 50, 400), view.PaneHost.Bounds);
        Assert.AreEqual(new Rect(50, 0, 550, 400), view.ContentHost.Bounds);

        open.Value = true;
        Finish(ui);

        Assert.AreEqual(new Rect(0, 0, 220, 400), view.PaneHost.Bounds);
        Assert.AreEqual(new Rect(220, 0, 380, 400), view.ContentHost.Bounds);
    }

    [TestMethod]
    public void EndPlacementAndRightToLeftMirroringPlacePaneOnExpectedSide()
    {
        SplitViewNode endLtr = null!;
        using (var ui = Harness.Open(() => endLtr = SplitView(Text("Pane"), Text("Content"), initiallyOpen: true,
            displayMode: SplitViewDisplayMode.Inline, panePlacement: SplitViewPanePlacement.End, openPaneLength: 180), 600, 300))
        {
            Assert.AreEqual(new Rect(0, 0, 420, 300), endLtr.ContentHost.Bounds);
            Assert.AreEqual(new Rect(420, 0, 180, 300), endLtr.PaneHost.Bounds);
        }

        SplitViewNode startRtl = null!;
        using (var ui = Harness.Open(() => (startRtl = SplitView(Text("Pane"), Text("Content"), initiallyOpen: true,
            displayMode: SplitViewDisplayMode.Inline, panePlacement: SplitViewPanePlacement.Start, openPaneLength: 180))
            .Direction(LayoutDirection.RightToLeft), 600, 300))
        {
            Assert.AreEqual(new Rect(0, 0, 420, 300), startRtl.ContentHost.Bounds);
            Assert.AreEqual(new Rect(420, 0, 180, 300), startRtl.PaneHost.Bounds);
        }

        SplitViewNode endRtl = null!;
        using (var ui = Harness.Open(() => (endRtl = SplitView(Text("Pane"), Text("Content"), initiallyOpen: true,
            displayMode: SplitViewDisplayMode.Inline, panePlacement: SplitViewPanePlacement.End, openPaneLength: 180))
            .Direction(LayoutDirection.RightToLeft), 600, 300))
        {
            Assert.AreEqual(new Rect(0, 0, 180, 300), endRtl.PaneHost.Bounds);
            Assert.AreEqual(new Rect(180, 0, 420, 300), endRtl.ContentHost.Bounds);
        }
    }

    [TestMethod]
    public void ClickingOutsideOverlayPaneLightDismissesWhileClickingInsideDoesNot()
    {
        var open = new Signal<bool>(true);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() =>
        {
            Node paneButton = Button("Inside", static () => { });
            return view = SplitView(() => open.Value, v => open.Value = v,
                paneButton, Text("Content"),
                displayMode: SplitViewDisplayMode.Overlay, openPaneLength: 200);
        }, 600, 400);
        Assert.IsTrue(open.Value);

        ui.Window.Click(80, 40);
        ui.Settle();
        Assert.IsTrue(open.Value);

        ui.Window.Click(450, 200);
        Finish(ui);
        Assert.IsFalse(open.Value);
        Assert.IsFalse(view.PaneHost.IsVisible);
    }

    [TestMethod]
    public void EscapeClosesOverlayModesButLeavesInlineModesOpen()
    {
        var open = new Signal<bool>(true);
        Node paneBtn = null!;
        SplitViewNode view = null!;

        using var ui = Harness.Open(() =>
        {
            paneBtn = Button("Pane action", static () => { });
            return view = SplitView(() => open.Value, v => open.Value = v,
                paneBtn, Text("Content"),
                displayMode: SplitViewDisplayMode.CompactOverlay, openPaneLength: 220, compactPaneLength: 48);
        }, 600, 400);
        paneBtn.Focus();
        PressKey(ui, NamedKey.Escape);
        Finish(ui);
        Assert.IsFalse(open.Value);

        view.DisplayMode = SplitViewDisplayMode.Inline;
        open.Value = true;
        Finish(ui);
        paneBtn.Focus();
        PressKey(ui, NamedKey.Escape);
        ui.Settle();
        Assert.IsTrue(open.Value);
    }

    [TestMethod]
    public void DimContentInOverlayChangesScrimFillAndKeepsLightDismiss()
    {
        var dim = new Signal<bool>(false);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() => view = SplitView(Text("Pane"), Text("Content"), initiallyOpen: true,
                displayMode: SplitViewDisplayMode.Overlay, openPaneLength: 200)
            .DimContentInOverlay(() => dim.Value), 600, 400);
        Node scrim = Find<StackLayout>(view, n => n.InteractionState?.Click is not null && n.Children.Length == 0);
        Assert.IsTrue(scrim.IsVisible);
        Color scrimColor = Light(SplitViewStyles.Scrim);
        bool hasScrim = false;
        foreach (Quad q in ui.Scene.Quads)
        {
            if (q.Background == scrimColor)
                hasScrim = true;
        }
        Assert.IsFalse(hasScrim);

        ui.Window.Click(450, 200);
        Finish(ui);
        Assert.IsFalse(view.IsPaneOpen);

        dim.Value = true;
        view.IsPaneOpen = true;
        Finish(ui);
        AssertColor(scrimColor, QuadAt(ui, scrim).Background);

        ui.Window.Click(450, 200);
        Finish(ui);
        Assert.IsFalse(view.IsPaneOpen);
    }

    [TestMethod]
    public void PaneAnimatesUnlessReducedMotionIsEnabled()
    {
        var open = new Signal<bool>(false);
        SplitViewNode animated = null!;

        using (var ui = Harness.Open(() => animated = SplitView(() => open.Value, v => open.Value = v,
            Text("Pane"), Text("Content"),
            displayMode: SplitViewDisplayMode.Inline, openPaneLength: 240), 600, 400))
        {
            open.Value = true;
            Step(ui, 3);
            float visibleEdge = animated.ContentHost.Bounds.Origin.X;
            Assert.IsGreaterThan(0f, visibleEdge);
            Assert.IsLessThan(240f, visibleEdge);
            Assert.IsLessThan(0f, animated.PaneHost.Bounds.Origin.X);

            Finish(ui);
            Assert.AreEqual(0f, animated.PaneHost.Bounds.Origin.X);
            Assert.AreEqual(240f, animated.ContentHost.Bounds.Origin.X);
        }

        open.Value = false;
        SplitViewNode reduced = null!;

        using (var ui = Harness.Open(() => reduced = SplitView(() => open.Value, v => open.Value = v,
            Text("Pane"), Text("Content"),
            displayMode: SplitViewDisplayMode.Inline, openPaneLength: 240), 600, 400))
        {
            ui.Host.Clock.ReducesMotion = true;
            open.Value = true;
            Step(ui, 1);
            Assert.AreEqual(0f, reduced.PaneHost.Bounds.Origin.X);
            Assert.AreEqual(240f, reduced.ContentHost.Bounds.Origin.X);
        }
    }

    [TestMethod]
    public void NavigationSemanticsAndModifiersUpdateLiveState()
    {
        var mode = new Signal<SplitViewDisplayMode>(SplitViewDisplayMode.CompactInline);
        var placement = new Signal<SplitViewPanePlacement>(SplitViewPanePlacement.Start);
        var openLen = new Signal<float>(200f);
        var compactLen = new Signal<float>(50f);
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;

        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v, Text("Nav"), Text("Body"))
            .DisplayMode(() => mode.Value)
            .PanePlacement(() => placement.Value)
            .OpenPaneLength(() => openLen.Value)
            .CompactPaneLength(() => compactLen.Value), 600, 400);
        SemanticTree tree = ui.Host.Semantics!;
        tree.Activate();
        ui.Settle();

        SemanticRecord nav = FindElement(tree, SemanticRole.Navigation);
        Assert.AreEqual(SemanticProperties.False, nav.Properties.Expanded);
        Assert.AreEqual(50f, view.PaneHost.Bounds.Size.Width);

        open.Value = true;
        openLen.Value = 260f;
        placement.Value = SplitViewPanePlacement.End;
        Finish(ui);

        nav = FindElement(tree, SemanticRole.Navigation);
        Assert.AreEqual(SemanticProperties.True, nav.Properties.Expanded);
        Assert.AreEqual(new Rect(340, 0, 260, 400), view.PaneHost.Bounds);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => view.OpenPaneLength = -1f);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => view.CompactPaneLength = float.NaN);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => view.DisplayMode = (SplitViewDisplayMode)99);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => view.PanePlacement = (SplitViewPanePlacement)99);
    }
}
