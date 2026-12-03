using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class GlyphAtlasTests
{
    [TestMethod]
    public void ClosingTheWindowReleasesTheAtlasTextures()
    {
        var ui = Harness.Open(() => Text("abc"));
        TestRenderer renderer = ui.Renderer;
        Assert.AreEqual(1, renderer.LiveTextures);
        ui.Dispose();
        Assert.AreEqual(0, renderer.LiveTextures);
        Assert.IsTrue(ui.Window.IsDisposed);
    }
}
