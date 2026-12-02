using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.State;

/// <summary>The checks of the reactive-core prototype, ported to the production core.</summary>
[TestClass]
public sealed class StateTrackingTests
{
    // ---- 1. Property identity is the field's byte offset ----

    [TestMethod]
    public void DifferentPropertiesOfOneObjectHaveDifferentIdentities()
    {
        var probe = new IdProbe();
        nint a = probe.IdA();
        nint b = probe.IdB();
        nint s = probe.IdS();
        Assert.AreNotEqual(a, b);
        Assert.AreNotEqual(b, s);
        Assert.AreNotEqual(a, s);
    }

    [TestMethod]
    public void OnePropertyHasTheSameIdentityOnEveryInstance()
    {
        Assert.AreEqual(new IdProbe().IdA(), new IdProbe().IdA());
    }

    [TestMethod]
    public void DerivedClassesKeepInheritedIdentitiesAndAddDistinctOnes()
    {
        var baseProbe = new IdProbe();
        var derived = new DerivedProbe();
        Assert.AreEqual(baseProbe.IdA(), derived.IdA());
        nint c = derived.IdC();
        Assert.AreNotEqual(baseProbe.IdA(), c);
        Assert.AreNotEqual(baseProbe.IdB(), c);
        Assert.AreNotEqual(baseProbe.IdS(), c);
    }

    [TestMethod]
    public void IdentitySurvivesACompactingCollection()
    {
        var probe = new IdProbe();
        nint before = probe.IdB();
        var garbage = new List<byte[]>();
        for (int i = 0; i < 2000; i++)
            garbage.Add(new byte[1024]);
        garbage.Clear();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        Assert.AreEqual(before, probe.IdB());
    }

    [TestMethod]
    public void NoIdentityIsZero()
    {
        // Zero marks unused entries of the per-object subscription table.
        Assert.AreNotEqual((nint)0, new IdProbe().IdA());
    }

    // ---- 2. One change touches one place ----

    [TestMethod]
    public void OneChangeRunsOneComputationAndBuildsNothing()
    {
        NamedCounter counter = null!;
        using var ui = Harness.Open(() => counter = new NamedCounter("A"));
        TextNode text = ui.All<TextNode>()[0];
        Assert.AreEqual("A: 0", text.Content);

        var work = Work.Start();
        counter.Count = 5;
        Assert.AreEqual("A: 0", text.Content, "Writes do not run computations before the flush.");
        ui.Settle();
        Assert.AreEqual("A: 5", text.Content);
        Assert.AreEqual(1, work.Runs, work.ToString());
        Assert.AreEqual(0, work.NodesCreated, work.ToString());
        Assert.AreEqual(0, work.TreeMutations, work.ToString());
    }

    [TestMethod]
    public void WritingTheSameValueRunsNothing()
    {
        NamedCounter counter = null!;
        using var ui = Harness.Open(() => counter = new NamedCounter("A"));
        counter.Count = 5;
        ui.Settle();

        var work = Work.Start();
        int requests = ui.Window.FrameRequests;
        counter.Count = 5;
        ui.Settle();
        Assert.AreEqual(0, work.Runs);
        Assert.AreEqual(requests, ui.Window.FrameRequests, "An unchanged value requests no frame.");
    }

    [TestMethod]
    public void ClickingTheButtonChangesStateThroughItsLambda()
    {
        using var ui = Harness.Open(() => new NamedCounter("A"));
        TextNode text = ui.All<TextNode>()[0];
        ui.Window.Click(ui.All<StackLayout>()[0]);
        ui.Settle();
        Assert.AreEqual("A: 1", text.Content);
    }

    [TestMethod]
    public void ClosingTheWindowLeavesNoSubscriptions()
    {
        NamedCounter counter = null!;
        var ui = Harness.Open(() => counter = new NamedCounter("A"));
        Assert.IsGreaterThan(0, counter.SubscriptionCount);
        ui.Dispose();

        var work = Work.Start();
        counter.Count = 100;
        Reactive.Flush();
        Assert.AreEqual(0, work.Runs);
        Assert.AreEqual(0, counter.SubscriptionCount);
    }

    // ---- 3. Derived properties and dynamic dependencies ----

    [TestMethod]
    public void DerivedPropertiesAndDynamicDependencies()
    {
        var person = new Person { First = "Ada", Last = "Byron" };
        using var ui = Harness.Open(() => Column(
            Text(() => person.Full),
            Text(() => person.Formal ? person.Last : person.First)));
        List<TextNode> texts = ui.All<TextNode>();

        var work = Work.Start();
        person.Last = "Lovelace";
        ui.Settle();
        Assert.AreEqual("Ada Lovelace", texts[0].Content, "A derived property (a plain getter) is tracked through.");
        Assert.AreEqual(1, work.Runs, "A binding that did not read the property does not run.");

        work = Work.Start();
        person.Age = 36;
        ui.Settle();
        Assert.AreEqual(0, work.Runs, "A property nobody read runs nothing.");

        person.Formal = true;
        ui.Settle();
        Assert.AreEqual("Lovelace", texts[1].Content, "The branch switched.");

        work = Work.Start();
        person.First = "Augusta";
        ui.Settle();
        Assert.AreEqual(1, work.Runs, "After the switch, the property no longer read no longer triggers the binding.");
        Assert.AreEqual("Lovelace", texts[1].Content);

        work = Work.Start();
        person.First = "Ada";
        person.Last = "King";
        ui.Settle();
        Assert.AreEqual("Ada King", texts[0].Content);
        Assert.AreEqual(2, work.Runs, "Two writes before a frame run each affected binding once.");
    }

    // ---- 4. Show and Visible ----

    [TestMethod]
    public void ShowCreatesAndDestroysVisibleOnlyHides()
    {
        var flag = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            Show(() => flag.Value, () => new NamedCounter("S")),
            Text("Always").Visible(() => flag.Value)));

        Assert.IsEmpty(ui.All<NamedCounter>(), "False condition: nothing is created.");
        TextNode always = ui.One<TextNode>();
        Assert.IsFalse(always.IsVisible, "Visible false: the node exists but is hidden.");

        flag.Value = true;
        ui.Settle();
        NamedCounter first = ui.One<NamedCounter>();
        Assert.IsTrue(first.IsMounted);
        Assert.HasCount(3, ui.All<TextNode>(), "The counter's text and button label, and the text that was always there.");
        Assert.IsTrue(always.IsVisible);

        first.Count = 3;
        flag.Value = false;
        ui.Settle();
        Assert.IsEmpty(ui.All<NamedCounter>());
        Assert.IsFalse(first.IsMounted);

        var work = Work.Start();
        first.Count = 9;
        Reactive.Flush();
        Assert.AreEqual(0, work.Runs, "A removed subtree no longer reacts.");
        Assert.AreEqual(0, first.SubscriptionCount, "A removed subtree leaves no subscriptions.");

        flag.Value = true;
        ui.Settle();
        NamedCounter second = ui.One<NamedCounter>();
        Assert.AreNotSame(first, second, "Shown again: a fresh instance.");
        Assert.AreEqual(0, second.Count);
    }

    // ---- 5. For with LINQ ----

    [TestMethod]
    public void ForWithLinqReusesNodesAndUpdatesOnlyWhatChanged()
    {
        TodoList list = null!;
        using var ui = Harness.Open(() => list = new TodoList(), width: 600, height: 600);
        StackLayout add = ui.All<StackLayout>()[0];
        Assert.IsFalse(add.IsEnabled);
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "Nothing to do"));

        list.Draft = "Groceries";
        ui.Settle();
        Assert.IsTrue(add.IsEnabled, "The button follows a derived property.");

        ui.Window.Click(add);
        ui.Settle();
        Assert.AreEqual(1, list.Todos.Count);
        Assert.AreEqual("", list.Draft);
        Assert.IsFalse(add.IsEnabled);
        Assert.IsFalse(ui.All<TextNode>().Exists(t => t.Content == "Nothing to do"));

        list.Draft = "Letter";
        ui.Settle();
        ui.Window.Click(add);
        list.Draft = "Run";
        ui.Settle();
        ui.Window.Click(add);
        ui.Settle();

        ForNode<Todo, int> forNode = ui.One<ForNode<Todo, int>>();
        Node[] rows = forNode.Children.ToArray();
        Assert.HasCount(3, rows);

        var work = Work.Start();
        list.Todos[1].Done = true;
        ui.Settle();
        Assert.AreEqual(1, work.Runs, "Changing one item runs only that row's colour binding.");
        Assert.AreEqual(0, work.NodesCreated);
        Assert.AreEqual(0, work.TreeMutations);
        Assert.AreEqual(TodoList.DoneColor, ((TextNode)rows[1].Children[0]).TextColor);

        work = Work.Start();
        list.HideDone = true;
        ui.Settle();
        Assert.HasCount(2, forNode.Children.ToArray());
        Assert.AreSame(rows[0], forNode.Children[0]);
        Assert.AreSame(rows[2], forNode.Children[1]);
        Assert.AreEqual(0, forNode.LastCreated);
        Assert.AreEqual(1, forNode.LastRemoved);
        Assert.AreEqual(0, work.NodesCreated);

        list.Todos[0].Done = true;
        ui.Settle();
        Assert.HasCount(1, forNode.Children.ToArray(), "State read by the LINQ filter updates the list.");
        Assert.AreEqual(1, forNode.LastRemoved);
        Assert.AreEqual(0, forNode.LastCreated);

        list.HideDone = false;
        ui.Settle();
        Assert.HasCount(3, forNode.Children.ToArray());
        Assert.AreEqual(2, forNode.LastCreated, "The two missing rows are created again.");
        Assert.AreSame(rows[2], forNode.Children[2], "The row that stayed is reused.");

        Node[] before = forNode.Children.ToArray();
        work = Work.Start();
        list.Todos.Move(2, 0);
        ui.Settle();
        Assert.AreEqual(0, forNode.LastCreated);
        Assert.AreEqual(0, forNode.LastRemoved);
        Assert.AreEqual(1, forNode.LastMoved, "Moving one item moves exactly one node.");
        Assert.AreEqual(0, work.NodesCreated);
        Assert.AreSame(before[2], forNode.Children[0]);
        Assert.AreSame(before[0], forNode.Children[1]);
        Assert.AreSame(before[1], forNode.Children[2]);
    }

    // ---- 6. Rebuild keeps state ----

    [TestMethod]
    public void RebuildReplacesTheSubtreeAndKeepsTheInstance()
    {
        using var ui = Harness.Open(() => new CounterPanel());
        List<NamedCounter> counters = ui.All<NamedCounter>();
        counters[0].Count = 3;
        counters[1].Count = 5;
        ui.Settle();

        TextNode oldText = ui.All<TextNode>()[1];
        counters[0].Rebuild();
        ui.Settle();
        TextNode newText = ui.All<TextNode>()[1];
        Assert.AreNotSame(oldText, newText);
        Assert.AreEqual("A: 3", newText.Content);
        Assert.AreSame(counters[0], ui.All<NamedCounter>()[0]);

        counters[0].Count = 4;
        ui.Settle();
        Assert.AreEqual("A: 4", ui.All<TextNode>()[1].Content, "The new subtree reacts to state.");
    }

    // ---- Shared probes ----

    private class IdProbe : Observable
    {
        public static nint LastId;

        public int A
        {
            get
            {
                LastId = IdentityOf(ref field);
                return Get(ref field);
            }
            set => Set(ref field, value);
        }

        public int B
        {
            get
            {
                LastId = IdentityOf(ref field);
                return Get(ref field);
            }
            set => Set(ref field, value);
        }

        public string S
        {
            get
            {
                LastId = IdentityOf(ref field);
                return Get(ref field);
            }
            set => Set(ref field, value);
        } = "";

        public nint IdA()
        {
            _ = A;
            return LastId;
        }

        public nint IdB()
        {
            _ = B;
            return LastId;
        }

        public nint IdS()
        {
            _ = S;
            return LastId;
        }
    }

    private sealed class DerivedProbe : IdProbe
    {
        public long C
        {
            get
            {
                LastId = IdentityOf(ref field);
                return Get(ref field);
            }
            set => Set(ref field, value);
        }

        public nint IdC()
        {
            _ = C;
            return LastId;
        }
    }
}
