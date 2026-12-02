using Fuju.Accessibility;
using Fuju.Testing;
using Gallery.Pages;

namespace Gallery.Tests;

/// <summary>
/// The examples of the collections, navigation and status pages respond as they say: each is mounted alone and driven
/// by intent.
/// </summary>
[TestClass]
public sealed class CollectionsNavigationStatusTests
{
    private static UITest Mount(Func<Node> example, float width = 900, float height = 600)
    {
        UITest ui = UITest.Mount(example, new Size(width, height));
        ui.RunUntilIdle();
        return ui;
    }

    private static string TextOf(UITest ui, string id) => ui.FindByTestId<TextNode>(id).Content;

    // ---- TableView ----

    [TestMethod]
    public void TheTableSortsByAClickedHeaderAndInvokesADoubleClickedRow()
    {
        using UITest ui = Mount(() => new TableViewPage.SortedTable());
        var table = ui.FindByTestId<TableViewNode<TableViewPage.Order, int>>("table-orders");
        ui.Click(ui.FindByText("Customer"));
        ui.RunUntilIdle();
        Assert.IsLessThanOrEqualTo(0, string.CompareOrdinal(table.Rows[0].Customer, table.Rows[999].Customer), "ascending by customer");
        Assert.AreEqual("Ada", table.Rows[0].Customer);

        ui.Click(ui.FindByText("Customer"));
        ui.RunUntilIdle();
        Assert.AreEqual("Radia", table.Rows[0].Customer, "descending: the last name alphabetically");

        TextNode first = ui.FindByText(table.Rows[0].Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        ui.DoubleClick(first);
        ui.RunUntilIdle();
        StringAssert.StartsWith(TextOf(ui, "table-invoked"), "Invoked order " + table.Rows[0].Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void TheWideTableSelectsSeveralRowsWithShift()
    {
        using UITest ui = Mount(() => new TableViewPage.WideTable());
        ui.Click(ui.FindByText("1000"));
        ui.RunUntilIdle();
        StringAssert.StartsWith(TextOf(ui, "table-selected"), "1 rows selected");
        ui.Press(NamedKey.ArrowDown, KeyModifiers.Shift);
        ui.Press(NamedKey.ArrowDown, KeyModifiers.Shift);
        ui.RunUntilIdle();
        StringAssert.StartsWith(TextOf(ui, "table-selected"), "3 rows selected");
        ui.Click(ui.FindByText("Clear the selection"));
        Assert.AreEqual("No rows selected.", TextOf(ui, "table-selected"));
    }

    [TestMethod]
    public void TheApplicationSortsWhatTheTableReportsAndTheColumnMenuSortsToo()
    {
        using UITest ui = Mount(() => new TableViewPage.ApplicationSort());
        ui.Click(ui.FindByText("City"));
        ui.RunUntilIdle();
        Assert.AreEqual("Sorted by City.", TextOf(ui, "table-sort"));

        ui.Focus(ui.FindByTestId("table-app"));
        ui.Press(NamedKey.ArrowUp); // To the header.
        ui.Press(NamedKey.F10, KeyModifiers.Shift);
        ui.RunUntilIdle();
        ui.Click(ui.FindByText("Sort descending"));
        ui.RunUntilIdle();
        StringAssert.EndsWith(TextOf(ui, "table-sort"), "(descending).");
    }

    // ---- TreeView ----

    [TestMethod]
    public void TheTreeExpandsWithTheKeyboardAndInvokesWithEnter()
    {
        using UITest ui = Mount(() => new TreeViewPage.StaticTree());
        ui.Focus(ui.FindByTestId("tree-folders"));
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Fuju" }));
        ui.Press(NamedKey.ArrowRight);
        ui.RunAnimations();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Fuju" }), "src expanded");
        ui.Press(NamedKey.Enter);
        Assert.AreEqual("Opened src", TextOf(ui, "tree-opened"));
    }

    [TestMethod]
    public void TheTreeFollowsExpansionKeptByTheApplication()
    {
        using UITest ui = Mount(() => new TreeViewPage.BoundExpansion());
        ui.Click(ui.FindByText("Expand all"));
        ui.RunAnimations();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Controls" }));
        StringAssert.StartsWith(TextOf(ui, "tree-bound-state"), "10 folders open");
        ui.Click(ui.FindByText("Collapse all"));
        ui.RunAnimations();
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Fuju" }));
    }

    [TestMethod]
    public void TheTreeLoadsChildrenWhenAnItemFirstOpens()
    {
        using UITest ui = Mount(() => new TreeViewPage.LoadingTree());
        ui.Focus(ui.FindByTestId("tree-async-tree"));
        ui.Press(NamedKey.ArrowRight);
        ui.RunUntil(() => ui.TryFind(n => n is TextNode { Content: "Item 1.1" }) is not null, TimeSpan.FromSeconds(5));
    }

    // ---- List ----

    [TestMethod]
    public void TheLazyListJumpsToItsLastItem()
    {
        using UITest ui = Mount(() => new ListPage.HundredThousand());
        ui.Click(ui.FindByText("Last"));
        ui.RunUntilIdle();
        StringAssert.EndsWith(TextOf(ui, "list-range"), "99,999");
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Item 99,999" }));
        Assert.IsLessThan(60, ui.FindAll<TextNode>().Count, "only the items in view exist");
    }

    [TestMethod]
    public void AnItemAddedAtTheTopOfTheListAppears()
    {
        using UITest ui = Mount(() => new ListPage.Messages());
        ui.Click(ui.FindByText("Add at the top"));
        ui.RunAnimations();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "New message 1" }));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "41 messages" }));
    }

    [TestMethod]
    public void TheHierarchyListOpensASection()
    {
        using UITest ui = Mount(() => new ListPage.Outline());
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Components" }));
        ui.Click(ui.FindByText("Nodes"));
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Components" }));
    }

    // ---- TabView ----

    [TestMethod]
    public void ClickingATabSelectsIt()
    {
        using UITest ui = Mount(() => new TabViewPage.FixedTabs());
        ui.Click(ui.FindByText("Advanced"));
        ui.RunUntilIdle();
        Assert.AreEqual("Selected tab: 3", TextOf(ui, "tabs-fixed-selected"));
    }

    [TestMethod]
    public void TheAddButtonAndCtrlF4ChangeTheApplicationsTabs()
    {
        using UITest ui = Mount(() => new TabViewPage.DocumentTabs());
        var tabs = ui.FindByTestId<KeyedTabViewNode<TabViewPage.DocumentTabs.Document, int>>("tabs-keyed-strip");
        ui.Click(tabs.AddButton!);
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Untitled 4" }), "added and selected");
        ui.Focus(tabs.Headers[tabs.SelectedIndex]);
        ui.Press(NamedKey.F4, KeyModifiers.Control);
        ui.RunAnimations();
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Untitled 4" }), "closed");
    }

    [TestMethod]
    public void AStripWithMoreTabsThanFitScrolls()
    {
        using UITest ui = Mount(() => new TabViewPage.ManyTabs(), 700);
        var tabs = ui.FindByTestId<TabViewNode>("tabs-many");
        Assert.IsGreaterThan(0f, tabs.Strip.MaxScrollOffset.X);
        Assert.IsTrue(tabs.ScrollButtons.Forward.IsVisible);
        ui.Click(tabs.ScrollButtons.Forward);
        ui.RunAnimations();
        Assert.IsGreaterThan(0f, tabs.Strip.ScrollOffset.X);
    }

    // ---- Menus ----

    [TestMethod]
    public void AMenuItemRunsItsCommandAndDisabledItemsDoNot()
    {
        using UITest ui = Mount(() => new MenusPage.ButtonMenu());
        ui.Click(ui.FindByTestId("menus-edit"));
        ui.RunAnimations();
        ui.Click(ui.FindByText("Cut"));
        ui.RunUntilIdle();
        Assert.AreEqual("Nothing chosen yet.", TextOf(ui, "menus-last"), "Cut is disabled until something is selected");
        ui.Press(NamedKey.Escape);
        ui.Click(ui.FindByTestId("menus-edit"));
        ui.RunAnimations();
        ui.Click(ui.FindByText("Paste"));
        ui.RunUntilIdle();
        Assert.AreEqual("Paste", TextOf(ui, "menus-last"));
    }

    [TestMethod]
    public void RadioAndCheckMenuItemsChangeTheState()
    {
        using UITest ui = Mount(() => new MenusPage.ViewMenu());
        ui.Click(ui.FindByTestId("menus-view"));
        ui.RunAnimations();
        ui.Click(ui.FindByText("150 %"));
        ui.RunUntilIdle();
        ui.Click(ui.FindByTestId("menus-view"));
        ui.RunAnimations();
        ui.Click(ui.FindByText("Ruler"));
        ui.RunUntilIdle();
        Assert.AreEqual("Ruler on, wrapping off, zoom 150 %", TextOf(ui, "menus-view-state"));
    }

    [TestMethod]
    public void ARightClickOpensTheContextMenu()
    {
        using UITest ui = Mount(() => new MenusPage.ContextArea());
        ui.RightClick(ui.FindByTestId("menus-context-area"));
        ui.RunAnimations();
        ui.Click(ui.FindByText("Rename"));
        ui.RunUntilIdle();
        Assert.AreEqual("Renaming", TextOf(ui, "menus-context-action"));
    }

    // ---- Split panel, expander ----

    [TestMethod]
    public void TheSplitPanelsDividerMovesWithTheKeyboardAndTheApplicationsState()
    {
        using UITest ui = Mount(() => new SplitPanelPage.SideBySide());
        var panel = ui.FindByTestId<SplitPanelNode>("split-horizontal-panel");
        Assert.AreEqual(200f, panel.StartSize, 0.5f);
        ui.Click(ui.FindByText("Wide"));
        ui.RunUntilIdle();
        Assert.AreEqual(400f, panel.StartSize, 0.5f);
        ui.Focus(panel.Divider);
        ui.Press(NamedKey.ArrowLeft);
        ui.RunUntilIdle();
        Assert.AreEqual("The start pane is 392 px wide.", TextOf(ui, "split-position"));
        ui.Press(NamedKey.Home);
        ui.RunUntilIdle();
        Assert.AreEqual("The start pane is 120 px wide.", TextOf(ui, "split-position"), "the start minimum");
    }

    [TestMethod]
    public void OpeningOneSectionOfTheAccordionClosesTheOther()
    {
        using UITest ui = Mount(() => new ExpanderPage.Accordion());
        ui.Click(ui.FindByText("What is Fuju?"));
        ui.RunAnimations();
        Assert.IsTrue(ui.FindByText("A GPU-rendered UI framework for .NET, built for Native AOT.").IsVisible);
        ui.Click(ui.FindByText("Is it fast?"));
        ui.RunAnimations();
        Assert.IsTrue(ui.FindByText("Steady frames allocate nothing; an idle window costs nothing.").IsVisible);
        Node? first = ui.TryFind(n => n is TextNode { Content: "A GPU-rendered UI framework for .NET, built for Native AOT." });
        Assert.IsTrue(first is null || !IsShown(first), "the first section closed");
    }

    private static bool IsShown(Node node)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (!n.IsVisible)
                return false;
        }

        return true;
    }

    // ---- Status ----

    [TestMethod]
    public void TheProgressBarShowsPausedAndError()
    {
        using UITest ui = Mount(() => new ProgressPage.States());
        ProgressBarNode bar = ui.FindAll<ProgressBarNode>()[0];
        Assert.AreEqual(ProgressStatus.Normal, bar.Status);
        ui.Click(ui.FindAccessible(SemanticRole.Switch, "Paused").Node!);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(300)); // The indeterminate bar beside it animates for ever.
        Assert.AreEqual(ProgressStatus.Paused, bar.Status);
        ui.Click(ui.FindAccessible(SemanticRole.Switch, "Error").Node!);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(300));
        Assert.AreEqual(ProgressStatus.Error, bar.Status, "error wins over paused");
    }

    [TestMethod]
    public void TheInfoBarClosesThroughTheApplicationsState()
    {
        using UITest ui = Mount(() => new InfoBarPage.Closable());
        ui.Click(ui.FindByText("Retry"));
        Assert.AreEqual("Retried 1 times", TextOf(ui, "info-bar-retries"));
        Node close = ui.FindAccessible(SemanticRole.Button, "Close").Node!;
        ui.Click(close);
        ui.RunUntilIdle();
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Low disk space" }));
        ui.Click(ui.FindByTestId("info-bar-reopen"));
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Low disk space" }));
    }

    /// <summary>
    /// An info bar shown through its own <c>isOpen</c> with an action opens a second time: each opening builds a new bar
    /// around the same action node, which takes it from the closed one (it used to throw "The node already has a parent").
    /// </summary>
    [TestMethod]
    public void AnInfoBarWithAnActionOpensAgain()
    {
        var open = new Signal<bool>(true);
        using UITest ui = UITest.Mount(() => Fuju.Fluent.FluentUI.InfoBar(InfoBarSeverity.Warning, "Title", "Message", () => open.Value, () => open.Value = false,
            Fuju.Fluent.FluentUI.Button("Retry", () => { })), new Size(400, 120));
        open.Value = false;
        ui.RunUntilIdle();
        open.Value = true;
        ui.RunUntilIdle();
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Retry" }));
    }

    /// <summary>The info bar's close button is a button named "Close", as documented.</summary>
    [TestMethod]
    public void TheInfoBarsCloseButtonIsNamedClose()
    {
        using UITest ui = UITest.Mount(() => Fuju.Fluent.FluentUI.InfoBar(InfoBarSeverity.Warning, "Title", "Message", closed: () => { }), new Size(400, 120));
        AccessibleElement close = ui.FindAccessible(SemanticRole.Button, "Close");
        Assert.IsNotNull(close.Node);
    }

    [TestMethod]
    public void AClickShowsAToastThatGoesAwayByItself()
    {
        using UITest ui = Mount(() => new ToastPage.Durations());
        ui.Click(ui.FindByText("Two seconds"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(700));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Gone in two seconds." }));
        ui.AdvanceTime(TimeSpan.FromSeconds(4));
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Gone in two seconds." }));
    }

    [TestMethod]
    public void AToastShownAfterAnAwaitAppears()
    {
        using UITest ui = Mount(() => new ToastPage.AfterWork());
        ui.Click(ui.FindByText("Export"));
        ui.RunUntil(() => ui.TryFind(n => n is TextNode { Content: "Exported 42 rows." }) is not null, TimeSpan.FromSeconds(5));
    }

    /// <summary>
    /// A screen reader that activates a button whose handler calls <c>Toast.Show(message)</c> gets the toast, as a pointer
    /// click does (the handler used to run outside the window's input handling and outside the node's scope, so
    /// <c>Toast.Show</c> found no window).
    /// </summary>
    [TestMethod]
    public void AToastShownByAScreenReadersClickAppears()
    {
        using UITest ui = UITest.Mount(() => Fuju.Fluent.FluentUI.Button("Save", () => Toast.Show("Saved.")), new Size(400, 300));
        AccessibleElement button = ui.FindAccessible(SemanticRole.Button, "Save");
        Assert.IsTrue(ui.PerformAccessibilityAction(button, SemanticAction.Click));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(700));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Saved." }));
    }

    [TestMethod]
    public void RestingThePointerOnAButtonOpensItsTooltip()
    {
        using UITest ui = Mount(() => new ToolTipPage.TextTips());
        ui.Hover(ui.FindByText("Save"));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(900));
        Assert.IsNotNull(ui.TryFind(n => n is TextNode { Content: "Save the document (Ctrl+S)" }));
        ui.Unhover();
        ui.AdvanceTime(TimeSpan.FromMilliseconds(100));
        Assert.IsNull(ui.TryFind(n => n is TextNode { Content: "Save the document (Ctrl+S)" }));
    }
}
