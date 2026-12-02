using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Styling;

/// <summary>
/// The drag-over layer of a style picked by a function (<c>.Style(() =&gt; on ? A : B)</c>): shown while the node is
/// the drop target of a compatible drag, above every other state but disabled, under the node's own
/// <c>.DragOver(...)</c>, and replayed frames match a full repaint.
/// </summary>
[TestClass]
public sealed class VariantDragOverTests
{
    private static readonly Color OffColor = Color.Rgb(10, 10, 10);
    private static readonly Color OnColor = Color.Rgb(0, 100, 0);
    private static readonly Color OffOver = Color.Rgb(0, 120, 215);
    private static readonly Color OnOver = Color.Rgb(200, 120, 0);
    private static readonly Color Hovered = Color.Rgb(90, 90, 90);
    private static readonly Color OwnOver = Color.Rgb(255, 0, 255);

    private static readonly Style Off = new Style().Background(OffColor).Hover(s => s.Background(Hovered)).DragOver(s => s.Background(OffOver));
    private static readonly Style On = new Style().Background(OnColor).Hover(s => s.Background(Hovered)).DragOver(s => s.Background(OnOver));

    private static TestDragData Files(string path) => new TestDragData().With(DataFormat.Files, new[] { new FileItem(path) });

    private static (Quad[] Quads, Batch[] Batches) Snapshot(Scene scene) => (scene.Quads.ToArray(), scene.Batches.ToArray());

    private static void AssertSameAsFullRepaint(Harness ui, string what)
    {
        var retained = Snapshot(ui.Scene);
        ui.Host.InvalidatePaint();
        Assert.IsTrue(ui.Window.FrameAtSameTime(), what + ": the reference frame");
        Assert.AreEqual(0, ui.Host.PaintContext!.ReplayedNodes, what + ": the reference frame repaints everything");
        var full = Snapshot(ui.Scene);
        CollectionAssert.AreEqual(full.Quads, retained.Quads, what + ": quads");
        CollectionAssert.AreEqual(full.Batches, retained.Batches, what + ": batches");
    }

    [TestMethod]
    public void AVariantStyleShowsItsDragOverLayerWhileTheNodeHasTheDrag()
    {
        var on = new Signal<bool>(false);
        using var ui = Harness.Open(() => Column(
            Stack().Width(100).Height(50).Style(() => on.Value ? On : Off).DropTarget(DragEffects.Copy, DataFormat.Files),
            Stack().Width(100).Height(50).Background(Color.Rgb(200, 0, 0))));
        Assert.AreEqual(OffColor, ui.Scene.Quads[0].Background);

        ui.Window.Move(10, 10);
        ui.Settle();
        Assert.AreEqual(Hovered, ui.Scene.Quads[0].Background);

        ui.Window.DragEnter(Files("/a"), 10, 10);
        ui.Settle();
        Assert.AreEqual(OffOver, ui.Scene.Quads[0].Background, "drag-over takes precedence over hover");
        Assert.IsGreaterThan(0, ui.Host.PaintContext!.ReplayedNodes, "the sibling replays");
        AssertSameAsFullRepaint(ui, "drag over");

        on.Value = true;
        ui.Settle();
        Assert.AreEqual(OnOver, ui.Scene.Quads[0].Background, "the newly picked style's own drag-over look");
        AssertSameAsFullRepaint(ui, "variant switched during the drag");

        ui.Window.DragOver(10, 80);
        ui.Settle();
        Assert.AreNotEqual(OnOver, ui.Scene.Quads[0].Background, "left the target");
        AssertSameAsFullRepaint(ui, "left");

        ui.Window.DragOver(10, 10);
        ui.Window.DropAt(10, 10);
        ui.Settle();
        Assert.AreNotEqual(OnOver, ui.Scene.Quads[0].Background, "a drop ends the state");
        AssertSameAsFullRepaint(ui, "dropped");
    }

    [TestMethod]
    public void DisabledTakesPrecedenceOverDragOver()
    {
        // A disabled node never becomes the target; one disabled while it holds the drag shows its disabled look.
        Color disabled = Color.Rgb(160, 160, 160);
        Style style = new Style().Background(OffColor).DragOver(s => s.Background(OffOver)).Disabled(s => s.Background(disabled));
        StackLayout target = null!;
        using var ui = Harness.Open(() => Column(
            target = Stack().Width(100).Height(50).Style(() => style).DropTarget(DragEffects.Copy, DataFormat.Files)));
        ui.Window.DragEnter(Files("/a"), 10, 10);
        ui.Settle();
        Assert.AreEqual(OffOver, ui.Scene.Quads[0].Background);
        target.IsEnabled = false;
        ui.Settle();
        Assert.AreEqual(disabled, ui.Scene.Quads[0].Background);
        AssertSameAsFullRepaint(ui, "disabled during the drag");
    }

    [TestMethod]
    public void TheNodesOwnDragOverStyleOverridesTheVariants()
    {
        using var ui = Harness.Open(() => Column(
            Stack().Width(100).Height(50).Style(() => Off).DropTarget(DragEffects.Copy, DataFormat.Files).DragOver(s => s.Background(OwnOver))));
        ui.Window.DragEnter(Files("/a"), 10, 10);
        ui.Settle();
        Assert.AreEqual(OwnOver, ui.Scene.Quads[0].Background);
        AssertSameAsFullRepaint(ui, "own over variant");
    }

    [TestMethod]
    public void AStyleAppliedDirectlyCarriesItsDragOverLayer()
    {
        using var ui = Harness.Open(() => Column(
            Stack().Width(100).Height(50).Style(Off).DropTarget(DragEffects.Copy, DataFormat.Files)));
        ui.Window.DragEnter(Files("/a"), 10, 10);
        ui.Settle();
        Assert.AreEqual(OffOver, ui.Scene.Quads[0].Background);
    }
}
