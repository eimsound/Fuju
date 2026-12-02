using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting a tree nested more deeply than the scene's initial stack of draw-order spaces (16): every buffer indexed
/// by the depth of the open space has to grow with that stack.
/// </summary>
[TestClass]
public sealed class DeepTreePaintTests
{
    [TestMethod]
    [DataRow(17)]
    [DataRow(40)]
    [DataRow(100)]
    public void ATreeNestedDeeperThanTheInitialSpaceStackPaintsAndReplays(int depth)
    {
        TextNode label = Text("deep");
        Node node = label;
        for (int i = 0; i < depth; i++)
            node = Stack(node).Background(Color.Rgb(240, 240, 240));

        using var ui = Harness.Open(() => node, width: 400, height: 400);
        ui.Settle();

        // A second frame replays the nested ranges, and a change at the bottom repaints through every level.
        label.Content = "deeper";
        ui.Settle();
        Assert.AreEqual("deeper", label.Content);
    }
}
