using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The drawn menu bar: opening its menus, moving between them, its tab stop.</summary>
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
    public void ABarThatFollowsItsItemsKeepsTheButtonsOfTheKeysThatStay()
    {
        var titles = new Signal<string[]>(["File", "Chart", "Help"]);
        MenuBarNode bar = null!;
        StackLayout before = null!;
        using Harness ui = Harness.Open(() => Column(before = Button("Before"), bar = MenuBar(
            () => titles.Value.Select(title => MenuBarItem(title, MenuFlyoutItem(title + " " + titles.Peek().Length, () => { }))),
            item => item.Title)), 500, 400);
        StackLayout help = bar.ItemButtons[2];
        help.Focus();

        titles.Value = ["Help", "File"];
        Finish(ui);
        Assert.AreEqual(2, bar.ItemButtons.Length);
        Assert.AreSame(help, bar.ItemButtons[0]);
        Assert.AreEqual(help, ui.Host.FocusedNode, "kept with its focus");
        Assert.AreEqual(0, help.BoundsInWindow.X - bar.BoundsInWindow.X - 4, "first in the bar now, after its padding");
        Click(ui, help);
        Assert.AreEqual("Help 2", Find<TextNode>(ui.Host.OpenPopupHosts[0].Root!).Content, "the new item's entries");
        PressKey(ui, NamedKey.ArrowRight);
        Assert.AreEqual(1, OpenIndex(bar), "the arrows go by the new order");
        PressKey(ui, NamedKey.Escape);

        titles.Value = ["Help"]; // The focused item goes.
        Finish(ui);
        before.Focus();
        ui.Window.Tab();
        Assert.AreEqual(help, ui.Host.FocusedNode, "the bar stays a tab stop");
    }

    [TestMethod]
    public void AnItemsTitleFollowsStateOrIsAnyContentWithANameAndItsButtonIsTheApplicationsToChange()
    {
        var language = new Signal<string>("en");
        var shown = new Signal<bool>(false);
        MenuBarNode bar = null!;
        using Harness ui = Harness.Open(() => Column(bar = MenuBar(
            () => [shown.Value
                ? MenuBarItem(Slot(() => Icon(Glyphs.Checkmark), "Marked"), MenuFlyoutItem("x", () => { }))
                : MenuBarItem(Slot(() => "File " + language.Value), MenuFlyoutItem("x", () => { })).ItemContainer(c => c.TestId("file"))],
            _ => 0)), 500, 400);
        StackLayout button = bar.ItemButtons[0];
        Assert.AreEqual("file", button.TestIdentifier);
        language.Value = "zh";
        Finish(ui);
        Assert.AreEqual("File zh", Find<TextNode>(button).Content);
        shown.Value = true;
        Finish(ui);
        Assert.AreSame(button, bar.ItemButtons[0]);
        Assert.IsNotNull(Find<IconNode>(button));
        Assert.AreEqual("Marked", bar.Items[0].Title);
        Assert.AreEqual("Marked", Semantics(ui, button).Name);
    }

    [TestMethod]
    public void ShortcutsAreFoundBesideASubmenuThatNeverEnds()
    {
        static MenuEntry[] Folder() => [MenuFlyoutSubItem("Folder", Folder)];
        int saved = 0;
        using Harness ui = Harness.Open(() => MenuBar(
            MenuBarItem("Go", Folder),
            MenuBarItem("File", MenuFlyoutItem("Save", () => saved++).WithShortcut(new KeyChord('s', KeyModifiers.Primary)))), 500, 400);
        ui.Window.Press('s', ui.Host.Platform.PrimaryModifier);
        Assert.AreEqual(1, saved);
    }

    [TestMethod]
    public void AnEntrysShortcutRunsItFromAnywhereInTheWindowWhileItAndItsMenusAreEnabled()
    {
        var m = new Model();
        var recent = new List<string> { "a" };
        MenuFlyoutItemEntry open = MenuFlyoutItem("Open", () => m.Invoked.Add("open")).WithShortcut(new KeyChord('o', KeyModifiers.Primary));
        StackLayout other = null!;
        using Harness ui = Harness.Open(() => Column(
            MenuBar(
                MenuBarItem("File", open),
                MenuBarItem("Edit", () => m.EditEnabled.Value,
                    MenuFlyoutSubItem("Recent", () => [.. recent.Select(name =>
                        MenuFlyoutItem(name, () => m.Invoked.Add(name)).WithShortcut(new KeyChord('r', KeyModifiers.Primary | KeyModifiers.Shift)))]))),
            other = Button("Other")), 500, 400);
        other.Focus();
        KeyModifiers primary = ui.Host.Platform.PrimaryModifier;
        ui.Window.Press('o', primary);
        ui.Window.Press('r', primary | KeyModifiers.Shift);
        recent[0] = "b";
        ui.Window.Press('r', primary | KeyModifiers.Shift);
        CollectionAssert.AreEqual(new[] { "open", "a", "b" }, m.Invoked);
        m.EditEnabled.Value = false;
        ui.Window.Press('r', primary | KeyModifiers.Shift);
        Assert.HasCount(3, m.Invoked, "its top-level item is disabled");
        Assert.AreEqual(primary == KeyModifiers.Meta ? "⌘O" : "Ctrl+O", open.Accelerator);
    }
}
