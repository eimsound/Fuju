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
    public void LeavingABranchCanCancelTheWorkerButBothTasksStillFinish()
    {
        var shown = new Signal<bool>(true);
        var started = new ManualResetEventSlim();
        var log = new List<int>();
        Task? worker = null;
        Task? task = null;

        async Task Work()
        {
            worker = Background.Run(async ct =>
            {
                started.Set();
                await Task.Delay(Timeout.Infinite, ct);
            });
            try
            {
                await worker;
            }
            finally
            {
                // Cleanup requested after unmount does not take the cancelled scope token.
                log.Add(await Background.Run(() => 42));
            }
        }

        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () =>
        {
            task = Work();
            return Stack();
        })));
        Wait.For(started);

        shown.Value = false;
        ui.Settle();
        ui.PumpUntil(() => task!.IsCompleted);
        Assert.IsTrue(worker!.IsCanceled);
        Assert.IsTrue(task!.IsCanceled);
        CollectionAssert.AreEqual(new[] { 42 }, log);
    }
}
