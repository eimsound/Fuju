using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class BackgroundTests
{
    [TestMethod]
    public void WorkRunsOnThePoolAndTheAwaitResumesOnTheUIThread()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        var model = new Person();
        int workThread = 0;

        async Task Compute()
        {
            int input = 20;
            model.Age = await Background.Run(() =>
            {
                workThread = Environment.CurrentManagedThreadId;
                return input + 1;
            });
            model.First = Environment.CurrentManagedThreadId == uiThread ? "ui" : "elsewhere";
        }

        Task task = ui.Host.RootScope.Run(Compute);
        ui.PumpUntil(() => task.IsCompleted);
        Assert.IsTrue(task.IsCompletedSuccessfully, task.Exception?.ToString());
        Assert.AreNotEqual(uiThread, workThread);
        Assert.AreEqual(21, model.Age);
        Assert.AreEqual("ui", model.First);
    }

    [TestMethod]
    public void EveryOverloadCompletesOnTheUIThread()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        var resumed = new List<int>();

        async Task All()
        {
            await Background.Run(() => { });
            resumed.Add(Environment.CurrentManagedThreadId);
            await Background.Run(ct => ct.ThrowIfCancellationRequested());
            resumed.Add(Environment.CurrentManagedThreadId);
            Assert.AreEqual(1, await Background.Run(() => 1));
            resumed.Add(Environment.CurrentManagedThreadId);
            Assert.AreEqual(2, await Background.Run(ct => 2));
            resumed.Add(Environment.CurrentManagedThreadId);
            await Background.Run(async () => await Task.Yield());
            resumed.Add(Environment.CurrentManagedThreadId);
            await Background.Run(async ct =>
            {
                await Task.Yield();
                ct.ThrowIfCancellationRequested();
            });
            resumed.Add(Environment.CurrentManagedThreadId);
            Assert.AreEqual(3, await Background.Run(async () =>
            {
                await Task.Yield();
                return 3;
            }));
            resumed.Add(Environment.CurrentManagedThreadId);
            Assert.AreEqual(4, await Background.Run(async ct =>
            {
                await Task.Yield();
                ct.ThrowIfCancellationRequested();
                return 4;
            }));
            resumed.Add(Environment.CurrentManagedThreadId);
        }

        Task task = ui.Host.RootScope.Run(All);
        ui.PumpUntil(() => task.IsCompleted);
        Assert.IsTrue(task.IsCompletedSuccessfully, task.Exception?.ToString());
        Assert.HasCount(8, resumed);
        Assert.IsTrue(resumed.TrueForAll(t => t == uiThread));
    }

    [TestMethod]
    public void AFailureIsThrownByTheAwaitOnTheUIThread()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        int caughtOn = 0;

        async Task Fail()
        {
            try
            {
                await Background.Run(() => throw new FormatException("background"));
            }
            catch (FormatException)
            {
                caughtOn = Environment.CurrentManagedThreadId;
            }
        }

        Task task = ui.Host.RootScope.Run(Fail);
        ui.PumpUntil(() => task.IsCompleted);
        Assert.AreEqual(uiThread, caughtOn);
    }

    [TestMethod]
    public void DisposingTheScopeCancelsTheWorkAndTheAwaitNeverResumes()
    {
        var shown = new Signal<bool>(true);
        var started = new ManualResetEventSlim();
        var observedCancellation = new ManualResetEventSlim();
        var log = new List<string>();
        Task? task = null;

        async Task Work()
        {
            await Background.Run(ct =>
            {
                started.Set();
                ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
                if (ct.IsCancellationRequested)
                    observedCancellation.Set();
            });
            log.Add("after");
        }

        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
        {
            task = Work();
            return Stack();
        })));
        Wait.For(started);

        long droppedBefore = Volatile.Read(ref UIDispatcher.Dropped);
        shown.Value = false;
        ui.Settle();
        Wait.For(observedCancellation);
        ui.PumpUntil(() => Volatile.Read(ref UIDispatcher.Dropped) > droppedBefore);
        ui.Pump();
        Assert.IsEmpty(log);
        Assert.IsFalse(task!.IsCompleted, "The work of a disposed scope never completes.");
    }

    [TestMethod]
    public void CalledOffTheUIThreadItIsAPlainPoolTask()
    {
        using var ui = Harness.Open(() => Stack());
        int result = 0;
        var thread = new Thread(() => result = Background.Run(() => 5).Result);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(5, result, "It completed without the UI thread pumping.");
    }
}
