using Fuju.Platform;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The drawn menu bar: building it, opening its menus, moving between them, its tab stop, mirroring, repaint and allocations.</summary>
[TestClass]
public sealed class MenuBarTests
{
    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    private sealed class Model
    {
        public readonly List<string> Invoked = [];
        public readonly Signal<bool> EditEnabled = new(true);
        public readonly Signal<bool> Wrap = new(false);
    }

    private static MenuBarItem[] Items(Model m) =>
    [
        MenuBarItem("File",
            MenuFlyoutItem("Open", () => m.Invoked.Add("open"), accelerator: "Ctrl+O"),
            MenuFlyoutSeparator(),
            MenuFlyoutItem("Quit", () => m.Invoked.Add("quit"))),
        MenuBarItem("Edit", () => m.EditEnabled.Value,
            MenuFlyoutItem("Copy", () => m.Invoked.Add("copy")),
            ToggleMenuFlyoutItem("Word wrap", () => m.Wrap.Value, v => m.Wrap.Value = v)),
        MenuBarItem("View",
            MenuFlyoutItem("Zoom", () => m.Invoked.Add("zoom"))),
    ];

    private static (Harness Ui, MenuBarNode Bar, StackLayout Before, StackLayout After) Open(Model m, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        MenuBarNode bar = null!;
        StackLayout before = null!, after = null!;
        Harness ui = Harness.Open(() => Column(
            before = Button("Before"),
            bar = MenuBar(Items(m)),
            after = Button("After")).Direction(direction), 500, 400);
        return (ui, bar, before, after);
    }

    private static int OpenIndex(MenuBarNode bar)
    {
        for (int i = 0; i < bar.ItemButtons.Length; i++)
        {
            if (MenuBehaviour.Of(bar.ItemButtons[i])!.IsOpen)
                return i;
        }

        return -1;
    }

    [TestMethod]
    public void ABarIsBuiltWithOneItemPerMenuInOrder()
    {
        var m = new Model();
        var (ui, bar, _, _) = Open(m);
        using (ui)
        {
            Assert.AreEqual(3, bar.Items.Length);
            Assert.AreEqual(3, bar.ItemButtons.Length);
            Assert.AreEqual("File", Find<TextNode>(bar.ItemButtons[0]).Content);
            Assert.AreEqual("View", Find<TextNode>(bar.ItemButtons[2]).Content);
            Assert.IsLessThan(UITest.BoundsOf(bar.ItemButtons[1]).X, UITest.BoundsOf(bar.ItemButtons[0]).X);
            Assert.IsGreaterThanOrEqualTo(MenuBarStyles.MinHeight, bar.Size.Height);
        }
    }

    [TestMethod]
    public void ABarWhoseFirstItemIsDisabledIsBuiltAndTabsToTheFirstEnabledItem()
    {
        var m = new Model();
        MenuBarNode bar = null!;
        StackLayout before = null!;
        using Harness ui = Harness.Open(() => Column(
            before = Button("Before"),
            bar = MenuBar(MenuBarItem("File", () => false, MenuFlyoutItem("Open", () => { })), MenuBarItem("Edit", MenuFlyoutItem("Copy", () => { })))), 500, 400);
        before.Focus();
        PressKey(ui, NamedKey.Tab);
        Assert.AreEqual(bar.ItemButtons[1], ui.Host.FocusedNode);
    }

    [TestMethod]
    public void AClickOpensTheItemsMenuAndChoosingAnEntryRunsIt()
    {
        var m = new Model();
        var (ui, bar, _, _) = Open(m);
        using (ui)
        {
            Click(ui, bar.ItemButtons[0]);
            Assert.AreEqual(0, OpenIndex(bar));
            Assert.HasCount(1, ui.Window.Popups);
            Assert.AreEqual(PopupSide.Below, ui.Window.Popups[0].Placement.Side);
            PressKey(ui, NamedKey.Enter); // The first entry, Open, has focus when the menu opens.
            CollectionAssert.AreEqual(new[] { "open" }, m.Invoked);
            Assert.AreEqual(-1, OpenIndex(bar));
            Assert.IsEmpty(ui.Window.Popups);
        }
    }

    [TestMethod]
    public void TheArrowsMoveBetweenOpenMenusAndSkipADisabledItem()
    {
        var m = new Model();
        var (ui, bar, _, _) = Open(m);
        using (ui)
        {
            Click(ui, bar.ItemButtons[0]);
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(1, OpenIndex(bar), "the arrow towards the end opens the next menu");
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(2, OpenIndex(bar));
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(0, OpenIndex(bar), "and wraps");
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(2, OpenIndex(bar));

            m.EditEnabled.Value = false;
            Finish(ui);
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(0, OpenIndex(bar), "the disabled Edit is skipped");
            PressKey(ui, NamedKey.Escape);
            Assert.AreEqual(-1, OpenIndex(bar));
        }
    }

    [TestMethod]
    public void HoveringAnotherItemWhileAMenuIsOpenSwitchesToIt()
    {
        var m = new Model();
        var (ui, bar, _, _) = Open(m);
        using (ui)
        {
            Hover(ui, bar.ItemButtons[2]);
            Assert.AreEqual(-1, OpenIndex(bar), "hovering opens nothing while no menu is open");
            Click(ui, bar.ItemButtons[0]);
            Hover(ui, bar.ItemButtons[2]);
            Assert.AreEqual(2, OpenIndex(bar));
            Assert.AreEqual(bar.ItemButtons[2], ui.Host.FocusedNode);
        }
    }

    [TestMethod]
    public void TheBarIsOneTabStopThatRemembersItsItem()
    {
        var m = new Model();
        var (ui, bar, before, after) = Open(m);
        using (ui)
        {
            before.Focus();
            PressKey(ui, NamedKey.Tab);
            Assert.AreEqual(bar.ItemButtons[0], ui.Host.FocusedNode, "Tab enters at the first item");
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(bar.ItemButtons[1], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.End);
            Assert.AreEqual(bar.ItemButtons[2], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.Home);
            Assert.AreEqual(bar.ItemButtons[0], ui.Host.FocusedNode);
            PressKey(ui, NamedKey.ArrowRight);
            PressKey(ui, NamedKey.Tab);
            Assert.AreEqual(after, ui.Host.FocusedNode, "one Tab leaves the bar");
            PressKey(ui, NamedKey.Tab, KeyModifiers.Shift);
            Assert.AreEqual(bar.ItemButtons[1], ui.Host.FocusedNode, "Shift+Tab comes back to the item that had focus");

            PressKey(ui, NamedKey.ArrowDown);
            Assert.AreEqual(1, OpenIndex(bar), "Down opens the focused item's menu");
        }
    }

    [TestMethod]
    public void InRightToLeftLayoutTheItemsRunFromTheRightAndTheArrowsAreMirrored()
    {
        var m = new Model();
        var (ui, bar, before, _) = Open(m, LayoutDirection.RightToLeft);
        using (ui)
        {
            Assert.IsGreaterThan(UITest.BoundsOf(bar.ItemButtons[1]).X, UITest.BoundsOf(bar.ItemButtons[0]).X);
            before.Focus();
            PressKey(ui, NamedKey.Tab);
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(bar.ItemButtons[1], ui.Host.FocusedNode, "left goes towards the end");

            Click(ui, bar.ItemButtons[0]);
            PressKey(ui, NamedKey.ArrowLeft);
            Assert.AreEqual(1, OpenIndex(bar), "in an open menu too");
            PressKey(ui, NamedKey.ArrowRight);
            Assert.AreEqual(0, OpenIndex(bar));
        }
    }

    [TestMethod]
    public void HoverPressAndOpeningEqualAFullRepaintAndHoverAndPressAllocateNothing()
    {
        var m = new Model();
        var (ui, bar, _, _) = Open(m);
        using (ui)
        {
            Point c = UITest.CenterOf(bar.ItemButtons[1]);
            ui.Window.Move(c.X, c.Y);
            SettleComparing(ui, "hover");
            ui.Window.Down(c.X, c.Y);
            SettleComparing(ui, "press");
            ui.Window.Up(c.X, c.Y);
            SettleComparing(ui, "open");
            Assert.AreEqual(1, OpenIndex(bar));
            ui.Window.Press(Key.Escape);
            SettleComparing(ui, "closed");

            Assert.AreEqual(0, Allocations(() =>
            {
                ui.Window.Move(c.X, c.Y);
                Finish(ui);
                ui.Window.Down(c.X, c.Y);
                Finish(ui);
                ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Cancel, default, PointerButton.Primary));
                Finish(ui);
                ui.Window.Move(490, 390);
                Finish(ui);
            }), "hover and press");
        }
    }

    [TestMethod]
    public void SubmenuOpensAndClosesWithArrowsInBothDirectionsAndExposesAccessibility()
    {
        foreach (LayoutDirection dir in new[] { LayoutDirection.LeftToRight, LayoutDirection.RightToLeft })
        {
            int nestedClicks = 0;
            using var ui = Harness.Open(() => Column(MenuBar(
                MenuBarItem("File",
                    MenuFlyoutItem("New", () => { }),
                    MenuFlyoutSubItem("Export",
                        MenuFlyoutItem("Pdf", () => nestedClicks++)),
                    MenuFlyoutItem("Quit", () => { })),
                MenuBarItem("Edit", MenuFlyoutItem("Undo", () => { })))).Direction(dir), 500, 300);

            var tree = ui.Host.Semantics!;
            tree.Activate();
            Finish(ui);
            var barEl = ui.Host.ReadAccessibility()!.DescendantsAndSelf()
                .Single(e => e.Role == Fuju.Accessibility.SemanticRole.MenuBar);
            Assert.IsNotNull(barEl);

            var fileBarItem = ui.Host.ReadAccessibility()!.DescendantsAndSelf()
                .Single(e => e.Role == Fuju.Accessibility.SemanticRole.MenuItem && e.Name == "File");
            Assert.AreNotEqual(true, fileBarItem.Expanded);

            ui.Window.Click(Find<TextNode>(ui.Root, t => t.Content == "File"));
            ui.Pump();
            fileBarItem = ui.Host.ReadAccessibility()!.DescendantsAndSelf()
                .Single(e => e.Role == Fuju.Accessibility.SemanticRole.MenuItem && e.Name == "File");
            Assert.IsTrue(fileBarItem.Expanded == true);
            Assert.HasCount(1, ui.Window.Popups, "root menu popup open");
            WindowHost rootMenuHost = (WindowHost)ui.Window.Popups[0].Events;

            // Navigate to Export submenu and open/close via directional arrows (mirrored in RTL).
            NamedKey openKey = dir == LayoutDirection.RightToLeft ? NamedKey.ArrowLeft : NamedKey.ArrowRight;
            NamedKey closeKey = dir == LayoutDirection.RightToLeft ? NamedKey.ArrowRight : NamedKey.ArrowLeft;
            ui.Window.Press(NamedKey.ArrowDown);
            ui.Pump();
            ui.Window.Press(openKey);
            ui.Pump();
            Assert.HasCount(1, rootMenuHost.OpenPopupHosts, "submenu popup opens on directional end arrow");

            // Pressing the start arrow closes the submenu back to the parent popup rather than switching bars.
            ui.Window.Press(closeKey);
            ui.Pump();
            Assert.IsEmpty(rootMenuHost.OpenPopupHosts, "start arrow closes submenu back to root menu");
            Assert.HasCount(1, ui.Window.Popups, "root menu remains open");

            // Re-open submenu and invoke the nested item.
            ui.Window.Press(openKey);
            ui.Pump();
            Assert.HasCount(1, rootMenuHost.OpenPopupHosts);
            ui.Window.Press(NamedKey.Enter);
            ui.Pump();
            Assert.AreEqual(1, nestedClicks);
            Assert.IsEmpty(ui.Window.Popups, "invoking nested item closes menus");
        }
    }
}
