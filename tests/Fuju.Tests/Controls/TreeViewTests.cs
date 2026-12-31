using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TreeViewTests
{
    internal sealed class Folder(string name, params Folder[] children)
    {
        public string Name { get; } = name;

        public Folder[] Children { get; } = children;

        public override string ToString() => Name;
    }

    private static Folder[] Sample() =>
    [
        new("Documents", new Folder("Letters", new Folder("Draft")), new Folder("Invoices")),
        new("Music", new Folder("Albums"), new Folder("Mixes")),
        new("Pictures"),
    ];

    private static (Harness Ui, TreeViewNode<Folder, string> Tree) Open(Folder[] roots, float width = 300, float height = 300)
    {
        TreeViewNode<Folder, string> tree = null!;
        Harness ui = Harness.Open(() =>
        {
            tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name));
            return Column(tree.Grow()).AlignItems(Align.Stretch);
        }, width, height);
        return (ui, tree);
    }

    private static string Rows(TreeViewNode<Folder, string> tree) =>
        string.Join(" ", Enumerable.Range(0, tree.Rows.Count).Select(i => new string('.', tree.Rows[i].Depth) + (tree.Rows[i].IsPlaceholder ? "…" : tree.Rows[i].Item.Name)));

    private static TreeRowNode RowOf(TreeViewNode<Folder, string> tree, string name) =>
        tree.Rows.Materialized.Select(m => m.Node).OfType<TreeRowNode>().Single(r => ((Folder)r.Item).Name == name);

    private static void Press(Harness ui, NamedKey key, KeyModifiers modifiers = KeyModifiers.None) => PressKey(ui, key, modifiers);

    private static void Type(Harness ui, char c)
    {
        ui.Window.Press(Key.FromCodePoint(c));
        Finish(ui);
    }

    /// <summary>The visible rows with their check boxes: x for checked, - for partly.</summary>
    private static string Checks(TreeViewNode<Folder, string> tree) =>
        string.Join(" ", Enumerable.Range(0, tree.Rows.Count).Select(i => tree.Rows[i].Item.Name + (tree.IsPartiallySelected(tree.Rows[i].Item) ? "-" : tree.IsSelected(tree.Rows[i].Item) ? "x" : "")));

    [TestMethod]
    public void CheckBoxesGoWithThoseUnderAndAboveThem()
    {
        var (ui, tree) = Open(Sample());
        using (ui)
        {
            tree.SelectionKind = SelectionMode.Toggle;
            Finish(ui);
            void ClickRow(string name)
            {
                ui.Window.Click(RowOf(tree, name));
                Finish(ui);
            }

            ClickRow("Documents");
            CollectionAssert.AreEquivalent(new[] { "Documents" }, tree.SelectedKeys.ToArray(), "what is under it has not been read");
            tree.Rows.SetExpanded(tree.Rows[0].Item, true);
            Finish(ui);
            Assert.AreEqual("Documentsx Lettersx Invoicesx Music Pictures", Checks(tree), "children read under a checked item are checked");

            ClickRow("Invoices");
            Assert.AreEqual("Documents- Lettersx Invoices Music Pictures", Checks(tree));
            CollectionAssert.AreEquivalent(new[] { "Letters" }, tree.SelectedKeys.ToArray());
            Assert.IsTrue(Find<IconNode>(RowOf(tree, "Documents"), i => i.IconPath == Glyphs.Dash).IsVisible);
            Assert.AreEqual(true, ui.FindAccessible(Fuju.Accessibility.SemanticRole.TreeItem, "Documents").IsMixed);

            tree.Rows.SetExpanded(tree.Rows[0].Item, false);
            Finish(ui);
            Assert.AreEqual("Documents- Music Pictures", Checks(tree), "still, with its children out of view");
            ClickRow("Documents");
            Assert.AreEqual("Documentsx Music Pictures", Checks(tree), "one partly checked is checked");
            CollectionAssert.AreEquivalent(new[] { "Documents", "Letters", "Invoices" }, tree.SelectedKeys.ToArray());
            ClickRow("Documents");
            Assert.IsEmpty(tree.SelectedKeys);

            tree.Rows.SetExpanded(tree.Rows[0].Item, true);
            tree.Rows.SetExpanded(tree.Rows[1].Item, true);
            Finish(ui);
            ClickRow("Draft");
            Assert.AreEqual("Documents- Lettersx Draftx Invoices Music Pictures", Checks(tree), "checked once all of its children are");

            tree.CascadesSelection = false;
            Finish(ui);
            ClickRow("Letters");
            ClickRow("Documents");
            Assert.AreEqual("Documentsx Letters Draftx Invoices Music Pictures", Checks(tree), "each on its own");
        }
    }

    [TestMethod]
    public void TheArrowsMoveExpandAndCollapseAsWinUIDefines()
    {
        var (ui, tree) = Open(Sample());
        using (ui)
        {
            ui.Window.Tab();
            Finish(ui);
            Assert.AreEqual((true, "Documents"), tree.CurrentItem);
            Assert.IsTrue(RowOf(tree, "Documents").Plate.ShowsFocus);

            Press(ui, NamedKey.ArrowRight);
            Assert.AreEqual("Documents .Letters .Invoices Music Pictures", Rows(tree), "Right expands.");
            Press(ui, NamedKey.ArrowRight);
            Assert.AreEqual("Letters", tree.CurrentItem.Key, "Right again moves to the first child.");
            Assert.IsTrue(tree.SelectedKeys.Contains("Letters"), "Selection follows in single mode.");
            Press(ui, NamedKey.ArrowRight);
            Press(ui, NamedKey.ArrowRight);
            Assert.AreEqual("Draft", tree.CurrentItem.Key);
            Press(ui, NamedKey.ArrowRight);
            Assert.AreEqual("Draft", tree.CurrentItem.Key, "Right on a leaf does nothing.");
            Press(ui, NamedKey.ArrowLeft);
            Assert.AreEqual("Letters", tree.CurrentItem.Key, "Left on a collapsed item moves to the parent.");
            Press(ui, NamedKey.ArrowLeft);
            Assert.AreEqual("Documents .Letters .Invoices Music Pictures", Rows(tree), "Left collapses.");
            Press(ui, NamedKey.ArrowDown);
            Press(ui, NamedKey.ArrowDown);
            Assert.AreEqual("Music", tree.CurrentItem.Key);
            Press(ui, NamedKey.Home);
            Assert.AreEqual("Documents", tree.CurrentItem.Key);
            Press(ui, NamedKey.End);
            Assert.AreEqual("Pictures", tree.CurrentItem.Key);
            Press(ui, NamedKey.ArrowUp);
            Assert.AreEqual("Music", tree.CurrentItem.Key);
        }
    }

    [TestMethod]
    public void StarExpandsTheSiblingsAndTypingFindsItems()
    {
        var (ui, tree) = Open(Sample());
        using (ui)
        {
            ui.Window.Tab();
            Finish(ui);
            Type(ui, '*');
            Assert.AreEqual("Documents .Letters .Invoices Music .Albums .Mixes Pictures", Rows(tree));
            Assert.AreEqual("Documents", tree.CurrentItem.Key);

            Type(ui, 'm');
            Assert.AreEqual("Music", tree.CurrentItem.Key);
            Type(ui, 'i');
            Assert.AreEqual("Mixes", tree.CurrentItem.Key, "\"mi\" typed within a second: the next item starting with it.");
            Tick(ui, 70);
            Type(ui, 'p');
            Assert.AreEqual("Pictures", tree.CurrentItem.Key);
            Tick(ui, 70);
            Type(ui, 'i');
            Assert.AreEqual("Invoices", tree.CurrentItem.Key, "A new search wraps round to the start.");
        }
    }

    [TestMethod]
    public void ChildrenCanLoadAsynchronouslyWithARing()
    {
        var pending = new TaskCompletionSource<IEnumerable<Folder>>();
        Folder[] roots = [new Folder("Server"), new Folder("Local")];
        TreeViewNode<Folder, string> tree = null!;
        using var ui = Harness.Open(() => Column((tree = TreeView(() => roots, f => f.Name,
            (Folder f, CancellationToken ct) => pending.Task, f => Text(f.Name))).Grow()).AlignItems(Align.Stretch), 300, 300);
        TreeRowNode server = RowOf(tree, "Server");
        Assert.IsTrue(server.Plate.Chevron.ShowsGlyph, "Unknown children: expandable.");
        ui.Window.Click(server.Plate.Chevron);
        Step(ui, 3);
        Assert.AreEqual("Server .… Local", Rows(tree));
        Assert.IsNotNull(TryFind<ProgressRingNode>(tree), "A ring under the item while it loads.");

        pending.SetResult([new Folder("Share")]);
        // The ring animates while loading, so the window is never idle: deliver posts and frames by hand.
        for (int i = 0; i < 50 && !(tree.Rows.Count == 3 && !tree.Rows[1].IsPlaceholder); i++)
        {
            ui.Platform.DrainPosted();
            Tick(ui);
        }

        Finish(ui);
        Assert.AreEqual("Server .Share Local", Rows(tree));
        Assert.IsNull(TryFind<ProgressRingNode>(tree));
    }

    [TestMethod]
    public void AChevronOfAnApplicationsOwnRowFollowsItsFunctionsAndTogglesWithoutClickingTheRow()
    {
        var open = new Signal<bool>(false);
        var expandable = new Signal<bool>(true);
        int clicks = 0;
        Node chevron = null!;
        using var ui = Harness.Open(() => Column(
            Row(chevron = TreeChevron(() => open.Value, () => expandable.Value, () => open.Value = !open.Peek()), Text("Folder"))
                .Clickable(() => clicks++)), 300, 100);
        var part = (TreeChevron)chevron;

        ui.Window.Click(chevron);
        Step(ui, 1);
        Assert.IsTrue(part.IsExpanded);
        Assert.AreEqual(0, clicks);

        expandable.Value = false;
        Step(ui, 1);
        Assert.IsFalse(part.ShowsGlyph);
        ui.Window.Click(chevron);
        Step(ui, 1);
        Assert.IsTrue(part.IsExpanded, "A leaf takes no press of its own.");
        Assert.AreEqual(1, clicks, "The press is the row's.");
    }
}
