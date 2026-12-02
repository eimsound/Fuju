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
#endif
    }

    [TestMethod]
    public void EditingALeafComponentRebuildsEachInstanceAndKeepsItsState()
    {
        if (!HotReload.IsSupported)
            Assert.Inconclusive("Hot Reload is trimmed out of this build.");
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
        if (!HotReload.IsSupported)
            Assert.Inconclusive("Hot Reload is trimmed out of this build.");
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
        if (!HotReload.IsSupported)
            Assert.Inconclusive("Hot Reload is trimmed out of this build.");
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
}
