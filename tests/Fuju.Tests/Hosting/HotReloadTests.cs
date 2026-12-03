using Fuju.Tests.Fakes;

namespace Fuju.Tests.Hosting;

[TestClass]
public sealed class HotReloadTests
{
    [TestMethod]
    public void HotReloadExistsOnlyWhereTheRuntimeSwitchAllowsIt()
    {
#if DEBUG
        Assert.IsTrue(HotReload.IsSupported, "Debug builds leave the switch unset, so Hot Reload is available.");
#else
        Assert.IsFalse(HotReload.IsSupported, "Release builds set the switch to false, so Hot Reload is trimmed away.");
        Assert.AreEqual(0, HotReload.Simulate(typeof(Counter)));
        HotReloadHandler.UpdateApplication([typeof(Counter)]);
        Assert.IsFalse(HotReload.Pending);
#endif
    }

#if DEBUG
    [TestMethod]
    public void EditingALeafComponentRebuildsEachInstanceAndKeepsItsState()
    {
        HotReload.ForceEnable();

        using var ui = Harness.Open(() => new CounterPanel());
        List<NamedCounter> counters = ui.All<NamedCounter>();
        counters[0].Count = 4;
        counters[1].Count = 5;
        ui.Settle();
        TextNode oldText = ui.All<TextNode>()[1];

        int rebuilt = HotReload.Simulate(typeof(NamedCounter));
        ui.Settle();
        Assert.AreEqual(2, rebuilt);
        List<NamedCounter> same = ui.All<NamedCounter>();
        Assert.AreSame(counters[0], same[0]);
        Assert.AreSame(counters[1], same[1]);
        Assert.AreNotSame(oldText, ui.All<TextNode>()[1], "The subtree was rebuilt.");
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "A: 4"));
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "B: 5"));
    }

    [TestMethod]
    public void EditingAParentMigratesChildStateByPosition()
    {
        HotReload.ForceEnable();

        CounterPanel panel = null!;
        using var ui = Harness.Open(() => panel = new CounterPanel());
        panel.Total = 7;
        List<NamedCounter> old = ui.All<NamedCounter>();
        old[0].Count = 4;
        old[1].Count = 5;
        ui.Settle();

        int rebuilt = HotReload.Simulate(typeof(CounterPanel));
        ui.Settle();
        Assert.AreEqual(1, rebuilt);
        Assert.AreEqual(7, panel.Total, "The edited component keeps its own state.");
        Assert.AreSame(panel, ui.Root);

        List<NamedCounter> fresh = ui.All<NamedCounter>();
        Assert.AreNotSame(old[0], fresh[0], "Children are new instances.");
        Assert.AreEqual(4, fresh[0].Count);
        Assert.AreEqual(5, fresh[1].Count);
        Assert.AreEqual("A", fresh[0].Name, "Constructor inputs come from the new build.");
        Assert.AreEqual(2, HotReload.MigratedCount);
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "Total 7"));
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "A: 4"));
        Assert.AreEqual(0, old[0].SubscriptionCount, "The replaced children leave no subscriptions.");
        Assert.AreEqual(0, old[1].SubscriptionCount);

        fresh[0].Count = 6;
        ui.Settle();
        Assert.IsTrue(ui.All<TextNode>().Exists(t => t.Content == "A: 6"), "Migrated state stays live.");
    }

    [TestMethod]
    public void AnUpdateFromAnotherThreadIsAppliedInTheNextFrame()
    {
        HotReload.ForceEnable();

        var platform = new TestPlatform();
        int rebuiltText = 0;
        platform.Script = p =>
        {
            TestWindow window = p.Windows[0];
            window.Settle();
            TextNode before = (TextNode)Find((WindowHost)window.Events);

            var thread = new Thread(() => HotReloadHandler.UpdateApplication([typeof(Counter)]));
            thread.Start();
            thread.Join();
            Assert.IsTrue(HotReload.Pending);
            Assert.IsFalse(window.FramePending, "Nothing touches the window off the UI thread.");

            Assert.AreEqual(1, p.DrainPosted(), "The update was posted to the UI thread.");
            Assert.IsTrue(window.FramePending);
            window.Settle();
            Assert.IsFalse(HotReload.Pending);
            if (!ReferenceEquals(before, Find((WindowHost)window.Events)))
                rebuiltText++;
            window.Events.OnCloseRequested();
        };

        App.Run(new CounterApp(), platform);
        Assert.AreEqual(1, rebuiltText);
    }

    private static Node Find(WindowHost host)
    {
        Node node = host.Root!;
        while (node is not TextNode)
            node = node.Children[0];
        return node;
    }

    private sealed class ClosureOwner : Component
    {
        public readonly Signal<int> Counter = new(1);
        public int Builds { get; private set; }

        public sealed class NestedClosureMarker { }

        protected override Node Build()
        {
            Builds++;
            return UI.Text(() => "v=" + Counter.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    [TestMethod]
    public void SimultaneousParentChildEditDeduplicatesNonComponentOrNullRebuildsAllAndNestedClosureMatchesOwner()
    {
        HotReload.ForceEnable();

        using var ui = Harness.Open(() => new CounterPanel());
        List<NamedCounter> old = ui.All<NamedCounter>();
        old[0].Count = 9;
        ui.Settle();

        // Both CounterPanel and NamedCounter edited together: HasAncestorIn deduplicates to 1 rebuild of parent.
        int rebuiltBoth = HotReload.Simulate(typeof(CounterPanel), typeof(NamedCounter));
        ui.Settle();
        Assert.AreEqual(1, rebuiltBoth);
        Assert.AreEqual(9, ui.All<NamedCounter>()[0].Count);

        // Unknown helper type falls back to rebuilding live components; null also rebuilds all live components.
        using var ui2 = Harness.Open(() => new ClosureOwner());
        var owner = ui2.One<ClosureOwner>();
        int buildsBefore = owner.Builds;
        Assert.IsGreaterThanOrEqualTo(1, HotReload.Simulate(typeof(string)));
        ui2.Settle();
        Assert.IsGreaterThan(buildsBefore, owner.Builds);

        int buildsBeforeNull = owner.Builds;
        Assert.IsGreaterThanOrEqualTo(1, HotReload.Simulate(null));
        ui2.Settle();
        Assert.IsGreaterThan(buildsBeforeNull, owner.Builds);

        // Nested closure type matches its declaring Component without rebuilding unrelated components.
        int buildsBeforeClosure = owner.Builds;
        int rebuiltClosure = HotReload.Simulate(typeof(ClosureOwner.NestedClosureMarker));
        ui2.Settle();
        Assert.AreEqual(1, rebuiltClosure);
        Assert.AreEqual(buildsBeforeClosure + 1, owner.Builds);
    }
#endif
}
