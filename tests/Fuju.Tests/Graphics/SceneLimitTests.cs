using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

/// <summary>
/// The fixed capacities, depths, index widths and coordinate ranges of the scene, the bounds tree, the paint context and
/// the replay records, each at (or across) its limit: what is supported keeps working there, and what is not is refused
/// with an exception rather than drawn wrongly.
/// </summary>
[TestClass]
public sealed class SceneLimitTests
{
    [TestMethod]
    public void MoreThanSixtyFiveThousandLayersSortWhenTheirPrimitivesAreOutOfOrder()
    {
        // A layer inside another, with the outer layer's quad after the inner one's: the quads are not in layer order, so
        // the scene sorts them by layer, order and index, each in as many bits as needed (16 for the layer, once).
        const int Pairs = 40_000;
        var scene = new Scene();
        for (int i = 0; i < Pairs; i++)
        {
            scene.PushLayer(new LayerOptions { Opacity = 0.5f });
            scene.PushLayer(new LayerOptions { Opacity = 0.5f });
            scene.Add(new Quad { Bounds = new Rect(i % 64, 0, 1, 1), Background = new Color(0, 0, 0, 1) });
            scene.PopLayer();
            scene.Add(new Quad { Bounds = new Rect(i % 64, 1, 1, 1), Background = new Color(0, 0, 0, 1) });
            scene.PopLayer();
        }

        scene.Finish();
        Assert.AreEqual(2 * Pairs + 1, scene.Layers.Length);
        ReadOnlySpan<Quad> quads = scene.Quads;
        for (int i = 1; i < quads.Length; i++)
            Assert.IsTrue(quads[i - 1].Layer < quads[i].Layer, "sorted by layer");
        Assert.AreEqual(new Rect(0, 1, 1, 1), quads[0].Bounds, "the outer layer's quad, in layer 1, first");
    }
}
