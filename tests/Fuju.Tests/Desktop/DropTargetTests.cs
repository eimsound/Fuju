using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Desktop;

/// <summary>Drop targets on the fake platform: registration, routing, effects, formats, lazy data, styles.</summary>
[TestClass]
public sealed class DropTargetTests
{
    private const DragEffects All = DragEffects.Copy | DragEffects.Move | DragEffects.Link;
    private static readonly Color Normal = Color.Rgb(10, 10, 10);
    private static readonly Color Over = Color.Rgb(0, 120, 215);
    private static readonly DataFormat Card = DataFormat.Custom("com.example.card");

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static TestDragData Files(params string[] paths)
    {
        var items = new FileItem[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            items[i] = new FileItem(paths[i]);
        return new TestDragData().With(DataFormat.Files, items);
    }

    [TestMethod]
    public void AWindowWithoutDropTargetsIsNeverRegistered()
    {
        using var ui = Harness.Open(() => Column(Box(50, 50), Text("x")));
        Assert.AreEqual(0, ui.Window.EnableDropCalls);
        Assert.IsNull(ui.Window.DropEvents);
    }

    [TestMethod]
    public void TheFirstDropTargetRegistersItsWindowOnceAndLaterOnesReuseIt()
    {
        var shown = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            Box(50, 50).DropTarget(DragEffects.Copy, DataFormat.Files),
            Show(() => shown.Value, () => Box(50, 50).OnDrop(_ => { }))));
        Assert.AreEqual(1, ui.Window.EnableDropCalls);
        shown.Value = true;
        ui.Settle();
        Assert.AreEqual(1, ui.Window.EnableDropCalls);
    }

    [TestMethod]
    public void ADropTargetAddedToAMountedNodeRegistersAtOnce()
    {
        StackLayout box = null!;
        using var ui = Harness.Open(() => box = Box(50, 50));
        Assert.AreEqual(0, ui.Window.EnableDropCalls);
        box.OnDrop(_ => { });
        Assert.AreEqual(1, ui.Window.EnableDropCalls);
    }

    [TestMethod]
    public void TheDragGoesToTheNearestTargetAboveTheHitNodeThatAcceptsItsFormats()
    {
        var log = new List<string>();
        StackLayout inner = null!, outer = null!;
        using var ui = Harness.Open(() => Stack(
            outer = Stack(
                inner = Box(50, 50).DropTarget(DragEffects.Copy, DataFormat.Text).OnDragEnter(_ => log.Add("inner enter")))
                .Width(200).Height(200)
                .DropTarget(DragEffects.Copy, DataFormat.Files).OnDragEnter(e => log.Add("outer enter " + (e.Target == outer)))));

        Assert.AreEqual(DragEffects.Copy, ui.Window.DragEnter(Files("/a.txt"), 10, 10));
        CollectionAssert.AreEqual(new[] { "outer enter True" }, log, "The inner target does not take files.");

        ui.Window.DragLeave();
        log.Clear();
        Assert.AreEqual(DragEffects.Copy, ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "hi"), 10, 10));
        CollectionAssert.AreEqual(new[] { "inner enter" }, log, "Text stops at the deepest target that takes it.");
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(300, 250), "Outside every target.");
        _ = inner;
    }

    [TestMethod]
    public void EnterOverLeaveAndDropArriveInOrderAsTheTargetChanges()
    {
        var log = new List<string>();
        StackLayout Target(string name) => Box(100, 100)
            .OnDragEnter(e => log.Add(name + " enter " + e.LocalPosition.X))
            .OnDragOver(e => log.Add(name + " over " + e.LocalPosition.X))
            .OnDragLeave(() => log.Add(name + " leave"))
            .OnDrop(e => log.Add(name + " drop " + e.Effect));
        using var ui = Harness.Open(() => Row(Target("a"), Target("b")));

        var data = new TestDragData().With(DataFormat.Text, "t");
        ui.Window.DragEnter(data, 10, 10);
        ui.Window.DragOver(20, 10);
        ui.Window.DragOver(110, 10);
        ui.Window.DragOver(120, 10);
        Assert.AreEqual(DragEffects.Copy, ui.Window.DropAt(130, 10));
        CollectionAssert.AreEqual(new[] { "a enter 10", "a over 20", "b enter 10", "a leave", "b over 20", "b over 30", "b drop Copy" }, log,
            "The new target enters before the old one leaves, as in browsers; a drop is preceded by an over at its position.");
        Assert.IsTrue(data.IsDisposed, "A synchronous drop handler's data is released when it returns.");
    }

    [TestMethod]
    public void LeavingTheWindowCallsLeaveAndReleasesTheData()
    {
        int leaves = 0;
        using var ui = Harness.Open(() => Box(100, 100).OnDragLeave(() => leaves++));
        var data = new TestDragData().With(DataFormat.Text, "t");
        ui.Window.DragEnter(data, 10, 10);
        ui.Window.DragLeave();
        Assert.AreEqual(1, leaves);
        Assert.IsTrue(data.IsDisposed);
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(10, 10), "No drag is over the window any more.");
    }

    [TestMethod]
    public void TheDefaultEffectIsCopyFromElsewhereAndMoveWithinTheApplication()
    {
        DragEffects allowed = default, seen = default;
        using var ui = Harness.Open(() => Box(100, 100).DropTarget(All).OnDragEnter(e =>
        {
            allowed = e.AllowedEffects;
            seen = e.Effect;
        }));

        Assert.AreEqual(DragEffects.Copy, ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10));
        Assert.AreEqual(All, allowed);
        ui.Window.DragLeave();

        Assert.AreEqual(DragEffects.Move, ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10, DragEffects.Move | DragEffects.Link));
        ui.Window.DragLeave();
        Assert.AreEqual(DragEffects.Link, ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10, DragEffects.Link));
        ui.Window.DragLeave();

        var local = new DragSession(new DragContent { Text = () => "t", AllowedEffects = All }, null, null);
        Assert.AreEqual(DragEffects.Move, ui.Window.DragEnter(new TestDragData(local), 10, 10));
        Assert.AreEqual(DragEffects.Move, seen);
    }

    [TestMethod]
    public void TheTargetsEffectsNarrowTheSourcesAndHandlersChooseAmongThem()
    {
        DragEffects wanted = DragEffects.Link;
        using var ui = Harness.Open(() => Box(100, 100).DropTarget(DragEffects.Copy | DragEffects.Link).OnDragOver(e => e.Effect = wanted));
        var data = new TestDragData().With(DataFormat.Text, "t");

        Assert.AreEqual(DragEffects.Copy, ui.Window.DragEnter(data, 10, 10, DragEffects.Move | DragEffects.Copy | DragEffects.Link));
        Assert.AreEqual(DragEffects.Link, ui.Window.DragOver(11, 10));
        wanted = DragEffects.Move;
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(12, 10), "The target cannot move: outside the allowed effects counts as none.");
        wanted = DragEffects.Copy | DragEffects.Link;
        Assert.AreEqual(DragEffects.Copy, ui.Window.DragOver(13, 10), "Several effects: the framework's order picks one.");
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(14, 10, DragEffects.Move), "The source allows only what the target cannot do.");
    }

    [TestMethod]
    public void AnEnterHandlerThatRefusesPassesTheDragToTheEnclosingTargetUntilThePointerLeavesIt()
    {
        var log = new List<string>();
        StackLayout inner = null!;
        using var ui = Harness.Open(() => Stack(
                Stack(inner = Box(50, 50).OnDragEnter(e =>
                {
                    log.Add("inner enter");
                    e.Effect = DragEffects.None;
                })).Width(200).Height(200))
            .OnDragEnter(_ => log.Add("outer enter")).OnDragLeave(() => log.Add("outer leave")));

        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10);
        ui.Window.DragOver(20, 20);
        ui.Window.DragOver(100, 100);
        CollectionAssert.AreEqual(new[] { "inner enter", "outer enter" }, log, "Refused once, while the pointer stays inside it.");
        ui.Window.DragOver(20, 20);
        CollectionAssert.AreEqual(new[] { "inner enter", "outer enter", "inner enter" }, log, "Asked again after the pointer left it.");
        _ = inner;
    }

    [TestMethod]
    public void DisabledTargetsAndTargetsInsideDisabledNodesAreSkipped()
    {
        var log = new List<string>();
        var enabled = new Signal<bool>(false);
        using var ui = Harness.Open(() => Stack(
                Stack(Box(50, 50).OnDragEnter(_ => log.Add("inner"))).Width(100).Height(100).Enabled(enabled))
            .OnDragEnter(_ => log.Add("outer")));

        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10);
        CollectionAssert.AreEqual(new[] { "outer" }, log);
        ui.Window.DragLeave();
        enabled.Value = true;
        ui.Settle();
        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10);
        CollectionAssert.AreEqual(new[] { "outer", "inner" }, log);
    }

    [TestMethod]
    public void FormatsAreVisibleWhileTheDragHoversButTheDataOnlyAfterTheDrop()
    {
        bool sawFiles = false, threw = false;
        string? text = null;
        using var ui = Harness.Open(() => Box(100, 100)
            .OnDragOver(e =>
            {
                sawFiles = e.Data.Contains(DataFormat.Files);
                try
                {
                    _ = e.Data.GetTextAsync();
                }
                catch (InvalidOperationException)
                {
                    threw = true;
                }
            })
            .OnDrop(async e => text = await e.Data.GetTextAsync()));
        var data = new TestDragData().With(DataFormat.Text, "hello").With(DataFormat.Files, Array.Empty<FileItem>());

        ui.Window.DragEnter(data, 10, 10);
        ui.Window.DragOver(12, 10);
        Assert.IsTrue(sawFiles);
        Assert.IsTrue(threw, "Reading while hovering is refused, as the web refuses it.");
        Assert.AreEqual(0, data.Reads);
        Assert.AreEqual(2, data.Formats.Length);

        ui.Window.DropAt(12, 10);
        ui.Pump();
        Assert.AreEqual("hello", text);
        Assert.AreEqual(1, data.Reads, "Only the format the handler asked for is read.");
        Assert.IsTrue(data.IsDisposed);
    }

    [TestMethod]
    public void AnAsyncDropHandlerReadsDataThatArrivesLaterAndTheDataIsReleasedWhenItEnds()
    {
        FileItem[]? files = null;
        int after = 0;
        using var ui = Harness.Open(() => Box(100, 100).DropTarget(DragEffects.Copy, DataFormat.Files).OnDrop(async e =>
        {
            files = await e.Data.GetFilesAsync();
            after++;
        }));
        TestDragData data = Files("/tmp/a.png", "/tmp/b.png");
        data.Gate = new TaskCompletionSource();

        ui.Window.DragEnter(data, 10, 10);
        Assert.AreEqual(DragEffects.Copy, ui.Window.DropAt(10, 10), "The effect is answered at once; the read goes on.");
        ui.Pump();
        Assert.AreEqual(0, after);
        Assert.IsFalse(data.IsDisposed, "Kept while the handler runs.");

        data.Gate.SetResult();
        ui.PumpUntil(() => after == 1);
        Assert.HasCount(2, files!);
        Assert.AreEqual("b.png", files![1].Name);
        Assert.IsTrue(data.IsDisposed);
    }

    [TestMethod]
    public void AnAsyncDropHandlerWhoseScopeIsDisposedStopsAndTheDataIsStillReleased()
    {
        var shown = new Signal<bool>(true);
        int after = 0;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => Box(100, 100).OnDrop(async e =>
        {
            _ = await e.Data.GetTextAsync();
            after++;
        }))));
        var data = new TestDragData().With(DataFormat.Text, "t");
        data.Gate = new TaskCompletionSource();
        ui.Window.DragEnter(data, 10, 10);
        ui.Window.DropAt(10, 10);
        shown.Value = false;
        ui.Settle();
        data.Gate.SetResult();
        ui.Pump();
        Assert.AreEqual(0, after, "Nothing after the await runs once the scope is gone.");
        Assert.IsTrue(data.IsDisposed);
    }

    [TestMethod]
    public void ADropWhereNothingAcceptsReturnsNoneAndReleasesTheData()
    {
        int drops = 0;
        using var ui = Harness.Open(() => Column(Box(50, 50).DropTarget(DragEffects.Copy, Card).OnDrop(_ => drops++), Box(50, 50)));
        var data = new TestDragData().With(DataFormat.Text, "t");
        Assert.AreEqual(DragEffects.None, ui.Window.DragEnter(data, 10, 10), "The target does not take text.");
        Assert.AreEqual(DragEffects.None, ui.Window.DropAt(10, 10));
        Assert.AreEqual(0, drops);
        Assert.IsTrue(data.IsDisposed);
    }

    [TestMethod]
    public void TheDragOverStyleShowsWhileTheNodeIsTheTargetAndRepaintsOnlyIt()
    {
        StackLayout target = null!;
        using var ui = Harness.Open(() => Column(
            target = Box(100, 50).Background(Normal).DropTarget(DragEffects.Copy, DataFormat.Files).DragOver(s => s.Background(Over)),
            Box(100, 50).Background(Color.Rgb(200, 0, 0))));
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);

        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10);
        Assert.IsFalse(ui.Window.FramePending, "An incompatible drag changes nothing.");
        ui.Window.DragLeave();

        ui.Window.DragEnter(Files("/a"), 10, 10);
        Assert.IsTrue(ui.Window.FramePending);
        ui.Settle();
        Assert.AreEqual(Over, ui.Scene.Quads[0].Background);
        Assert.AreEqual(1, ui.Host.PaintContext!.ReplayedNodes, "The target and its parent repaint; the sibling replays.");
        AssertSameAsFullRepaint(ui, "drag over");

        ui.Window.DragOver(20, 20);
        Assert.IsFalse(ui.Window.FramePending, "Moving within the target changes nothing.");
        ui.Window.DragOver(10, 80);
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);
        AssertSameAsFullRepaint(ui, "left the target");

        ui.Window.DragOver(10, 10);
        ui.Window.DropAt(10, 10);
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background, "A drop ends the state.");
        _ = target;
    }

    [TestMethod]
    public void TheDragOverStyleFollowsTheDirectionMirroredLayout()
    {
        StackLayout target = null!;
        using var ui = Harness.Open(() => Row(
                Box(100, 50),
                target = Box(100, 50).Background(Normal).OnDrop(_ => { }).DragOver(s => s.Background(Over)))
            .Direction(LayoutDirection.RightToLeft));
        Point center = UITest.CenterOf(target);
        Assert.AreEqual(250f, center.X, "Mirrored: the second child is to the left of the first, which starts at the right edge.");
        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), center.X, center.Y);
        ui.Settle();
        Assert.AreEqual(Over, Array.Find(ui.Scene.Quads.ToArray(), q => q.Background == Over).Background);
    }

    [TestMethod]
    public void RemovingTheTargetWhileTheDragIsOverItCallsLeave()
    {
        var shown = new Signal<bool>(true);
        var log = new List<string>();
        using var ui = Harness.Open(() => Stack(
                Show(() => shown.Value, () => Box(50, 50).OnDragLeave(() => log.Add("inner leave")).DragOver(s => s.Background(Over))))
            .OnDragEnter(_ => log.Add("outer enter")));
        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10);
        shown.Value = false;
        ui.Settle();
        CollectionAssert.AreEqual(new[] { "inner leave" }, log);
        ui.Window.DragOver(11, 10);
        CollectionAssert.AreEqual(new[] { "inner leave", "outer enter" }, log, "The next move finds the enclosing target.");
    }

    [TestMethod]
    public void AFailingHandlerLeavesNoDragBehind()
    {
        using var ui = Harness.Open(() => Box(100, 100).OnDrop((Action<DropEventArgs>)(_ => throw new InvalidOperationException("drop"))));
        var data = new TestDragData().With(DataFormat.Text, "t");
        ui.Window.DragEnter(data, 10, 10);
        Assert.ThrowsExactly<InvalidOperationException>(() => ui.Window.DropAt(10, 10));
        Assert.IsTrue(data.IsDisposed);
        Assert.AreEqual(DragEffects.None, ui.Window.DragOver(10, 10));
    }

    [TestMethod]
    public void SteadyDragMovesAllocateNothing()
    {
        int overs = 0;
        using var ui = Harness.Open(() => Row(Box(100, 100).OnDragOver(_ => overs++).DragOver(s => s.Background(Over)), Box(100, 100)));
        ui.Window.DragEnter(new TestDragData().With(DataFormat.Text, "t"), 10, 10);
        ui.Settle();

        void Round()
        {
            for (int i = 0; i < 20; i++)
                ui.Window.DragOver(10 + i, 10);
        }

        for (int i = 0; i < 3; i++)
            Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
            Round();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine("allocation: 1000 drag moves over a drop target: " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture) + " bytes");
        Assert.AreEqual(0, bytes);
        Assert.AreEqual(1060, overs);
    }

    /// <summary>Asserts that the frame just rendered equals a full repaint of the same state.</summary>
    [TestMethod]
    public void APartThatFollowsTheTargetsStateShowsItsDragOverStyleAndRepaintsWithIt()
    {
        StackLayout target = null!, part = null!;
        using var ui = Harness.Open(() =>
        {
            part = Box(40, 20).Background(Normal).DragOver(s => s.Background(Over));
            target = Stack(part).Width(100).Height(50).DropTarget(DragEffects.Copy, DataFormat.Files);
            part.InteractionStateFrom(target);
            return Column(target, Box(100, 50).Background(Color.Rgb(200, 0, 0)));
        });
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);

        ui.Window.DragEnter(Files("/a"), 60, 30);
        Assert.IsTrue(ui.Window.FramePending, "The part shows the target's state.");
        ui.Settle();
        Assert.AreEqual(Over, ui.Scene.Quads[0].Background);
        AssertSameAsFullRepaint(ui, "drag over, the part");

        ui.Window.DragOver(10, 80);
        ui.Settle();
        Assert.AreEqual(Normal, ui.Scene.Quads[0].Background);
        AssertSameAsFullRepaint(ui, "left the target, the part");
        ui.Window.DragLeave();
    }

    [TestMethod]
    public void DragOverTakesPrecedenceOverHoverAndFocus()
    {
        Color hover = Color.Rgb(50, 50, 50), focus = Color.Rgb(60, 60, 60);
        StackLayout target = null!;
        using var ui = Harness.Open(() => target = Box(100, 50).Background(Normal).Focusable()
            .Hover(s => s.Background(hover)).Focused(s => s.Background(focus))
            .DropTarget(DragEffects.Copy, DataFormat.Files).DragOver(s => s.Background(Over)));
        ui.Window.Move(10, 10);
        target.Focus();
        ui.Settle();
        Assert.AreEqual(focus, ui.Scene.Quads[0].Background);
        ui.Window.DragEnter(Files("/a"), 10, 10);
        ui.Settle();
        Assert.AreEqual(Over, ui.Scene.Quads[0].Background);
        AssertSameAsFullRepaint(ui, "drag over a hovered, focused node");
        ui.Window.DragLeave();
        ui.Settle();
        Assert.AreEqual(focus, ui.Scene.Quads[0].Background);
    }

    internal static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        Quad[] retained = ui.Scene.Quads.ToArray();
        MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray();
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        CollectionAssert.AreEqual(ui.Scene.Quads.ToArray(), retained, what + ": quads");
        CollectionAssert.AreEqual(ui.Scene.MonoSprites.ToArray(), sprites, what + ": sprites");
    }
}
