using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>SVG through resvg in Fuju's native library: sizing, recolouring, and the image node.</summary>
[TestClass]
public sealed class SvgTests
{
    private const string Square =
        """<svg xmlns="http://www.w3.org/2000/svg" width="20" height="10" viewBox="0 0 20 10"><rect x="0" y="0" width="10" height="10" fill="#ff0000"/><rect x="10" y="0" width="10" height="10" fill="#0000ff" fill-opacity="0.5"/></svg>""";

    [TestMethod]
    public void AnSvgImageIsRasterisedAtTheSizeAndScaleShownAndAgainWhenThatChanges()
    {
        var width = new Signal<float>(40);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(SvgSource.FromText(Square)).Width(width)), scale: 2);
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);

        Assert.AreEqual(new Size(20, 10), node!.NaturalSize);
        Assert.AreEqual(new Size(40, 20), node.Size);
        AssertSharp(ui, 80, 40);

        width.Value = 61;
        ui.PumpUntil(() => node.ShownRendition!.Width == 122);
        Assert.AreEqual(new Size(61, 30.5f), node.Size);
        AssertSharp(ui, 122, 61);

        // Smaller too: never a scaled bitmap.
        width.Value = 10;
        ui.PumpUntil(() => node.ShownRendition!.Width == 20);
        AssertSharp(ui, 20, 10);

        static void AssertSharp(Harness ui, int width, int height)
        {
            ReadOnlySpan<PolySprite> sprites = ui.Scene.PolySprites;
            Assert.AreEqual(1, sprites.Length);
            Assert.AreEqual(new Rect(0, 0, width, height), sprites[0].Bounds, "drawn at the device size");
            // The source is in the atlas page's texels: only its size says how large the raster is.
            Assert.AreEqual(new Size(width, height), sprites[0].Source.Size, "from a raster of exactly that size");
        }
    }

    [TestMethod]
    public void AMonochromeSvgFollowsTheInheritedForegroundWithoutRasterisingAgain()
    {
        var color = new Signal<Color>(new Color(0, 0.5f, 0, 1));
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(SvgSource.FromText(Square)).Monochrome()).Foreground(color));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(new Color(0, 0.5f, 0, 1), ui.Scene.PolySprites[0].Tint);
        ImageRendition rendition = node!.ShownRendition!;
        Assert.IsTrue(rendition.Monochrome);

        color.Value = new Color(1, 0, 1, 1);
        ui.Pump();
        Assert.AreEqual(new Color(1, 0, 1, 1), ui.Scene.PolySprites[0].Tint);
        Assert.AreSame(rendition, node.ShownRendition, "recoloured by the tint, not rasterised again");
    }
}
