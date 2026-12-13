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
        Assert.AreEqual(menu.Id, ui.FindAccessible(SemanticRole.Button, "File").Controls?.Id, "an open menu button names its menu");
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
        AccessibleElement? list = ui.FindAccessible(SemanticRole.ComboBox).Controls;
        Assert.IsNotNull(list, "an expanded combo box names its open list");
        Assert.IsTrue(list.DescendantsAndSelf().Any(e => e.Id == three.Id), "the list it names holds the options");
        Assert.AreEqual(false, three.Selected);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.ListBoxOption, "Two").Selected);
        ui.PerformAccessibilityAction(three, SemanticAction.Click);
        Assert.AreEqual("Three", choice.Value);
        Assert.AreEqual("Three", ui.FindAccessible(SemanticRole.ComboBox).Value);

        AccessibleElement status = ui.FindAccessible(SemanticRole.Status, "Careful");
        Assert.AreEqual("Something happened", status.Description);
    }

    [TestMethod]
    public void AMenuHeaderNamesAGroupOfTheItemsAfterItUpToTheNextSeparatorOrHeader()
    {
        // ARIA's menu owns items, groups and separators only: a header is the name of a group holding its section,
        // not an element of its own, and a header with nothing after it names no group.
        using var ui = UITest.Mount(() => Column(
            Button("Edit").MenuFlyout(
                MenuFlyoutItem("Undo", () => { }),
                MenuFlyoutHeader("Clipboard"),
                MenuFlyoutItem("Cut", () => { }),
                MenuFlyoutItem("Copy", () => { }),
                MenuFlyoutSeparator(),
                MenuFlyoutHeader("Nothing here"),
                MenuFlyoutHeader("Find"),
                MenuFlyoutItem("Find next", () => { }),
                MenuFlyoutHeader("Nothing at the end"))), new Size(400, 400));

        Assert.IsTrue(ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.Button, "Edit"), SemanticAction.Expand));
        AccessibleElement menu = ui.FindAccessible(SemanticRole.Menu);
        Assert.IsFalse(menu.DescendantsAndSelf().Any(e => e.Role != SemanticRole.Group &&
                (e.Name ?? e.Value) is "Clipboard" or "Find" or "Nothing here" or "Nothing at the end"),
            "a header's text is not read again, nor that of a header that names nothing");
        AccessibleElement[] groups = [.. menu.DescendantsAndSelf().Where(e => e.Role == SemanticRole.Group)];
        CollectionAssert.AreEqual(new[] { "Clipboard", "Find" }, groups.Select(g => g.Name).ToArray(), "a group per header that names something");
        CollectionAssert.AreEqual(new[] { "Cut", "Copy" }, groups[0].Children.Select(e => e.Name).ToArray(), "the group owns its section, up to the separator");
        Assert.IsTrue(groups[0].Children.All(e => e.Role == SemanticRole.MenuItem));
        CollectionAssert.AreEqual(new[] { "Find next" }, groups[1].Children.Select(e => e.Name).ToArray());
        ulong body = groups[0].Parent!.Id; // The menu's scroll view.
        Assert.AreEqual(body, groups[1].Parent!.Id);
        Assert.AreEqual(body, menu.DescendantsAndSelf().First(e => e.Name == "Undo").Parent!.Id, "an item before the first header is the menu's");
        Assert.AreEqual(body, menu.DescendantsAndSelf().First(e => e.Role == SemanticRole.Splitter).Parent!.Id, "the separator ends the group");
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
    public void ASortedColumnsHeaderSaysItsSortDirectionAndTheOthersNone()
    {
        var rows = new StateList<int>([3, 1, 2]);
        using var ui = UITest.Mount(() => Column(
            TableView(() => rows, r => r,
                TableViewColumn<int>("Number", r => Text(r.ToString(CultureInfo.InvariantCulture))).SortBy(r => r),
                TableViewColumn<int>("Square", r => Text((r * r).ToString(CultureInfo.InvariantCulture))).SortBy(r => r * r)).SortRows().Height(200)),
            new Size(500, 300));

        AccessibleElement number = ui.FindAccessible(SemanticRole.ColumnHeader, "Number");
        Assert.IsNull(number.Sort, "not sorted yet");
        ui.PerformAccessibilityAction(number, SemanticAction.Click);
        number = ui.FindAccessible(SemanticRole.ColumnHeader, "Number");
        Assert.AreEqual(SortDirection.Ascending, number.Sort);
        Assert.IsNull(number.Description, "the direction is a state, not text the header makes up");
        Assert.IsNull(ui.FindAccessible(SemanticRole.ColumnHeader, "Square").Sort);

        ui.PerformAccessibilityAction(number, SemanticAction.Click);
        Assert.AreEqual(SortDirection.Descending, ui.FindAccessible(SemanticRole.ColumnHeader, "Number").Sort);
    }

    [TestMethod]
    public void AVirtualisedTableAndATreeGiveCountsAndPositionsOfTheWholeSource()
    {
        var rows = new StateList<int>(Enumerable.Range(0, 5000));
        Folder[] roots = [new("A", [new("A1", []), new("A2", [])]), new("B", [])];
        using var ui = UITest.Mount(() => Column(
            TableView(() => rows, r => r, TableViewColumn<int>("Number", r => Text(r.ToString(CultureInfo.InvariantCulture))),
                TableViewColumn<int>("Square", r => Text((r * r).ToString(CultureInfo.InvariantCulture)))).Height(200),
            TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name), f => f.Children.Length > 0).Height(200)), new Size(500, 500));

        AccessibleElement grid = ui.FindAccessible(SemanticRole.Grid);
        Assert.IsTrue(grid.Children.Count < 60, "only the rows that exist are elements");
        Assert.IsNotNull(ui.FindAccessible(SemanticRole.ColumnHeader, "Number"));
        // The column headers are in row 0; the first data row is row 1, and so are its cells.
        AccessibleElement number = ui.FindAccessible(SemanticRole.ColumnHeader, "Number");
        Assert.AreEqual(SemanticRole.Row, number.Parent!.Role);
        Assert.AreEqual(0, number.Parent.Node!.SemanticRecord!.Properties.RowIndex);
        AccessibleElement row = grid.DescendantsAndSelf().First(e => e.Role == SemanticRole.Row && e.Children.Any(c => c.Role == SemanticRole.GridCell));
        Assert.AreEqual(false, row.Selected);
        AccessibleElement cell = row.Children.First(e => e.Role == SemanticRole.GridCell && e.Name == "0");
        Assert.AreEqual(1, cell.Node!.SemanticRecord!.Properties.RowIndex);
        Assert.AreEqual(false, cell.Selected, "a cell of a row that is not selected is not selected");
        Assert.IsTrue(ui.PerformAccessibilityAction(row, SemanticAction.Click));

        // UI Automation reads selection on the cells: they follow their row.
        AccessibleElement selected = ui.FindAccessible(SemanticRole.Grid).DescendantsAndSelf().First(e => e.Role == SemanticRole.Row && e.Children.Any(c => c.Role == SemanticRole.GridCell));
        Assert.AreEqual(true, selected.Selected);
        Assert.IsTrue(selected.Children.Where(e => e.Role == SemanticRole.GridCell).All(e => e.Selected == true));

        // A row added above moves the rows shown down by one, and their cells with them.
        rows.Insert(0, -1);
        ui.RunUntilIdle();
        AccessibleElement zero = ui.FindAccessible(SemanticRole.Grid).DescendantsAndSelf().First(e => e.Role == SemanticRole.GridCell && e.Name == "0");
        Assert.AreEqual(2, zero.Node!.SemanticRecord!.Properties.RowIndex);
        Assert.AreEqual(2, zero.Parent!.Node!.SemanticRecord!.Properties.RowIndex);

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

    private sealed record Track(string Title);

    [TestMethod]
    public void ListsThatSelectAreListBoxesOfOptionsAndOthersAreLists()
    {
        Track[] tracks = [new("One"), new("Two"), new("Three")];
        var keys = new Signal<IReadOnlySet<string>>(new HashSet<string> { "Two" });
        using var ui = UITest.Mount(() => Column(
            ListView(() => tracks, t => t.Title, t => Text(t.Title)).Selects(SelectionMode.Single).Height(100).TestId("single"),
            ListView(() => tracks, t => t.Title, t => Text("Plain " + t.Title)).Selects(SelectionMode.None).Height(100).TestId("plain"),
            GridView(() => tracks, t => t.Title, t => Text("Tile " + t.Title), itemWidth: 80, itemHeight: 40, selectionMode: SelectionMode.Multiple,
                selectedKeys: () => keys.Value, setSelectedKeys: v => keys.Value = v).Height(100).TestId("tiles")), new Size(400, 400));

        AccessibleElement single = ui.AccessibleElementOf(ui.FindByTestId("single"))!;
        Assert.AreEqual(SemanticRole.ListBox, single.Role);
        AccessibleElement one = ui.FindAccessible(SemanticRole.ListBoxOption, "One");
        Assert.AreEqual(false, one.Selected);
        Assert.AreEqual(1, one.PositionInSet);
        Assert.AreEqual(3, one.SizeOfSet);
        ui.PerformAccessibilityAction(one, SemanticAction.Click);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.ListBoxOption, "One").Selected);

        // Without selection: a list of items that have no selected state at all.
        Assert.AreEqual(SemanticRole.List, ui.AccessibleElementOf(ui.FindByTestId("plain"))!.Role);
        Assert.IsNull(ui.FindAccessible(SemanticRole.ListItem, "Plain One").Selected);

        // A grid view's tiles are options too, of a list box that takes several.
        Node tiles = ui.FindByTestId("tiles");
        Assert.AreEqual(SemanticRole.ListBox, ui.AccessibleElementOf(tiles)!.Role);
        Assert.AreNotEqual(SemanticFlags.None, tiles.SemanticRecord!.Properties.Flags & SemanticFlags.Multiselectable);
        AccessibleElement tileTwo = ui.FindAccessible(SemanticRole.ListBoxOption, "Tile Two");
        Assert.AreEqual(true, tileTwo.Selected);
        Assert.AreEqual(2, tileTwo.PositionInSet);
        Assert.AreEqual(false, ui.FindAccessible(SemanticRole.ListBoxOption, "Tile One").Selected);
    }

    [TestMethod]
    public void ANavigationViewsItemsAreOptionsTreeItemsOrTabs()
    {
        var selected = new Signal<string?>("home");
        NavigationEntry[] flat = [NavigationViewItem("home", "Home"), NavigationViewItem("music", "Music")];
        using (var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, flat, () => Text("Page"),
                   showSettings: true, paneMode: NavigationPaneMode.Left), new Size(1200, 600)))
        {
            AccessibleElement home = ui.FindAccessible(SemanticRole.ListBoxOption, "Home");
            Assert.AreEqual(SemanticRole.ListBox, home.Parent!.Role);
            Assert.AreEqual(true, home.Selected);
            Assert.AreEqual(1, home.PositionInSet);
            Assert.AreEqual(2, home.SizeOfSet);
            Assert.AreEqual(false, ui.FindAccessible(SemanticRole.ListBoxOption, "Settings").Selected);
            ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.ListBoxOption, "Music"), SemanticAction.Click);
            Assert.AreEqual("music", selected.Value);
            Assert.AreEqual(true, ui.FindAccessible(SemanticRole.ListBoxOption, "Music").Selected);
        }

        NavigationEntry[] nested = [NavigationViewItem("docs", "Docs", children: [NavigationViewItem("intro", "Intro"), NavigationViewItem("api", "API")]), NavigationViewItem("blog", "Blog")];
        selected.Value = "blog";
        using (var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, nested, () => Text("Page"),
                   paneMode: NavigationPaneMode.Left), new Size(1200, 600)))
        {
            AccessibleElement docs = ui.FindAccessible(SemanticRole.TreeItem, "Docs");
            Assert.AreEqual(SemanticRole.Tree, docs.Parent!.Role);
            Assert.AreEqual(1, docs.Level);
            Assert.AreEqual(false, docs.Expanded);
            Assert.AreEqual(false, docs.Selected);
            Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Blog").Selected);
            ui.PerformAccessibilityAction(docs, SemanticAction.Expand);
            ui.RunAnimations();
            Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Docs").Expanded);
            AccessibleElement api = ui.FindAccessible(SemanticRole.TreeItem, "API");
            Assert.AreEqual(2, api.Level);
            Assert.AreEqual(2, api.PositionInSet);
        }

        using (var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, flat, () => Text("Page"),
                   paneMode: NavigationPaneMode.Top), new Size(1200, 600)))
        {
            AccessibleElement music = ui.FindAccessible(SemanticRole.Tab, "Music");
            Assert.AreEqual(SemanticRole.TabList, music.Parent!.Role);
            Assert.AreEqual(false, music.Selected);
            ui.PerformAccessibilityAction(music, SemanticAction.Click);
            Assert.AreEqual(true, ui.FindAccessible(SemanticRole.Tab, "Music").Selected);
        }
    }
}
