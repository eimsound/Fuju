using System.Globalization;
using Fuju.Accessibility;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>The overlay and data controls in the semantic tree, read through UITest as an assistive technology would.</summary>
[TestClass]
public sealed class OverlayAndDataSemanticsTests
{
    private sealed record Folder(string Name, Folder[] Children);

    [TestMethod]
    public void MenusFlyoutsAndAComboBoxExposeTheirPopupsWhereTheyAreDeclared()
    {
        var bold = new Signal<bool>(false);
        var choice = new Signal<string?>("Two");
        int saved = 0;
        using var ui = UITest.Mount(() => Column(
            Button("File").MenuFlyout(MenuFlyoutItem("Save", () => saved++, accelerator: "Ctrl+S"), MenuFlyoutSeparator(),
                ToggleMenuFlyoutItem("Bold", () => bold.Value, v => bold.Value = v), MenuFlyoutSubItem("More", MenuFlyoutItem("Deep", () => { }))),
            Button("Options").Flyout(() => Text("Flyout content")),
            Button("Hint", () => { }).ToolTip("Helpful words"),
            ComboBox(() => choice.Value, v => choice.Value = v, ["One", "Two", "Three"]),
            InfoBar(InfoBarSeverity.Warning, "Careful", "Something happened")), new Size(500, 500));

        AccessibleElement file = ui.FindAccessible(SemanticRole.Button, "File");
        Assert.AreEqual(false, file.Expanded);
        Assert.IsTrue(ui.PerformAccessibilityAction(file, SemanticAction.Expand));
        AccessibleElement menu = ui.FindAccessible(SemanticRole.Menu);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.Button, "File").Expanded);
        AccessibleElement save = ui.FindAccessible(SemanticRole.MenuItem, "Save");
        Assert.IsTrue(menu.DescendantsAndSelf().Any(e => e.Id == save.Id), "the item is inside the menu (in its scroll view)");
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.MenuItemCheckBox, "Bold").Toggled);
        _ = ui.FindAccessible(SemanticRole.MenuItem, "More");
        Assert.IsTrue(ui.PerformAccessibilityAction(save, SemanticAction.Click));
        Assert.AreEqual(1, saved);

        AccessibleElement options = ui.FindAccessible(SemanticRole.Button, "Options");
        Assert.AreEqual(false, options.Expanded);
        ui.PerformAccessibilityAction(options, SemanticAction.Expand);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.Button, "Options").Expanded);

        AccessibleElement combo = ui.FindAccessible(SemanticRole.ComboBox);
        Assert.AreEqual("Two", combo.Value);
        ui.PerformAccessibilityAction(combo, SemanticAction.Expand);
        AccessibleElement three = ui.FindAccessible(SemanticRole.ListBoxOption, "Three");
        Assert.AreEqual(false, three.Selected);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.ListBoxOption, "Two").Selected);
        ui.PerformAccessibilityAction(three, SemanticAction.Click);
        Assert.AreEqual("Three", choice.Value);
        Assert.AreEqual("Three", ui.FindAccessible(SemanticRole.ComboBox).Value);

        AccessibleElement status = ui.FindAccessible(SemanticRole.Status, "Careful");
        Assert.AreEqual("Something happened", status.Description);
    }

    [TestMethod]
    public void AddingRowsAboveTheViewportUpdatesCountsAndIndicesOfTheRowsShown()
    {
        var rows = new StateList<int>();
        for (int i = 0; i < 100; i++)
            rows.Add(i);
        using var ui = UITest.Mount(() => Column(List(() => rows, r => r, r => Text("Row " + r.ToString(CultureInfo.InvariantCulture)).Height(20)).Height(100)), new Size(300, 200));
        AccessibleElement first = ui.FindAccessible(SemanticRole.ListItem, "Row 0");
        Assert.AreEqual(1, first.PositionInSet);
        Assert.AreEqual(100, first.SizeOfSet);
        rows.Add(100);
        AccessibleElement same = ui.FindAccessible(SemanticRole.ListItem, "Row 0");
        Assert.AreEqual(101, same.SizeOfSet, "the count follows the source though the rows shown are the same");
        rows.Insert(0, -1);
        Assert.AreEqual(2, ui.FindAccessible(SemanticRole.ListItem, "Row 0").PositionInSet);
    }

    [TestMethod]
    public void AVirtualisedTableAndATreeGiveCountsAndPositionsOfTheWholeSource()
    {
        int[] rows = Enumerable.Range(0, 5000).ToArray();
        Folder[] roots = [new("A", [new("A1", []), new("A2", [])]), new("B", [])];
        using var ui = UITest.Mount(() => Column(
            TableView(() => rows, r => r, TableViewColumn<int>("Number", r => Text(r.ToString(CultureInfo.InvariantCulture))),
                TableViewColumn<int>("Square", r => Text((r * r).ToString(CultureInfo.InvariantCulture)))).Height(200),
            TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name), f => f.Children.Length > 0).Height(200)), new Size(500, 500));

        AccessibleElement grid = ui.FindAccessible(SemanticRole.Grid);
        Assert.IsTrue(grid.Children.Count < 60, "only the rows that exist are elements");
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.ColumnHeader, "Number"));
        AccessibleElement row = grid.DescendantsAndSelf().First(e => e.Role == SemanticRole.Row);
        Assert.AreEqual(false, row.Selected);
        Assert.IsTrue(row.DescendantsAndSelf().Any(e => e.Role == SemanticRole.GridCell && e.Name == "0"));
        Assert.IsTrue(ui.PerformAccessibilityAction(row, SemanticAction.Click));
        AccessibleElement refreshedGrid = ui.FindAccessible(SemanticRole.Grid);
        Assert.AreEqual(true, refreshedGrid.DescendantsAndSelf().First(e => e.Role == SemanticRole.Row).Selected);

        AccessibleElement a = ui.FindAccessible(SemanticRole.TreeItem, "A");
        Assert.AreEqual(1, a.Level);
        Assert.AreEqual(1, a.PositionInSet);
        Assert.AreEqual(2, a.SizeOfSet);
        Assert.AreEqual(false, a.Expanded);
        ui.PerformAccessibilityAction(a, SemanticAction.Expand);
        ui.RunAnimations();
        AccessibleElement a2 = ui.FindAccessible(SemanticRole.TreeItem, "A2");
        Assert.AreEqual(2, a2.Level);
        Assert.AreEqual(2, a2.PositionInSet);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "A").Expanded);
    }

    [TestMethod]
    public void TooltipsExposeTooltipRoleWhilePreservingOwnerDescription()
    {
        using var ui = UITest.Mount(() => Column(
            Button("Hint", () => { }).ToolTip("Helpful words"),
            Button("Rich", () => { }).ToolTip(() => Column(Text("First"), Text("Second"))),
            Button("Custom", () => { }).AccessibleDescription("Explicit").ToolTip("Ignored tip")).Padding(16).Gap(8), new Size(500, 400));

        AccessibleElement hint = ui.FindAccessible(SemanticRole.Button, "Hint");
        Assert.IsNull(hint.Description);
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Role == SemanticRole.Tooltip));

        ui.Hover(ui.FindByText("Hint"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));

        hint = ui.FindAccessible(SemanticRole.Button, "Hint");
        Assert.AreEqual("Helpful words", hint.Description);
        Assert.AreNotEqual(SemanticActions.None, hint.Actions & SemanticActions.HideTooltip);
        AccessibleElement tip = ui.FindAccessible(SemanticRole.Tooltip, "Helpful words");
        Assert.AreEqual(hint.Id, tip.Parent!.Id);
        Assert.IsEmpty(tip.Children);
        Assert.AreEqual(SemanticActions.None, tip.Actions);

        Assert.IsTrue(ui.PerformAccessibilityAction(hint, SemanticAction.HideTooltip));
        hint = ui.FindAccessible(SemanticRole.Button, "Hint");
        Assert.IsNull(hint.Description);
        Assert.AreEqual(SemanticActions.None, hint.Actions & SemanticActions.HideTooltip);
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Role == SemanticRole.Tooltip));

        ui.Hover(ui.FindByText("Rich"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        AccessibleElement rich = ui.FindAccessible(SemanticRole.Button, "Rich");
        Assert.AreEqual("First Second", rich.Description);
        AccessibleElement richTip = ui.FindAccessible(SemanticRole.Tooltip, "First Second");
        Assert.AreEqual(rich.Id, richTip.Parent!.Id);
        Assert.IsEmpty(richTip.Children);

        ui.Unhover();
        ui.Hover(ui.FindByText("Custom"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        AccessibleElement custom = ui.FindAccessible(SemanticRole.Button, "Custom");
        Assert.AreEqual("Explicit", custom.Description);
        AccessibleElement customTip = ui.FindAccessible(SemanticRole.Tooltip, "Ignored tip");
        Assert.AreEqual(custom.Id, customTip.Parent!.Id);
    }

    [TestMethod]
    public void AContextMenuLeavesItsOwnerItsRoleAndStates()
    {
        int reset = 0;
        using var ui = UITest.Mount(() => Column(
            Button("Save", () => { }).ContextMenu(MenuFlyoutItem("Reset", () => reset++)),
            Text("Notes").ContextMenu(MenuFlyoutItem("Copy", () => { }))).Padding(16), new Size(400, 300));

        // Not a menu button: no popup, no expanded state, no expand action, still a button that clicks.
        AccessibleElement save = ui.FindAccessible(SemanticRole.Button, "Save");
        Assert.IsNull(save.Expanded);
        Assert.AreEqual(0, save.Node!.SemanticRecord!.Properties.HasPopup);
        Assert.AreEqual(SemanticActions.None, save.Actions & (SemanticActions.Expand | SemanticActions.Collapse));
        Assert.AreNotEqual(SemanticActions.None, save.Actions & SemanticActions.Click);
        Assert.AreNotEqual(SemanticActions.None, save.Actions & SemanticActions.ShowContextMenu);
        AccessibleElement notes = ui.AccessibleElementOf(ui.FindByText("Notes"))!;
        Assert.AreEqual(SemanticRole.Label, notes.Role);
        Assert.IsNull(notes.Expanded);

        // Showing it opens the menu below the owner, which stays as it was.
        Assert.IsTrue(ui.PerformAccessibilityAction(save, SemanticAction.ShowContextMenu));
        AccessibleElement item = ui.FindAccessible(SemanticRole.MenuItem, "Reset");
        Rect anchor = ui.Window.Popups[0].Request.Anchor;
        Assert.AreEqual(save.Bounds.Bottom, anchor.Y, 1, "the menu opens below the owner, not at the window's corner");
        Assert.IsNull(ui.FindAccessible(SemanticRole.Button, "Save").Expanded);
        ui.PerformAccessibilityAction(item, SemanticAction.Click);
        Assert.AreEqual(1, reset);
    }

    [TestMethod]
    public void EveryBehaviourOnANodeDescribesItAndActsForIt()
    {
        var bold = new Signal<bool>(false);
        using var ui = UITest.Mount(() => Column(
            ToggleButton("Bold", () => bold.Value, v => bold.Value = v)
                .ToolTip("Bold text")
                .ContextMenu(MenuFlyoutItem("Clear formatting", () => bold.Value = false))).Padding(40), new Size(400, 300));

        // The toggle button's own behaviour sets the role and state; the tooltip and the context menu add to it.
        AccessibleElement button = ui.FindAccessible(SemanticRole.Button, "Bold");
        Assert.AreEqual(false, button.Toggled);
        Assert.AreNotEqual(SemanticActions.None, button.Actions & SemanticActions.ShowContextMenu);
        ui.Hover(ui.FindByText("Bold"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        button = ui.FindAccessible(SemanticRole.Button, "Bold");
        Assert.AreEqual("Bold text", button.Description);
        Assert.AreEqual(false, button.Toggled);

        // Each acts for the requests it handles.
        Assert.IsTrue(ui.PerformAccessibilityAction(button, SemanticAction.HideTooltip));
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Bold"), SemanticAction.Click));
        Assert.IsTrue(bold.Value);
        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Bold"), SemanticAction.ShowContextMenu));
        _ = ui.FindAccessible(SemanticRole.MenuItem, "Clear formatting");
    }

    [TestMethod]
    public void ATooltipThatRepeatsTheNameIsNoDescription()
    {
        using var ui = UITest.Mount(() => Column(
            // The name comes from a describer that runs after the tooltip's, as on Fuju.Fluent's back buttons.
            Stack(Icon(TestIcon).Width(16).Height(16)).Padding(8).Clickable(() => { }).Semantics(static s => s.Name("Back")).ToolTip("Back").TestId("back"),
            Button("Hint", () => { }).ToolTip("Helpful words")).Padding(40).Gap(40), new Size(400, 300));

        ui.Hover(ui.FindByTestId("back"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        AccessibleElement back = ui.FindAccessible(SemanticRole.Button, "Back");
        Assert.IsNull(back.Description, "read once, as the name");
        Assert.AreEqual(back.Id, ui.FindAccessible(SemanticRole.Tooltip, "Back").Parent!.Id, "the tooltip itself is still shown");

        ui.Unhover();
        ui.Hover(ui.FindByText("Hint"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        Assert.AreEqual("Helpful words", ui.FindAccessible(SemanticRole.Button, "Hint").Description);
    }

    private static readonly VectorPath TestIcon = VectorPath.Parse("M0 0H16V16H0Z");

}
