using Fuju.Accessibility;
using Fuju.Fluent;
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
}
