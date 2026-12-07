using Fuju.Testing;
using Fuju.Tests.Async;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.State;

[TestClass]
public sealed class SchedulingTests
{
    [TestCleanup]
    public void Cleanup() => Reactive.Flush();

    [TestMethod]
    public void FlushRunsInCreationOrderWhateverTheWriteOrder()
    {
        var first = new Signal<int>(0);
        var second = new Signal<int>(0);
        var order = new List<string>();
        var scope = new Scope(parent: null);
        scope.Run(() =>
        {
            Effect.Start(() =>
            {
                _ = first.Value;
                order.Add("first");
            });
            Effect.Start(() =>
            {
                _ = second.Value;
                order.Add("second");
            });
        });
        order.Clear();

        second.Value = 1;
        first.Value = 1;
        Reactive.Flush();
        CollectionAssert.AreEqual(new[] { "first", "second" }, order);
        scope.Dispose();
    }

    [TestMethod]
    public void AChildDisposedByItsParentInTheSameFlushNeverRuns()
    {
        var value = new Signal<int>(0);
        int childRuns = 0;
        using var ui = Harness.Open(() => Column(
            Show(() => value.Value < 5, () => Text(() =>
            {
                childRuns++;
                return value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }))));
        Assert.AreEqual(1, childRuns);

        value.Value = 1;
        ui.Settle();
        Assert.AreEqual(2, childRuns, "While shown, the child follows the value.");

        // The condition and the child both read the value; the Show runs first and disposes the child.
        value.Value = 10;
        ui.Settle();
        Assert.AreEqual(2, childRuns, "The disposed child did not run.");
        Assert.IsEmpty(ui.All<TextNode>());
    }

    [TestMethod]
    public void AComputationDirtiedDuringTheFlushRunsInTheSameFlush()
    {
        var source = new Signal<int>(0);
        var derived = new Signal<int>(0);
        int observed = -1;
        var scope = new Scope(parent: null);
        scope.Run(() =>
        {
            // Created first, so it runs first; the effect below then dirties it again.
            Effect.Start(() => observed = derived.Value);
            Effect.Start(() => derived.Value = source.Value * 2);
        });

        source.Value = 21;
        Reactive.Flush();
        Assert.AreEqual(42, observed);
        Assert.IsFalse(Reactive.HasPendingWork);
        scope.Dispose();
    }

    [TestMethod]
    public void AnEventTheWindowReceivesIsAppliedAfterWorkTheApplicationLeftPending()
    {
        var draft = new Signal<string>("hello");
        TextEditorNode field = null!;
        using var ui = Harness.Open(() => Column(field = TextField(() => draft.Value, v => draft.Value = v).Width(200)));
        field.Focus();
        ui.Settle();

        // The application clears the field, and the user types before a frame has brought the value to it.
        draft.Value = "";
        ui.Window.Type("x");
        Assert.AreEqual("x", field.Text);
        ui.Settle();
        Assert.AreEqual("x", draft.Value);
        Assert.AreEqual("x", field.Text);
    }

    [TestMethod]
    public void AComputationThatKeepsInvalidatingItselfIsReportedAsACycle()
    {
        var counter = new Signal<int>(0);
        var scope = new Scope(parent: null);
        scope.Run(() => Effect.Start(() => counter.Value = counter.Value + 1));
        counter.Value = 100;
        Assert.ThrowsExactly<InvalidOperationException>(Reactive.Flush);
        scope.Dispose();
        Reactive.Flush();
    }

    [TestMethod]
    public void ManyComputationsOnOnePropertyAreAllNotifiedAndCleanedUp()
    {
        var shared = new Signal<int>(0);
        var scope = new Scope(parent: null);
        int runs = 0;
        scope.Run(() =>
        {
            for (int i = 0; i < 1000; i++)
                Effect.Start(() => runs += shared.Value >= 0 ? 1 : 0);
        });
        Assert.AreEqual(1000, shared.SubscriptionCount);

        shared.Value = 1;
        Reactive.Flush();
        Assert.AreEqual(2000, runs);
        Assert.AreEqual(1000, shared.SubscriptionCount, "Re-runs keep exactly one subscription each.");
        scope.Dispose();
        Assert.AreEqual(0, shared.SubscriptionCount);
    }

    [TestMethod]
    public void ScopeDisposeIsolatesThrowingCancellationCallbacksWhileDisposingChildrenAndComputations()
    {
        var app = new TestApp(() => Stack());
        UITest.Run(app, ui =>
        {
            int baseline = DependencyGraph.LiveEdges;
            var value = new Signal<int>(1);
            int childRuns = 0;

            var parent = new Scope(parent: null);
            Scope child = null!;
            Effect childEffect = null!;
            parent.Run(() =>
            {
                child = new Scope();
                child.Run(() => childEffect = Effect.Start(() =>
                {
                    _ = value.Value;
                    childRuns++;
                }));
            });

            parent.CancellationToken.Register(() => throw new InvalidOperationException("cancel-callback-boom"));

            int edgesWithChild = DependencyGraph.LiveEdges;
            Assert.IsGreaterThan(baseline, edgesWithChild);

            parent.Dispose();
            Assert.IsTrue(parent.IsDisposed);
            Assert.IsTrue(child.IsDisposed);
            Assert.IsTrue(childEffect.IsDisposed);
            Assert.AreEqual(baseline, DependencyGraph.LiveEdges, "all child computations were disposed before reporting");
            ui.RunUntilIdle();
            Assert.HasCount(1, app.Errors);
            StringAssert.Contains(app.Errors[0].Message, "cancel-callback-boom");

            value.Value = 2;
            Reactive.Flush();
            Assert.AreEqual(1, childRuns, "disposed child effect no longer responds after failed cancel");
        });
    }
}
