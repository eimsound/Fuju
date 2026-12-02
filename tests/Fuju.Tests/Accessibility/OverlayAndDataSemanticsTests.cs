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
    public void ADialogIsAModalDialogNamedByItsTitleAndAToastALiveStatus()
    {
        Node? button = null;
        using var ui = UITest.Mount(() => Column(button = Button("Ask", () => { })), new Size(600, 500));
        _ = Dialog.Show(button!, new ContentDialog { Title = "Delete?", Content = () => Text("This cannot be undone."), PrimaryButtonText = "Delete", CloseButtonText = "Cancel" });
        AccessibleElement dialog = ui.FindAccessible(SemanticRole.Dialog, "Delete?");
        Assert.IsTrue(dialog.DescendantsAndSelf().Any(e => e.Role == SemanticRole.Button && e.Name == "Delete"));
        Toast.Show(button!, "Saved");
        ui.RunUntilIdle();
        AccessibleElement toast = ui.FindAccessible(SemanticRole.Status, "Saved");
        Assert.AreEqual(LiveRegion.Polite, toast.Live);
    }

    [TestMethod]
    public void AClosableToastExposesACloseButtonThatDismissesIt()
    {
        Node? button = null;
        using var ui = UITest.Mount(() => Column(button = Button("Ask", () => { })), new Size(600, 500));
        Toast.Show(button!, "Saved", closable: true);
        ui.RunUntilIdle();
        AccessibleElement closeBtn = ui.FindAccessible(SemanticRole.Button, ControlStrings.Current.Close);
        Assert.AreNotEqual(SemanticActions.None, closeBtn.Actions & SemanticActions.Click);
        Assert.IsTrue(ui.PerformAccessibilityAction(closeBtn, SemanticAction.Click));
        ui.RunAnimations();
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Role == SemanticRole.Status && e.Name == "Saved"));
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
    public void SubMenuItemsExposeExpandedStateAndExpandCollapse()
    {
        using var ui = UITest.Mount(() => Column(
            Button("File").MenuFlyout(
                MenuFlyoutItem("Save", () => { }),
                MenuFlyoutSubItem("More",
                    MenuFlyoutItem("Deep", () => { }),
                    MenuFlyoutSubItem("Deeper", MenuFlyoutItem("Leaf", () => { }))),
                MenuFlyoutSubItem("Other", MenuFlyoutItem("Alt", () => { })))), new Size(500, 500));

        AccessibleElement file = ui.FindAccessible(SemanticRole.Button, "File");
        Assert.IsTrue(ui.PerformAccessibilityAction(file, SemanticAction.Expand));

        AccessibleElement save = ui.FindAccessible(SemanticRole.MenuItem, "Save");
        Assert.IsNull(save.Expanded);

        AccessibleElement more = ui.FindAccessible(SemanticRole.MenuItem, "More");
        Assert.AreEqual(false, more.Expanded);
        Assert.AreNotEqual(SemanticActions.None, more.Actions & SemanticActions.Expand);
        Assert.AreEqual(SemanticActions.None, more.Actions & SemanticActions.Collapse);

        Assert.IsTrue(ui.PerformAccessibilityAction(more, SemanticAction.Expand));
        more = ui.FindAccessible(SemanticRole.MenuItem, "More");
        Assert.AreEqual(true, more.Expanded);
        Assert.AreNotEqual(SemanticActions.None, more.Actions & SemanticActions.Collapse);
        Assert.AreEqual(SemanticActions.None, more.Actions & SemanticActions.Expand);
        AccessibleElement deep = ui.FindAccessible(SemanticRole.MenuItem, "Deep");
        Assert.IsTrue(more.DescendantsAndSelf().Any(e => e.Id == deep.Id));

        AccessibleElement deeper = ui.FindAccessible(SemanticRole.MenuItem, "Deeper");
        Assert.AreEqual(false, deeper.Expanded);
        Assert.IsTrue(ui.PerformAccessibilityAction(deeper, SemanticAction.Expand));
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.MenuItem, "Deeper").Expanded);
        _ = ui.FindAccessible(SemanticRole.MenuItem, "Leaf");

        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.MenuItem, "Deeper"), SemanticAction.Collapse));
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.MenuItem, "Deeper").Expanded);
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Name == "Leaf"));

        // Expanding a sibling submenu collapses the previously open one.
        AccessibleElement other = ui.FindAccessible(SemanticRole.MenuItem, "Other");
        Assert.IsTrue(ui.PerformAccessibilityAction(other, SemanticAction.Expand));
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.MenuItem, "More").Expanded);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.MenuItem, "Other").Expanded);
        _ = ui.FindAccessible(SemanticRole.MenuItem, "Alt");

        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.MenuItem, "Other"), SemanticAction.Collapse));
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.MenuItem, "Other").Expanded);
        Assert.IsFalse(ui.Accessibility.DescendantsAndSelf().Any(e => e.Name == "Alt"));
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
}
