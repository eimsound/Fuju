using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

[TestClass]
public sealed class ResourceTests
{
    /// <summary>A load function whose calls the test completes one by one.</summary>
    private sealed class Loads
    {
        public List<(int Source, TaskCompletionSource<string> Result, CancellationToken Token)> Calls { get; } = [];

        public Task<string> Load(int source, CancellationToken token)
        {
            var result = new TaskCompletionSource<string>();
            Calls.Add((source, result, token));
            return result.Task; // Ignores the token on purpose, like a careless API.
        }
    }

    private static Resource<string> Create(Harness ui, Signal<int> source, Loads loads, TimeSpan debounce = default, TimeProvider? time = null) =>
        ui.Host.RootScope.Run(() => Resource.Create(() => source.Value, loads.Load, debounce, time));

    [TestMethod]
    public void TheFirstLoadStartsAtOnceAndItsResultBecomesTheValue()
    {
        using var ui = Harness.Open(() => Stack());
        var source = new Signal<int>(1);
        var loads = new Loads();
        Resource<string> resource = Create(ui, source, loads);

        Assert.HasCount(1, loads.Calls);
        Assert.IsTrue(resource.IsLoading);
        Assert.IsFalse(resource.HasValue);
        Assert.IsNull(resource.Value);

        loads.Calls[0].Result.SetResult("one");
        ui.Pump();
        Assert.IsFalse(resource.IsLoading);
        Assert.IsTrue(resource.HasValue);
        Assert.AreEqual("one", resource.Value);
        Assert.IsNull(resource.Error);
    }

    [TestMethod]
    public void AChangeOfSourceDuringALoadCancelsItAndOnlyTheNewResultWins()
    {
        using var ui = Harness.Open(() => Stack());
        var source = new Signal<int>(1);
        var loads = new Loads();
        Resource<string> resource = Create(ui, source, loads);

        source.Value = 2;
        ui.Settle();
        Assert.HasCount(2, loads.Calls);
        Assert.AreEqual(2, loads.Calls[1].Source);
        Assert.IsTrue(loads.Calls[0].Token.IsCancellationRequested, "The superseded load was cancelled.");
        Assert.IsTrue(resource.IsLoading);

        // Out of order: the newer load finishes first, then the stale one, which ignored its token.
        loads.Calls[1].Result.SetResult("two");
        ui.Pump();
        Assert.AreEqual("two", resource.Value);
        loads.Calls[0].Result.SetResult("one (stale)");
        ui.Pump();
        Assert.AreEqual("two", resource.Value, "A stale result never wins.");
        Assert.IsFalse(resource.IsLoading);
    }

    [TestMethod]
    public void AStaleResultThatArrivesFirstIsIgnoredToo()
    {
        using var ui = Harness.Open(() => Stack());
        var source = new Signal<int>(1);
        var loads = new Loads();
        Resource<string> resource = Create(ui, source, loads);
        source.Value = 2;
        ui.Settle();

        loads.Calls[0].Result.SetResult("one (stale)");
        ui.Pump();
        Assert.IsNull(resource.Value);
        Assert.IsTrue(resource.IsLoading, "Still waiting for the current load.");

        loads.Calls[1].Result.SetException(new FormatException("stale-free failure"));
        ui.Pump();
        Assert.IsInstanceOfType<FormatException>(resource.Error);
    }

    [TestMethod]
    public void AnUnchangedSourceValueDoesNotReload()
    {
        using var ui = Harness.Open(() => Stack());
        var person = new Person { First = "a" };
        int loads = 0;
        Resource<int> resource = ui.Host.RootScope.Run(() => Resource.Create(() => person.First.Length, (n, _) =>
        {
            loads++;
            return Task.FromResult(n);
        }));
        Assert.AreEqual(1, resource.Value, "A synchronous result applies at once.");

        person.First = "b"; // Same length.
        ui.Settle();
        Assert.AreEqual(1, loads);
        person.First = "bc";
        ui.Settle();
        Assert.AreEqual(2, loads);
        Assert.AreEqual(2, resource.Value);
    }

    [TestMethod]
    public void DebounceWaitsUntilTheSourceSettlesAndLoadsOnce()
    {
        using var ui = Harness.Open(() => Stack());
        var time = new ManualTimeProvider();
        var source = new Signal<int>(1);
        var loads = new Loads();
        Resource<string> resource = Create(ui, source, loads, TimeSpan.FromMilliseconds(300), time);
        Assert.HasCount(1, loads.Calls, "The first load does not wait.");
        loads.Calls[0].Result.SetResult("1");
        ui.Pump();

        for (int value = 2; value <= 4; value++)
        {
            source.Value = value;
            ui.Settle();
            Assert.IsTrue(resource.IsLoading, "Loading while the debounce waits.");
            time.Advance(TimeSpan.FromMilliseconds(200));
            ui.Pump();
        }

        Assert.HasCount(1, loads.Calls, "Nothing loaded while the source kept changing.");
        Assert.AreEqual(1, time.ActiveTimers);

        time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.HasCount(1, loads.Calls, "The timer only posts; the load starts on the UI thread.");
        ui.Pump();
        Assert.HasCount(2, loads.Calls);
        Assert.AreEqual(4, loads.Calls[1].Source);
        Assert.AreEqual(0, time.ActiveTimers);
        loads.Calls[1].Result.SetResult("4");
        ui.Pump();
        Assert.AreEqual("4", resource.Value);
        Assert.IsFalse(resource.IsLoading);
    }

    [TestMethod]
    public void AChangeAfterTheDebounceTimerFiredButBeforeTheLoadStartedWins()
    {
        using var ui = Harness.Open(() => Stack());
        var time = new ManualTimeProvider();
        var source = new Signal<int>(1);
        var loads = new Loads();
        Create(ui, source, loads, TimeSpan.FromMilliseconds(100), time);

        source.Value = 2;
        ui.Settle();
        time.Advance(TimeSpan.FromMilliseconds(100)); // Posted, not yet run.
        source.Value = 3;
        ui.Settle();
        ui.Pump();
        Assert.HasCount(1, loads.Calls, "The posted start for 2 found itself superseded.");
        time.Advance(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.HasCount(2, loads.Calls);
        Assert.AreEqual(3, loads.Calls[1].Source);
    }

    [TestMethod]
    public void AnErrorKeepsTheLastValueAndASuccessfulLoadRecovers()
    {
        using var ui = Harness.Open(() => Stack());
        var source = new Signal<int>(1);
        var loads = new Loads();
        Resource<string> resource = Create(ui, source, loads);
        loads.Calls[0].Result.SetResult("one");
        ui.Pump();

        source.Value = 2;
        ui.Settle();
        loads.Calls[1].Result.SetException(new FormatException("offline"));
        ui.Pump();
        Assert.IsInstanceOfType<FormatException>(resource.Error);
        Assert.AreEqual("one", resource.Value, "The last good value is kept.");
        Assert.IsFalse(resource.IsLoading);

        resource.Reload();
        Assert.HasCount(3, loads.Calls);
        Assert.AreEqual(2, loads.Calls[2].Source);
        Assert.IsTrue(resource.IsLoading);
        loads.Calls[2].Result.SetResult("two");
        ui.Pump();
        Assert.IsNull(resource.Error, "Recovered.");
        Assert.AreEqual("two", resource.Value);
    }

    [TestMethod]
    public void DisposingTheScopeMidLoadCancelsAndAppliesNothing()
    {
        using var ui = Harness.Open(() => Stack());
        var time = new ManualTimeProvider();
        var source = new Signal<int>(1);
        var loads = new Loads();
        var scope = new Scope(ui.Host.RootScope);
        Resource<string> resource = scope.Run(() => Resource.Create(() => source.Value, loads.Load, TimeSpan.FromMilliseconds(50), time));
        source.Value = 2;
        ui.Settle(); // A debounce timer is pending too.
        Assert.AreEqual(1, time.ActiveTimers);

        scope.Dispose();
        Assert.IsTrue(loads.Calls[0].Token.IsCancellationRequested);
        Assert.IsTrue(resource.IsDisposed);
        Assert.AreEqual(0, time.ActiveTimers, "The debounce timer was disposed.");
        Assert.AreEqual(0, source.SubscriptionCount, "The resource stopped following its source.");

        loads.Calls[0].Result.SetResult("late");
        time.Advance(TimeSpan.FromSeconds(1));
        ui.Pump();
        Assert.IsNull(resource.Value);
        Assert.HasCount(1, loads.Calls);
    }

    [TestMethod]
    public void DisposingTheResourceStopsIt()
    {
        using var ui = Harness.Open(() => Stack());
        var source = new Signal<int>(1);
        var loads = new Loads();
        Resource<string> resource = Create(ui, source, loads);
        resource.Dispose();
        Assert.IsFalse(resource.IsLoading);
        source.Value = 2;
        ui.Settle();
        resource.Reload();
        Assert.HasCount(1, loads.Calls);
        loads.Calls[0].Result.SetResult("late");
        ui.Pump();
        Assert.IsNull(resource.Value);
    }

    [TestMethod]
    public void ALoaderThatReadsStateBeforeItsFirstAwaitIsTracked()
    {
        using var ui = Harness.Open(() => Stack());
        var person = new Person { First = "Ada" };
        var gates = new List<TaskCompletionSource>();

        async Task<string> Load(CancellationToken token)
        {
            string name = person.First; // Tracked.
            var gate = new TaskCompletionSource();
            gates.Add(gate);
            await gate.Task;
            _ = person.Last; // After the await: not tracked.
            return name.ToUpperInvariant();
        }

        Resource<string> resource = ui.Host.RootScope.Run(() => Resource.Create(Load));
        gates[0].SetResult();
        ui.Pump();
        Assert.AreEqual("ADA", resource.Value);

        person.Last = "Lovelace";
        ui.Settle();
        Assert.HasCount(1, gates, "A read after the first await is not a dependency.");

        person.First = "Grace";
        ui.Settle();
        Assert.HasCount(2, gates);
        Assert.IsTrue(resource.IsLoading);
        gates[1].SetResult();
        ui.Pump();
        Assert.AreEqual("GRACE", resource.Value);

        resource.Reload();
        Assert.HasCount(3, gates);
    }

    [TestMethod]
    public void TheLoadRunsInTheResourcesScopeOnTheUIThread()
    {
        using var ui = Harness.Open(() => Stack());
        int uiThread = Environment.CurrentManagedThreadId;
        var source = new Signal<int>(1);
        int after = 0;
        Scope? inLoad = null;
        Resource<int> resource = ui.Host.RootScope.Run(() => Resource.Create(() => source.Value, async (n, ct) =>
        {
            await Task.Run(() => { }, ct);
            after = Environment.CurrentManagedThreadId;
            inLoad = Scope.CurrentScope;
            return n;
        }));
        ui.PumpUntil(() => resource.HasValue);
        Assert.AreEqual(uiThread, after);
        Assert.AreSame(ui.Host.RootScope, inLoad);
    }
}
