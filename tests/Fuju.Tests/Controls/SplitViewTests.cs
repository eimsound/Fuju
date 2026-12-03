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
}
