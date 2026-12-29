using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class SplitViewTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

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
        Assert.IsFalse(open.Value);

        view.DisplayMode = SplitViewDisplayMode.Inline;
        open.Value = true;
        Finish(ui);
        paneBtn.Focus();
        PressKey(ui, NamedKey.Escape);
        Assert.IsTrue(open.Value);
    }

    [TestMethod]
    [DataRow(SplitViewDisplayMode.Overlay, 350, 120)]
    [DataRow(SplitViewDisplayMode.CompactOverlay, 350, 120)]
    [DataRow(SplitViewDisplayMode.Inline, 200, 100)]
    [DataRow(SplitViewDisplayMode.CompactInline, 200, 200)]
    public void ThePaneOpensAndClosesInTheTimeOfItsDisplayMode(SplitViewDisplayMode mode, int opens, int closes)
    {
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;
        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v, Text("Pane"), Text("Content"), displayMode: mode), 600, 400);

        open.Value = true;
        Assert.AreEqual(opens, MillisecondsUntil(1), 17);
        Assert.AreEqual(320, view.PaneLength);
        open.Value = false;
        Assert.AreEqual(closes, MillisecondsUntil(0), 17);
        Assert.AreEqual(mode is SplitViewDisplayMode.CompactOverlay or SplitViewDisplayMode.CompactInline ? 48 : 0, view.PaneLength);

        int MillisecondsUntil(float progress)
        {
            Step(ui, 2); // The state applies in the first frame, and the animation counts from the second.
            int frames = 0;
            while (view.PaneOpenProgress != progress && ui.Window.Frame())
                frames++;
            return frames * 16;
        }
    }

    [TestMethod]
    public void ADisplayModeThatChangesWithTheStateAppliesAtOnce()
    {
        var narrow = new Signal<bool>(false);
        SplitViewNode view = null!;
        using var ui = Harness.Open(() => view = SplitView(() => !narrow.Value, _ => { }, Text("Pane"), Text("Content"))
            .DisplayMode(() => narrow.Value ? SplitViewDisplayMode.CompactOverlay : SplitViewDisplayMode.CompactInline), 600, 400);
        Assert.AreEqual(320, view.ContentHost.Bounds.X);

        narrow.Value = true;
        ui.Window.Frame();
        Assert.AreEqual(0, view.PaneOpenProgress);
        Assert.AreEqual(new Rect(0, 0, 48, 400), view.PaneHost.Bounds);
        Assert.AreEqual(48, view.ContentHost.Bounds.X);
    }

    [TestMethod]
    public void TheDimmingFadesWithThePaneAndTheClosedStripTakesTheInlineLookAgain()
    {
        var open = new Signal<bool>(false);
        SplitViewNode view = null!;
        using var ui = Harness.Open(() => view = SplitView(() => open.Value, v => open.Value = v, Text("Pane"), Text("Content"),
            displayMode: SplitViewDisplayMode.CompactOverlay, dimContentInOverlay: true), 600, 400);
        Node scrim = view.Children[1];
        Assert.IsFalse(scrim.IsVisible);

        open.Value = true;
        Step(ui, 4);
        Assert.IsTrue(scrim.IsVisible);
        Assert.AreEqual(view.PaneOpenProgress, scrim.GroupOpacity);
        Assert.IsTrue(scrim.GroupOpacity is > 0 and < 1, "part way: " + scrim.GroupOpacity);
        Finish(ui);
        Assert.AreEqual(SplitViewStyles.OverlayPane, view.PaneHost.StyleData.Variant);

        open.Value = false;
        Step(ui, 3);
        Assert.IsTrue(scrim.IsVisible, "it fades out");
        Finish(ui);
        Assert.IsFalse(scrim.IsVisible);
        Assert.AreEqual(SplitViewStyles.InlinePane, view.PaneHost.StyleData.Variant, "no shadow is left on the strip");
    }

    [TestMethod]
    public void TheGripResizesThePaneAtEitherEdgeMirroredAndWritesTheApplicationsWidth()
    {
        var width = new Signal<float>(300);
        var open = new Signal<bool>(true);
        SplitViewNode view = null!;
        using var ui = Fuju.Testing.UITest.Mount(() => view = SplitView(() => open.Value, v => open.Value = v, Text("Pane"), Text("Content"),
                displayMode: SplitViewDisplayMode.Inline)
            .OpenPaneLength(() => width.Value, w => width.Value = w)
            .PaneResizable(200, 400), new Size(1000, 400));
        Node grip = view.PaneResizeGrip!;
        Assert.AreEqual(new Rect(298, 0, 9, 400), Fuju.Testing.UITest.BoundsOf(grip), "2 px over the pane");
        Drag(50);
        Assert.AreEqual(350, width.Value);
        Assert.AreEqual(350, view.ContentHost.Bounds.X);

        view.PanePlacement = SplitViewPanePlacement.End;
        ui.RunUntilIdle();
        Assert.AreEqual(new Rect(643, 0, 9, 400), Fuju.Testing.UITest.BoundsOf(grip));
        Drag(-20);
        Assert.AreEqual(370, width.Value, "a pane at the end grows leftwards");

        view.Direction(LayoutDirection.RightToLeft);
        ui.RunUntilIdle();
        Drag(500);
        Assert.AreEqual(400, width.Value, "mirrored it grows rightwards, to the maximum");

        open.Value = false;
        ui.RunAnimations();
        Assert.IsFalse(grip.IsVisible, "a closed pane has no grip");

        void Drag(float distance)
        {
            Point c = Fuju.Testing.UITest.CenterOf(grip);
            ui.Drag(grip, new Point(c.X + distance, c.Y));
            ui.RunUntilIdle();
        }
    }
}
