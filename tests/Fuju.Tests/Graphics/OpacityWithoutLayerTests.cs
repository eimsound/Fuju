using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// A faded node whose content cannot overlap itself is drawn without an offscreen layer, through each primitive's own
/// alpha; its pixels are those of the layer, within one level per channel. The reference draws the very same primitives
/// through a layer (<see cref="RandomReplayTests.AssertPaintOrder"/>).
/// </summary>
[TestClass]
public sealed class OpacityWithoutLayerTests
{
    private static readonly Color Red = Color.Rgb(220, 40, 40);
    private static readonly Color Blue = Color.Rgb(30, 60, 200);

    private static void AssertLooksLikeALayer(Harness ui, string what)
    {
        Image capture = ui.Renderer.Capture();
        RandomReplayTests.AssertPaintOrder(ui.Renderer, ui.Scene, capture.Bytes, new PixelSize(capture.Width, capture.Height), what);
    }

    [TestMethod]
    public void ASingleQuadFadesThroughItsAlpha()
    {
        using Harness ui = Harness.Open(() => Column(Stack().Width(40).Height(30).Background(Red).CornerRadius(6).Opacity(0.5f)).Padding(10)
            .Background(Blue), 100, 100, scale: 2);
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "no layer");
        Assert.AreEqual(0.5f, ui.Scene.Quads[1].Background.A, 1e-6f, "the quad's own alpha");
        AssertLooksLikeALayer(ui, "a faded quad");
    }

    [TestMethod]
    public void ContentThatDoesNotOverlapFadesWithoutALayer()
    {
        using Harness ui = Harness.Open(() => Column(
            Row(Stack().Width(20).Height(20).Background(Red), Stack().Width(20).Height(20).Background(Blue),
                Stack().Width(20).Height(20).Elevation(Fuju.Fluent.FluentElevation.Card)).Gap(20).Opacity(0.4f)).Padding(10), 200, 100);
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length);
        AssertLooksLikeALayer(ui, "three apart");
    }

    [TestMethod]
    public void ContentThatOverlapsKeepsItsLayer()
    {
        // A background under its children, siblings over each other, a quad's border over its own fill: each overlaps.
        using Harness ui = Harness.Open(() => Column(
            Stack(Stack().Width(20).Height(20).Background(Blue)).Padding(4).Background(Red).Opacity(0.5f),
            Stack().Width(30).Height(20).Background(Red).Border(2, Blue).Opacity(0.5f)).Gap(10).Padding(10), 200, 100);
        Assert.AreEqual(2, ui.Scene.LayerComposites.Length);
        AssertLooksLikeALayer(ui, "overlapping");
    }

    [TestMethod]
    public void AFadeThatReplaysItsChildrenEqualsARepaintAndALayer()
    {
        var opacity = new Signal<float>(1);
        using Harness ui = Harness.Open(() => Column(Row(Text("Hello"), Stack().Width(16).Height(16).Background(Red)).Gap(30)
            .Opacity(() => opacity.Value)).Padding(10), 200, 100);
        for (float o = 0.9f; o > 0.05f; o -= 0.2f)
        {
            opacity.Value = o;
            ui.Settle();
            Assert.IsGreaterThan(0, ui.Host.PaintContext!.ReplayedNodes, "the children replay");
            AssertLooksLikeALayer(ui, "opacity " + o);
            Image retained = ui.Renderer.Capture();
            ui.Host.InvalidatePaint();
            ui.Window.FrameAtSameTime();
            CollectionAssert.AreEqual(ui.Renderer.Capture().Bytes, retained.Bytes, "a repaint at " + o);
        }
    }

    [TestMethod]
    public void ManyFadingListItemsNeedNoLayers()
    {
        var items = new StateList<int>([]);
        using Harness ui = Harness.Open(() => Column(For(() => items, i => i, i => Row(Stack().Width(8).Height(8).Background(Red), Text("Item " + i))
            .Gap(6).Enter(s => s.Opacity(0), Fuju.Fluent.FluentMotion.ControlNormal))), 200, 600);
        for (int i = 0; i < 30; i++)
            items.Add(i);
        ui.Window.Frame();
        ui.Window.Frame();
        Assert.AreEqual(0, ui.Scene.LayerComposites.Length, "30 items fading, no layer");
        AssertLooksLikeALayer(ui, "fading items");
    }
}
