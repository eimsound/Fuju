using System.Globalization;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

[TestClass]
public sealed class TreeViewTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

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

    private static (Harness Ui, TreeViewNode<Folder, string> Tree) Open(Folder[] roots, Func<TreeViewNode<Folder, string>, TreeViewNode<Folder, string>>? configure = null, float width = 300, float height = 300)
    {
        TreeViewNode<Folder, string> tree = null!;
        Harness ui = Harness.Open(() =>
        {
            tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name));
            if (configure is not null)
                tree = configure(tree);
            return Column(tree.Grow()).AlignItems(Align.Stretch);
        }, width, height);
        return (ui, tree);
    }

    private static string Rows(TreeViewNode<Folder, string> tree) =>
        string.Join(" ", Enumerable.Range(0, tree.Rows.Count).Select(i => new string('.', tree.Rows[i].Depth) + (tree.Rows[i].IsPlaceholder ? "…" : tree.Rows[i].Item.Name)));

    private static TreeRowNode RowOf(TreeViewNode<Folder, string> tree, string name) =>
        tree.Rows.Materialized.Select(m => m.Node).OfType<TreeRowNode>().Single(r => ((Folder)r.Item).Name == name);

    private static Point Window(Node node, float x, float y)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    private static void Press(Harness ui, NamedKey key, KeyModifiers modifiers = KeyModifiers.None) => PressKey(ui, key, modifiers);

    private static void Type(Harness ui, char c)
    {
        ui.Window.Press(Key.FromCodePoint(c));
        Finish(ui);
    }

    [TestMethod]
    public void TheChevronExpandsAndCollapsesWithWinUIsLook()
    {
        var (ui, tree) = Open(Sample());
        using (ui)
        {
            Assert.AreEqual("Documents Music Pictures", Rows(tree));
            TreeRowNode documents = RowOf(tree, "Documents");
            Assert.AreEqual(32, documents.Size.Height);
            Assert.AreEqual(new Point(4, 2), documents.Plate.Position, "The backplate's 4,2 margin.");
            TreeChevron chevron = documents.Plate.Chevron;
            Assert.AreEqual(new Size(40, 28), chevron.Size);
            Assert.IsTrue(chevron.ShowsGlyph);
            Assert.IsFalse(RowOf(tree, "Pictures").Plate.Chevron.ShowsGlyph, "A leaf shows no chevron.");

            Click(ui, chevron);
            Assert.AreEqual("Documents .Letters .Invoices Music Pictures", Rows(tree));
            Assert.IsTrue(chevron.IsExpanded);
            Assert.AreEqual(0, tree.SelectedKeys.Count, "The chevron does not select.");
            TreeRowNode letters = RowOf(tree, "Letters");
            Assert.AreEqual(16, letters.Plate.Chevron.Position.X, "16 px of indentation per level.");
            Node content = letters.Plate.Children[1];
            Assert.AreEqual(56, content.Position.X, "The content after the 40 px chevron area.");

            Click(ui, chevron);
            Assert.AreEqual("Documents Music Pictures", Rows(tree));
        }
    }

    [TestMethod]
    public void ADisabledTreeTakesNoPressOrKey()
    {
        var enabled = new Signal<bool>(false);
        var (ui, tree) = Open(Sample(), t => t.Enabled(() => enabled.Value));
        using (ui)
        {
            Click(ui, RowOf(tree, "Documents").Plate.Chevron);
            Assert.AreEqual("Documents Music Pictures", Rows(tree), "The chevron of a disabled tree does nothing.");
            Click(ui, RowOf(tree, "Music"));
            Assert.AreEqual(0, tree.SelectedKeys.Count);
            Assert.IsFalse(ui.Window.Tab() && tree.IsFocused, "Not a Tab stop.");
            enabled.Value = true;
            Finish(ui);
            Click(ui, RowOf(tree, "Documents").Plate.Chevron);
            Assert.AreEqual("Documents .Letters .Invoices Music Pictures", Rows(tree));
        }
    }

    [TestMethod]
    public void RowsAddedByExpandingAppearAtOnce()
    {
        // WinUI's TreeView item transitions (Content, Reorder, Entrance) do not run for added or deleted items.
        var (ui, tree) = Open(Sample());
        using (ui)
        {
            ui.Window.Click(RowOf(tree, "Music").Plate.Chevron);
            ui.Window.Frame();
            Assert.AreEqual(1f, RowOf(tree, "Albums").StyleData.Current.Opacity, "The new row is there at once.");
            Assert.AreEqual(default, RowOf(tree, "Albums").StyleData.Current.Translation);
            Assert.AreEqual(1f, RowOf(tree, "Pictures").StyleData.Current.Opacity);
        }
    }

    [TestMethod]
    public void ClicksSelectAndInvoke()
    {
        string? invoked = null;
        var (ui, tree) = Open(Sample(), t => t.Selects(SelectionMode.Multiple).OnItemInvoked(f => invoked = f.Name));
        using (ui)
        {
            Click(ui, RowOf(tree, "Music"));
            CollectionAssert.AreEquivalent(new[] { "Music" }, tree.SelectedKeys.ToArray());
            Assert.AreEqual("Music", invoked);
            Assert.IsTrue(RowOf(tree, "Music").Plate.IsSelected);
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Down, UITest.CenterOf(RowOf(tree, "Documents")), PointerButton.Primary) { Modifiers = KeyModifiers.Shift, ClickCount = 1 });
            ui.Window.Events.OnPointer(new PointerEvent(PointerEventKind.Up, UITest.CenterOf(RowOf(tree, "Documents")), PointerButton.Primary) { Modifiers = KeyModifiers.Shift, ClickCount = 1 });
            Finish(ui);
            CollectionAssert.AreEquivalent(new[] { "Documents", "Music" }, tree.SelectedKeys.ToArray());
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
    public void TheArrowsAreMirroredInRightToLeftLayout()
    {
        var (ui, tree) = Open(Sample());
        using (ui)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Window.Tab();
            Finish(ui);
            Press(ui, NamedKey.ArrowLeft);
            Assert.AreEqual("Documents .Letters .Invoices Music Pictures", Rows(tree), "Left expands in right-to-left layout.");
            TreeRowNode letters = RowOf(tree, "Letters");
            Assert.AreEqual(letters.Plate.Size.Width - 16 - 40, letters.Plate.Chevron.Position.X, "Indented from the right edge.");
            Press(ui, NamedKey.ArrowRight);
            Assert.AreEqual("Documents Music Pictures", Rows(tree), "Right collapses.");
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
    public void ExpandingReplaysTheSameFramesAsAFullRepaint()
    {
        var (ui, tree) = Open(Sample(), t => t.Selects(SelectionMode.Multiple));
        using (ui)
        {
            Click(ui, RowOf(tree, "Music"));
            AssertSameAsFullRepaint(ui, "selected");
            ui.Window.Click(RowOf(tree, "Documents").Plate.Chevron);
            SettleComparing(ui, "expanding");
            Hover(ui, RowOf(tree, "Letters"));
            AssertSameAsFullRepaint(ui, "hovered");
            ui.Host.Direction = LayoutDirection.RightToLeft;
            Finish(ui);
            AssertSameAsFullRepaint(ui, "mirrored");
        }
    }

    [TestMethod]
    public void ScrollingATreeAllocatesNothingOnceWarm()
    {
        Folder[] roots = Enumerable.Range(0, 1000).Select(i => new Folder("F" + i.ToString(CultureInfo.InvariantCulture), new Folder("C" + i.ToString(CultureInfo.InvariantCulture)))).ToArray();
        var (ui, tree) = Open(roots);
        using (ui)
        {
            ui.Window.Scroll(100, 100, 0, 15);
            Finish(ui);
            long bytes = Allocations(() =>
            {
                for (int i = 0; i < 20; i++)
                {
                    ui.Window.Scroll(100, 100, 0, 10);
                    ui.Window.Frame();
                    ui.Window.Scroll(100, 100, 0, -10);
                    ui.Window.Frame();
                }
            }, warmups: 10); // Every call site warm, also in a full run on Windows, where 3 rounds were once not enough.
            Assert.AreEqual(0, bytes);
        }
    }
}
