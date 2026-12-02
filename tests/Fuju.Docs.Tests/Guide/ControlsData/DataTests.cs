using Fuju;
using Fuju.Platform;
using Fuju.Testing;

namespace ControlsData.Tests;

[TestClass]
public sealed class DataTests
{
    private static List<Order> ManyOrders(int count)
    {
        var orders = new List<Order>(count);
        for (int i = 0; i < count; i++)
            orders.Add(new Order(i, $"Customer {i:D5}", (i * 7919) % 1000));
        return orders;
    }

    private static readonly Folder[] Roots =
    [
        new("docs", new Folder("docs/guide", new Folder("docs/guide/controls")), new Folder("docs/measurements")),
        new("src"),
    ];

    [TestMethod]
    public void OnlyTheRowsInViewAreCreated()
    {
        using var ui = UITest.Mount(() => new Orders(ManyOrders(100_000)), new Size(600, 400));
        int created = ui.FindAllContainingText("Customer ").Count;
        Assert.IsGreaterThan(5, created);
        Assert.IsLessThan(40, created, "a few dozen rows of 100,000");
    }

    [TestMethod]
    public void AHeaderClickSortsAscendingThenDescending()
    {
        using var ui = UITest.Mount(() => new Orders(ManyOrders(1_000)), new Size(600, 400));
        var table = ui.Find<TableViewNode<Order, int>>();

        ui.Click(ui.FindByText("Quantity"));
        Assert.AreEqual(TableViewSort.By(1), table.CurrentSort);
        Assert.AreEqual(0, table.Rows[0].Quantity);

        ui.Click(ui.FindByText("Quantity"));
        Assert.AreEqual(TableViewSort.By(1, descending: true), table.CurrentSort);
        Assert.AreEqual(999, table.Rows[0].Quantity);
    }

    [TestMethod]
    public void ClicksAndShiftArrowsSelectRowsByKey()
    {
        using var ui = UITest.Mount(() => new Orders(ManyOrders(1_000)), new Size(600, 400));
        Orders orders = ui.Find<Orders>();

        ui.Click(ui.FindByText("Customer 00002"));
        ui.Press(Key.FromNamed(NamedKey.ArrowDown), KeyModifiers.Shift);
        CollectionAssert.AreEquivalent(new[] { 2, 3 }, orders.Selected.ToArray());

        ui.Press(Key.FromNamed(NamedKey.Enter));
        Assert.AreEqual("Customer 00003", orders.Opened, "Enter invokes the current row");
    }

    [TestMethod]
    public void AltAndAnArrowResizeTheCurrentColumn()
    {
        using var ui = UITest.Mount(() => new Orders(ManyOrders(10)), new Size(600, 400));
        var table = ui.Find<TableViewNode<Order, int>>();
        Assert.AreEqual(120f, table.ColumnWidth(1));

        ui.Click(ui.FindAllContainingText("Customer 00000")[0]);
        ui.Press(Key.FromNamed(NamedKey.ArrowRight)); // To the Quantity cell.
        ui.Press(Key.FromNamed(NamedKey.ArrowRight), KeyModifiers.Alt);
        Assert.AreEqual(128f, table.ColumnWidth(1));
    }

    [TestMethod]
    public void TheTreeExpandsWithTheArrowKeys()
    {
        using var ui = UITest.Mount(() => new FolderTree(Roots));
        Assert.IsEmpty(ui.FindAllContainingText("guide"), "collapsed at first: children are not even asked for");

        ui.Tab();
        ui.Press(Key.FromNamed(NamedKey.ArrowRight)); // Expands "docs".
        ui.FindByText("guide");
        ui.Press(Key.FromNamed(NamedKey.ArrowRight)); // Moves to its first child.
        ui.Press(Key.FromNamed(NamedKey.Enter));
        Assert.AreEqual("docs/guide", ui.Find<FolderTree>().Opened);

        ui.Press(Key.FromNamed(NamedKey.ArrowLeft)); // To the parent.
        ui.Press(Key.FromNamed(NamedKey.ArrowLeft)); // Collapses it.
        Assert.IsEmpty(ui.FindAllContainingText("guide"));
    }

    [TestMethod]
    public void TypingMovesToTheNextItemThatStartsWithIt()
    {
        using var ui = UITest.Mount(() => new FolderTree(Roots));
        var tree = ui.Find<TreeViewNode<Folder, string>>();
        ui.Tab();
        ui.Press(Key.FromCodePoint('s')); // Type-ahead reads key presses, not text input.
        Assert.AreEqual("src", tree.CurrentItem.Key);
    }

    [TestMethod]
    public void AsynchronousChildrenLoadOnFirstExpand()
    {
        var pending = new TaskCompletionSource<IEnumerable<string>>();
        int loads = 0;
        using var ui = UITest.Mount(() => new RemoteFolders((path, _) => { loads++; return pending.Task; }));

        ui.Tab();
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.AreEqual(1, loads);
        var tree = ui.Find<TreeViewNode<string, string>>();
        Assert.IsTrue(tree.Rows.IsLoading("/"), "a progress ring stands under it meanwhile");

        pending.SetResult(["/photos/", "/notes.txt"]);
        ui.RunUntilIdle();
        ui.FindByText("/photos/");
        ui.FindByText("/notes.txt");

        ui.Press(Key.FromNamed(NamedKey.ArrowLeft));
        ui.Press(Key.FromNamed(NamedKey.ArrowRight));
        Assert.AreEqual(1, loads, "loaded children are kept");
    }

    [TestMethod]
    public void TheHierarchyListShowsTheChildrenOfExpandedItems()
    {
        using var ui = UITest.Mount(() => new Outline(Roots));
        ui.Click(ui.FindByText("docs"));
        CollectionAssert.AreEqual(new[] { "docs" }, ui.Find<Outline>().OpenPaths.ToArray());
        ui.FindByText("guide");
        ui.FindByText("measurements");
    }

    [TestMethod]
    public void TheListViewSelectsInvokesAndTypeAheads()
    {
        var tracks = new StateList<string>(["Amber", "Cobalt", "Indigo"]);
        using var ui = UITest.Mount(() => new Playlist(tracks), new Size(400, 240));
        Playlist playlist = ui.Find<Playlist>();

        ui.Click(ui.FindByText("Cobalt"));
        Assert.AreEqual("Cobalt", playlist.Playing);

        ui.Press(Key.FromNamed(NamedKey.ArrowDown), KeyModifiers.Shift);
        CollectionAssert.AreEquivalent(new[] { "Cobalt", "Indigo" }, playlist.Selected.ToArray());

        ui.Press(Key.FromCodePoint('a'));
        Assert.AreEqual("Amber", ui.Find<ListViewNode<string, string>>().CurrentItem.Key);
    }

    [TestMethod]
    public void SemanticZoomSwitchesViewsBetweenHeadersTilesAndWheel()
    {
        using var ui = UITest.Mount(() => new GroupedContacts(), new Size(400, 240));
        SemanticZoomNode zoom = ui.Find<SemanticZoomNode>();

        ui.Click(ui.FindByText("Group A"));
        ui.RunAnimations();
        Assert.IsFalse(zoom.IsZoomedInView);

        ui.Click(ui.FindByText("C"));
        ui.RunAnimations();
        Assert.IsTrue(zoom.IsZoomedInView);
        Assert.AreEqual("C", zoom.ActiveGroup);

        ui.Window.Scroll(new ScrollEvent(new Point(120, 100), 0f, 120f)
        {
            Modifiers = KeyModifiers.Control,
            IsPrecise = true,
        });
        ui.RunAnimations();
        Assert.IsFalse(zoom.IsZoomedInView);
    }
}
