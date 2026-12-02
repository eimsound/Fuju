using System.Runtime.CompilerServices;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class InboxTests
{
    [TestMethod]
    public void ItemsFromManyThreadsArriveOnTheUIThreadInEachThreadsOrder()
    {
        const int Threads = 8;
        const int PerThread = 2000;
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        var received = new StateList<(int Thread, int Sequence)>();
        bool offThread = false;
        Inbox<(int, int)> inbox = ui.Host.RootScope.Run(() => new Inbox<(int, int)>(item =>
        {
            offThread |= Environment.CurrentManagedThreadId != uiThread;
            received.Add(item); // State: only allowed on the UI thread.
        }));

        using var start = new ManualResetEventSlim();
        var producers = new Thread[Threads];
        for (int t = 0; t < Threads; t++)
        {
            int id = t;
            producers[t] = new Thread(() =>
            {
                start.Wait();
                for (int i = 0; i < PerThread; i++)
                    Assert.IsTrue(inbox.Send((id, i)));
            });
            producers[t].Start();
        }

        start.Set();
        ui.PumpUntil(() => received.Count == Threads * PerThread);
        foreach (Thread producer in producers)
            producer.Join();

        Assert.IsFalse(offThread);
        var next = new int[Threads];
        foreach ((int thread, int sequence) in received)
        {
            Assert.AreEqual(next[thread], sequence, "Each thread's items arrive in the order it sent them.");
            next[thread]++;
        }

        Assert.IsLessThan(Threads * PerThread, ui.Platform.PostCount, "Items that arrive together share a wake-up.");
    }

    [TestMethod]
    public void AfterTheScopeIsDisposedSendIsIgnoredAndWaitingItemsAreDropped()
    {
        using var ui = Harness.Open(() => Stack());
        var scope = new Scope(ui.Host.RootScope);
        var received = new List<int>();
        Inbox<int> inbox = scope.Run(() => new Inbox<int>(received.Add));
        inbox.Send(1);
        ui.Pump();
        inbox.Send(2);

        scope.Dispose();
        Assert.IsTrue(inbox.IsClosed);
        Assert.IsFalse(inbox.Send(3));
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 1 }, received);
    }

    [TestMethod]
    public void AHandlerThatThrowsDoesNotLoseTheItemsBehindIt()
    {
        using var ui = Harness.Open(() => Stack());
        var received = new List<int>();
        Inbox<int> inbox = ui.Host.RootScope.Run(() => new Inbox<int>(i =>
        {
            if (i == 2)
                throw new FormatException("bad item");
            received.Add(i);
        }));
        for (int i = 1; i <= 4; i++)
            inbox.Send(i);

        Assert.ThrowsExactly<FormatException>(() => ui.Platform.DrainPosted());
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 1, 3, 4 }, received);
    }

    [TestMethod]
    public void ItemsSentBeforeAnyWindowWaitForOne()
    {
        var received = new List<int>();
        var inbox = new Inbox<int>(received.Add);
        inbox.Send(1);
        using var ui = Harness.Open(() => Stack());
        inbox.Send(2);
        ui.Pump();
        CollectionAssert.AreEqual(new[] { 1, 2 }, received);
        inbox.Dispose();
        Assert.IsFalse(inbox.Send(3));
    }

    [TestMethod]
    public void AnAsynchronousStreamIsConsumedOnTheUIThreadInOrder()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        var received = new StateList<int>();
        bool offThread = false;
        ui.Host.RootScope.Run(() => Inbox.Consume(Numbers(500, CancellationToken.None), n =>
        {
            offThread |= Environment.CurrentManagedThreadId != uiThread;
            received.Add(n);
        }));

        ui.PumpUntil(() => received.Count == 500);
        Assert.IsFalse(offThread);
        for (int i = 0; i < 500; i++)
            Assert.AreEqual(i, received[i]);
    }

    [TestMethod]
    public void DisposingTheScopeStopsTheStream()
    {
        using var ui = Harness.Open(() => Stack());
        var scope = new Scope(ui.Host.RootScope);
        var received = new List<int>();
        var stopped = new ManualResetEventSlim();
        scope.Run(() => Inbox.Consume(Endless(stopped), received.Add));
        ui.PumpUntil(() => received.Count >= 3);

        scope.Dispose();
        Wait.For(stopped);
        int count = received.Count;
        ui.Pump();
        Assert.AreEqual(count, received.Count, "Nothing is handled after the scope is gone.");
    }

    [TestMethod]
    public void AFailingStreamReachesTheApplicationAfterItsItems()
    {
        var platform = new TestPlatform();
        var received = new List<int>();
        var app = new TestApp(() =>
        {
            Inbox.Consume(Failing(), received.Add);
            return Stack();
        });
        platform.Script = p =>
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (app.Errors.Count == 0 && DateTime.UtcNow < deadline)
            {
                p.WaitForPost(TimeSpan.FromSeconds(1));
                p.DrainPosted();
            }

            p.Windows[0].Events.OnCloseRequested();
        };

        App.Run(app, platform);
        CollectionAssert.AreEqual(new[] { 1, 2 }, received);
        Assert.HasCount(1, app.Errors);
        Assert.IsInstanceOfType<FormatException>(app.Errors[0]);
    }

    private static async IAsyncEnumerable<int> Numbers(int count, [EnumeratorCancellation] CancellationToken token)
    {
        for (int i = 0; i < count; i++)
        {
            if (i % 50 == 0)
                await Task.Yield();
            token.ThrowIfCancellationRequested();
            yield return i;
        }
    }

    private static async IAsyncEnumerable<int> Endless(ManualResetEventSlim stopped, [EnumeratorCancellation] CancellationToken token = default)
    {
        try
        {
            for (int i = 0; i < 3; i++)
            {
                await Task.Yield();
                token.ThrowIfCancellationRequested();
                yield return i;
            }

            await Task.Delay(Timeout.Infinite, token);
        }
        finally
        {
            stopped.Set();
        }
    }

    private static async IAsyncEnumerable<int> Failing()
    {
        await Task.Yield();
        yield return 1;
        yield return 2;
        throw new FormatException("stream broke");
    }
}
