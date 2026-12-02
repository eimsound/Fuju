using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class ThreadAccessTests
{
    private static Exception? OnAnotherThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                error = e;
            }
        });
        thread.Start();
        thread.Join();
        return error;
    }

    [TestMethod]
    public void TheCheckExistsOnlyInDevelopmentBuilds()
    {
#if DEBUG
        Assert.IsTrue(ThreadAccess.IsChecked, "Debug builds leave the switch unset, so the check is on.");
#else
        Assert.IsFalse(ThreadAccess.IsChecked, "Release builds set the switch to false, so the check is trimmed away.");
#endif
    }

    [TestMethod]
    public void ReadingOrWritingStateOffTheUIThreadThrowsAndSaysWhatToDo()
    {
        if (!ThreadAccess.IsChecked)
            Assert.Inconclusive("The check is trimmed out of this build.");

        var person = new Person { First = "Ada", Age = 1 };
        var signal = new Signal<int>(1);
        var list = new StateList<int> { 1 };

        Exception? read = OnAnotherThread(() => _ = person.First);
        Assert.IsInstanceOfType<InvalidOperationException>(read);
        Assert.Contains("UI thread", read.Message);
        Assert.Contains("await", read.Message);
        Assert.Contains("Background.Run", read.Message);
        Assert.Contains("Inbox", read.Message);

        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => person.Age = 2));
        Assert.AreEqual(1, person.Age, "A refused write changes nothing.");
        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => person.Age = 1), "Checked before comparing.");

        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => _ = signal.Value));
        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => _ = signal.Peek()));
        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => signal.Value = 2));

        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => _ = list.Count));
        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => list.Add(2)));
        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(() => list[0] = 5));
        Assert.IsInstanceOfType<InvalidOperationException>(OnAnotherThread(list.Clear));
        CollectionAssert.AreEqual(new[] { 1 }, list.ToArray(), "A refused change leaves the list as it was.");
    }

    [TestMethod]
    public void OnTheUIThreadTheCheckIsSilent()
    {
        var person = new Person();
        var list = new StateList<int>();
        var signal = new Signal<int>(0);
        for (int i = 0; i < 10; i++)
        {
            person.Age = i;
            _ = person.Age;
            list.Add(i);
            signal.Value = signal.Peek() + 1;
        }

        Assert.AreEqual(9, person.Age);
        Assert.AreEqual(10, list.Count);
        Assert.AreEqual(10, signal.Value);
    }

    [TestMethod]
    public void WithoutAClaimedUIThreadStateMayBeUsedFromAnyThread()
    {
        ThreadAccess.Restore(0);
        var person = new Person();
        Assert.IsNull(OnAnotherThread(() => person.Age = 3));
        Assert.AreEqual(3, person.Age);
    }

    [TestMethod]
    public void InPublishedBuildsOffThreadAccessIsNotChecked()
    {
        if (ThreadAccess.IsChecked)
            Assert.Inconclusive("This build checks; see the test above.");
        var person = new Person();
        Assert.IsNull(OnAnotherThread(() => person.Age = 4));
        Assert.AreEqual(4, person.Age);
    }

    [TestMethod]
    public void ContinuationThatLeavesTheUIThreadIsCaught()
    {
        if (!ThreadAccess.IsChecked)
            Assert.Inconclusive("The check is trimmed out of this build.");

        using var ui = Harness.Open(() => Stack());
        var person = new Person();

        async Task Wrong()
        {
            await Task.Delay(1).ConfigureAwait(false);
            person.Age = 5; // On the thread pool now.
        }

        Task task = ui.Host.RootScope.Run(Wrong);
        Wait.For(Task.WhenAny(task));
        Assert.IsTrue(task.IsFaulted);
        Assert.IsInstanceOfType<InvalidOperationException>(task.Exception!.InnerException);
        Assert.AreEqual(0, person.Age);
    }
}
