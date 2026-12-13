using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Async;

/// <summary>
/// The asynchronous model must not cost anything in the steady state: frames and state writes allocate
/// nothing because of it.
/// </summary>
[TestClass]
public sealed class AsyncAllocationTests
{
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
    public void AStateWriteInAComponentsScopeAllocatesNothing()
    {
        // The binding re-runs in the component's scope, so each run switches the synchronization
        // context to the scope's and back.
        Dashboard dashboard = null!;
        using var ui = Harness.Open(() => dashboard = new Dashboard());
        Allocations.AssertNone(100, _ =>
        {
            dashboard.Count++;
            ui.Settle();
        }, "state writes and their frames in a component scope");
    }
}
