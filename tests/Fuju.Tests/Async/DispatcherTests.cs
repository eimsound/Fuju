using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class DispatcherTests
{
    [TestMethod]
    public void AwaitResumesOnTheUIThreadInTheOrderWorkCompleted()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        var gates = new[] { new TaskCompletionSource(), new TaskCompletionSource(), new TaskCompletionSource() };
        var log = new List<string>();
        var threads = new List<int>();

        async Task Step(int i)
        {
            log.Add("start " + i);
            await gates[i].Task;
            threads.Add(Environment.CurrentManagedThreadId);
            log.Add("resume " + i);
        }

        Task[] steps = ui.Host.RootScope.Run(() => new[] { Step(0), Step(1), Step(2) });
        int posts = ui.Platform.PostCount;
        var other = new Thread(() =>
        {
            gates[2].SetResult();
            gates[0].SetResult();
            gates[1].SetResult();
        });
        other.Start();
        other.Join();

        CollectionAssert.AreEqual(new[] { "start 0", "start 1", "start 2" }, log, "Nothing resumed on the completing thread.");
        Assert.IsLessThanOrEqualTo(1, ui.Platform.PostCount - posts, "A burst of continuations costs one platform post.");

        ui.Platform.DrainPosted();
        CollectionAssert.AreEqual(new[] { "start 0", "start 1", "start 2", "resume 2", "resume 0", "resume 1" }, log);
        CollectionAssert.AreEqual(new[] { uiThread, uiThread, uiThread }, threads);
        Assert.IsTrue(Array.TrueForAll(steps, t => t.IsCompletedSuccessfully));
    }

    [TestMethod]
    public void AContinuationIsNeverRunInlineEvenOnTheUIThread()
    {
        using var ui = Harness.Open(() => Stack());
        var log = new List<string>();

        async Task Yielding()
        {
            log.Add("before");
            await Task.Yield();
            log.Add("after");
        }

        ui.Host.RootScope.Run(Yielding);
        CollectionAssert.AreEqual(new[] { "before" }, log);
        Assert.AreEqual(1, ui.Platform.PendingPosts);
        ui.Platform.DrainPosted();
        CollectionAssert.AreEqual(new[] { "before", "after" }, log);
    }

    [TestMethod]
    public void WorkOnTheThreadPoolResumesOnTheUIThread()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        int poolThread = 0, resumedThread = 0;

        async Task Work()
        {
            poolThread = await Task.Run(() => Environment.CurrentManagedThreadId);
            resumedThread = Environment.CurrentManagedThreadId;
        }

        Task task = ui.Host.RootScope.Run(Work);
        ui.PumpUntil(() => task.IsCompleted);
        Assert.AreNotEqual(uiThread, poolThread);
        Assert.AreEqual(uiThread, resumedThread);
    }

    [TestMethod]
    public void ANestedEventLoopKeepsDrainingInOrder()
    {
        using var ui = Harness.Open(() => Stack());
        var log = new List<string>();
        ui.Host.RootScope.Run(() =>
        {
            SynchronizationContext context = SynchronizationContext.Current!;
            context.Post(_ =>
            {
                log.Add("a");
                ui.Platform.DrainPosted(); // A modal loop inside the work item.
                log.Add("a returns");
            }, null);
            context.Post(_ => log.Add("b"), null);
            context.Post(_ => log.Add("c"), null);
        });

        ui.Platform.DrainPosted();
        CollectionAssert.AreEqual(new[] { "a", "b", "c", "a returns" }, log);
        Assert.AreEqual(0, ui.Platform.PendingPosts);
    }

    [TestMethod]
    public void AnItemThatThrowsLeavesTheLoopAndTheRestStillRun()
    {
        using var ui = Harness.Open(() => Stack());
        var log = new List<string>();
        ui.Host.RootScope.Run(() =>
        {
            SynchronizationContext context = SynchronizationContext.Current!;
            context.Post(_ => throw new InvalidOperationException("first"), null);
            context.Post(_ => log.Add("second"), null);
        });

        Assert.ThrowsExactly<InvalidOperationException>(() => ui.Platform.DrainPosted());
        ui.Platform.DrainPosted();
        CollectionAssert.AreEqual(new[] { "second" }, log);
    }

    [TestMethod]
    public void ItemsPostedWhileDrainingWaitForTheNextDrain()
    {
        using var ui = Harness.Open(() => Stack());
        var log = new List<int>();
        ui.Host.RootScope.Run(() =>
        {
            SynchronizationContext context = SynchronizationContext.Current!;
            context.Post(_ =>
            {
                log.Add(1);
                context.Post(_ => log.Add(3), null);
            }, null);
            context.Post(_ => log.Add(2), null);
        });

        Assert.IsTrue(ui.Platform.RunOnePosted());
        CollectionAssert.AreEqual(new[] { 1, 2 }, log, "A drain runs what was queued when it started.");
        ui.Platform.DrainPosted();
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, log);
    }

    [TestMethod]
    public void AppRunInstallsTheUIContextForTheLoopAndRemovesItAfterwards()
    {
        var platform = new TestPlatform();
        SynchronizationContext? during = null;
        int owner = 0;
        platform.Script = p =>
        {
            during = SynchronizationContext.Current;
            owner = ThreadAccess.Owner;
            p.Windows[0].Events.OnCloseRequested();
        };

        ThreadAccess.Restore(0);
        App.Run(new TestApp(() => Stack()), platform);
        Assert.IsInstanceOfType<UIContext>(during);
        Assert.AreEqual(ThreadAccess.IsChecked ? Environment.CurrentManagedThreadId : 0, owner, "App.Run claims the UI thread where the check exists.");
        Assert.IsNull(SynchronizationContext.Current);
        Assert.IsNull(UIDispatcher.Current);
        Assert.AreEqual(0, ThreadAccess.Owner, "The claim is given back.");
    }

    [TestMethod]
    public void WorkThatCompletesAfterShutdownIsDropped()
    {
        var platform = new TestPlatform();
        var scoped = new TaskCompletionSource();
        var unscoped = new TaskCompletionSource();
        var log = new List<string>();

        async Task InScope()
        {
            await scoped.Task;
            log.Add("scoped");
        }

        async Task OutsideScopes()
        {
            await unscoped.Task;
            log.Add("unscoped");
        }

        Task? a = null, b = null;
        platform.Script = p =>
        {
            var host = (WindowHost)p.Windows[0].Events;
            a = host.RootScope.Run(InScope);
            b = OutsideScopes();
            p.Windows[0].Events.OnCloseRequested();
        };
        App.Run(new TestApp(() => Stack()), platform);

        long dropped = UIDispatcher.Dropped;
        scoped.SetResult();
        unscoped.SetResult();
        platform.DrainPosted();
        Assert.IsEmpty(log);
        Assert.AreEqual(dropped + 2, UIDispatcher.Dropped);
        Assert.IsFalse(a!.IsCompleted);
        Assert.IsFalse(b!.IsCompleted);
    }

    [TestMethod]
    public void WorkQueuedAtShutdownIsDroppedAndALateDrainDoesNothing()
    {
        var platform = new TestPlatform();
        var log = new List<string>();
        platform.Script = p =>
        {
            SynchronizationContext.Current!.Post(_ => log.Add("late"), null);
            p.Windows[0].Events.OnCloseRequested();
        };

        // Stands in for a platform that delivers the drain only after the loop has ended.
        var captured = new List<Action>();
        var wrapper = new DeferringPlatform(platform, captured);
        App.Run(new TestApp(() => Stack()), wrapper);
        Assert.HasCount(1, captured);
        foreach (Action drain in captured)
            drain();
        Assert.IsEmpty(log);
    }

    [TestMethod]
    public void SendRunsInlineOnTheUIThreadAndIsRefusedElsewhere()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        SynchronizationContext context = ui.Host.RootScope.Run(() => SynchronizationContext.Current!);
        Exception? refused = null;
        var thread = new Thread(() =>
        {
            try
            {
                context.Send(_ => { }, null);
            }
            catch (NotSupportedException e)
            {
                refused = e;
            }
        });
        thread.Start();
        thread.Join();
        Assert.IsNotNull(refused, "Blocking another thread on the UI thread is not supported.");
        Assert.Contains("Inbox", refused.Message);

        int inline = 0;
        context.Send(_ => inline = Environment.CurrentManagedThreadId, null);
        Assert.AreEqual(uiThread, inline, "On the UI thread it runs inline.");
    }

    [TestMethod]
    public void AWindowOpenedWithoutAppRunLeavesTheThreadsContextAlone()
    {
        using var ui = Harness.Open(() => Stack());
        Assert.IsNull(SynchronizationContext.Current);
        SynchronizationContext? inScope = ui.Host.RootScope.Run(() => SynchronizationContext.Current);
        Assert.IsInstanceOfType<ScopeContext>(inScope);
        Assert.IsNull(SynchronizationContext.Current, "Leaving the scope restores the thread's own context.");

        ui.Window.Close();
        Assert.IsNull(UIDispatcher.Current, "The last window to close removes the dispatcher it installed.");
    }

    /// <summary>A platform whose posts are kept for later instead of being run by the loop.</summary>
    private sealed class DeferringPlatform(TestPlatform inner, List<Action> deferred) : Fuju.Platform.IPlatform
    {
        public Fuju.Typography.ITextSystem TextSystem => inner.TextSystem;

        public Fuju.Platform.IPlatformWindow CreateWindow(in Fuju.Platform.WindowOptions options, Fuju.Platform.IWindowEvents events) =>
            inner.CreateWindow(options, events);

        public void Run(Action onReady)
        {
            onReady();
            inner.Script?.Invoke(inner);
        }

        public void Quit() => inner.Quit();

        public void Post(Action action) => deferred.Add(action);
    }
}
