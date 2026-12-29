using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>Selection, keyboard and row hooks: of the list controls, and of lists whose rows are the application's own.</summary>
[TestClass]
public sealed class ItemNavigationTests
{
    private sealed record Place(string Name, bool Enabled = true, params Place[] Children)
    {
        public override string ToString() => Name;
    }

    private static readonly Place[] Fruit = [new("Apple"), new("Banana", false), new("Cherry"), new("Date"), new("Elder berry"), new("Elder flower")];

    private static void Press(UITest ui, NamedKey key, KeyModifiers modifiers = KeyModifiers.None)
    {
        ui.Window.Press(key, modifiers);
        ui.RunUntilIdle();
    }

    private static void Type(UITest ui, string text)
    {
        foreach (char c in text)
            ui.Window.Press(Key.FromCodePoint(c));
        ui.RunUntilIdle();
    }

    [TestMethod]
    public void AListOfTheApplicationsRowsHasTheSelectionAndKeyboardOfAListView()
    {
        var navigator = new ItemNavigator<string>();
        Place? opened = null;
        using var ui = UITest.Mount(() => List(() => Fruit, f => f.Name, f => Text(f.Name).Padding(8).TestId(f.Name))
            .ItemNavigation(navigator, f => opened = f, isEnabled: f => f.Enabled), new Size(300, 400));

        ui.Window.Tab();
        ui.RunUntilIdle();
        Assert.AreEqual((true, "Apple"), navigator.CurrentItem);
        Assert.IsTrue(navigator.ShowsFocus("Apple"));
        Press(ui, NamedKey.ArrowDown);
        Assert.AreEqual("Cherry", navigator.CurrentItem.Key, "a disabled row is passed over");
        Assert.IsTrue(navigator.IsSelected("Cherry"));
        Type(ui, "elder f"); // Space goes on with the text being typed.
        Assert.AreEqual("Elder flower", navigator.CurrentItem.Key);
        Press(ui, NamedKey.Home);
        Assert.AreEqual("Apple", navigator.CurrentItem.Key);
        Press(ui, NamedKey.End);
        Press(ui, NamedKey.Enter);
        Assert.AreEqual("Elder flower", opened?.Name);
        ui.Click(ui.FindByTestId("Banana"));
        Assert.AreEqual("Elder flower", navigator.CurrentItem.Key, "nor is it clicked");
        ui.Click(ui.FindByTestId("Date"));
        Assert.AreEqual("Date", opened?.Name);

        AccessibleElement list = ui.FindAccessible(SemanticRole.ListBox);
        AccessibleElement date = ui.FindAccessible(SemanticRole.ListBoxOption, "Date");
        Assert.AreEqual(true, date.Selected);
        Assert.AreEqual((4, 6), (date.PositionInSet, date.SizeOfSet));
        Assert.AreEqual(date.Id, list.Related(SemanticRelation.ActiveDescendant).Single().Id, "the list has the focus and names the current item");
        Assert.IsTrue(ui.FindAccessible(SemanticRole.ListBoxOption, "Banana").IsDisabled);
    }

    [TestMethod]
    public void AHierarchyListOfTheApplicationsRowsHasTheKeyboardOfATree()
    {
        Place[] roots = [new("Home", true, new Place("Desk"), new Place("Attic")), new("Work")];
        var navigator = new ItemNavigator<string>(SelectionMode.Multiple);
        HierarchyListNode<Place, string> list = null!;
        using var ui = UITest.Mount(() => list = HierarchyList(() => roots, p => p.Name, p => p.Children, row => Text(row.Item.Name).Padding(8))
            .ItemNavigation(navigator), new Size(300, 400));

        ui.Window.Tab();
        Press(ui, NamedKey.ArrowRight);
        Assert.AreEqual(4, list.Count);
        Press(ui, NamedKey.ArrowRight);
        Assert.AreEqual("Desk", navigator.CurrentItem.Key);
        AccessibleElement attic = ui.FindAccessible(SemanticRole.TreeItem, "Attic");
        Assert.AreEqual((2, 2, 2), (attic.Level, attic.PositionInSet, attic.SizeOfSet));
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Home").Expanded);
        Press(ui, NamedKey.ArrowDown, KeyModifiers.Shift);
        CollectionAssert.AreEquivalent(new[] { "Desk", "Attic" }, navigator.Selection.Keys.ToArray());
        Press(ui, NamedKey.ArrowLeft);
        Press(ui, NamedKey.ArrowLeft);
        Assert.AreEqual("Home", navigator.CurrentItem.Key);
        Assert.AreEqual(2, list.Count);
    }

    [TestMethod]
    public void ItemsOfAForAreReachedAsTheyLie()
    {
        // Three to a line: the arrows go by place, not by order.
        string[] names = ["a", "b", "c", "d", "e"];
        var navigator = new ItemNavigator<string>();
        using var ui = UITest.Mount(() =>
        {
            ForNode<string, string> items = For(() => names, n => n, n => Text(n).Width(90).Height(30).TestId(n));
            return Column(Wrap(items).ItemNavigation(navigator, items).AlignSelf(Align.Stretch));
        }, new Size(300, 400));

        ui.Window.Tab();
        Press(ui, NamedKey.ArrowRight);
        Assert.AreEqual("b", navigator.CurrentItem.Key);
        Press(ui, NamedKey.ArrowDown);
        Assert.AreEqual("e", navigator.CurrentItem.Key);
        Press(ui, NamedKey.ArrowDown);
        Assert.AreEqual("e", navigator.CurrentItem.Key);
        Press(ui, NamedKey.ArrowLeft);
        Press(ui, NamedKey.ArrowUp);
        Assert.AreEqual("a", navigator.CurrentItem.Key);
        ui.Click(ui.FindByTestId("c"));
        Assert.IsTrue(navigator.IsSelected("c"));
        Assert.AreEqual((3, 5), (ui.FindAccessible(SemanticRole.ListBoxOption, "c").PositionInSet, ui.FindAccessible(SemanticRole.ListBoxOption, "c").SizeOfSet));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheMenuKeyOpensTheCurrentRowsMenuWhetherTheRowOrItsContentHasIt(bool onRow)
    {
        string? chosen = null;
        ListViewNode<Place, string> list = null!;
        MenuEntry[] MenuOf(Place f) => [MenuFlyoutItem("Eat " + f.Name, () => chosen = f.Name)];
        using var ui = UITest.Mount(() => list = onRow
            ? ListView(() => Fruit, f => f.Name, f => Text(f.Name)).ItemContainer((f, row) => row.ContextMenu(MenuOf(f)).TestId(f.Name))
            : ListView(() => Fruit, f => f.Name, f => Text(f.Name).TestId(f.Name).ContextMenu(MenuOf(f))), new Size(300, 400));

        ui.Window.Tab();
        Press(ui, NamedKey.ArrowDown);
        Press(ui, NamedKey.F10, KeyModifiers.Shift);
        AccessibleElement item = ui.FindAccessible(SemanticRole.MenuItem, "Eat Banana");
        ui.PerformAccessibilityAction(item, SemanticAction.Click);
        ui.RunUntilIdle();
        Assert.AreEqual("Banana", chosen);

        Press(ui, NamedKey.ArrowDown);
        Press(ui, NamedKey.ContextMenu);
        _ = ui.FindAccessible(SemanticRole.MenuItem, "Eat Cherry");
    }

    [TestMethod]
    public void ARowsContainerTakesAnyModifierAndADisabledItemIsPassedOverOutOfViewToo()
    {
        Place[] many = [.. Enumerable.Range(0, 1000).Select(i => new Place("Item " + i, i is not (1 or 999)))];
        ListViewNode<Place, string> list = null!;
        using var ui = UITest.Mount(() => list = ListView(() => many, f => f.Name, f => Text(f.Name))
            .Selects(SelectionMode.Multiple)
            .ItemEnabled(f => f.Enabled)
            .ItemContainer((f, row) => row.TestId(f.Name).ToolTip("About " + f.Name)), new Size(300, 400));

        Node first = ui.FindByTestId("Item 0");
        Assert.AreEqual(list.Size.Width, first.Size.Width, "the whole row");
        ui.Window.Tab();
        Press(ui, NamedKey.ArrowDown);
        Assert.AreEqual("Item 2", list.CurrentItem.Key);
        Press(ui, NamedKey.End);
        Assert.AreEqual("Item 998", list.CurrentItem.Key);
        ui.Window.Press(Key.FromCodePoint('a'), ui.Host.Input.PrimaryModifier);
        Assert.HasCount(998, list.SelectedKeys);
        ui.AdvanceTime(TimeSpan.FromSeconds(2));
        Assert.IsNotEmpty(ui.Window.Popups, "the current row's tooltip opens for the keyboard");
    }

    [TestMethod]
    public void AClickTogglesAnItemInToggleModeAndTheArrowsOnlyMove()
    {
        ListViewNode<Place, string> list = null!;
        using var ui = UITest.Mount(() => list = ListView(() => Fruit, f => f.Name, f => Text(f.Name).TestId(f.Name)).Selects(SelectionMode.Toggle), new Size(300, 400));
        float inset = ui.FindByTestId("Apple").Position.X;

        ui.Click(ui.FindByTestId("Apple"));
        ui.Click(ui.FindByTestId("Cherry"));
        CollectionAssert.AreEquivalent(new[] { "Apple", "Cherry" }, list.SelectedKeys.ToArray());
        ui.Click(ui.FindByTestId("Apple"));
        CollectionAssert.AreEquivalent(new[] { "Cherry" }, list.SelectedKeys.ToArray());
        Press(ui, NamedKey.ArrowDown);
        CollectionAssert.AreEquivalent(new[] { "Cherry" }, list.SelectedKeys.ToArray());
        ui.Window.Press(Key.Space);
        CollectionAssert.AreEquivalent(new[] { "Banana", "Cherry" }, list.SelectedKeys.ToArray());
        Assert.IsTrue(ui.FindAccessible(SemanticRole.ListBox).IsMultiselectable);

        list.CheckBoxes(false);
        ui.RunUntilIdle();
        Assert.AreEqual(inset - 28, ui.FindByTestId("Apple").Position.X, "without check boxes the content is back at the start");
    }

    [TestMethod]
    public void TheHeaderFooterAndGroupHeadersScrollWithTheItemsAndAreNotAmongThem()
    {
        string[] names = ["#A", "Ada", "Alan", "#B", "Barbara", "#C", .. Enumerable.Range(0, 50).Select(i => "Claude " + i)];
        ListViewNode<string, string> list = null!;
        using var ui = UITest.Mount(() => list = ListView(() => names, n => n, n => Text(n).TestId(n))
            .GroupHeaders(n => n[0] == '#')
            .Selects(SelectionMode.Multiple)
            .Header(Slot(() => Text("People").Height(60).TestId("header")))
            .Footer(Slot(() => Text("51 people").Height(30).TestId("footer"))), new Size(300, 400));

        Assert.AreEqual(60, list.Items.MaterializedNode(0)!.Position.Y);
        ui.Window.Tab();
        Assert.AreEqual("Ada", list.CurrentItem.Key);
        Press(ui, NamedKey.ArrowDown);
        Press(ui, NamedKey.ArrowDown);
        Assert.AreEqual("Barbara", list.CurrentItem.Key);
        AccessibleElement barbara = ui.FindAccessible(SemanticRole.ListBoxOption, "Barbara");
        Assert.AreEqual((3, 53), (barbara.PositionInSet, barbara.SizeOfSet));
        Assert.AreEqual(SemanticRole.Heading, ui.FindAccessible(SemanticRole.Heading, "#B").Role);
        ui.Click(ui.FindByTestId("#B"));
        Assert.AreEqual("Barbara", list.CurrentItem.Key);

        list.Items.ScrollBy(0, 100000);
        ui.RunUntilIdle();
        Node footer = ui.FindByTestId("footer");
        Assert.AreEqual(400, footer.BoundsInWindow.Bottom, 0.5f, "the footer ends the content");
        Assert.AreEqual(list.Items.MaterializedNode(names.Length - 1)!.BoundsInWindow.Bottom, footer.BoundsInWindow.Y, 0.5f);
        Press(ui, NamedKey.Home);
        Assert.AreEqual("Ada", list.CurrentItem.Key);
        Assert.AreEqual(0, ui.FindByTestId("header").BoundsInWindow.Y, 0.5f, "the first item brings the header with it");
    }

    [TestMethod]
    public void TheHeaderStaysInFrontOfTheFirstSectionHeaderWhileThatIsPinned()
    {
        string[] names = ["#A", .. Enumerable.Range(0, 50).Select(i => "a" + i)];
        ListNode<string, string> list = null!;
        using var ui = UITest.Mount(() => list = List(() => names, n => n, n => Text(n).Height(40))
            .StickyHeaders(n => n[0] == '#')
            .Header(Slot(() => Text("Title").Height(60).TestId("header"))), new Size(300, 400));

        list.ScrollBy(0, 80); // The header is out of view; the first section's is 20 above its place, and pinned.
        ui.RunUntilIdle();
        Assert.AreEqual(0, list.MaterializedNode(0)!.Position.Y);
        Assert.AreEqual(-80, ui.FindByTestId("header").Position.Y, 0.5f);
        Assert.AreEqual(80, list.CurrentOffsetUntracked.Y, 0.5f);
    }

    private sealed class Pills : ListPresenter
    {
        public override bool ShowsSelectionIndicator => false;

        public override Edges ItemMargin(Orientation orientation) => new(10, 1, 10, 1);

        public override Node TreeItem(TreeItemContext item, Node content) => Row(ExpandButton(item), content).TestId("custom");
    }

    [TestMethod]
    public void APresenterGivesTheRowsAnotherLook()
    {
        ListViewNode<Place, string> list = null!;
        TreeViewNode<Place, string> tree = null!;
        Place[] roots = [new("Home", true, new Place("Desk"))];
        using var ui = UITest.Mount(() => Column(
            list = ListView(() => Fruit, f => f.Name, f => Text(f.Name)).ItemPresenter(new Pills()).Height(200),
            tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name)).ItemPresenter(new Pills()).Height(150)).AlignItems(Align.Stretch), new Size(300, 400));

        Node row = list.Items.MaterializedNode(0)!;
        Assert.AreEqual(280, row.Children[0].Size.Width);
        ui.Click(row);
        Color accent = ui.Host.Theme.Get(Fuju.Styling.ListViewStyles.SelectionIndicator);
        Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.Background == accent), "no indicator");

        Node custom = ui.FindByTestId("custom");
        ui.Click(custom.Children[0]);
        Assert.AreEqual(2, tree.Rows.Count, "the part that expands works in a row of another look");
    }

    [TestMethod]
    public void ATreesRowsAreAsHighAsAskedOrAsTheirContent()
    {
        Place[] roots = [new("Home"), new("Work")];
        TreeViewNode<Place, string> tree = null!;
        var height = new Signal<float>(48);
        using var ui = UITest.Mount(() => tree = TreeView(() => roots, f => f.Name, f => f.Children,
            f => f.Name == "Home" ? Text(f.Name).Height(60) : Text(f.Name)).ItemHeight(() => height.Value), new Size(300, 400));

        Assert.AreEqual(48, tree.Rows.MaterializedNode(1)!.Size.Height);
        height.Value = float.NaN;
        ui.RunUntilIdle();
        Assert.AreEqual(72, tree.Rows.MaterializedNode(0)!.Size.Height);
        Assert.AreEqual(TreeViewNode.RowHeight, tree.Rows.MaterializedNode(1)!.Size.Height);
    }

    [TestMethod]
    public void AFailedLoadIsToldAndTheLoadingRowIsTheApplications()
    {
        Place[] roots = [new("Home")];
        var loading = new TaskCompletionSource<IEnumerable<Place>>();
        (Place Item, Exception Error)? failed = null;
        TreeViewNode<Place, string> tree = null!;
        using var ui = UITest.Mount(() => tree = TreeView(() => roots, f => f.Name, (f, _) => loading.Task, f => Text(f.Name))
            .LoadingContent(f => Text("Loading " + f.Name))
            .OnLoadFailed((item, error) => failed = (item, error)), new Size(300, 400));

        tree.Rows.SetExpanded(roots[0], true);
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.FindByText("Loading Home"));
        loading.SetException(new IOException("offline"));
        ui.RunUntilIdle();
        Assert.AreEqual("Home", failed?.Item.Name);
        Assert.AreEqual("offline", failed?.Error.Message);
        Assert.IsFalse(tree.Rows.IsExpanded(roots[0]));
    }

    [TestMethod]
    public void TypedCharactersAddUpForASecondAndASearchWrapsRound()
    {
        string?[] texts = ["mango", " Melon", null, "mint"];
        var search = new TypeAhead();
        TimeSpan now = TimeSpan.FromSeconds(10);
        Assert.AreEqual(1, search.Find('m', now, texts.Length, 0, i => texts[i]), "a new search starts after the current item; leading spaces do not count");
        Assert.AreEqual(1, search.Find('E', now, texts.Length, 1, i => texts[i]), "going on may stay, whatever the case");
        Assert.AreEqual(-1, search.Find('e', now, texts.Length, 1, i => texts[i]));
        Assert.AreEqual("mEe", search.Text);
        now += TimeSpan.FromSeconds(1.1);
        Assert.IsFalse(search.IsSearching(now));
        Assert.AreEqual(3, search.Find('m', now, texts.Length, 1, i => texts[i]));
        now += TimeSpan.FromSeconds(1.1);
        Assert.AreEqual(0, search.Find('m', now, texts.Length, 3, i => texts[i]));
    }
}
