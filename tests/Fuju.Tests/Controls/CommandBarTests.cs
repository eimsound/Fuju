using Fuju.Accessibility;
using Fuju.Fluent;
using Fuju.Input;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class CommandBarTests
{
    private static string[] Texts(CommandBarNode bar) =>
        [.. MenuBehaviour.Of(bar.OverflowButton)!.Items.Select(entry => entry is MenuFlyoutSeparatorEntry ? "-" : entry.Text)];

    [TestMethod]
    public void OverflowedCommandsAreInTheMenuBeforeTheSecondaryOnes()
    {
        CommandBarNode bar = null!;
        var width = new Signal<float>(1000);
        AppBarSeparatorEntry separator = AppBarSeparator(); // One entry may stand in several places.
        int saved = 0;
        using var ui = UITest.Mount(() => Stack(Stack(bar = CommandBar(
            [
                AppBarButton("Open", () => { }), separator, AppBarButton("Save", () => saved++), separator,
                AppBarButton("Sort", () => [MenuFlyoutItem("By name", () => { })]),
                AppBarElement(() => Stack().Width(60).Height(20), () => [MenuFlyoutItem("100 %", () => { }), MenuFlyoutItem("200 %", () => { })]),
            ],
            [AppBarButton("Settings", () => { })])).Width(() => width.Value).AlignItems(Align.Stretch)), new Size(1200, 100));

        Assert.AreEqual(0, bar.OverflowCount);
        CollectionAssert.AreEqual(new[] { "Settings" }, Texts(bar));
        Assert.IsNotNull(MenuBehaviour.Of((Node)ui.FindAccessible(SemanticRole.Button, "Sort").Node!));

        width.Value = 120;
        ui.RunUntilIdle();
        Assert.AreEqual(3, bar.OverflowCount);
        CollectionAssert.AreEqual(new[] { "Save", "-", "Sort", "100 %", "200 %", "-", "Settings" }, Texts(bar));
        Assert.IsInstanceOfType<MenuFlyoutSubItemEntry>(MenuBehaviour.Of(bar.OverflowButton)!.Items[2]);
        ui.Click(bar.OverflowButton);
        ui.Click(ui.FindByRole(SemanticRole.MenuItem, "Save"));
        Assert.AreEqual(1, saved);
    }

    [TestMethod]
    public void CommandsFollowTheirSourceAndVisibilityAndThoseThatStayKeepFocus()
    {
        var selected = new Signal<bool>(false);
        AppBarButtonEntry add = AppBarButton("New", () => { }), rename = AppBarButton("Rename", () => { });
        AppBarButtonEntry share = AppBarButton("Share", () => { }).Visible(() => selected.Value);
        AppBarButtonEntry delete = AppBarButton("Delete", () => { }).Visible(() => selected.Value);
        CommandBarNode bar = null!;
        using var ui = UITest.Mount(() => bar = CommandBar(() => selected.Value ? [rename, add, share] : [add, share], () => [delete]), new Size(600, 100));
        var button = (Node)ui.FindAccessible(SemanticRole.Button, "New").Node!;
        Assert.IsTrue(button.Focus());
        Assert.IsFalse(bar.OverflowButton.IsVisible, "No secondary command is shown.");
        Assert.IsFalse(ui.FindAllAccessible(SemanticRole.Button).Any(e => e.Name == "Share"));

        selected.Value = true;
        ui.RunUntilIdle();
        Assert.AreSame(button, ui.FindAccessible(SemanticRole.Button, "New").Node);
        Assert.IsTrue(button.IsFocused);
        Assert.IsTrue(ui.FindAccessible(SemanticRole.Button, "Rename").Bounds.X < button.BoundsInWindow.X);
        ui.FindAccessible(SemanticRole.Button, "Share");
        Assert.IsTrue(bar.OverflowButton.IsVisible);
        CollectionAssert.AreEqual(new[] { "Delete" }, Texts(bar));
    }

    [TestMethod]
    public void WithoutDynamicOverflowNoCommandLeavesTheBar()
    {
        CommandBarNode bar = null!;
        using var ui = UITest.Mount(() => Stack(Stack(bar = CommandBar(AppBarButton("Open", () => { }), AppBarButton("Save", () => { })).DynamicOverflow(false)).Width(60)), new Size(400, 100));
        Assert.AreEqual(0, bar.OverflowCount);
        bar.IsDynamicOverflowEnabled = true;
        ui.RunUntilIdle();
        Assert.IsGreaterThan(0, bar.OverflowCount);
    }

    [TestMethod]
    public void LabelsAndIconsFollowStateOrAreContentAndTheMenuShowsTheirNames()
    {
        var selected = new Signal<int>(1);
        var open = new Signal<bool>(false);
        CommandBarNode bar = null!;
        var width = new Signal<float>(1000);
        Node dot = null!;
        using var ui = UITest.Mount(() => Stack(Stack(bar = CommandBar(
            AppBarButton("Open", () => { }),
            AppBarButton(Slot(() => $"Delete {selected.Value}"), () => { }, Slot(() => open.Value ? Glyphs.ChevronDown : Glyphs.ChevronEnd)),
            AppBarToggleButton(Slot(() => Row(Text("Unread"), Text("7")), "Unread mail"), () => false, _ => { }, Slot(() => dot = Stack())))
            ).Width(() => width.Value)), new Size(1200, 100));

        var delete = (Node)ui.FindAccessible(SemanticRole.Button, "Delete 1").Node!;
        var unread = (Node)ui.FindAccessible(SemanticRole.Button, "Unread mail").Node!;
        Assert.IsTrue(unread.IsAncestorOrSelf(ui.FindByText("7")));
        Assert.IsTrue(unread.IsAncestorOrSelf(dot));
        selected.Value = 2;
        open.Value = true;
        ui.RunUntilIdle();
        Assert.AreSame(delete, ui.FindAccessible(SemanticRole.Button, "Delete 2").Node);

        width.Value = 60;
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { "Open", "Delete 2", "Unread mail" }, Texts(bar));
        Assert.AreSame(Glyphs.ChevronDown, MenuBehaviour.Of(bar.OverflowButton)!.Items[1].Icon);
        ui.Click(bar.OverflowButton);
        selected.Value = 3;
        ui.RunUntilIdle();
        ui.FindByRole(SemanticRole.MenuItem, "Delete 3");
    }

    [TestMethod]
    public void ACollapsedLabelNamesItsButtonAndFollowsState()
    {
        var name = new Signal<string>("Mute");
        using var ui = UITest.Mount(() => CommandBar([AppBarButton(Slot(() => name.Value), () => { }, Glyphs.Clock)],
            labelPosition: CommandBarLabelPosition.Collapsed), new Size(400, 100));
        var button = (Node)ui.FindAccessible(SemanticRole.Button, "Mute").Node!;
        name.Value = "Unmute";
        ui.RunUntilIdle();
        Assert.AreSame(button, ui.FindAccessible(SemanticRole.Button, "Unmute").Node);
    }

    [TestMethod]
    public void AnEntrysContainerIsItsButtonAndTheApplicationsValuesWin()
    {
        var configured = new List<Node>();
        using var ui = UITest.Mount(() => CommandBar(
            AppBarButton("Open", () => { }, isEnabled: () => true).ItemContainer(configured.Add).ItemContainer(c => c.MinHeight(50)),
            AppBarElement(() => Text("12 selected")).ItemContainer(configured.Add).Visible(() => true)), new Size(400, 100));
        Assert.HasCount(2, configured);
        Assert.AreSame(ui.FindAccessible(SemanticRole.Button, "Open").Node, configured[0]);
        Assert.AreEqual(50, configured[0].BoundsInWindow.Height);
        Assert.AreSame(ui.FindByText("12 selected").Parent, configured[1]);
    }

    [TestMethod]
    public void TheMenuShowsACommandsContentAndIconInARowThatIsItsContainer()
    {
        var on = new Signal<bool>(false);
        var configured = new List<Node>();
        Node dot = null!;
        CommandBarNode bar = null!;
        using var ui = UITest.Mount(() => bar = CommandBar(
            [],
            [
                AppBarToggleButton(Slot(() => on.Value ? "Mute" : "Unmute"), () => on.Value, v => on.Value = v),
                AppBarButton(Slot(() => Row(Text("Inbox"), Text("7")), "Inbox, 7 unread"), () => { }, Slot(() => dot = Stack())).ItemContainer(configured.Add),
            ]), new Size(400, 300));
        ui.Click(bar.OverflowButton);
        var toggle = (Node)ui.FindAccessible(SemanticRole.MenuItemCheckBox, "Unmute").Node!;
        var inbox = (Node)ui.FindAccessible(SemanticRole.MenuItem, "Inbox, 7 unread").Node!;
        Assert.IsTrue(inbox.IsAncestorOrSelf(dot));
        Assert.IsTrue(inbox.IsAncestorOrSelf(ui.FindByText("7")));
        Assert.HasCount(1, configured);
        Assert.AreSame(inbox, configured[0]);

        on.Value = true;
        ui.RunUntilIdle();
        Assert.AreSame(toggle, ui.FindAccessible(SemanticRole.MenuItemCheckBox, "Mute").Node);
    }

    [TestMethod]
    public void ASeparatorAmongTheSecondaryCommandsShowsTheMoreButton()
    {
        CommandBarNode bar = null!;
        using var ui = UITest.Mount(() => bar = CommandBar([AppBarButton("Open", () => { })], [AppBarSeparator()]), new Size(400, 100));
        Assert.IsTrue(bar.OverflowButton.IsVisible);
    }

    [TestMethod]
    public void ArrowsMoveAmongTheButtonsWithoutWrappingAndTabVisitsEach()
    {
        CommandBarNode bar = null!;
        using var ui = UITest.Mount(() => bar = CommandBar(
            [AppBarButton("Open", () => { }), AppBarSeparator(), AppBarButton("Print", () => { }, isEnabled: () => false), AppBarButton("Save", () => { })],
            [AppBarButton("Settings", () => { })]), new Size(400, 100));
        var open = (Node)ui.FindAccessible(SemanticRole.Button, "Open").Node!;
        var save = (Node)ui.FindAccessible(SemanticRole.Button, "Save").Node!;
        Assert.IsTrue(open.Focus());
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(save.IsFocused, "The disabled command is passed.");
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(bar.OverflowButton.IsFocused);
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.IsTrue(bar.OverflowButton.IsFocused, "The last one.");
        ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
        Assert.IsTrue(save.IsFocused);

        open.Focus();
        ui.Tab();
        Assert.IsTrue(save.IsFocused);
        ui.Tab();
        Assert.IsTrue(bar.OverflowButton.IsFocused);
    }

    [TestMethod]
    public void AShortcutRunsItsCommandWhereverItStandsWhileShownAndEnabled()
    {
        var shown = new Signal<bool>(true);
        var enabled = new Signal<bool>(true);
        var width = new Signal<float>(1000);
        bool bold = false;
        int saved = 0, exported = 0;
        using var ui = UITest.Mount(() => Stack(Stack(CommandBar(
            [AppBarButton("Save", () => saved++, isEnabled: () => enabled.Value).WithShortcut(new KeyChord('s', KeyModifiers.Primary))],
            [
                AppBarButton("Export", () => exported++).WithShortcut(new KeyChord('e', KeyModifiers.Primary)).Visible(() => shown.Value),
                AppBarToggleButton("Bold", () => bold, v => bold = v).WithShortcut(new KeyChord('b', KeyModifiers.Primary)),
            ])).Width(() => width.Value)), new Size(1200, 100));

        ui.PressShortcut((Key)'s');
        ui.PressShortcut((Key)'e');
        ui.PressShortcut((Key)'b');
        Assert.AreEqual((1, 1, true), (saved, exported, bold));

        width.Value = 40;
        ui.RunUntilIdle();
        ui.PressShortcut((Key)'s');
        Assert.AreEqual(2, saved, "Overflowed.");

        enabled.Value = false;
        shown.Value = false;
        ui.RunUntilIdle();
        ui.PressShortcut((Key)'s');
        ui.PressShortcut((Key)'e');
        Assert.AreEqual((2, 1), (saved, exported));
    }

    [TestMethod]
    public void AShortcutsTextIsInTheTooltipAndTheMenuRow()
    {
        CommandBarNode bar = null!;
        using var ui = UITest.Mount(() => bar = CommandBar(
            [
                AppBarButton("Save", () => { }).WithAccelerator("Ctrl+S"),
                AppBarButton("Open", () => { }).WithAccelerator("Ctrl+O").ItemContainer(button => button.ToolTip("Opens a file")),
            ],
            [AppBarButton("Export", () => { }).WithAccelerator("Ctrl+E")]), new Size(400, 300));
        ui.Hover((Node)ui.FindAccessible(SemanticRole.Button, "Save").Node!);
        ui.AdvanceTime(TimeSpan.FromSeconds(2));
        ui.FindByText("Save (Ctrl+S)");
        ui.Hover((Node)ui.FindAccessible(SemanticRole.Button, "Open").Node!);
        ui.AdvanceTime(TimeSpan.FromSeconds(2));
        ui.FindByText("Opens a file");
        Assert.IsEmpty(ui.FindAllContainingText("Ctrl+O"));

        ui.Unhover();
        ui.Click(bar.OverflowButton);
        ui.FindByText("Ctrl+E");
        Assert.AreEqual("Ctrl+E", ui.FindAccessible(SemanticRole.MenuItem, "Export").KeyboardShortcut);
    }

    [TestMethod]
    public void AButtonWithoutAnActionOrAMenuIsRefused() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => AppBarButton("Save", null!));
}
