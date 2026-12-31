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
    public void EveryExampleRuns()
    {
        using (var ui = UITest.Mount(() => new Orders(ManyOrders(100)), new Size(600, 400)))
            Assert.IsNotEmpty(ui.FindAllContainingText("Customer "));

        using (var ui = UITest.Mount(() => new FolderTree(Roots)))
        {
            ui.Tab();
            ui.Press(Key.FromNamed(NamedKey.ArrowRight));
            ui.FindByText("guide");
        }

        using (var ui = UITest.Mount(() => new RemoteFolders((_, _) => Task.FromResult<IEnumerable<string>>(["/photos/"]))))
        {
            ui.Tab();
            ui.Press(Key.FromNamed(NamedKey.ArrowRight));
            ui.FindByText("/photos/");
        }

        using (var ui = UITest.Mount(() => new Outline(Roots)))
        {
            ui.Click(ui.FindByText("docs"));
            ui.FindByText("guide");
        }

        using (var ui = UITest.Mount(() => new Playlist(new StateList<string>(["Amber", "Cobalt"])), new Size(400, 240)))
        {
            ui.Click(ui.FindByText("Cobalt"));
            Assert.AreEqual("Cobalt", ui.Find<Playlist>().Playing);
        }

        using (var ui = UITest.Mount(() => new Contacts(new StateList<Contact>([new("A", IsHeader: true), new("Ada"), new("Bob", IsBlocked: true)])), new Size(400, 300)))
        {
            ui.RightClick("Ada");
            ui.Click(ui.FindByText("Remove"));
            ui.RunAnimations(); // The row fades out.
            Assert.IsEmpty(ui.FindAllContainingText("Ada"));
        }

        using (var ui = UITest.Mount(ListPresenterUse.Build, new Size(400, 200)))
            ui.Click(ui.FindByText("Sent"));

        using (var ui = UITest.Mount(() => new Sidebar(["Home", "Photos"]), new Size(400, 200)))
        {
            ui.Tab();
            ui.Press(Key.FromNamed(NamedKey.ArrowDown));
            ui.Press(Key.FromNamed(NamedKey.Enter));
            Assert.AreEqual("Photos", ui.Find<Sidebar>().Opened);
        }

        var cards = new StateList<Card>([new("Plan", "To do"), new("Build", "To do"), new("Ship", "To do"), new("Name", "Done")]);
        using (var ui = UITest.Mount(() => new Board(cards), new Size(400, 200)))
        {
            ui.FindByText("Plan");
            ui.FindByText("Name");
        }

        using (var ui = UITest.Mount(() => new Tags(["red", "green"]), new Size(400, 200)))
        {
            ui.Click(ui.FindByText("red"));
            ui.Click(ui.FindByText("green"));
            Assert.HasCount(2, ui.Find<Tags>().Navigator.Selection.Keys);
        }

        using (var ui = UITest.Mount(() => new OrderColumns(ManyOrders(10), new Dictionary<string, float> { ["quantity"] = 90 }), new Size(600, 400)))
        {
            TableViewNode<Order, int> table = ui.Find<TableViewNode<Order, int>>();
            Assert.AreEqual(90, table.ColumnWidth(1));
            ui.Find<OrderColumns>().ShowsQuantity = false;
            ui.RunAnimations();
            ui.FindByText("Customer only");
            Assert.AreEqual(0, table.ColumnWidth(1));
        }

        using (var ui = UITest.Mount(() => new OrdersByCustomer(ManyOrders(10)), new Size(600, 400)))
        {
            ui.Click(ui.FindByText("Customer 00000"));
            Assert.IsFalse(ui.Find<TableViewNode<Order, int>>().IsGroupExpanded("Customer 00000"));
        }

        var day = new DateOnly(2026, 5, 1);
        using (var ui = UITest.Mount(() => new Album(new StateList<Photo>([new(1, "Lake", day), new(2, "Hill", day.AddDays(1))])), new Size(600, 400)))
        {
            ui.Find<Album>().Choosing = true;
            ui.RunAnimations();
            ui.Click(ui.FindByText("Hill"));
            CollectionAssert.AreEqual(new[] { 2 }, ui.Find<GridViewNode<Photo, int>>().SelectedKeys.ToArray());
        }

        using (var ui = UITest.Mount(() => new GroupedContacts(), new Size(400, 240)))
        {
            ui.Click(ui.FindByText("Group A"));
            ui.RunAnimations();
            Assert.IsFalse(ui.Find<SemanticZoomNode>().IsZoomedInView);
        }
    }
}
