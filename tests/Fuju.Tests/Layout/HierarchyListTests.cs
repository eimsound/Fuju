using Fuju.Tests.Async;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>The lazy list over a flattened hierarchy: the general capability under the tree.</summary>
[TestClass]
public sealed class HierarchyListTests
{
    internal sealed class Item(int id, params Item[] children)
    {
        public int Id { get; } = id;

        public StateList<Item> Children { get; } = new(children);

        public override string ToString() => Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static Item Branch(int id, int children, int first) =>
        new(id, Enumerable.Range(first, children).Select(i => new Item(i)).ToArray());

    private static (Harness Ui, HierarchyListNode<Item, int> List) Open(Func<IEnumerable<Item>> roots, Func<HierarchyListNode<Item, int>, HierarchyListNode<Item, int>>? configure = null)
    {
        HierarchyListNode<Item, int> list = null!;
        Harness ui = Harness.Open(() =>
        {
            list = HierarchyList(roots, i => i.Id, i => i.Children, e => Stack().Height(20)).ItemExtent(20);
            configure?.Invoke(list);
            return Column(list.Grow()).AlignItems(Align.Stretch);
        }, width: 200, height: 200);
        return (ui, list);
    }

    private static string Rows(HierarchyListNode<Item, int> list) =>
        string.Join(" ", Enumerable.Range(0, list.Count).Select(i => new string('.', list[i].Depth) + (list[i].IsPlaceholder ? "…" : list[i].Item.ToString())));

    [TestMethod]
    public void ExpandingInsertsTheChildrenAndCollapsingRemovesThem()
    {
        Item[] roots = [new Item(1, new Item(11), new Item(12, new Item(121))), new Item(2)];
        var (ui, list) = Open(() => roots);
        using (ui)
        {
            Assert.AreEqual("1 2", Rows(list));
            list.SetExpanded(roots[0], true);
            ui.Settle();
            Assert.AreEqual("1 .11 .12 2", Rows(list));
            list.ExpandAll(roots[0]);
            ui.Settle();
            Assert.AreEqual("1 .11 .12 ..121 2", Rows(list));
            Assert.AreEqual(2, list.ParentIndexOf(3));
            Assert.AreEqual(-1, list.ParentIndexOf(4));

            list.SetExpanded(roots[0], false);
            ui.Settle();
            Assert.AreEqual("1 2", Rows(list));
            Assert.AreEqual(-1, list.IndexOf(121), "Hidden under a collapsed item.");
            list.SetExpanded(roots[0], true);
            ui.Settle();
            Assert.AreEqual("1 .11 .12 ..121 2", Rows(list), "The list keeps the expansion of items under a collapsed one.");
        }
    }

    [TestMethod]
    public void AChildrenCollectionThatChangesRebuildsOnlyItsRows()
    {
        Item[] roots = [Branch(1, 3, 10), Branch(2, 3, 20)];
        var (ui, list) = Open(() => roots);
        using (ui)
        {
            list.SetExpanded(roots[0], true);
            list.SetExpanded(roots[1], true);
            ui.Settle();
            Assert.AreEqual("1 .10 .11 .12 2 .20 .21 .22", Rows(list));
            Node kept = list.Materialized.Single(m => m.Index == 6).Node;

            roots[1].Children.Insert(0, new Item(19));
            roots[1].Children.RemoveAt(3);
            ui.Settle();
            Assert.AreEqual("1 .10 .11 .12 2 .19 .20 .21", Rows(list));
            Assert.AreSame(kept, list.Materialized.Single(m => m.Index == 7).Node, "Item 21 kept its node.");
        }
    }

    private sealed record Entry(string Id, string Name, Entry[] Children);

    [TestMethod]
    public void AKeyThatSurvivesWithANewValueOrDepthIsBuiltAgainWithTheNewValuesChildren()
    {
        var roots = new Signal<Entry[]>([new Entry("a", "Old", [new Entry("a1", "OldChild", [])]), new Entry("b", "B", [])]);
        int built = 0;
        HierarchyListNode<Entry, string> list = null!;
        using Harness ui = Harness.Open(() =>
        {
            list = HierarchyList(() => roots.Value, e => e.Id, e => e.Children, row =>
            {
                built++;
                return Text(row.Depth + row.Item.Name);
            }).ItemExtent(20);
            return Column(list.Grow()).AlignItems(Align.Stretch);
        }, width: 200, height: 200);
        string Shown() => string.Join(" ", list.Materialized.Select(m => ((TextNode)m.Node).Content));

        list.SetExpanded(roots.Value[0], true);
        ui.Settle();
        Assert.AreEqual("0Old 1OldChild 0B", Shown());

        Entry b = roots.Value[1];
        built = 0;
        roots.Value = [new Entry("a", "New", [new Entry("a1", "NewChild", []), new Entry("a2", "Added", [])]), b];
        ui.Settle();
        Assert.AreEqual("0New 1NewChild 1Added 0B", Shown());
        Assert.AreEqual(3, built, "The item whose value is unchanged keeps its row.");

        // The same value one level up.
        Entry a = roots.Value[0];
        roots.Value = [a with { Children = [a.Children[0]] }, a.Children[1], b];
        ui.Settle();
        Assert.AreEqual("0New 1NewChild 0Added 0B", Shown());
    }

    [TestMethod]
    public void ExpansionCanBeBoundToTheApplication()
    {
        Item[] roots = [Branch(1, 2, 10), Branch(2, 2, 20)];
        var expanded = new StateList<int>();
        var (ui, list) = Open(() => roots, l =>
        {
            l.Expanded(i => expanded.Contains(i.Id), (i, v) =>
            {
                if (v)
                    expanded.Add(i.Id);
                else
                    expanded.Remove(i.Id);
            });
            return l;
        });
        using (ui)
        {
            expanded.Add(2);
            ui.Settle();
            Assert.AreEqual("1 2 .20 .21", Rows(list));
            list.SetExpanded(roots[0], true);
            ui.Settle();
            CollectionAssert.AreEquivalent(new[] { 2, 1 }, expanded.ToArray());
            Assert.AreEqual("1 .10 .11 2 .20 .21", Rows(list));
            Assert.IsTrue(list.IsExpanded(roots[0]));
        }
    }

    [TestMethod]
    public void AFailedLoadCollapsesTheBranchAndReloadDiscardsTheCancelledResult()
    {
        var loads = new Queue<(TaskCompletionSource<IEnumerable<Item>> Source, CancellationToken Token)>();
        Task<IEnumerable<Item>> Load(Item item, CancellationToken token)
        {
            var source = new TaskCompletionSource<IEnumerable<Item>>(TaskCreationOptions.RunContinuationsAsynchronously);
            loads.Enqueue((source, token));
            return source.Task;
        }

        Item root = new(1);
        Item[] roots = [root];
        HierarchyListNode<Item, int> list = null!;
        var app = new TestApp(() => list = HierarchyList(() => roots, i => i.Id, Load, _ => Stack().Height(20)).ItemExtent(20));
        UITest.Run(app, ui =>
        {
            list.SetExpanded(root, true);
            ui.RunUntilIdle();
            Assert.IsTrue(list.IsLoading(root));
            Assert.AreEqual("1 .…", Rows(list));

            var failure = new InvalidOperationException();
            loads.Dequeue().Source.SetException(failure);
            ui.RunUntil(() => app.Errors.Count != 0);
            Assert.AreSame(failure, app.Errors.Single());
            Assert.IsFalse(list.IsExpanded(root));
            Assert.IsFalse(list.IsLoading(root));
            Assert.AreEqual("1", Rows(list));

            list.SetExpanded(root, true);
            ui.RunUntilIdle();
            var stale = loads.Dequeue();
            list.Reload(root);
            ui.RunUntilIdle();
            Assert.IsTrue(stale.Token.IsCancellationRequested);
            stale.Source.SetResult([new Item(999)]);
            ui.RunUntilIdle();
            Assert.IsTrue(list.IsLoading(root));
            Assert.AreEqual("1 .…", Rows(list));

            loads.Dequeue().Source.SetResult([new Item(11), new Item(12)]);
            ui.RunUntil(() => !list.IsLoading(root));
            Assert.AreEqual("1 .11 .12", Rows(list));
        });
    }
}
