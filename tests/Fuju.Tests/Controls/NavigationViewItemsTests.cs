using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Fluent;
using Fuju.Styling;
using Fuju.Testing;
using static Fuju.Fluent.FluentUI;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>A navigation view's entries: from the application's own items, by the thousand, under each other, and with content of their own.</summary>
[TestClass]
public sealed class NavigationViewItemsTests
{
    private sealed record Page(string Id, string Title, Page[]? Under = null, bool IsHeader = false);

    private static Page P(string id, params Page[] under) => new(id, "Page " + id, under.Length == 0 ? null : under);

    private static NavigationViewNode View(Func<IEnumerable<Page>> pages, Signal<string?> selected, NavigationPaneMode mode = NavigationPaneMode.Left,
        Func<Page, bool>? hasChildren = null, Func<Page, NavigationEntry>? item = null) =>
        NavigationView(() => selected.Value, k => selected.Value = k, pages, p => p.Id,
            item ?? (p => p.IsHeader ? NavigationViewItemHeader(p.Title) : NavigationViewItem(p.Title).ItemContainer(c => c.TestId(p.Id))),
            () => Text("Content"), p => p.Under, hasChildren, paneMode: mode);

    private static Key Named(NamedKey key) => Key.FromNamed(key);

    /// <summary>The titles of the rows there are, from the top.</summary>
    private static List<string> Rows(UITest ui) =>
        [.. ui.FindAllAccessible(SemanticRole.TreeItem).Where(e => e.Node!.Size.Height > 0).OrderBy(e => UITest.BoundsOf(e.Node!).Y).Select(e => e.Name!)];

    [TestMethod]
    public void OfThousandsOfItemsOnlyTheRowsNearViewAreMadeAndTheKeysReachAll()
    {
        Page[] pages = [.. Enumerable.Range(0, 12_000).Select(i => new Page("k" + i, "Item " + i))];
        var selected = new Signal<string?>("k3");
        int made = 0;
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = View(() => pages, selected,
            item: p => NavigationViewItem(p.Title).ItemContainer(c =>
            {
                made++;
                c.TestId(p.Id);
            })), new Size(1200, 600));
        Assert.IsLessThan(40, made, "rows for the 600 px in view and a little around them");

        ui.FindByTestId("k3").Focus();
        ui.Press(Named(NamedKey.End));
        Assert.AreEqual("k11999", ui.FocusedNode?.TestIdentifier);
        ui.Press(Named(NamedKey.ArrowDown));
        Assert.AreEqual("k0", ui.FocusedNode?.TestIdentifier, "round to the first, whose row had gone");
        ui.Press(Named(NamedKey.ArrowUp));
        Assert.AreEqual("k11999", ui.FocusedNode?.TestIdentifier);
        ui.Press(Named(NamedKey.Home));
        Assert.AreEqual("k0", ui.FocusedNode?.TestIdentifier);
        ui.Type("Item 8000");
        Assert.AreEqual("k8000", ui.FocusedNode?.TestIdentifier, "typing, a space included, goes to the label");
        Assert.AreEqual("k3", selected.Value, "moving selects nothing");
        Assert.IsTrue(view.PaneHost.Bounds.Contains(UITest.CenterOf(ui.FocusedNode!)), "scrolled into view");

        AccessibleElement row = ui.AccessibleElementOf(ui.FocusedNode!)!;
        Assert.AreEqual(8001, row.PositionInSet);
        Assert.AreEqual(12_000, row.SizeOfSet);
        ui.Press(Key.Enter);
        Assert.AreEqual("k8000", selected.Value);

        view.BringItemIntoView("k5000");
        ui.RunUntilIdle();
        Assert.IsTrue(view.PaneHost.Bounds.Contains(UITest.CenterOf(ui.FindByTestId("k5000"))));
        Assert.IsLessThan(60, ui.FindAllAccessible(SemanticRole.TreeItem).Count);
    }

    [TestMethod]
    public void TabReachesASelectedItemWhoseRowIsNotMade()
    {
        Page[] pages = [.. Enumerable.Range(0, 500).Select(i => P(i.ToString()))];
        var selected = new Signal<string?>("300");
        using var ui = UITest.Mount(() => View(() => pages, selected), new Size(1200, 400));
        ui.FindAccessible(SemanticRole.Button).Node!.Focus();
        ui.Tab();
        Assert.AreEqual("300", ui.FocusedNode?.TestIdentifier);
    }

    [TestMethod]
    public void ItemsThatStayKeepTheirRowTheirFocusAndWhetherTheyAreOpen()
    {
        Page a = P("a"), b = P("b", P("b1"), P("b2")), c = P("c");
        var pages = new Signal<Page[]>([a, b, c]);
        var selected = new Signal<string?>("a");
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = View(() => pages.Value, selected), new Size(1200, 600));
        view.SetItemExpanded("b", true);
        ui.RunAnimations();
        Node row = ui.FindByTestId("b1");
        row.Focus();

        pages.Value = [P("new"), c, b with { Title = "Renamed", Under = [P("b0"), .. b.Under!] }];
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { "Page new", "Page c", "Renamed", "Page b0", "Page b1", "Page b2" }, Rows(ui));
        Assert.AreSame(row, ui.FocusedNode, "the same row, still focused");
        Assert.AreSame(row, ui.FindByTestId("b1"));

        pages.Value = [c, b with { Under = [b.Under![1]] }];
        ui.RunUntilIdle();
        Assert.AreEqual("b2", ui.FocusedNode?.TestIdentifier, "focus on an item that went is on the one in its place");
        pages.Value = [c];
        ui.RunUntilIdle();
        Assert.AreEqual("c", ui.FocusedNode?.TestIdentifier);
        pages.Value = [c, b];
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { "Page c", "Page b", "Page b1", "Page b2" }, Rows(ui), "an item that comes back is open as it was");

        pages.Value = [c, new Page("b", "Now a header", IsHeader: true)];
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { "Page c" }, Rows(ui));
        Assert.AreEqual(1, ui.FindAccessible(SemanticRole.TreeItem, "Page c").SizeOfSet);
        ui.FindAccessible(SemanticRole.Heading, "Now a header");
    }

    [TestMethod]
    public void AnOpeningItemsRowsAreUncoveredByThoseBelowThatSlideAndALongLevelMakesOnlyThoseInView()
    {
        Page[] pages = [P("a", [.. Enumerable.Range(0, 10_000).Select(i => P("a" + i))]), P("b", P("b0"), P("b1")), P("c")];
        var selected = new Signal<string?>("c");
        using var ui = UITest.Mount(() => View(() => pages, selected), new Size(1200, 600));
        float Y(string id) => UITest.BoundsOf(ui.FindByTestId(id)).Y;
        float before = Y("c");

        ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.TreeItem, "Page b"), SemanticAction.Expand);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(60));
        float moving = Y("c");
        Assert.IsTrue(moving > before && moving < before + 80, "the item below is on its way: " + moving);
        Assert.AreEqual(Y("b") + 40, Y("b0"), "those that open are in their places");
        ui.RunAnimations();
        Assert.AreEqual(before + 80, Y("c"));

        // Back while it closes, from where it is.
        ui.FindByTestId("b1").Focus();
        ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.TreeItem, "Page b"), SemanticAction.Collapse);
        Assert.AreEqual("b", ui.FocusedNode?.TestIdentifier, "focus leaves the rows that go");
        ui.RunAnimations();
        Assert.AreEqual(before, Y("c"));
        Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "b0"));

        ui.FindByTestId("a").Focus();
        ui.Press(Named(NamedKey.ArrowRight));
        ui.AdvanceTime(TimeSpan.FromMilliseconds(60));
        Assert.IsLessThan(110, ui.FindAllAccessible(SemanticRole.TreeItem).Count);
        ui.RunAnimations();
        Assert.IsLessThan(40, ui.FindAllAccessible(SemanticRole.TreeItem).Count);
        ui.Press(Named(NamedKey.End));
        Assert.AreEqual("c", ui.FocusedNode?.TestIdentifier);
        ui.Press(Named(NamedKey.ArrowUp));
        ui.Press(Named(NamedKey.ArrowUp));
        Assert.AreEqual("a9999", ui.FocusedNode?.TestIdentifier);
        ui.Press(Named(NamedKey.ArrowLeft));
        Assert.AreEqual("a", ui.FocusedNode?.TestIdentifier, "left goes to the item it is under, whose row had gone");
    }

    [TestMethod]
    public void ChildrenAreReadAsTheirItemOpensAndASelectedItemUnderOneThatIsClosedMarksThat()
    {
        int read = 0;
        Page[] pages = [P("a", P("a1", P("a2"))), P("b")];
        var selected = new Signal<string?>(null);
        using (var ui = UITest.Mount(() => NavigationView(() => selected.Value, k => selected.Value = k, () => pages, p => p.Id, p => NavigationViewItem(p.Title),
                   () => Text("Content"), p =>
                   {
                       read++;
                       return p.Under;
                   }, p => p.Under is not null, paneMode: NavigationPaneMode.Left), new Size(1200, 600)))
        {
            Assert.AreEqual(0, read);
            ui.Click(ui.FindAccessible(SemanticRole.TreeItem, "Page a").Node!);
            ui.RunAnimations();
            Assert.AreEqual(1, read);
            CollectionAssert.AreEqual(new[] { "Page a", "Page a1", "Page b" }, Rows(ui));
        }

        selected.Value = "b";
        NavigationViewNode view = null!;
        using (var ui = UITest.Mount(() => view = View(() => pages, selected), new Size(1200, 600)))
        {
            selected.Value = "a2";
            ui.RunUntilIdle();
            Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Page a").Selected, "the item it is under stands for it");
            view.SetItemExpanded("a", true);
            ui.RunAnimations();
            Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Page a1").Selected);
            Assert.AreEqual(false, ui.FindAccessible(SemanticRole.TreeItem, "Page a").Selected);
        }
    }

    [TestMethod]
    public void TheItemSelectedAtTheStartIsBroughtIntoViewOnceEvenIfTheSourceHasItLater()
    {
        Page[] all = [.. Enumerable.Range(0, 200).Select(i => i == 150 ? P("150", P("under")) : P(i.ToString()))];
        var pages = new Signal<Page[]>([]);
        var selected = new Signal<string?>("under");
        NavigationViewNode view = null!;
        using (UITest ui = UITest.Mount(() => view = View(() => pages.Value, selected), new Size(1200, 400)))
        {
            pages.Value = all;
            ui.RunUntilIdle();
            Assert.IsTrue(view.PaneHost.Bounds.Contains(UITest.CenterOf(ui.FindByTestId("150"))), "the item it is under, which is closed");
            selected.Value = "0";
            ui.RunUntilIdle();
            Assert.IsNull(ui.TryFind(n => n.TestIdentifier == "0"), "a later selection moves nothing");
        }

        selected.Value = "under";
        using var second = UITest.Mount(() => view = View(() => all, selected), new Size(1200, 400));
        Assert.IsTrue(view.PaneHost.Bounds.Contains(UITest.CenterOf(second.FindByTestId("under"))));
    }

    [TestMethod]
    public void ASelectedItemUnderOneWhoseChildrenWereNotReadShowsWhereItsPathSays()
    {
        int read = 0;
        Page[] pages = [P("a", P("a1", P("a2"))), P("b")];
        var selected = new Signal<string?>("a2");
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = NavigationView(() => selected.Value, k => selected.Value = k, () => pages, p => p.Id,
            p => NavigationViewItem(p.Title).ItemContainer(c => c.TestId(p.Id)), () => Text("Content"), p =>
            {
                read++;
                return p.Under;
            }, p => p.Under is not null, paneMode: NavigationPaneMode.Left).ItemPath<string>(k => k == "a2" ? ["a", "a1"] : k == "a1" ? ["a"] : []), new Size(1200, 600));
        Assert.AreEqual(0, read);
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Page a").Selected);
        view.SetItemExpanded("a", true);
        ui.RunAnimations();
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Page a1").Selected);
        view.BringItemIntoView("a2");
        ui.RunAnimations();
        Assert.AreEqual(true, ui.FindAccessible(SemanticRole.TreeItem, "Page a2").Selected);
    }

    [TestMethod]
    public void LevelsOpenAtTheSameTimeAlsoOneInsideAnother()
    {
        Page[] pages = [P("a", P("a0", P("a00"), P("a01")), P("a1")), P("b", P("b0"), P("b1")), P("c")];
        using var ui = UITest.Mount(() => View(() => pages, new Signal<string?>("c")), new Size(1200, 600));
        float Y(string id) => UITest.BoundsOf(ui.FindByTestId(id)).Y;
        void Do(string name, SemanticAction action) => ui.PerformAccessibilityAction(ui.FindAccessible(SemanticRole.TreeItem, "Page " + name), action);
        float b = Y("b"), c = Y("c");
        Do("a", SemanticAction.Expand);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(60));
        float first = Y("b");
        Do("b", SemanticAction.Expand);
        Assert.AreEqual(first, Y("b"), 0.01f, "opening another finishes nothing");
        ui.AdvanceTime(TimeSpan.FromMilliseconds(40));
        Assert.IsTrue(Y("b") > first && Y("b") < b + 80, "the first goes on");
        Assert.IsTrue(Y("c") - Y("b") > c - b && Y("c") - Y("b") < c - b + 80, "beside the second");
        ui.RunAnimations();
        Assert.AreEqual(b + 80, Y("b"));
        Assert.AreEqual(c + 160, Y("c"));

        Do("a0", SemanticAction.Expand);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(60));
        Do("a", SemanticAction.Collapse);
        ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
        Assert.IsTrue(Y("b") > b && Y("b") < b + 160, "the outer closes around the inner that opens");
        ui.RunAnimations();
        Assert.AreEqual(b, Y("b"));
        Do("a", SemanticAction.Expand);
        ui.RunAnimations();
        Assert.AreEqual(b + 160, Y("b"));
    }

    [TestMethod]
    public void TwoItemsBesideEachOtherWithOneKeyAreRefused()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => View(() => [P("a"), P("a")], new Signal<string?>(null)));
        Assert.ThrowsExactly<ArgumentException>(() => NavigationView(() => null, _ => { }, [NavigationViewItem("No key")], () => Text("")));
    }

    [TestMethod]
    public void LabelsIconsBadgesHeadersAndWholeRowsAreAnyContentAndFollowState()
    {
        var unread = new Signal<string>("3");
        var name = new Signal<string>("Inbox");
        var enabled = new Signal<bool>(true);
        var selected = new Signal<string?>("mail");
        NavigationEntry[] items =
        [
            NavigationViewItemHeader(Slot(() => Text("Folders").TestId("header"), "Folders")),
            NavigationViewItem("mail", (Func<string>)(() => name.Value), Slot(() => Stack().TestId("icon")), Slot(() => Text(() => unread.Value).TestId("badge")),
                () => enabled.Value).ItemContainer(c => c.TestId("row")),
            NavigationViewItem("me", "Kim").RowContent(() => Column(Text("Kim"), Text("Away"), Text("Until noon")).TestId("own")),
        ];
        NavigationViewNode view = null!;
        using var ui = UITest.Mount(() => view = NavigationView(() => selected.Value, k => selected.Value = k, items, () => Text("Page"),
            paneMode: NavigationPaneMode.Left), new Size(1200, 600));
        ui.FindAccessible(SemanticRole.Heading, "Folders");
        ui.FindByTestId("icon");
        ui.FindByTestId("badge");
        name.Value = "Post";
        enabled.Value = false;
        ui.RunUntilIdle();
        Assert.IsFalse(ui.FindAccessible(SemanticRole.ListBoxOption, "Post").Node!.IsEffectivelyEnabled);

        AccessibleElement kim = ui.FindAccessible(SemanticRole.ListBoxOption, "Kim");
        Rect own = UITest.BoundsOf(ui.FindByTestId("own"));
        Assert.IsGreaterThan(NavigationViewStyles.ItemHeight, kim.Node!.Size.Height, "a row as high as its content");
        view.TogglePane();
        ui.RunAnimations();
        Assert.AreEqual(own.Width, ui.FindByTestId("own").Size.Width, "laid out for the open pane in the strip too");
        Assert.AreEqual(own.X, UITest.BoundsOf(ui.FindByTestId("own")).X);
        Node window = ui.FindByTestId("own").Parent!;
        Assert.IsTrue(window.ClipsContent && window.Size.Width == 16, "of which the strip shows as much as an icon");
        ui.Click(kim.Node!);
        Assert.AreEqual("me", selected.Value);
    }

    [TestMethod]
    public void AnItemOfTheApplicationsFollowsWhatItsFunctionReads()
    {
        var loud = new Signal<bool>(false);
        var selected = new Signal<string?>("a");
        Page[] pages = [P("a"), P("b")];
        using var ui = UITest.Mount(() => View(() => pages, selected,
            item: p => NavigationViewItem(loud.Value ? p.Title.ToUpperInvariant() : p.Title, isEnabled: loud.Value ? static () => false : null)
                .ItemContainer(c => c.TestId(p.Id))), new Size(1200, 600));
        Node row = ui.FindByTestId("a");
        loud.Value = true;
        ui.RunUntilIdle();
        Assert.AreSame(row, ui.FindAccessible(SemanticRole.TreeItem, "PAGE A").Node, "the row stays, its content is another");
        ui.FindByText("PAGE A");
        Assert.IsFalse(row.IsEffectivelyEnabled);
    }

    [TestMethod]
    public void AtTheTopWhatDoesNotFitIsInAMenuAndTheSelectedItemStaysInTheBar()
    {
        Page[] pages = [.. Enumerable.Range(0, 12).Select(i => i == 11 ? P("11", P("under")) : P(i.ToString()))];
        var selected = new Signal<string?>("0");
        using var ui = UITest.Mount(() => View(() => pages, selected, NavigationPaneMode.Top), new Size(500, 400));
        Node more = ui.FindAccessible(SemanticRole.Button, ControlStrings.English.More).Node!;
        Assert.IsTrue(ui.FindByTestId("0").IsEffectivelyVisible);
        Assert.IsFalse(ui.FindByTestId("9").IsEffectivelyVisible);

        ui.Click(more);
        ui.RunAnimations();
        ui.Click(ui.FindAccessible(SemanticRole.MenuItem, "Page 9").Node!);
        ui.RunAnimations();
        Assert.AreEqual("9", selected.Value);
        Assert.IsTrue(ui.FindByTestId("9").IsEffectivelyVisible, "chosen from the menu, it is in the bar");

        ui.Click(more);
        ui.RunAnimations();
        Assert.IsNull(ui.FindAllAccessible(SemanticRole.MenuItem).Find(e => e.Name == "Page 9"));
        ui.FindAccessible(SemanticRole.MenuItem, "Page 11");
    }
}
