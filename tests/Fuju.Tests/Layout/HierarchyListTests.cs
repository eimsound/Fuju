using Fuju.Tests.Async;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Layout;

/// <summary>The lazy list over a flattened hierarchy: the general capability under the tree.</summary>
[TestClass]
public sealed class HierarchyListTests
{
    [TestInitialize]
    public void Reset() => Scroller.ResetLatch();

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
            list.SetExpanded(roots[0].Children[1], true);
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
    public void ARowAboveTheViewportExpandingLeavesTheVisibleRowsInPlace()
    {
        Item[] roots = Enumerable.Range(0, 100).Select(i => Branch(i, 5, 1000 + (i * 10))).ToArray();
        var (ui, list) = Open(() => roots);
        using (ui)
        {
            list.ScrollTo(0, 410);
            ui.Settle();
            Node visible = list.Materialized.Single(m => m.Index == 25).Node;
            Assert.AreEqual(90, visible.Position.Y);
            int created = 0;
            list.SetExpanded(roots[2], true);
            ui.Settle();
            created += list.LastCreated;
            Assert.AreEqual(90, visible.Position.Y, "Five rows inserted above the viewport moved nothing visible.");
            Assert.AreEqual(25 + 5, list.IndexOf(25));
            Assert.AreEqual(0, created, "No row in view was created again.");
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
    public void ChildrenLoadedAsynchronouslyShowAPlaceholderMeanwhile()
    {
        var pending = new Dictionary<int, TaskCompletionSource<IEnumerable<Item>>>();
        Item[] roots = [new Item(1), new Item(2)];
        HierarchyListNode<Item, int> list = null!;
        using var ui = Harness.Open(() =>
        {
            list = HierarchyList(() => roots, i => i.Id,
                (Item i, CancellationToken ct) =>
                {
                    var source = new TaskCompletionSource<IEnumerable<Item>>();
                    pending[i.Id] = source;
                    return source.Task;
                },
                e => Stack().Height(20)).ItemExtent(20);
            return Column(list.Grow()).AlignItems(Align.Stretch);
        }, width: 200, height: 200);

        list.SetExpanded(roots[0], true);
        ui.Settle();
        Assert.AreEqual("1 .… 2", Rows(list));
        Assert.IsTrue(list.IsLoading(roots[0]));

        pending[1].SetResult([new Item(11), new Item(12)]);
        ui.PumpUntil(() => list.Count == 4);
        ui.Settle();
        Assert.AreEqual("1 .11 .12 2", Rows(list));
        Assert.IsFalse(list.IsLoading(roots[0]));

        list.SetExpanded(roots[0], false);
        list.SetExpanded(roots[0], true);
        ui.Settle();
        Assert.AreEqual("1 .11 .12 2", Rows(list), "Loaded children are kept.");
        Assert.AreEqual(1, pending.Count);
    }

    [TestMethod]
    public void AsyncFailureRecoveryReloadCancellationExpandAllRtlReplayAndScrollZeroAlloc()
    {
        var tasks = new Dictionary<int, List<(TaskCompletionSource<IEnumerable<Item>> Source, CancellationToken Token)>>();
        Item root1 = new(1);
        Item root2 = new(2);
        Item[] roots = [root1, root2];
        HierarchyListNode<Item, int> list = null!;
        var app = new TestApp(() =>
        {
            list = HierarchyList(
                    () => roots,
                    i => i.Id,
                    (Item i, CancellationToken ct) =>
                    {
                        var tcs = new TaskCompletionSource<IEnumerable<Item>>(TaskCreationOptions.RunContinuationsAsynchronously);
                        if (!tasks.TryGetValue(i.Id, out var q))
                            tasks[i.Id] = q = [];
                        q.Add((tcs, ct));
                        return tcs.Task;
                    },
                    e => Row(Text(() => e.IsPlaceholder ? "..." : e.Item.ToString())).Height(20).Background(Color.Rgb(230, 230, 230)))
                .ItemExtent(20);
            return Column(list.Grow()).AlignItems(Align.Stretch);
        });

        UITest.Run(app, ui =>
        {
            // 1) Loader failure collapses item, clears IsLoading, removes placeholder, and reports via AsyncErrors.
            list.SetExpanded(root1, true);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
            Assert.IsTrue(list.IsLoading(root1));
            Assert.AreEqual("1 .… 2", Rows(list));

            tasks[1][0].Source.SetException(new InvalidOperationException("async boom"));
            SpinWait.SpinUntil(() => app.Errors.Count == 1, TimeSpan.FromSeconds(5));
            ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
            Assert.HasCount(1, app.Errors);
            Assert.IsFalse(list.IsExpanded(root1));
            Assert.IsFalse(list.IsLoading(root1));
            Assert.AreEqual("1 2", Rows(list));

            // 2) Reload(item) cancels in-flight task, drops stale completion, and accepts the fresh load.
            list.SetExpanded(root1, true);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
            var stale = tasks[1][1];
            list.Reload(root1);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
            Assert.IsTrue(stale.Token.IsCancellationRequested);
            stale.Source.TrySetResult([new Item(999)]);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(20));

            Assert.IsGreaterThanOrEqualTo(3, tasks[1].Count);
            var fresh = tasks[1][^1];
            fresh.Source.SetResult([new Item(11), new Item(12)]);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(20));
            Assert.AreEqual("1 .11 .12 2", Rows(list));
        });

        // 3) ExpandAll, RTL, retained-paint replay parity, and zero-alloc steady scrolling with synchronous HierarchyList.
        Item tree = new(100, new Item(101, new Item(102)), new Item(103));
        Item[] treeRoots = Enumerable.Range(0, 30).Select(i => i == 0 ? tree : new Item(i)).ToArray();
        HierarchyListNode<Item, int> syncList = null!;
        using var syncUi = Harness.Open(() =>
        {
            syncList = HierarchyList(() => treeRoots, i => i.Id, i => i.Children,
                e => Row(Text(() => e.Item.ToString())).Background(Color.Rgb(240, 240, 240)).Height(20))
                .ItemExtent(20);
            return Column(syncList.Grow()).Direction(LayoutDirection.RightToLeft).AlignItems(Align.Stretch);
        }, width: 200, height: 120);

        syncList.ExpandAll(tree);
        syncUi.Settle();
        Assert.IsTrue(syncList.IsExpanded(tree));
        Assert.IsTrue(syncList.IsExpanded(tree.Children[0]));
        Controls.ControlTestSupport.AssertSameAsFullRepaint(syncUi, "hierarchylist after ExpandAll in RTL");

        // Warm scrolling within already-realized rows and verify 0 bytes allocated in steady-state scroll frames.
        void ScrollCycle()
        {
            syncUi.Window.Scroll(50, 50, 0, 10);
            syncUi.Settle();
            syncUi.Window.Scroll(50, 50, 0, -10);
            syncUi.Settle();
        }
        syncUi.Window.Scroll(50, 50, 0, 5);
        syncUi.Settle();
        ScrollCycle();
        ScrollCycle();
        long before = GC.GetAllocatedBytesForCurrentThread();
        ScrollCycle();
        ScrollCycle();
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
