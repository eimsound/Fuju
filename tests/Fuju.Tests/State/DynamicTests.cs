using System.Globalization;
using Fuju.Animation;
using Fuju.Graphics;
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
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    internal enum Page
    {
        Home,
        Settings,
        Missing,
    }

    private sealed class HomeView : Component
    {
        public static int Built;

        public CancellationToken Token { get; private set; }

        protected override Node Build()
        {
            Built++;
            Token = Scope.CurrentScope!.CancellationToken;
            return Text("Home");
        }
    }

    private sealed class SettingsView : Component
    {
        protected override Node Build() => Text("Settings");
    }

    private sealed class NotFoundView : Component
    {
        protected override Node Build() => Text("Not found");
    }

    /// <summary>The counter of the brief, with its condition written as ordinary code.</summary>
    private sealed class PlentyCounter : Component
    {
        public int Count { get => Get(ref field); set => Set(ref field, value); }

        protected override Node Build() =>
            Column(
                Text(() => Count.ToString(CultureInfo.InvariantCulture)),
                Dynamic(() =>
                {
                    if (Count >= 10)
                        return Text("That is plenty");
                    else if (Count < 0)
                        return Text("Below zero");
                    else
                        return null;
                }));
    }

    private sealed class Pages : Component
    {
        public Page Page { get => Get(ref field); set => Set(ref field, value); }

        protected override Node Build() =>
            Column(Dynamic(() => Page switch
            {
                Page.Home => new HomeView(),
                Page.Settings => new SettingsView(),
                _ => new NotFoundView(),
            }));
    }

    private static List<string> Texts(Harness ui) => ui.All<TextNode>().ConvertAll(t => t.Content);

    // ---- Semantics ----

    [TestMethod]
    public void TheIfElseExampleFollowsTheCountAndNullShowsNothing()
    {
        PlentyCounter counter = null!;
        using var ui = Harness.Open(() => counter = new PlentyCounter());
        DynamicNode dynamic = ui.One<DynamicNode>();
        Assert.IsNull(dynamic.Content);
        Assert.IsEmpty(dynamic.Children);

        counter.Count = 10;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "10", "That is plenty" }, Texts(ui));
        TextNode ten = (TextNode)dynamic.Content!;

        counter.Count = 11;
        ui.Settle();
        Assert.AreNotSame(ten, dynamic.Content, "The same branch again still rebuilds: that is the documented cost.");
        Assert.IsFalse(ten.IsMounted);
        CollectionAssert.AreEqual(new[] { "11", "That is plenty" }, Texts(ui));

        counter.Count = -1;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "-1", "Below zero" }, Texts(ui));

        counter.Count = 3;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "3" }, Texts(ui));
        Assert.IsEmpty(dynamic.Children);
    }

    [TestMethod]
    public void TheSwitchExampleShowsOneComponentPerPageAndDisposesTheOldOne()
    {
        Pages pages = null!;
        using var ui = Harness.Open(() => pages = new Pages());
        HomeView home = ui.One<HomeView>();
        Assert.IsFalse(home.Token.IsCancellationRequested);

        pages.Page = Page.Settings;
        ui.Settle();
        Assert.IsTrue(home.Token.IsCancellationRequested, "The component's scope, and its asynchronous work, end with it.");
        Assert.IsFalse(home.IsMounted);
        CollectionAssert.AreEqual(new[] { "Settings" }, Texts(ui));

        pages.Page = Page.Missing;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "Not found" }, Texts(ui));

        pages.Page = Page.Home;
        ui.Settle();
        Assert.AreNotSame(home, ui.One<HomeView>(), "A page shown again is a fresh instance.");
    }

    [TestMethod]
    public void ARunThatChangesNothingWhatTheBlockReturnsStillRebuilds()
    {
        var count = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(Dynamic(() => count.Value > 5 ? Text("big") : Text("small"))));
        var work = Work.Start();
        count.Value = 1;
        ui.Settle();
        Assert.AreEqual(1, work.Runs);
        Assert.AreEqual(1, work.NodesCreated, "Rebuilt although the branch is the same.");
    }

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
    public void ADestroyedSubtreeLeavesNoSubscriptions()
    {
        var page = new Signal<int>(0);
        var detail = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(Dynamic(() => page.Value == 0
            ? Column(Text(() => detail.Value.ToString(CultureInfo.InvariantCulture)), Show(() => detail.Value > 3, () => Text("x")))
            : null)));
        Assert.AreEqual(2, detail.SubscriptionCount);

        page.Value = 1;
        ui.Settle();
        Assert.AreEqual(0, detail.SubscriptionCount);
        var work = Work.Start();
        detail.Value = 9;
        Reactive.Flush();
        Assert.AreEqual(0, work.Runs);
        Assert.AreEqual(1, page.SubscriptionCount, "The block itself still reads the page.");
    }

    [TestMethod]
    public void ABlockThatReadsNoStateRunsOnce()
    {
        var unrelated = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(Dynamic(() => Text("fixed")), Text(() => unrelated.Value.ToString(CultureInfo.InvariantCulture))));
        DynamicNode dynamic = ui.One<DynamicNode>();
        unrelated.Value = 1;
        ui.Settle();
        Assert.AreEqual(1, dynamic.Runs);
        Assert.AreEqual("fixed", ((TextNode)dynamic.Content!).Content);
    }

    [TestMethod]
    public void NullAgainChangesNothingInTheTree()
    {
        var count = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(Dynamic(() => count.Value > 100 ? Text("x") : null)));
        var work = Work.Start();
        count.Value = 1;
        ui.Settle();
        Assert.AreEqual(1, work.Runs);
        Assert.AreEqual(0, work.TreeMutations);
    }

    // ---- The same instance again ----

    [TestMethod]
    public void TheSameInstanceAgainIsKeptAndWhatTheRunCreatedIsDisposed()
    {
        var count = new Signal<int>(0);
        var other = new Signal<int>(0);
        StackLayout kept = Stack(Text("kept")).Width(40).Height(20).Background(Red);
        using var ui = Harness.Open(() => Column(Dynamic(() =>
        {
            _ = count.Value;
            _ = Text(() => other.Value.ToString(CultureInfo.InvariantCulture)); // created by the run and discarded
            return kept;
        })));
        Assert.AreEqual(1, other.SubscriptionCount);

        var work = Work.Start();
        int renders = ui.Renderer.RenderCount;
        count.Value = 1;
        ui.Settle();
        Assert.AreEqual(0, work.TreeMutations, "Kept: nothing is added or removed.");
        Assert.AreEqual(renders, ui.Renderer.RenderCount, "Nothing is laid out or painted: the frame renders nothing.");
        Assert.IsTrue(kept.IsMounted);
        Assert.AreEqual(1, other.SubscriptionCount, "What the second run created is disposed; the first run's is kept with its node.");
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

    [TestMethod]
    public void ANodeCreatedInsideTheBlockAndReturnedByTheSameRunAgainIsKept()
    {
        // Returning the current node again (the same run's instance, kept) is not the dead-node case.
        var tick = new Signal<int>(0);
        TextNode? cached = null;
        using var ui = Harness.Open(() => Column(Dynamic(() => { _ = tick.Value; return cached ??= Text("kept"); })));
        tick.Value = 1;
        ui.Settle();
        Assert.AreSame(cached, ui.One<DynamicNode>().Content);
    }

    [TestMethod]
    public void ANodeAlreadyElsewhereInTheTreeIsRefusedAndTheOldContentStays()
    {
        var bad = new Signal<bool>(false);
        TextNode elsewhere = Text("elsewhere");
        using var ui = Harness.Open(() => Column(elsewhere, Dynamic(() => bad.Value ? elsewhere : Text("fine"))));
        bad.Value = true;
        Assert.Throws<InvalidOperationException>(Reactive.Flush);
        CollectionAssert.AreEqual(new[] { "elsewhere", "fine" }, Texts(ui));
    }

    // ---- Failures ----

    [TestMethod]
    public void AFirstRunThatThrowsDisposesWhatItCreated()
    {
        var text = new Signal<string>("x");
        var read = new Signal<int>(0);
        int runs = 0;
        using var scope = new Scope(null);
        Assert.Throws<InvalidOperationException>(() => scope.Run(() => Dynamic(() =>
        {
            runs++;
            _ = read.Value;
            _ = Text(() => text.Value);
            throw new InvalidOperationException("boom");
        })));
        Assert.AreEqual(0, text.SubscriptionCount, "What the failed run created is disposed.");
        Assert.AreEqual(0, read.SubscriptionCount, "and the block, whose node was never returned, with it");
        read.Value = 1;
        Reactive.Flush();
        Assert.AreEqual(1, runs);
    }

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
    public void ReturningANodeThatIsStillExitingShowsItAgain()
    {
        var showA = new Signal<bool>(true);
        StackLayout a = null!, b = null!;
        using var ui = Harness.Open(() =>
        {
            a = Stack().Width(50).Height(50).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlNormal);
            b = Stack().Width(50).Height(50).Background(Green);
            return Stack(Dynamic(() => showA.Value ? a : b));
        });
        DynamicNode dynamic = ui.One<DynamicNode>();

        showA.Value = false;
        ui.Window.Frame();
        Assert.IsTrue(a.IsExiting);
        showA.Value = true;
        ui.Window.Frame();
        Assert.IsFalse(a.IsExiting, "Its exit is cancelled.");
        Assert.IsTrue(a.IsMounted);
        Assert.HasCount(1, dynamic.Children);
        Assert.AreSame(a, dynamic.Content);
        ui.Settle();
        Assert.IsTrue(a.IsMounted, "and the cut-short exit does not remove it later");
        Assert.AreEqual(1, ui.Scene.Quads.Length);
    }

    [TestMethod]
    public void EnteringAndExitingSubtreesMatchAFullRepaintInEveryFrame()
    {
        var page = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(
            Stack().Width(30).Height(20).Background(Green),
            Dynamic(() => Stack(Text("Page " + page.Value.ToString(CultureInfo.InvariantCulture))).Width(60).Height(20).Background(Red)
                .Enter(s => s.Opacity(0).Translate(0, 8), FluentMotion.ControlNormal)
                .Exit(s => s.Opacity(0), FluentMotion.ControlNormal)),
            Stack().Width(30).Height(20).Background(Green)));

        page.Value = 1;
        int frames = SettleComparing(ui, "replace");
        Assert.IsGreaterThan(2, frames);
        page.Value = 2;
        Assert.IsTrue(ui.Window.Frame());
        page.Value = 3;
        SettleComparing(ui, "replace while exiting");
        Assert.HasCount(1, ui.One<DynamicNode>().Children);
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

    // ---- Focus ----

    [TestMethod]
    public void DestroyingTheFocusedSubtreeReturnsFocusToWhatHadItBefore()
    {
        var page = new Signal<int>(0);
        StackLayout opener = Stack().Width(20).Height(20).Focusable();
        StackLayout inner = null!;
        using var ui = Harness.Open(() => Column(opener, Dynamic(() => page.Value == 1 ? Column(inner = Stack().Width(20).Height(20).Focusable()).FocusScope(contain: true) : null)));

        opener.Focus();
        page.Value = 1;
        ui.Settle();
        Assert.IsTrue(inner.Focus());

        page.Value = 0;
        ui.Settle();
        Assert.AreSame(opener, ui.Host.FocusedNode);
    }

    // ---- Retained paint and layout ----

    [TestMethod]
    public void AReplacementRepaintsOnlyWhatChangedAndMatchesAFullRepaint()
    {
        var page = new Signal<int>(0);
        StackLayout after = null!;
        using var ui = Harness.Open(() => Column(
            Stack(Text("before")).Width(80).Height(20).Background(Green),
            Dynamic(() => page.Value == 0 ? Stack().Width(40).Height(20).Background(Red) : Stack().Width(60).Height(40).Background(Green)),
            after = Stack(Text("after")).Width(80).Height(20).Background(Green)));
        Assert.AreEqual(40f, after.Position.Y);

        page.Value = 1;
        Assert.IsTrue(ui.Window.Frame());
        Assert.AreEqual(60f, after.Position.Y, "The sibling after it moves down: the change was laid out.");
        PaintContext paint = ui.Host.PaintContext!;
        Assert.IsGreaterThan(0, paint.ReplayedNodes, "The siblings are replayed, not repainted.");
        AssertSameAsFullRepaint(ui, "replaced");

        page.Value = 0;
        Assert.IsTrue(ui.Window.Frame());
        Assert.AreEqual(40f, after.Position.Y);
        AssertSameAsFullRepaint(ui, "replaced back");
    }

    [TestMethod]
    public void AReplacementIsLaidOutMirroredInARightToLeftWindow()
    {
        var page = new Signal<int>(0);
        StackLayout after = null!;
        using var ui = Harness.Open(() => Row(
            Dynamic(() => Stack().Width(page.Value == 0 ? 40 : 70).Height(20)),
            after = Stack().Width(30).Height(20)), width: 200, height: 50);
        ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        Assert.AreEqual(200f - 40 - 30, after.Position.X);

        page.Value = 1;
        ui.Settle();
        Assert.AreEqual(200f - 70 - 30, after.Position.X);
        Node content = ui.One<DynamicNode>().Content!;
        Assert.AreEqual(200f - 70, content.Position.X);
    }

    // ---- Nesting ----

    [TestMethod]
    public void NestedBlocksRunIndependentlyAndTheOuterDisposesTheInner()
    {
        var outerState = new Signal<int>(0);
        var innerState = new Signal<int>(0);
        DynamicNode outer = null!;
        DynamicNode inner = null!;
        using var ui = Harness.Open(() => Column(outer = Dynamic(() =>
            Column(Text("outer " + outerState.Value.ToString(CultureInfo.InvariantCulture)),
                inner = Dynamic(() => Text("inner " + innerState.Value.ToString(CultureInfo.InvariantCulture)))))));

        innerState.Value = 1;
        ui.Settle();
        Assert.AreEqual(1, outer.Runs);
        Assert.AreEqual(2, inner.Runs);
        CollectionAssert.AreEqual(new[] { "outer 0", "inner 1" }, Texts(ui));

        DynamicNode oldInner = inner;
        outerState.Value = 1;
        ui.Settle();
        Assert.AreNotSame(oldInner, inner);
        Assert.AreEqual(1, innerState.SubscriptionCount, "The old inner block is disposed with the outer run.");
        innerState.Value = 2;
        ui.Settle();
        Assert.AreEqual(2, oldInner.Runs);
        CollectionAssert.AreEqual(new[] { "outer 1", "inner 2" }, Texts(ui));
    }

    [TestMethod]
    public void ABlockInsideForAndShowEndsWithItsItemAndBranch()
    {
        var items = new StateList<int>([1, 2]);
        var shown = new Signal<bool>(true);
        var state = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(
            For(() => items, i => i, i => Dynamic(() => Text(i.ToString(CultureInfo.InvariantCulture) + ":" + state.Value.ToString(CultureInfo.InvariantCulture)))),
            Show(() => shown.Value, () => Dynamic(() => Text("s" + state.Value.ToString(CultureInfo.InvariantCulture))))));
        Assert.AreEqual(3, state.SubscriptionCount);

        state.Value = 1;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "1:1", "2:1", "s1" }, Texts(ui));

        items.RemoveAt(0);
        shown.Value = false;
        ui.Settle();
        Assert.AreEqual(1, state.SubscriptionCount);
        CollectionAssert.AreEqual(new[] { "2:1" }, Texts(ui));
    }

    // ---- Hot Reload ----

    private sealed class PageHost : Component
    {
        public int Page { get => Get(ref field); set => Set(ref field, value); }

        protected override Node Build() => Column(Dynamic(() => Page == 0 ? new NamedCounter("A") : Text("other")));
    }

    [TestMethod]
    public void HotReloadRebuildsTheBlockWithItsComponentAndMigratesState()
    {
        if (!HotReload.IsSupported)
            Assert.Inconclusive("Hot Reload is trimmed out of this build.");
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

    // ---- Scope reuse ----

    [TestMethod]
    public void ScopeIsEmptyTracksChildrenComputationsTokenAndDisposal()
    {
        using var scope = new Scope(parent: null);
        Assert.IsTrue(scope.IsEmpty);

        scope.Run(() => { });
        Assert.IsTrue(scope.IsEmpty);

        var child = new Scope(scope);
        Assert.IsFalse(scope.IsEmpty);
        child.Dispose();
        Assert.IsTrue(scope.IsEmpty, "Disposing the child scope leaves the parent empty again.");

        Effect effect = scope.Run(() => Effect.Start(() => { }));
        Assert.IsFalse(scope.IsEmpty);
        effect.Dispose();
        Assert.IsTrue(scope.IsEmpty, "Disposing the computation leaves the scope empty again.");

        _ = scope.CancellationToken;
        Assert.IsFalse(scope.IsEmpty, "Requesting CancellationToken marks the scope non-empty.");

        scope.Dispose();
        Assert.IsFalse(scope.IsEmpty);

        using var empty = new Scope(parent: null);
        Assert.IsTrue(empty.IsEmpty);
        empty.Dispose();
        Assert.IsFalse(empty.IsEmpty);
    }

    [TestMethod]
    public void ReturningTheSameInstanceReusesTheEmptyScopeAndAllocatesNothing()
    {
        var count = new Signal<int>(0);
        StackLayout kept = Stack().Width(10).Height(10);
        Scope? first = null;
        Scope? second = null;
        Scope? third = null;
        int run = 0;

        using (var ui = Harness.Open(() => Column(Dynamic(() =>
        {
            _ = count.Value;
            run++;
            if (run == 1)
                first = Scope.CurrentScope;
            else if (run == 2)
                second = Scope.CurrentScope;
            else if (run == 3)
                third = Scope.CurrentScope;
            return kept;
        }))))
        {
            count.Value++;
            ui.Settle();
            count.Value++;
            ui.Settle();

            Assert.IsNotNull(first);
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second, "The first run's scope stays owned by the kept subtree.");
            Assert.AreSame(second, third, "The third run reuses the empty spare scope from the second run.");
            Assert.IsFalse(first.IsDisposed);
            Assert.IsFalse(second.IsDisposed);
        }

        Assert.IsTrue(first!.IsDisposed);
        Assert.IsTrue(second!.IsDisposed);

        var steadyCount = new Signal<int>(0);
        StackLayout steadyNode = Stack().Width(10).Height(10);
        using var steadyUi = Harness.Open(() => Column(Dynamic(() =>
        {
            _ = steadyCount.Value;
            return steadyNode;
        })));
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

    // ---- Allocation ----

    [TestMethod]
    public void ReportWhatARunAllocatesBeyondItsSubtree()
    {
        var count = new Signal<int>(0);
        StackLayout a = Stack().Width(10).Height(10);
        using var ui = Harness.Open(() => Column(
            Dynamic(() =>
            {
                _ = count.Value;
                return a;
            })));
        for (int i = 0; i < 4; i++)
        {
            count.Value++;
            ui.Settle();
        }

        long keep = PerStep(() =>
        {
            count.Value++;
            ui.Settle();
        });
        Report("a run that returns the same instance, with its frame (per run)", keep);

        // Empty runs that return the previous instance reuse the spare Scope (with its cached ScopeContext) and allocate nothing.
        Assert.AreEqual(0, keep);
    }

    [TestMethod]
    public void ReportWhatSwitchingBetweenPrebuiltNodesAllocates()
    {
        var showA = new Signal<bool>(false);
        StackLayout a = Stack().Width(10).Height(10).Background(Red), b = Stack().Width(20).Height(10).Background(Green);
        using var ui = Harness.Open(() => Column(Dynamic(() => showA.Value ? a : b)));
        for (int i = 0; i < 4; i++)
        {
            showA.Value = !showA.Value;
            ui.Settle();
        }

        long bytes = PerStep(() =>
        {
            showA.Value = !showA.Value;
            ui.Settle();
        });
        Report("switching between two nodes created outside the block, with layout and paint (per switch)", bytes);
        Assert.AreEqual(128, bytes, "one Scope and ScopeContext per swap; the swap, its layout and its paint allocate nothing more");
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

    private void Report(string what, long bytes)
    {
        string line = "allocation: Dynamic, " + what + ": " + bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
        Console.WriteLine(line);
        TestContext.WriteLine(line);
    }

    // ---- Retained paint helpers ----

    private static (Quad[] Quads, MonoSprite[] Sprites, PolySprite[] ColorSprites, ShadowPrimitive[] Shadows, Underline[] Underlines, LayerComposite[] Composites, ClipRect[] Clips, Batch[] Batches, LayerInfo[] Layers) Snapshot(Scene scene) =>
        (scene.Quads.ToArray(), scene.MonoSprites.ToArray(), scene.PolySprites.ToArray(), scene.Shadows.ToArray(), scene.Underlines.ToArray(),
            scene.LayerComposites.ToArray(), scene.Clips.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        var retained = Snapshot(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        var full = Snapshot(ui.Scene);
        CollectionAssert.AreEqual(full.Quads, retained.Quads, what + ": quads");
        CollectionAssert.AreEqual(full.Sprites, retained.Sprites, what + ": sprites");
        CollectionAssert.AreEqual(full.ColorSprites, retained.ColorSprites, what + ": colour sprites");
        CollectionAssert.AreEqual(full.Shadows, retained.Shadows, what + ": shadows");
        CollectionAssert.AreEqual(full.Underlines, retained.Underlines, what + ": underlines");
        CollectionAssert.AreEqual(full.Composites, retained.Composites, what + ": composites");
        CollectionAssert.AreEqual(full.Clips, retained.Clips, what + ": clips and their radii");
        CollectionAssert.AreEqual(full.Batches, retained.Batches, what + ": batches");
        CollectionAssert.AreEqual(full.Layers, retained.Layers, what + ": layers");
    }

    private static int SettleComparing(Harness ui, string what)
    {
        int frames = 0;
        while (ui.Window.Frame())
        {
            frames++;
            Assert.IsLessThan(40, frames, what + ": the window kept requesting frames");
            if (frames % 2 == 1 || !ui.Window.FramePending)
                AssertSameAsFullRepaint(ui, what + ", frame " + frames);
        }

        return frames;
    }
}
