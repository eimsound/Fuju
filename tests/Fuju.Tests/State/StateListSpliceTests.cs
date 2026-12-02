using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.State;

[TestClass]
public sealed class StateListSpliceTests
{
    private static readonly Color Tint = Color.Rgb(0, 120, 215);

    private sealed record RowItem(int Id, string Label);

    private static StateList<int> Range(int count)
    {
        var items = new StateList<int>();
        for (int i = 0; i < count; i++)
            items.Add(i);
        return items;
    }

    private static int[] ForChildTags(ForNode forNode, Dictionary<Node, int> ids)
    {
        int[] result = new int[forNode.Children.Length];
        for (int i = 0; i < result.Length; i++)
            result[i] = ids[forNode.Children[i]];
        return result;
    }

    private static int[] ListValues(ListNode<int, int> list)
    {
        int[] result = new int[list.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = list[i];
        return result;
    }

    private static (Quad[] Quads, LayerComposite[] Composites, Batch[] Batches, LayerInfo[] Layers) Snapshot(Scene scene) =>
        (scene.Quads.ToArray(), scene.LayerComposites.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        var retained = Snapshot(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": full repaint frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": full repaint replays nothing");
        var full = Snapshot(ui.Scene);
        CollectionAssert.AreEqual(full.Quads, retained.Quads, what + ": quads");
        CollectionAssert.AreEqual(full.Composites, retained.Composites, what + ": composites");
        CollectionAssert.AreEqual(full.Batches, retained.Batches, what + ": batches");
        CollectionAssert.AreEqual(full.Layers, retained.Layers, what + ": layers");
    }

    // ---- 1. For single splice fast path ----

    [TestMethod]
    public void ForSingleSplicesPreserveNodesAndCallKeyOnlyForChangedItems()
    {
        var items = new StateList<RowItem>();
        for (int i = 0; i < 100; i++)
            items.Add(new RowItem(i, "item " + i));

        int keyCalls = 0;
        int templateCalls = 0;
        var nodes = new Dictionary<int, Node>();
        var ids = new Dictionary<Node, int>();
        var tokens = new Dictionary<int, CancellationToken>();

        using var ui = Harness.Open(() => Column(For(
            () => items,
            item =>
            {
                keyCalls++;
                return item.Id;
            },
            item =>
            {
                templateCalls++;
                var box = Stack().Height(10);
                ids[box] = item.Id;
                nodes[item.Id] = box;
                tokens[item.Id] = Scope.CurrentScope!.CancellationToken;
                return box;
            })));

        ForNode forNode = ui.One<ForNode>();
        Assert.AreEqual(100, keyCalls);
        Assert.AreEqual(100, templateCalls);
        Assert.AreEqual(100, forNode.Count);

        Node kept0 = nodes[0];
        Node kept50 = nodes[50];
        Node kept99 = nodes[99];

        // Append
        keyCalls = 0;
        templateCalls = 0;
        items.Add(new RowItem(100, "item 100"));
        ui.Settle();
        Assert.AreEqual(1, keyCalls, "Append calls key selector once");
        Assert.AreEqual(1, templateCalls);
        Assert.AreEqual(1, forNode.LastCreated);
        Assert.AreEqual(0, forNode.LastRemoved);
        Assert.AreEqual(0, forNode.LastMoved);
        Assert.AreSame(kept0, forNode.Children[0]);
        Assert.AreSame(kept99, forNode.Children[99]);
        Assert.AreSame(nodes[100], forNode.Children[100]);

        // Middle insert
        keyCalls = 0;
        templateCalls = 0;
        items.Insert(10, new RowItem(1000, "inserted"));
        ui.Settle();
        Assert.AreEqual(1, keyCalls, "Insert calls key selector once");
        Assert.AreEqual(1, templateCalls);
        Assert.AreEqual(102, forNode.Count);
        Assert.AreSame(kept0, forNode.Children[0]);
        Assert.AreSame(nodes[1000], forNode.Children[10]);
        Assert.AreSame(kept50, forNode.Children[51]);

        // RemoveAt
        keyCalls = 0;
        templateCalls = 0;
        CancellationToken removedToken = tokens[25];
        items.RemoveAt(26); // item with Id 25 (shifted by insert at 10)
        ui.Settle();
        Assert.AreEqual(0, keyCalls, "RemoveAt does not call key selector");
        Assert.AreEqual(0, templateCalls);
        Assert.AreEqual(0, forNode.LastCreated);
        Assert.AreEqual(1, forNode.LastRemoved);
        Assert.AreEqual(0, forNode.LastMoved);
        Assert.IsTrue(removedToken.IsCancellationRequested);
        Assert.AreSame(kept50, forNode.Children[50]);

        // Move forward & backward
        keyCalls = 0;
        templateCalls = 0;
        items.Move(5, 80);
        ui.Settle();
        Assert.AreEqual(0, keyCalls, "Move does not call key selector");
        Assert.AreEqual(0, templateCalls);
        Assert.AreEqual(0, forNode.LastCreated);
        Assert.AreEqual(0, forNode.LastRemoved);
        Assert.AreEqual(1, forNode.LastMoved);
        Assert.IsTrue(forNode.Children[80].IsMounted);
        Assert.AreEqual(5, ids[forNode.Children[80]]);

        items.Move(80, 5);
        ui.Settle();
        Assert.AreEqual(0, keyCalls);
        Assert.AreEqual(1, forNode.LastMoved);
        Assert.AreEqual(5, ids[forNode.Children[5]]);

        // Same-key equal-value replace preserves node without running the template
        keyCalls = 0;
        templateCalls = 0;
        Node beforeSameKeyReplace = forNode.Children[3];
        items[3] = items[3];
        ui.Settle();
        Assert.AreEqual(0, keyCalls);
        Assert.AreEqual(0, templateCalls);
        Assert.AreEqual(0, forNode.LastCreated);
        Assert.AreEqual(0, forNode.LastRemoved);
        Assert.AreSame(beforeSameKeyReplace, forNode.Children[3]);

        // Same-key value replace rebuilds in place without exit or entrance
        keyCalls = 0;
        templateCalls = 0;
        items[3] = new RowItem(3, "item 3 updated");
        ui.Settle();
        Assert.AreEqual(1, keyCalls);
        Assert.AreEqual(1, templateCalls);
        Assert.AreEqual(1, forNode.LastCreated);
        Assert.AreEqual(0, forNode.LastRemoved);
        Assert.AreNotSame(beforeSameKeyReplace, forNode.Children[3]);
        Assert.AreEqual(3, ids[forNode.Children[3]]);

        // Different-key replace swaps node & disposes old scope
        keyCalls = 0;
        templateCalls = 0;
        CancellationToken token3 = tokens[3];
        items[3] = new RowItem(2000, "replaced");
        ui.Settle();
        Assert.AreEqual(1, keyCalls);
        Assert.AreEqual(1, templateCalls);
        Assert.AreEqual(1, forNode.LastCreated);
        Assert.AreEqual(1, forNode.LastRemoved);
        Assert.IsTrue(token3.IsCancellationRequested);
        Assert.AreEqual(2000, ids[forNode.Children[3]]);
    }

    // ---- 2. For multi-edit batching & reclamation ----

    [TestMethod]
    public void ForBatchReclaimsReinsertedKeysAndPreservesSurvivingRuns()
    {
        var items = Range(50);
        int keyCalls = 0;
        int templateCalls = 0;
        var nodes = new Dictionary<int, Node>();
        var ids = new Dictionary<Node, int>();
        var tokens = new Dictionary<int, CancellationToken>();

        using var ui = Harness.Open(() => Column(For(
            () => items,
            i =>
            {
                keyCalls++;
                return i;
            },
            i =>
            {
                templateCalls++;
                var box = Stack().Height(8);
                ids[box] = i;
                nodes[i] = box;
                tokens[i] = Scope.CurrentScope!.CancellationToken;
                return box;
            })));

        ForNode forNode = ui.One<ForNode>();
        keyCalls = 0;
        templateCalls = 0;

        // Multi-edit batch in one frame: remove 1, reinsert 1 at index 0, swap 5 and 7 via indexer, remove 20, add 99.
        items.RemoveAt(1);
        items.Insert(0, 1);
        (items[5], items[7]) = (items[7], items[5]);
        items.RemoveAt(20);
        items.Add(99);
        ui.Settle();

        Assert.IsLessThanOrEqualTo(4, keyCalls, "Only inserted/replaced slots are keyed in a batch");
        Assert.AreEqual(1, templateCalls, "Reclaimed items reuse their nodes");
        Assert.AreSame(nodes[1], forNode.Children[0], "Removed+reinserted key 1 keeps its node");
        Assert.AreSame(nodes[7], forNode.Children[5], "Indexer swap keeps node 7");
        Assert.AreSame(nodes[5], forNode.Children[7], "Indexer swap keeps node 5");
        Assert.IsTrue(tokens[20].IsCancellationRequested);
        Assert.IsFalse(tokens[1].IsCancellationRequested);
        Assert.IsFalse(tokens[5].IsCancellationRequested);
        Assert.AreEqual(50, forNode.Count);
        Assert.AreEqual(99, ids[forNode.Children[49]]);

        // Insert followed by removing that exact inserted item cancels out cleanly.
        keyCalls = 0;
        templateCalls = 0;
        items.Insert(2, 500);
        items.RemoveAt(2);
        ui.Settle();
        Assert.AreEqual(0, keyCalls);
        Assert.AreEqual(0, templateCalls);
        Assert.AreEqual(50, forNode.Count);
    }

    [TestMethod]
    public void ForExitAnimationAndTakeOverWorkAcrossSingleAndBatchSplices()
    {
        var items = Range(4);
        var made = new Dictionary<int, List<StackLayout>>();
        var ids = new Dictionary<Node, int>();

        using var ui = Harness.Open(() => Column(For(
            () => items,
            static i => i,
            i =>
            {
                StackLayout box = Stack().Width(30).Height(12).Background(Tint).Exit(s => s.Opacity(0), FluentMotion.ControlNormal);
                ids[box] = i;
                if (!made.TryGetValue(i, out List<StackLayout>? list))
                    made[i] = list = [];
                list.Add(box);
                return box;
            })));

        ForNode forNode = ui.One<ForNode>();
        StackLayout first1 = made[1][0];

        // Single RemoveAt while idle starts exit animation.
        items.RemoveAt(1);
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsTrue(ui.Window.Frame());
        Assert.HasCount(4, forNode.Children, "Exiting item 1 remains in children while exiting");
        AssertSameAsFullRepaint(ui, "single splice exit");

        // Reinsert item 1 while exiting triggers TakeOver even through single splice!
        items.Insert(1, 1);
        Assert.IsTrue(ui.Window.Frame());
        Assert.HasCount(2, made[1]);
        Assert.IsFalse(first1.IsMounted);
        Assert.AreSame(made[1][1], forNode.Children[1]);
        AssertSameAsFullRepaint(ui, "single splice takeover");

        // Remove item 2 while exiting item finishes, plus insert item 10 while exiting item is active.
        items.RemoveAt(2);
        Assert.IsTrue(ui.Window.Frame());
        items.Add(10);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 0, 1, 3, 10 }, ForChildTags(forNode, ids));
        AssertSameAsFullRepaint(ui, "settled after active exit");
    }

    [TestMethod]
    public void ForHandlesOverflowClearReplaceAllSortAndRanges()
    {
        var items = Range(10);
        var ids = new Dictionary<Node, int>();
        using var ui = Harness.Open(() => Column(For(() => items, static i => i, i =>
        {
            var box = Stack().Height(10);
            ids[box] = i;
            return box;
        })));
        ForNode forNode = ui.One<ForNode>();
        Node kept0 = forNode.Children[0];

        // Overflow (>64 changes in one batch) falls back cleanly to full reconcile while preserving surviving keys.
        for (int i = 10; i < 80; i++)
            items.Add(i);
        ui.Settle();
        Assert.AreEqual(80, forNode.Count);
        Assert.AreSame(kept0, forNode.Children[0]);

        // AddRange / InsertRange / RemoveRange / Sort / ReplaceAll / Clear
        items.AddRange([80, 81]);
        ui.Settle();
        Assert.AreEqual(82, forNode.Count);

        items.RemoveRange(1, 79);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 0, 80, 81 }, ForChildTags(forNode, ids));
        Assert.AreSame(kept0, forNode.Children[0]);

        items.InsertRange(1, [50, 40]);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 0, 50, 40, 80, 81 }, ForChildTags(forNode, ids));

        items.Sort();
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 0, 40, 50, 80, 81 }, ForChildTags(forNode, ids));
        Assert.AreSame(kept0, forNode.Children[0]);

        items.ReplaceAll([81, 50]);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 81, 50 }, ForChildTags(forNode, ids));

        items.Clear();
        ui.Settle();
        Assert.AreEqual(0, forNode.Count);
    }

    [TestMethod]
    public void ForDuplicateKeysThrowOnSingleAndBatchEdits()
    {
        var items = Range(3);
        using var ui = Harness.Open(() => Column(For(() => items, static i => i, static i => Stack().Height(10))));

        items.Add(1);
        Assert.ThrowsExactly<InvalidOperationException>(() => ui.Settle());

        // Also test duplicate introduced in a batch without removing the colliding item.
        var items2 = Range(4);
        using var ui2 = Harness.Open(() => Column(For(() => items2, static i => i, static i => Stack().Height(10))));
        items2.Insert(1, 9);
        items2.Add(2);
        Assert.ThrowsExactly<InvalidOperationException>(() => ui2.Settle());

        // Replacing an item with a key that was simultaneously removed in the same batch succeeds.
        var items3 = Range(3);
        var ids3 = new Dictionary<Node, int>();
        using var ui3 = Harness.Open(() => Column(For(() => items3, static i => i, i =>
        {
            var box = Stack().Height(10);
            ids3[box] = i;
            return box;
        })));
        items3[0] = 2;
        items3.RemoveAt(2);
        ui3.Settle();
        CollectionAssert.AreEqual(new[] { 2, 1 }, ForChildTags(ui3.One<ForNode>(), ids3));
    }

    // ---- 3. Lazy List splice fast path ----

    [TestMethod]
    public void ListSplicesKeepMaterializedNodesWithoutReKeyingAndMaintainIndexOf()
    {
        var items = Range(200);
        int keyCalls = 0;
        int templateCalls = 0;
        ListNode<int, int> list = null!;

        using var ui = Harness.Open(
            () => Column((list = List(
                () => items,
                i =>
                {
                    keyCalls++;
                    return i;
                },
                i =>
                {
                    templateCalls++;
                    var box = Stack().Height(20);
                    return box;
                })).Grow()).AlignItems(Align.Stretch),
            width: 200,
            height: 200);

        Assert.AreEqual(200, keyCalls);
        Assert.AreEqual(16, templateCalls);
        Node kept0 = list.Materialized.Single(m => m.Index == 0).Node;
        Node kept5 = list.Materialized.Single(m => m.Index == 5).Node;

        // Single insert near start
        keyCalls = 0;
        templateCalls = 0;
        items.Insert(2, 999);
        ui.Settle();
        Assert.AreEqual(1, keyCalls, "Insert keys only the inserted item");
        Assert.AreEqual(1, templateCalls, "Insert creates only the newly visible item");
        Assert.AreEqual(201, list.Count);
        Assert.AreEqual(6, list.IndexOf(5), "IndexOf stays valid after insert");
        Assert.AreEqual(2, list.IndexOf(999));
        Assert.AreSame(kept0, list.Materialized.Single(m => m.Index == 0).Node);
        Assert.AreSame(kept5, list.Materialized.Single(m => m.Index == 6).Node);

        // Single remove range in offscreen tail (zero template calls, zero key calls)
        keyCalls = 0;
        templateCalls = 0;
        items.RemoveRange(150, 20);
        ui.Settle();
        Assert.AreEqual(0, keyCalls, "RemoveRange calls key 0 times");
        Assert.AreEqual(0, templateCalls);
        Assert.AreEqual(181, list.Count);
        Assert.AreEqual(-1, list.IndexOf(155));
        Assert.AreEqual(161, list.IndexOf(180));

        // Move visible item without re-keying or recreating it
        keyCalls = 0;
        templateCalls = 0;
        Node kept999 = list.Materialized.Single(m => m.Index == 2).Node;
        items.Move(2, 4);
        ui.Settle();
        Assert.AreEqual(0, keyCalls, "Move calls key 0 times");
        Assert.AreEqual(0, templateCalls, "Move does not recreate materialized node");
        Assert.AreEqual(4, list.IndexOf(999));
        Assert.AreSame(kept999, list.Materialized.Single(m => m.Index == 4).Node);

        // Multi-edit batch (remove + reinsert reclaimed key + append + replace)
        keyCalls = 0;
        templateCalls = 0;
        items.RemoveAt(0);
        items.Insert(3, 0);
        items.Add(777);
        items[1] = 888;
        ui.Settle();
        Assert.IsLessThanOrEqualTo(3, keyCalls, "Batch only keys new/replaced slots");
        Assert.AreEqual(3, list.IndexOf(0));
        Assert.AreEqual(1, list.IndexOf(888));
        Assert.AreEqual(list.Count - 1, list.IndexOf(777));
        Assert.AreSame(kept0, list.Materialized.Single(m => m.Index == 3).Node, "Reclaimed key 0 keeps materialized node");
    }

    [TestMethod]
    public void ListHandlesOverflowClearReplaceAllSortAndDuplicateKeys()
    {
        var items = Range(10);
        ListNode<int, int> list = null!;
        using var ui = Harness.Open(
            () => Column((list = List(() => items, static i => i, static i => Stack().Height(20))).Grow())
                .AlignItems(Align.Stretch),
            width: 200,
            height: 200);

        Node kept0 = list.Materialized.Single(m => m.Index == 0).Node;

        // Ring overflow (>64 edits) preserves keys cleanly via fallback Reconcile.
        for (int i = 10; i < 85; i++)
            items.Add(i);
        ui.Settle();
        Assert.AreEqual(85, list.Count);
        Assert.AreSame(kept0, list.Materialized.Single(m => m.Index == 0).Node);
        Assert.AreEqual(84, list.IndexOf(84));

        // ScrollToItem uses up-to-date IndexOf after splices.
        items.RemoveRange(5, 10);
        ui.Settle();
        list.ScrollToItem(80);
        ui.Settle();
        Assert.IsTrue(list.Materialized.Any(m => m.Index == list.IndexOf(80)));

        // Sort / ReplaceAll / Clear
        items.ReplaceAll([30, 10, 20]);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 30, 10, 20 }, ListValues(list));

        items.Sort();
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 10, 20, 30 }, ListValues(list));

        items.Clear();
        ui.Settle();
        Assert.AreEqual(0, list.Count);

        // Duplicate key check
        items.AddRange([1, 2]);
        ui.Settle();
        items.Add(1);
        Assert.ThrowsExactly<InvalidOperationException>(() => ui.Settle());
    }

    // ---- 4. Multi-reader sharing & source switching ----

    [TestMethod]
    public void SharedStateListServesMultipleIndependentReadersAtDifferentAges()
    {
        var items = Range(5);
        var showSecond = new Signal<bool>(true);
        var ids = new Dictionary<Node, int>();
        ListNode<int, int> list = null!;

        using var ui = Harness.Open(() => Column(
            For(() => items, static i => i, i =>
            {
                var box = Stack().Height(10);
                ids[box] = i;
                return box;
            }),
            Show(() => showSecond.Value, () => For(() => items, static i => i, i =>
            {
                var box = Stack().Height(10);
                ids[box] = i;
                return box;
            })),
            (list = List(() => items, static i => i, static i => Stack().Height(20))).Height(60)));

        ForNode firstFor = ui.All<ForNode>()[0];
        ForNode secondFor = ui.All<ForNode>()[1];
        Node node0First = firstFor.Children[0];
        Node node0Second = secondFor.Children[0];

        // Mutate while all three are live.
        items.Insert(2, 99);
        items.Move(0, 5);
        ui.Settle();

        Assert.AreSame(node0First, firstFor.Children[5]);
        Assert.AreSame(node0Second, secondFor.Children[5]);
        Assert.AreEqual(5, list.IndexOf(0));
        CollectionAssert.AreEqual(new[] { 1, 99, 2, 3, 4, 0 }, ForChildTags(firstFor, ids));
        CollectionAssert.AreEqual(new[] { 1, 99, 2, 3, 4, 0 }, ForChildTags(secondFor, ids));
        CollectionAssert.AreEqual(new[] { 1, 99, 2, 3, 4, 0 }, ListValues(list));

        // Hide second For, perform edits, show it again, mutate again.
        showSecond.Value = false;
        ui.Settle();
        items.RemoveAt(1);
        ui.Settle();
        showSecond.Value = true;
        ui.Settle();

        ForNode recreatedSecond = ui.All<ForNode>()[1];
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 0 }, ForChildTags(recreatedSecond, ids));

        items.Add(42);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 0, 42 }, ForChildTags(firstFor, ids));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 0, 42 }, ForChildTags(recreatedSecond, ids));
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 0, 42 }, ListValues(list));
    }

    [TestMethod]
    public void SourceSwitchingBetweenStateListsAndArraysKeepsCorrectState()
    {
        var listA = Range(4);
        var listB = new StateList<int>([10, 20]);
        var mode = new Signal<int>(0);
        var ids = new Dictionary<Node, int>();
        ListNode<int, int> list = null!;

        using var ui = Harness.Open(() => Column(
            For(() => mode.Value switch { 0 => (IEnumerable<int>)listA, 1 => listB, _ => new[] { 1, 2, 99 } },
                static i => i,
                i =>
                {
                    var box = Stack().Height(10);
                    ids[box] = i;
                    return box;
                }),
            (list = List(() => mode.Value switch { 0 => (IEnumerable<int>)listA, 1 => listB, _ => new[] { 1, 2, 99 } },
                static i => i,
                static i => Stack().Height(20))).Height(60)));

        ForNode forNode = ui.One<ForNode>();
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, ForChildTags(forNode, ids));

        mode.Value = 1;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 10, 20 }, ForChildTags(forNode, ids));
        CollectionAssert.AreEqual(new[] { 10, 20 }, ListValues(list));

        listB.Insert(1, 15);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 10, 15, 20 }, ForChildTags(forNode, ids));
        CollectionAssert.AreEqual(new[] { 10, 15, 20 }, ListValues(list));

        mode.Value = 2;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 1, 2, 99 }, ForChildTags(forNode, ids));
        CollectionAssert.AreEqual(new[] { 1, 2, 99 }, ListValues(list));

        mode.Value = 0;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, ForChildTags(forNode, ids));

        listA.RemoveAt(0);
        ui.Settle();
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, ForChildTags(forNode, ids));
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, ListValues(list));
    }

    // ---- 5. Steady-frame and splice zero allocations ----

    [TestMethod]
    public void UnchangedReevaluationAndWarmMovesAllocateNothing()
    {
        var items = Range(100);
        var tick = new Signal<int>(0);
        ListNode<int, int> list = null!;
        ForNode forNode = null!;

        using var ui = Harness.Open(
            () => Column(
                forNode = For(() => { _ = tick.Value; return items; }, static i => i, static i => Stack().Height(10)),
                (list = List(() => { _ = tick.Value; return items; }, static i => i, static i => Stack().Height(20))).Grow())
                .AlignItems(Align.Stretch),
            width: 200,
            height: 200);

        for (int w = 0; w < 3; w++)
        {
            tick.Value++;
            ui.Settle();
        }

        long beforeTick = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
        {
            tick.Value++;
            ui.Settle();
        }

        long tickBytes = GC.GetAllocatedBytesForCurrentThread() - beforeTick;
        Assert.AreEqual(0, forNode.LastCreated);
        Assert.AreEqual(0, list.LastCreated);
        Assert.AreEqual(0, tickBytes, "Re-evaluating unchanged StateList in For and List allocates nothing");

        // Warm off-screen / materialized moves
        for (int w = 0; w < 3; w++)
        {
            items.Move(50, 90);
            ui.Settle();
            items.Move(90, 50);
            ui.Settle();
        }

        long beforeMove = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
        {
            items.Move(50, 90);
            ui.Settle();
            items.Move(90, 50);
            ui.Settle();
        }

        long moveBytes = GC.GetAllocatedBytesForCurrentThread() - beforeMove;
        Assert.AreEqual(0, moveBytes, "Warm StateList moves in For and List allocate nothing");
    }
}
