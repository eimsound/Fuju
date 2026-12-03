using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.Fluent.FluentUI;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class NavigationAndCommandTests
{
    [TestMethod]
    public void NavigationViewSwitchesTiersSelectsNestedItemsFiresBackAndReplays()
    {
        var selected = new Signal<string?>("home");
        var width = new Signal<float>(1000);
        int backCount = 0;
        var canBack = new Signal<bool>(true);
        NavigationViewNode nav = null!;

        using var ui = Harness.Open(() => Stack(
            nav = NavigationView(
                () => selected.Value,
                k => selected.Value = k,
                [
                    NavigationViewItem("home", "Home"),
                    NavigationViewItem("group", "Group",
                        children: [NavigationViewItem("sub", "SubItem")]),
                ],
                () => Text(() => selected.Value ?? ""),
                showBackButton: true,
                onBack: () => backCount++,
                compactThreshold: 600,
                expandedThreshold: 900,
                isBackEnabled: () => canBack.Value).Width(() => width.Value).Height(400)), 1050, 420);

        Assert.IsTrue(nav.IsPaneOpen, "expanded tier opens pane");
        AssertSameAsFullRepaint(ui, "NavigationView expanded");

        // Expand nested item group and select child.
        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "Group"));
        Finish(ui);
        ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "SubItem"));
        Finish(ui);
        Assert.AreEqual("sub", selected.Value);

        // Adaptive threshold transitions: Expanded (1000) -> Compact (700) -> Minimal (450).
        width.Value = 700;
        Finish(ui);
        Assert.IsFalse(nav.IsPaneOpen, "compact tier closes expanded inline pane");

        width.Value = 450;
        Finish(ui);
        Assert.IsFalse(nav.IsPaneOpen, "minimal tier starts closed");
        AssertSameAsFullRepaint(ui, "NavigationView minimal");

        // Back button enabled/disabled reactivity.
        ui.Host.Semantics!.Activate();
        Finish(ui);
        AccessibleElement backEl = ui.Host.ReadAccessibility()!.DescendantsAndSelf()
            .Single(e => e.Role == SemanticRole.Button && e.Name == "Back");
        Point backCenter = new(backEl.Bounds.X + backEl.Bounds.Width * 0.5f, backEl.Bounds.Y + backEl.Bounds.Height * 0.5f);
        ui.Window.Click(backCenter);
        Finish(ui);
        Assert.AreEqual(1, backCount);

        canBack.Value = false;
        Finish(ui);
        ui.Window.Click(backCenter);
        Finish(ui);
        Assert.AreEqual(1, backCount);
    }

    [TestMethod]
    public void CommandBarAndBreadcrumbBarOverflowInvokeRtlAndReplayWork()
    {
        var barWidth = new Signal<float>(520);
        var wrapped = new Signal<bool>(false);
        int saves = 0;
        CommandBarNode bar = null!;

        using (var ui = Harness.Open(() => Column(
            bar = CommandBar(
                [
                    AppBarButton("New", () => { }),
                    AppBarButton("Save", () => saves++),
                    AppBarButton("Share", () => { }),
                    AppBarButton("Export", () => { }),
                ],
                secondaryCommands: [AppBarToggleButton("Wrap", () => wrapped.Value, v => wrapped.Value = v)])
                .Width(() => barWidth.Value)).Padding(8), 600, 240))
        {
            Assert.AreEqual(0, bar.OverflowCount);
            AssertSameAsFullRepaint(ui, "CommandBar wide");

            barWidth.Value = 160;
            Finish(ui);
            Assert.IsGreaterThan(0, bar.OverflowCount, "narrowing pushes trailing primary commands into overflow");
            Assert.IsTrue(bar.OverflowButton.IsVisible);

            ui.Window.Click(bar.OverflowButton);
            ui.Settle();
            Assert.HasCount(2, ui.Platform.Windows, "overflow popup opens");
            TestWindow popup = ui.Platform.Windows[1];
            popup.Settle(400);
            popup.Click(Find<TextNode>(MenuBehaviour.Of(bar.OverflowButton)!.Popup.Opened!.Root!, t => t.Content == "Wrap"));
            Finish(ui);
            Assert.IsTrue(wrapped.Value);
        }

        // BreadcrumbBar: item click, collapse at narrow width, and RTL direction.
        (string Item, int Index)? clicked = null;
        var crumbWidth = new Signal<float>(500);
        BreadcrumbBarNode<string> crumbs = null!;
        string[] path = ["Root", "Projects", "Fuju", "Controls", "Navigation"];

        using (var ui = Harness.Open(() => Column(
            crumbs = BreadcrumbBar(() => path, (item, idx) => clicked = (item, idx)).Width(() => crumbWidth.Value))
            .Direction(LayoutDirection.RightToLeft), 560, 140))
        {
            Node rootText = Find<TextNode>(ui.Root, t => t.Content == "Root");
            Node navText = Find<TextNode>(ui.Root, t => t.Content == "Navigation");
            Assert.IsGreaterThan(navText.BoundsInWindow.Left, rootText.BoundsInWindow.Left, "RTL places root on right");

            ui.Window.Click(rootText);
            Finish(ui);
            Assert.AreEqual(("Root", 0), clicked);

            crumbWidth.Value = 220;
            Finish(ui);
            Assert.IsGreaterThan(0, crumbs.CollapsedCount);
            Assert.IsTrue(crumbs.EllipsisButton.IsVisible);
            AssertSameAsFullRepaint(ui, "BreadcrumbBar collapsed RTL");
        }
    }
}
