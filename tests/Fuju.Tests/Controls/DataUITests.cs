using System.Globalization;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;

namespace Fuju.Tests.Controls;

/// <summary>The table and the tree driven as an application's tests drive them: through <see cref="UITest"/>, by text and test id.</summary>
[TestClass]
public sealed class DataUITests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

    internal sealed record Row(int Id, string Name);

    [TestMethod]
    public void ATableIsDrivenByTextAndTestId()
    {
        var rows = Enumerable.Range(0, 1000).Select(i => new Row(i, "Row " + i.ToString(CultureInfo.InvariantCulture))).ToList();
        TableViewNode<Row, int> table = null!;
        using UITest ui = UITest.Mount(() => Column((table = TableView(() => rows, r => r.Id,
                TableViewColumn("Name", (Row r) => Text(r.Name), 200).SortBy(r => r.Name, StringComparer.Ordinal),
                TableViewColumn("Id", (Row r) => Text(r.Id.ToString(CultureInfo.InvariantCulture)), Star).SortBy(r => r.Id))
            .SortRows().Selects(SelectionMode.Multiple).TestId("orders")).Grow()).AlignItems(Align.Stretch), new Size(400, 300));

        ui.Click(ui.FindByText("Row 2"));
        CollectionAssert.AreEquivalent(new[] { 2 }, table.SelectedKeys.ToArray());
        ui.Click(ui.FindByText("Id"));
        ui.Click(ui.FindByText("Id"));
        Assert.AreEqual(TableViewSort.By(1, descending: true), table.CurrentSort, "Clicked twice: descending.");
        Assert.AreEqual(999, table.Rows[0].Id);
        Assert.AreEqual("Row 999", ui.FindAllContainingText("Row ").OrderBy(t => UITest.BoundsOf(t).Y).First().Content,
            "Sorted descending by id: " + string.Join(",", ui.FindAllContainingText("Row ").Select(t => t.Content + "@" + UITest.BoundsOf(t).Y.ToString(CultureInfo.InvariantCulture))));
        ui.Focus(ui.FindByTestId("orders"));
        ui.Press(NamedKey.End, ui.Platform.PrimaryModifier);
        Assert.AreEqual(0, table.CurrentCell.Key);
        ui.Scroll(ui.FindByTestId("orders"), 0, -100_000);
        ui.RunAnimations();
        Assert.AreEqual(0, table.Rows.ScrollOffset.Y);
    }

    internal sealed class Folder(string name, params Folder[] children)
    {
        public string Name { get; } = name;

        public Folder[] Children { get; } = children;

        public override string ToString() => Name;
    }

    [TestMethod]
    public void ATreeIsDrivenByTextAndKeys()
    {
        Folder[] roots = [new("Documents", new Folder("Letters")), new("Music")];
        TreeViewNode<Folder, string> tree = null!;
        using UITest ui = UITest.Mount(() => Column((tree = TreeView(() => roots, f => f.Name, f => f.Children, f => Text(f.Name))
            .TestId("folders")).Grow()).AlignItems(Align.Stretch), new Size(300, 300));

        ui.Click(ui.FindByText("Documents"));
        Assert.IsTrue(tree.SelectedKeys.Contains("Documents"));
        ui.Focus(ui.FindByTestId("folders"));
        ui.Press(NamedKey.ArrowRight);
        Assert.IsNotNull(ui.FindByText("Letters"), "Expanded by the keyboard.");
        ui.Press(Key.FromCodePoint('m')); // Type-ahead reads key presses: a tree takes no text input.
        Assert.AreEqual("Music", tree.CurrentItem.Key);
    }
}
