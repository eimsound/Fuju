using System.Globalization;
using Fuju.Animation;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.State;

// These tests choose between fixed subtrees on purpose, to exercise what Dynamic does where Show would be the better tool.
#pragma warning disable FUJU0106

/// <summary>
/// <c>Dynamic</c>: a tracked block of ordinary code that returns a subtree, rebuilt whenever what the block read
/// changes, and how it meets scopes, components, animation, focus, retained paint, layout and Hot Reload.
/// </summary>
[TestClass]
public sealed class DynamicTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);

    private static List<string> Texts(Harness ui) => ui.All<TextNode>().ConvertAll(t => t.Content);

    // ---- Semantics ----

    [TestMethod]
    public void OnlyTheBlocksOwnReadsAreTracked()
    {
        var page = new Signal<int>(0);
        var label = new Signal<string>("a");
        var flag = new Signal<bool>(true);
        var inner = new Signal<int>(0);
        var items = new StateList<int>([1, 2]);
        NamedCounter counter = null!;
        DynamicNode outer = null!;
        using var ui = Harness.Open(() => Column(outer = Dynamic(() =>
        {
            _ = page.Value;
            return Column(
                Text(() => label.Value),
                Show(() => flag.Value, () => Text("flag")),
                For(() => items, i => i, i => Text(i.ToString(CultureInfo.InvariantCulture))),
                Dynamic(() => Text(inner.Value.ToString(CultureInfo.InvariantCulture))),
                counter = new NamedCounter("c"));
        })));

        Assert.AreEqual(1, outer.Runs);
        label.Value = "b";
        flag.Value = false;
        inner.Value = 1;
        items.Add(3);
        counter.Count = 4;
        ui.Settle();
        Assert.AreEqual(1, outer.Runs, "Reads of the nodes it created, including a component's Build, are theirs.");
        Assert.IsTrue(Texts(ui).Contains("b") && Texts(ui).Contains("1") && Texts(ui).Contains("3") && Texts(ui).Contains("c: 4"));

        NamedCounter old = counter;
        page.Value = 1;
        ui.Settle();
        Assert.AreEqual(2, outer.Runs);
        Assert.AreNotSame(old, counter);
        Assert.AreEqual(1, label.SubscriptionCount, "Only the new subtree's binding reads the label.");
        Assert.AreEqual(1, inner.SubscriptionCount, "Only the new nested block reads it.");
        Assert.AreEqual(0, old.SubscriptionCount, "The old component's bindings are gone.");
    }

    [TestMethod]
    public void NodesCreatedOutsideTheBlockSurviveBeingSwitchedAwayFrom()
    {
        var showA = new Signal<bool>(true);
        var text = new Signal<string>("one");
        TextNode a = null!;
        NamedCounter b = null!;
        using var ui = Harness.Open(() =>
        {
            a = Text(() => text.Value);
            b = new NamedCounter("b");
            return Column(Dynamic(() => showA.Value ? a : b));
        });

        showA.Value = false;
        ui.Settle();
        b.Count = 5;
        Assert.IsFalse(a.IsMounted);
        text.Value = "two";
        Reactive.Flush();
        Assert.AreEqual("two", a.Content, "A node created outside keeps its bindings while it is not shown.");

        showA.Value = true;
        ui.Settle();
        Assert.IsTrue(a.IsMounted);
        Assert.AreSame(a, ui.One<DynamicNode>().Content);
        text.Value = "three";
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "three" }, Texts(ui));

        showA.Value = false;
        ui.Settle();
        Assert.AreSame(b, ui.One<NamedCounter>());
        Assert.AreEqual(5, b.Count, "The component keeps its instance and its state.");
        Assert.IsTrue(Texts(ui).Contains("b: 5"), "and builds its subtree again, which follows it");
    }

    [TestMethod]
    public void ANodeCachedInsideTheBlockIsRefusedWhenReturnedAfterItsRunEnded()
    {
        // A node meant to be returned again must be created outside the block; one cached inside it has dead bindings,
        // and returning it is refused loudly instead of showing a node that no longer follows state.
        var showA = new Signal<bool>(true);
        var text = new Signal<string>("one");
        TextNode? cached = null;
        using var ui = Harness.Open(() => Column(Dynamic(() => showA.Value ? (cached ??= Text(() => text.Value)) : Text("b"))));

        showA.Value = false;
        ui.Settle();
        Assert.AreEqual(0, text.SubscriptionCount, "Its binding was disposed with the run that created it.");
        showA.Value = true;
        var e = Assert.ThrowsExactly<InvalidOperationException>(Reactive.Flush);
        StringAssert.Contains(e.Message, "outside the block");
        CollectionAssert.AreEqual(new[] { "b" }, Texts(ui), "The previous content stays.");
    }

    // ---- Failures ----

    [TestMethod]
    public void ARunThatThrowsKeepsThePreviousContentAndRecoversOnTheNextChange()
    {
        var count = new Signal<int>(0);
        var text = new Signal<string>("x");
        using var ui = Harness.Open(() => Column(Dynamic(() =>
        {
            int n = count.Value;
            _ = Text(() => text.Value);
            if (n == 1)
                throw new InvalidOperationException("boom");
            return Text("n=" + n.ToString(CultureInfo.InvariantCulture));
        })));
        DynamicNode dynamic = ui.One<DynamicNode>();
        Assert.AreEqual(1, text.SubscriptionCount, "the first run's discarded text, kept with its scope");

        count.Value = 1;
        Assert.Throws<InvalidOperationException>(Reactive.Flush);
        Assert.AreEqual(1, text.SubscriptionCount, "The failed run's binding is disposed.");
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "n=0" }, Texts(ui), "The previous content stays.");

        count.Value = 2;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "n=2" }, Texts(ui), "What it read before throwing is still tracked.");
        Assert.AreEqual(3, dynamic.Runs);
    }

    // ---- Exit and enter animations ----

    [TestMethod]
    public void AnExitingSubtreeStaysUntilItsExitEndsAndRapidRunsStackExits()
    {
        var count = new Signal<int>(0);
        var made = new List<StackLayout>();
        using var ui = Harness.Open(() => Stack(Dynamic(() =>
        {
            var node = Stack().Width(50).Height(50).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlFaster)
                .Clickable(() => { });
            made.Add(node);
            _ = count.Value;
            return node;
        })));
        DynamicNode dynamic = ui.One<DynamicNode>();

        count.Value = 1;
        ui.Window.Frame();
        Assert.IsTrue(made[0].IsMounted && made[0].IsExiting, "The first stays while its exit plays.");
        count.Value = 2;
        ui.Window.Frame();
        Assert.IsTrue(made[1].IsExiting);
        Assert.HasCount(3, dynamic.Children, "Two exiting beside the current one.");
        Assert.AreSame(made[2], dynamic.Content);
        Assert.AreSame(made[2], ui.Root.HitTest(25, 25), "Exiting subtrees take no input.");

        ui.Settle();
        Assert.HasCount(1, dynamic.Children);
        Assert.IsFalse(made[0].IsMounted || made[1].IsMounted);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void AnExitCutShortByUnmountingDoesNotComeBackWhenMountedAgain()
    {
        var outer = new Signal<bool>(true);
        var inner = new Signal<int>(0);
        Node panel = null!;
        DynamicNode dynamic = null!;
        using var ui = Harness.Open(() =>
        {
            panel = Column(dynamic = Dynamic(() => Stack().Width(10 + inner.Value).Height(10).Background(Red)
                .Exit(s => s.Opacity(0), FluentMotion.ControlNormal)));
            return Stack(Dynamic(() => outer.Value ? panel : null));
        });

        inner.Value = 1;
        ui.Window.Frame();
        Assert.HasCount(2, dynamic.Children, "one exiting, one current");
        outer.Value = false;
        ui.Settle();
        outer.Value = true;
        ui.Settle();
        Assert.HasCount(1, dynamic.Children);
        Assert.AreSame(dynamic.Content, dynamic.Children[0]);
        Assert.AreEqual(1, ui.Scene.Quads.Length);
    }

    // ---- Hot Reload ----

#if DEBUG
    private sealed class PageHost : Component
    {
        public int Page { get => Get(ref field); set => Set(ref field, value); }

        protected override Node Build() => Column(Dynamic(() => Page == 0 ? new NamedCounter("A") : Text("other")));
    }

    [TestMethod]
    public void HotReloadRebuildsTheBlockWithItsComponentAndMigratesState()
    {
        HotReload.ForceEnable();

        using var ui = Harness.Open(() => new PageHost());
        NamedCounter counter = ui.One<NamedCounter>();
        counter.Count = 4;
        ui.Settle();
        DynamicNode block = ui.One<DynamicNode>();

        // Editing the component inside the block rebuilds it in place; the block does not run.
        Assert.AreEqual(1, HotReload.Simulate(typeof(NamedCounter)));
        ui.Settle();
        Assert.AreSame(counter, ui.One<NamedCounter>());
        Assert.AreEqual(1, block.Runs);
        Assert.IsTrue(Texts(ui).Contains("A: 4"));

        // Editing the component that holds the block builds a new block; the component it returns takes over the state.
        HotReload.Simulate(typeof(PageHost));
        ui.Settle();
        Assert.AreNotSame(block, ui.One<DynamicNode>());
        Assert.AreEqual(4, ui.One<NamedCounter>().Count);
    }
#endif

    // ---- Scope reuse ----

    [TestMethod]
    public void NonEmptyRerunsDisposeTheirScopeInsteadOfReusingIt()
    {
        var mode = new Signal<int>(0);
        var inner = new Signal<int>(0);
        StackLayout kept = Stack().Width(10).Height(10);
        Scope? spare = null;
        Scope? withComputation = null;
        Scope? withChildScope = null;
        Scope? withToken = null;
        Scope? childScope = null;
        Scope? afterNonEmpty = null;
        CancellationToken token = default;
        int effectRuns = 0;

        using var ui = Harness.Open(() => Column(Dynamic(() =>
        {
            switch (mode.Value)
            {
                case 0:
                    return kept;
                case 1:
                    spare = Scope.CurrentScope;
                    return kept;
                case 2:
                    withComputation = Scope.CurrentScope;
                    Effect.Start(() =>
                    {
                        _ = inner.Value;
                        effectRuns++;
                    });
                    return kept;
                case 3:
                    withChildScope = Scope.CurrentScope;
                    childScope = new Scope();
                    return kept;
                case 4:
                    withToken = Scope.CurrentScope;
                    token = Scope.CurrentScope!.CancellationToken;
                    return kept;
                default:
                    afterNonEmpty = Scope.CurrentScope;
                    return kept;
            }
        })));

        mode.Value = 1;
        ui.Settle();
        Assert.IsNotNull(spare);
        Assert.IsFalse(spare.IsDisposed);

        mode.Value = 2;
        ui.Settle();
        Assert.AreSame(spare, withComputation);
        Assert.IsTrue(withComputation!.IsDisposed);
        Assert.AreEqual(1, effectRuns);
        Assert.AreEqual(0, inner.SubscriptionCount);
        inner.Value = 1;
        Reactive.Flush();
        Assert.AreEqual(1, effectRuns, "The computation created in the discarded rerun stopped reacting.");

        mode.Value = 3;
        ui.Settle();
        Assert.AreNotSame(withComputation, withChildScope);
        Assert.IsTrue(withChildScope!.IsDisposed);
        Assert.IsTrue(childScope!.IsDisposed);

        mode.Value = 4;
        ui.Settle();
        Assert.AreNotSame(withChildScope, withToken);
        Assert.IsTrue(withToken!.IsDisposed);
        Assert.IsTrue(token.IsCancellationRequested);

        mode.Value = 5;
        ui.Settle();
        Assert.IsNotNull(afterNonEmpty);
        Assert.AreNotSame(withToken, afterNonEmpty);
        Assert.IsFalse(afterNonEmpty.IsDisposed);
    }

    [TestMethod]
    public void RepeatedNullReturnsReuseTheScopeAndDisposeSpareOnParentAndUnmount()
    {
        var count = new Signal<int>(0);
        Scope? firstNull = null;
        Scope? secondNull = null;
        int run = 0;

        using (var ui = Harness.Open(() => Column(Dynamic(() =>
        {
            _ = count.Value;
            run++;
            if (run == 1)
                firstNull = Scope.CurrentScope;
            else if (run == 2)
                secondNull = Scope.CurrentScope;
            return null;
        }))))
        {
            count.Value++;
            ui.Settle();
            Assert.IsNotNull(firstNull);
            Assert.AreSame(firstNull, secondNull, "The second null run reuses the first run's spare scope.");
            Assert.IsFalse(firstNull.IsDisposed);
        }

        Assert.IsTrue(firstNull!.IsDisposed, "Closing the window disposes its root scope and the spare scope.");

        var steadyCount = new Signal<int>(0);
        using (var steadyUi = Harness.Open(() => Column(Dynamic(() =>
        {
            _ = steadyCount.Value;
            return null;
        }))))
        {
            for (int i = 0; i < 4; i++)
            {
                steadyCount.Value++;
                steadyUi.Settle();
            }

            long allocated = PerStep(() =>
            {
                steadyCount.Value++;
                steadyUi.Settle();
            });
            Assert.AreEqual(0, allocated);
        }

        var phase = new Signal<int>(0);
        Scope? afterNodeFirst = null;
        Scope? afterNodeSecond = null;
        using (var parent = new Scope(parent: null))
        {
            parent.Run(() => Dynamic(() =>
            {
                int p = phase.Value;
                if (p == 0)
                    return Text("x");
                if (p == 1)
                    afterNodeFirst = Scope.CurrentScope;
                else if (p == 2)
                    afterNodeSecond = Scope.CurrentScope;
                return null;
            }));

            phase.Value = 1;
            Reactive.Flush();
            phase.Value = 2;
            Reactive.Flush();

            Assert.IsNotNull(afterNodeFirst);
            Assert.AreSame(afterNodeFirst, afterNodeSecond);
            Assert.IsFalse(afterNodeFirst.IsDisposed);
        }

        Assert.IsTrue(afterNodeFirst!.IsDisposed, "Disposing the parent scope disposes the spare scope.");

        var shown = new Signal<bool>(true);
        var innerTick = new Signal<int>(0);
        Scope? unownedSpare = null;
        DynamicNode unowned = Dynamic(() =>
        {
            _ = innerTick.Value;
            unownedSpare = Scope.CurrentScope;
            return null;
        });
        using (var ui = Harness.Open(() => Column(Dynamic(() => shown.Value ? unowned : null))))
        {
            innerTick.Value = 1;
            Reactive.Flush();
            Scope hostOwnedSpare = unownedSpare!;
            Assert.IsFalse(hostOwnedSpare.IsDisposed);

            shown.Value = false;
            ui.Settle();
            Assert.IsTrue(hostOwnedSpare.IsDisposed, "Unmounting disposes a spare scope whose parent is not _owner.");

            shown.Value = true;
            ui.Settle();
            innerTick.Value = 2;
            Reactive.Flush();
            Assert.AreNotSame(hostOwnedSpare, unownedSpare);
            Assert.IsFalse(unownedSpare!.IsDisposed);
        }
    }

    /// <summary>
    /// The bytes one step allocates: the lowest average over three passes of 100, so that a buffer some earlier test
    /// left small, growing once, does not count.
    /// </summary>
    private static long PerStep(Action step)
    {
        long best = long.MaxValue;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
                step();
            best = Math.Min(best, (GC.GetAllocatedBytesForCurrentThread() - before) / 100);
        }

        return best;
    }
}
