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

#if DEBUG
    [TestMethod]
    public void ReadingOrWritingStateOffTheUIThreadThrowsAndSaysWhatToDo()
    {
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
    public void WithoutAClaimedUIThreadStateMayBeUsedFromAnyThread()
    {
        ThreadAccess.Restore(0);
        var person = new Person();
        Assert.IsNull(OnAnotherThread(() => person.Age = 3));
        Assert.AreEqual(3, person.Age);
    }

#else
    [TestMethod]
    public void InPublishedBuildsOffThreadAccessIsNotChecked()
    {
        var person = new Person();
        Assert.IsNull(OnAnotherThread(() => person.Age = 4));
        Assert.AreEqual(4, person.Age);
    }
#endif
}
