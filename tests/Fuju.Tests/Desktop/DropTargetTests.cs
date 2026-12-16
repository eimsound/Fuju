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
    private static readonly Color Normal = Color.Rgb(10, 10, 10);
    private static readonly Color Over = Color.Rgb(0, 120, 215);

    private static StackLayout Box(float width, float height) => Stack().Width(width).Height(height);

    private static TestDragData Files(params string[] paths)
    {
        var items = new FileItem[paths.Length];
        for (int i = 0; i < paths.Length; i++)
            items[i] = FileItem.FromPath(paths[i]);
        return new TestDragData().With(DataFormat.Files, items);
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
    public void AnAsyncDropHandlerReadsDataThatArrivesLaterAndTheDataIsReleasedWhenItEnds()
    {
        StorageItem[]? files = null;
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
    public void AnAsyncDropKeepsItsDataUntilTheHandlerFinishesEvenWhenTheTargetGoes()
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
        Assert.IsFalse(data.IsDisposed, "The pending read still owns the data.");
        data.Gate.SetResult();
        ui.Pump();
        Assert.AreEqual(1, after);
        Assert.IsTrue(data.IsDisposed);
    }

    [TestMethod]
    public void AReadOutlivesTheWindowButShutdownReleasesAnyRemainingData()
    {
        using var ui = Harness.Open(() => Stack());
        int finished = 0;
        WindowHost target = WindowHost.Open(ui.Platform, new Window("Drop", new Size(120, 120), () =>
            Box(100, 100).OnDrop(async e =>
            {
                _ = await e.Data.GetTextAsync();
                finished++;
            })));
        ui.Settle();
        TestWindow window = ui.Platform.Windows[^1];
        TestDragData StartDrop()
        {
            var data = new TestDragData().With(DataFormat.Text, "text");
            data.Gate = new TaskCompletionSource();
            window.DragEnter(data, 10, 10);
            window.DropAt(10, 10);
            return data;
        }

        TestDragData first = StartDrop();
        TestDragData second = StartDrop();
        target.Close();
        Assert.IsFalse(first.IsDisposed);
        first.Gate!.SetResult();
        ui.Pump();
        Assert.AreEqual(1, finished);
        Assert.IsTrue(first.IsDisposed);
        Assert.IsFalse(second.IsDisposed);
        ui.Window.Close();
        Assert.IsTrue(second.IsDisposed);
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
