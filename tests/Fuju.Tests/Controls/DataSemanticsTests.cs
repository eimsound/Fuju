using System.Globalization;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Controls.ControlTestSupport;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>What the table and the tree tell accessibility through their semantics objects.</summary>
[TestClass]
public sealed class DataSemanticsTests
{
    internal sealed record Line(int Id);

    internal sealed class Folder(string name, params Folder[] children)
    {
        public string Name { get; } = name;

        public Folder[] Children { get; } = children;
    }

    [TestMethod]
    public void ATableDescribesItsGridRowsAndHeaders()
    {
        var lines = Enumerable.Range(0, 1000).Select(i => new Line(i)).ToList();
        TableNode<Line, int> table = null!;
        using var ui = Harness.Open(() => Column((table = Table(() => lines, l => l.Id,
            TableColumn("Id", (Line l) => Text(l.Id.ToString(CultureInfo.InvariantCulture)), 100).SortBy(l => l.Id),
            TableColumn("Other", (Line l) => Text("x"), Star)).SortRows().Selects(SelectionMode.Multiple)).Grow()).AlignItems(Align.Stretch), 400, 300);

        var grid = (TableSemantics)table.InteractionState!.Semantics!;
        Assert.AreEqual(1000, grid.RowCount);
        Assert.AreEqual(2, grid.ColumnCount);
        Assert.AreEqual("Other", grid.ColumnHeader(1));
        Assert.AreEqual(SelectionMode.Multiple, grid.SelectionMode);
        Assert.AreEqual((0, 8), grid.VisibleRows, "266 px of 32 px rows.");

        Node row3 = table.Body.Materialized.Single(m => m.Index == 3).Node;
        var row = (TableRowSemantics)row3.InteractionState!.Semantics!;
        Assert.AreEqual(3, row.Index);
        row.Select();
        Finish(ui);
        Assert.IsTrue(row.IsSelected);

        var header = (TableColumnHeaderSemantics)TryFind<TableHeaderCell>(table, c => c.Column == 0)!.InteractionState!.Semantics!;
        Assert.AreEqual("Id", header.Name);
        Assert.IsNull(header.SortsDescending);
        header.Invoke();
        header.Invoke();
        Finish(ui);
        Assert.IsTrue(header.SortsDescending);
    }

    [TestMethod]
    public void ATreeDescribesItsItemsPlaces()
    {
        Folder[] roots = [new("A", new Folder("A1"), new Folder("A2"), new Folder("A3")), new("B")];
        TreeNode<Folder, string> tree = null!;
        using var ui = Harness.Open(() => Column((tree = Tree(() => roots, f => f.Name, f => f.Children, f => Text(f.Name))).Grow()).AlignItems(Align.Stretch), 300, 300);
        TreeItemSemantics Item(string name) => (TreeItemSemantics)tree.Rows.Materialized.Select(m => m.Node).OfType<TreeRowNode>()
            .Single(r => ((Folder)r.Item).Name == name).InteractionState!.Semantics!;

        TreeItemSemantics a = Item("A");
        Assert.AreEqual(1, a.Level);
        Assert.AreEqual((1, 2), a.PositionInSet);
        Assert.IsTrue(a.CanExpand);
        Assert.IsFalse(a.IsExpanded);
        a.SetExpanded(true);
        Finish(ui);
        Assert.IsTrue(a.IsExpanded);
        TreeItemSemantics a2 = Item("A2");
        Assert.AreEqual(2, a2.Level);
        Assert.AreEqual((2, 3), a2.PositionInSet);
        Assert.IsFalse(a2.CanExpand, "A leaf.");
        Assert.AreEqual((2, 2), Item("B").PositionInSet);
        a2.Select();
        Finish(ui);
        Assert.IsTrue(a2.IsSelected);
        Assert.AreEqual(5, ((TreeSemantics)tree.InteractionState!.Semantics!).VisibleCount);
    }
}
