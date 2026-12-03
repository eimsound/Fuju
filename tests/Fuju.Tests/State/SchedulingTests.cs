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
    public void WritesAreBatchedUntilTheFlush()
    {
        var a = new Signal<int>(0);
        var b = new Signal<int>(0);
        var scope = new Scope(parent: null);
        int runs = 0;
        int seen = 0;
        scope.Run(() => Effect.Start(() =>
        {
            runs++;
            seen = a.Value + b.Value;
        }));
        Assert.AreEqual(1, runs, "An effect runs once when it starts.");

        a.Value = 1;
        b.Value = 2;
        a.Value = 3;
        Assert.AreEqual(1, runs, "Writes do not run anything by themselves.");
        Assert.IsTrue(Reactive.HasPendingWork);

        Reactive.Flush();
        Assert.AreEqual(2, runs, "One run for any number of writes.");
        Assert.AreEqual(5, seen);
        Assert.IsFalse(Reactive.HasPendingWork);
        scope.Dispose();
    }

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
    public void DisposingAScopeRemovesEverySubscriptionInIt()
    {
        int baseline = DependencyGraph.LiveEdges;
        var people = new Person[50];
        for (int i = 0; i < people.Length; i++)
            people[i] = new Person { First = "P" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) };

        var scope = new Scope(parent: null);
        scope.Run(() =>
        {
            var nested = new Scope();
            foreach (Person person in people)
            {
                Effect.Start(() => _ = person.Full);
                nested.Run(() => Effect.Start(() => _ = person.Formal ? person.Last : person.First));
            }
        });

        Assert.AreEqual(baseline + (people.Length * 4), DependencyGraph.LiveEdges);
        scope.Dispose();
        Assert.AreEqual(baseline, DependencyGraph.LiveEdges);
        foreach (Person person in people)
            Assert.AreEqual(0, person.SubscriptionCount);
        Assert.IsTrue(scope.IsDisposed);
    }

    [TestMethod]
    public void AComputationCreatedInADisposedScopeNeverRuns()
    {
        var scope = new Scope(parent: null);
        scope.Dispose();
        int runs = 0;
        Effect effect = scope.Run(() => Effect.Start(() => runs++));
        Assert.AreEqual(0, runs);
        Assert.IsTrue(effect.IsDisposed);
    }

    [TestMethod]
    public void DisposingOneEffectLeavesItsSiblingsRunning()
    {
        var value = new Signal<int>(0);
        var scope = new Scope(parent: null);
        int a = 0;
        int b = 0;
        Effect first = null!;
        scope.Run(() =>
        {
            first = Effect.Start(() => a += value.Value >= 0 ? 1 : 0);
            Effect.Start(() => b += value.Value >= 0 ? 1 : 0);
        });

        first.Dispose();
        value.Value = 1;
        Reactive.Flush();
        Assert.AreEqual(1, a);
        Assert.AreEqual(2, b);
        scope.Dispose();
        Assert.AreEqual(0, value.SubscriptionCount);
    }

    [TestMethod]
    public void RerunningWithTheSameReadsReusesItsSubscriptions()
    {
        var people = new Person[20];
        for (int i = 0; i < people.Length; i++)
            people[i] = new Person();
        var trigger = new Signal<int>(0);
        var scope = new Scope(parent: null);
        Effect effect = scope.Run(() => Effect.Start(() =>
        {
            _ = trigger.Value;
            foreach (Person person in people)
                _ = person.First + person.Last;
        }));

        int edges = DependencyGraph.LiveEdges;
        Assert.AreEqual(41, effect.DependencyCount);
        for (int i = 1; i <= 5; i++)
        {
            trigger.Value = i;
            Reactive.Flush();
        }

        Assert.AreEqual(edges, DependencyGraph.LiveEdges);
        Assert.AreEqual(41, effect.DependencyCount);
        scope.Dispose();
    }

    [TestMethod]
    public void ReadingAPropertyTwiceSubscribesOnce()
    {
        var value = new Signal<int>(1);
        var scope = new Scope(parent: null);
        Effect effect = scope.Run(() => Effect.Start(() => _ = value.Value + value.Value + value.Value));
        Assert.AreEqual(1, effect.DependencyCount);
        Assert.AreEqual(1, value.SubscriptionCount);
        scope.Dispose();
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
    public void UntrackedReadsCreateNoDependency()
    {
        var value = new Signal<int>(0);
        var scope = new Scope(parent: null);
        int runs = 0;
        scope.Run(() => Effect.Start(() =>
        {
            runs++;
            _ = Reactive.Untracked(() => value.Value);
            _ = value.Peek();
        }));
        value.Value = 1;
        Reactive.Flush();
        Assert.AreEqual(1, runs);
        scope.Dispose();
    }

    [TestMethod]
    public void StateListReportsEveryKindOfChange()
    {
        var list = new StateList<int> { 1, 2, 3 };
        var scope = new Scope(parent: null);
        int sum = 0;
        scope.Run(() => Effect.Start(() =>
        {
            sum = 0;
            foreach (int item in list)
                sum += item;
        }));
        Assert.AreEqual(6, sum);

        list.Add(4);
        Reactive.Flush();
        Assert.AreEqual(10, sum);
        list.RemoveAt(0);
        Reactive.Flush();
        Assert.AreEqual(9, sum);
        list[0] = 10;
        Reactive.Flush();
        Assert.AreEqual(17, sum);
        list.Insert(0, 1);
        list.Move(0, 3);
        Reactive.Flush();
        Assert.AreEqual(18, sum);
        CollectionAssert.AreEqual(new[] { 10, 3, 4, 1 }, list.ToArray());
        list.Clear();
        Reactive.Flush();
        Assert.AreEqual(0, sum);
        scope.Dispose();
    }

    [TestMethod]
    public void AWriteToAWindowsStateRequestsThatWindowsFrame()
    {
        var value = new Signal<string>("a");
        using var ui = Harness.Open(() => Text(() => value.Value));
        int requests = ui.Window.FrameRequests;
        Assert.IsFalse(ui.Window.FramePending);

        value.Value = "b";
        Assert.IsTrue(ui.Window.FramePending);
        Assert.AreEqual(requests + 1, ui.Window.FrameRequests);
        value.Value = "c";
        Assert.AreEqual(requests + 1, ui.Window.FrameRequests, "Further writes before the frame ask for nothing more.");

        Assert.AreEqual(1, ui.Settle(), "One frame handles it all.");
        Assert.AreEqual("c", ui.One<TextNode>().Content);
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
