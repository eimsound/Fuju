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
}
