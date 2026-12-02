using Fuju.Animation;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Animation;

// These tests choose between fixed subtrees on purpose.
#pragma warning disable FUJU0106

/// <summary>
/// A node that comes back while it plays its exit reverses the exit from where it has got to, in place: the same node
/// when a <c>Dynamic</c> block returns it again, and a rebuilt node that takes over the exiting one's values when a
/// <c>Show</c> condition flips back or a <c>For</c> key returns. Every frame matches a full repaint.
/// </summary>
[TestClass]
public sealed class ExitCancelTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    private static float Opacity(Node node) => node.StyleDataOrNull!.Current.Opacity;

    private static (Quad[] Quads, LayerComposite[] Composites, Batch[] Batches, LayerInfo[] Layers) Snapshot(Scene scene) =>
        (scene.Quads.ToArray(), scene.LayerComposites.ToArray(), scene.Batches.ToArray(), scene.Layers.ToArray());

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        var retained = Snapshot(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        var full = Snapshot(ui.Scene);
        CollectionAssert.AreEqual(full.Quads, retained.Quads, what + ": quads");
        CollectionAssert.AreEqual(full.Composites, retained.Composites, what + ": composites");
        CollectionAssert.AreEqual(full.Batches, retained.Batches, what + ": batches");
        CollectionAssert.AreEqual(full.Layers, retained.Layers, what + ": layers");
    }

    /// <summary>Frames until the window is idle, comparing with a full repaint; checks that the opacity of
    /// <paramref name="node"/> only rises; returns the number of frames.</summary>
    private static int SettleRising(Harness ui, Func<Node> node, string what)
    {
        int frames = 0;
        float last = Opacity(node());
        while (ui.Window.Frame())
        {
            frames++;
            Assert.IsLessThan(60, frames, what + ": the window kept requesting frames");
            float now = Opacity(node());
            Assert.IsGreaterThanOrEqualTo(last, now, what + ": the reversed exit only rises, frame " + frames);
            last = now;
            AssertSameAsFullRepaint(ui, what + ", frame " + frames);
        }

        Assert.AreEqual(1f, Opacity(node()), what + ": it ends at its resolved value");
        return frames;
    }

    /// <summary>Plays a few frames of an exit and returns the opacity it has got to.</summary>
    private static float PlayPartOfTheExit(Harness ui, Node exiting)
    {
        for (int i = 0; i < 4; i++)
            Assert.IsTrue(ui.Window.Frame(), "the exit is still playing");
        float reached = Opacity(exiting);
        Assert.IsTrue(reached is > 0.05f and < 0.95f, "the exit is under way: " + reached);
        Assert.IsTrue(exiting.IsExiting);
        return reached;
    }

    [TestMethod]
    public void ANodeReturnedByDynamicWhileExitingReversesItsExitInPlace()
    {
        var showA = new Signal<bool>(true);
        StackLayout a = null!, b = null!;
        using var ui = Harness.Open(() =>
        {
            // An exit only: no enter and no transition, so nothing else could animate the way back.
            a = Stack().Width(50).Height(50).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlNormal);
            b = Stack().Width(50).Height(50).Background(Green).Exit(s => s.Opacity(0), FluentMotion.ControlFaster);
            return Column(Stack().Width(20).Height(10).Background(Green), Dynamic(() => showA.Value ? a : b));
        });
        DynamicNode dynamic = ui.One<DynamicNode>();

        showA.Value = false;
        float reached = PlayPartOfTheExit(ui, a);
        Assert.AreEqual(0, dynamic.Children.IndexOf(a), "the exiting node is before its replacement");

        showA.Value = true;
        Assert.IsTrue(ui.Window.Frame());
        Assert.IsFalse(a.IsExiting, "the exit is cancelled");
        Assert.AreSame(a, dynamic.Content);
        Assert.AreEqual(0, dynamic.Children.IndexOf(a), "in place");
        Assert.IsTrue(b.IsExiting, "and what replaced it exits in turn");
        Assert.IsLessThan(reached + 0.25f, Opacity(a), "no jump at the cancel frame");
        Assert.IsGreaterThan(reached - 0.15f, Opacity(a), "at most one more frame of the exit (the frame ticks before it rebuilds)");
        Assert.AreSame(a, ui.Root.HitTest(25, 35), "it takes input again");
        AssertSameAsFullRepaint(ui, "cancel frame");

        SettleRising(ui, () => a, "dynamic");
        Assert.IsTrue(a.IsMounted, "the cancelled exit never removes it");
        Assert.HasCount(1, dynamic.Children);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void AShowConditionFlippingBackRebuildsTheBranchWhereTheExitHadGot()
    {
        var on = new Signal<bool>(true);
        var made = new List<StackLayout>();
        using var ui = Harness.Open(() => Column(
            Stack().Width(20).Height(10).Background(Green),
            Show(() => on.Value, () =>
            {
                StackLayout node = Stack().Width(50).Height(50).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlNormal);
                made.Add(node);
                return node;
            }, () => Stack().Width(50).Height(20).Background(Green).Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));
        ShowNode show = ui.One<ShowNode>();

        on.Value = false;
        float reached = PlayPartOfTheExit(ui, made[0]);

        on.Value = true;
        Assert.IsTrue(ui.Window.Frame());
        Assert.HasCount(2, made, "the branch is built again: its old scope is gone");
        Assert.IsFalse(made[0].IsMounted, "the exiting node is replaced");
        Assert.AreEqual(0, show.Children.IndexOf(made[1]), "where it was");
        Assert.IsLessThan(reached + 0.25f, Opacity(made[1]), "the new node starts where the exit had got, not from scratch");
        Assert.IsGreaterThan(reached - 0.15f, Opacity(made[1]), "at most one more frame of the exit (the frame ticks before it rebuilds)");
        AssertSameAsFullRepaint(ui, "flip back");

        SettleRising(ui, () => made[1], "show");
        Assert.HasCount(1, show.Children);
        Assert.AreSame(made[1], show.Children[0]);
    }

    [TestMethod]
    public void AShowConditionFlippingBackAfterTheExitEndedEntersAsUsual()
    {
        var on = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(Show(() => on.Value, () =>
            Stack().Width(50).Height(50).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));
        on.Value = false;
        ui.Settle();
        Assert.IsEmpty(ui.One<ShowNode>().Children);
        on.Value = true;
        ui.Settle();
        Assert.AreEqual(1f, Opacity(ui.One<ShowNode>().Children[0]));
    }

    [TestMethod]
    public void AKeyThatReturnsWhileItsItemExitsTakesOverItsPlace()
    {
        var items = new Signal<int[]>([1, 2, 3]);
        var made = new Dictionary<int, List<StackLayout>>();
        using var ui = Harness.Open(() => Column(For(() => items.Value, static i => i, i =>
        {
            StackLayout node = Stack().Width(40).Height(10 + i).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlNormal);
            if (!made.TryGetValue(i, out List<StackLayout>? list))
                made[i] = list = [];
            list.Add(node);
            return node;
        })));
        ForNode list = ui.One<ForNode>();
        StackLayout first = made[2][0];

        items.Value = [1, 3];
        float reached = PlayPartOfTheExit(ui, first);
        Assert.HasCount(3, list.Children, "the exiting item stays where it was");

        items.Value = [1, 2, 3];
        Assert.IsTrue(ui.Window.Frame());
        Assert.HasCount(2, made[2], "the item is created again");
        StackLayout second = made[2][1];
        Assert.IsFalse(first.IsMounted, "and takes the exiting one's place");
        CollectionAssert.AreEqual(new Node[] { made[1][0], second, made[3][0] }, list.Children.ToArray());
        Assert.IsLessThan(reached + 0.25f, Opacity(second), "from where the exit had got");
        Assert.IsGreaterThan(reached - 0.15f, Opacity(second), "at most one more frame of the exit (the frame ticks before it rebuilds)");
        Assert.AreEqual(1f, Opacity(made[1][0]), "its neighbours are untouched");
        AssertSameAsFullRepaint(ui, "returned key");

        SettleRising(ui, () => second, "for");
        Assert.HasCount(3, list.Children);
        Assert.IsFalse(ui.Host.Clock.IsRunning);
    }

    [TestMethod]
    public void AnotherKeyLeavingMeanwhileStillExitsNormally()
    {
        var items = new Signal<int[]>([1, 2, 3]);
        using var ui = Harness.Open(() => Column(For(() => items.Value, static i => i, i =>
            Stack().Width(40).Height(10).Background(Red).Exit(s => s.Opacity(0), FluentMotion.ControlFaster))));
        ForNode list = ui.One<ForNode>();

        items.Value = [1, 3];
        Assert.IsTrue(ui.Window.Frame());
        items.Value = [2, 3];
        Assert.IsTrue(ui.Window.Frame());
        Assert.HasCount(3, list.Children, "2 came back in place of its exiting node; 1 exits");
        ui.Settle();
        Assert.HasCount(2, list.Children);
    }
}
