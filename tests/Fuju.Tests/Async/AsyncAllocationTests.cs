using System.Diagnostics;
using System.Globalization;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

/// <summary>
/// The asynchronous model must not cost anything in the steady state: frames and state writes allocate
/// nothing because of it, and reading and writing state costs what it did (reported here).
/// </summary>
[TestClass]
public sealed class AsyncAllocationTests
{
    public TestContext TestContext { get; set; } = null!;

    private sealed class Dashboard : Component
    {
        public int Count { get => Get(ref field); set => Set(ref field, value); }

        public Command Refresh => field ??= new(() => Task.CompletedTask);

        public Inbox<int> Updates => field ??= new(v => Count = v);

        protected override Node Build() =>
            Column(
                Text("Count").Color(() => (Count & 1) == 0 ? Color.Black : Color.White),
                Button("Save", async () => await Task.Yield()),
                Button("Refresh", Refresh),
                Await(() => Count >> 10, (n, _) => Task.FromResult(n), loading: null, error: null, content: n => Text("Page")),
                Show(() => Updates is not null, () => Stack().Width(10).Height(10)));
    }

    [TestMethod]
    public void AnIdleFrameWithAsynchronousWorkInTheTreeAllocatesNothing()
    {
        Dashboard dashboard = null!;
        using var ui = Harness.Open(() => dashboard = new Dashboard());
        ui.Pump();
        for (int i = 0; i < 3; i++)
            ui.Window.Events.OnFrame(TimeSpan.FromSeconds(i));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            ui.Window.Events.OnFrame(TimeSpan.FromSeconds(i));
            ui.Platform.DrainPosted();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Report("idle frame with async handlers, a command, a resource and an inbox (average of 100)", bytes / 100);
        Assert.AreEqual(0, bytes);
        _ = dashboard;
    }

    [TestMethod]
    public void AStateWriteInAComponentsScopeAllocatesNothing()
    {
        // The binding re-runs in the component's scope, so each run switches the synchronization
        // context to the scope's and back.
        Dashboard dashboard = null!;
        using var ui = Harness.Open(() => dashboard = new Dashboard());
        for (int i = 0; i < 4; i++)
        {
            dashboard.Count++;
            ui.Settle();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            dashboard.Count++;
            ui.Settle();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Report("state write and its frame in a component scope (average of 100)", bytes / 100);
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ReadingAndWritingStateAllocatesNothing()
    {
        var person = new Person();
        for (int i = 0; i < 1000; i++)
            person.Age = person.Age + 1;

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100_000; i++)
            person.Age = person.Age + 1;
        Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [TestMethod]
    public void ReportTheCostOfAComputationRunWithAndWithoutScopeContexts()
    {
        double without = MeasureEffectRuns();
        using var ui = Harness.Open(() => Stack()); // Installs a dispatcher: runs now switch contexts.
        double with = MeasureEffectRuns();
        Report("state cost: effect re-run in a scope, no dispatcher " + without.ToString("F1", CultureInfo.InvariantCulture)
            + " ns, with a dispatcher (context switched in and out) " + with.ToString("F1", CultureInfo.InvariantCulture) + " ns", 0);

        static double MeasureEffectRuns()
        {
            const int N = 200_000;
            var signal = new Signal<int>(0);
            var scope = new Scope(parent: null);
            int sink = 0;
            scope.Run(() => Effect.Start(() => sink += signal.Value));
            double best = double.MaxValue;
            for (int round = 0; round < 5; round++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < N; i++)
                {
                    signal.Value = i + round * N + 1;
                    Reactive.Flush();
                }

                best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalNanoseconds / N);
            }

            scope.Dispose();
            GC.KeepAlive(sink);
            return best;
        }
    }

    private void Report(string what, long bytes)
    {
        string line = bytes == 0 && what.StartsWith("state cost", StringComparison.Ordinal)
            ? "measurement: " + what
            : "allocation: " + what + ": " + bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
        Console.WriteLine(line);
        TestContext.WriteLine(line);
    }
}
