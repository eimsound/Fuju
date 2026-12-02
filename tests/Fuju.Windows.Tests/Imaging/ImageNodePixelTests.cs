using Fuju.Windows.Imaging;
using Fuju.Windows.Tests.EndToEnd;
using Fuju.Windows.Tests.Support;
using Fuju.Imaging;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Imaging;

/// <summary>
/// The image node's stretch modes, alignment, mirroring, corner radius and recolouring of a raster image, decoded by WIC and drawn by
/// Direct3D 11, read back pixel by pixel at scales 1 and 2: a port of Fuju.Apple.Tests' test of the same name, with
/// the same expected values (so the two renderers agree within 1 per channel).
/// </summary>
/// <remarks>
/// The image is the corpus's <c>quadrants.png</c>: 64 x 48, red, green, blue and white at alpha 128 (top left, top
/// right, bottom left, bottom right), drawn over black, where the last quadrant shows as grey 128. Pixels are sampled
/// well inside each quadrant, where filtering leaves the colour exact.
/// </remarks>
[TestClass]
public sealed class ImageNodePixelTests
{
    private static readonly Rgba Black = new(0, 0, 0, 255);
    private static readonly Rgba Red = new(255, 0, 0, 255);
    private static readonly Rgba Green = new(0, 255, 0, 255);
    private static readonly Rgba Blue = new(0, 0, 255, 255);
    private static readonly Rgba Grey = new(128, 128, 128, 255);

    private static string Quadrants => Path.Combine(AppContext.BaseDirectory, "data", "images", "quadrants.png");

    [TestCleanup]
    public void Cleanup()
    {
        ImageCache.Clear(); // Public API only: the core's internals are not visible to this assembly.
    }

    /// <summary>Renders one image node, filling a window of the given size over black, and returns the pixels.</summary>
    private static Image Render(float scale, Size window, Func<ImageNode> image, LayoutDirection direction = LayoutDirection.LeftToRight)
    {
        using var platform = new OffscreenPlatform { Scale = scale, ImageDecoder = new WicDecoder() };
        ImageNode? node = null;
        WindowHost host = WindowHost.Open(platform, new Window("Image", window, () =>
            Column(node = image()).Background(new Color(0, 0, 0, 1)).Direction(direction)));
        try
        {
            platform.PumpUntil(() => node!.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
            Assert.AreEqual(ImageLoadState.Loaded, node!.LoadState, node.LoadError?.ToString());
            platform.PumpUntil(() => true);
            return platform.Windows[0].Image;
        }
        finally
        {
            platform.Windows[0].Close();
        }
    }

    private static void Expect(Image image, float scale, params (float X, float Y, Rgba Colour)[] samples)
    {
        foreach ((float x, float y, Rgba colour) in samples)
            image.AssertPixel((int)(x * scale), (int)(y * scale), colour, tolerance: 1, what: "scale " + scale);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void StretchNoneCentresTheNaturalSize(float scale)
    {
        Image image = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Stretch(Stretch.None).Width(100).Height(100));
        // 64 x 48 at (18, 26).
        Expect(image, scale, (34, 38, Red), (66, 38, Green), (34, 62, Blue), (66, 62, Grey), (5, 5, Black), (95, 95, Black), (50, 20, Black));
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void StretchFillFillsTheBox(float scale)
    {
        Image image = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Stretch(Stretch.Fill).Width(100).Height(100));
        Expect(image, scale, (2, 2, Red), (25, 25, Red), (75, 25, Green), (25, 75, Blue), (75, 75, Grey), (97, 97, Grey));
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void StretchUniformLetterboxes(float scale)
    {
        Image image = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Width(100).Height(100));
        // 100 x 75 at y 12.5.
        Expect(image, scale, (25, 31, Red), (75, 31, Green), (25, 68, Blue), (75, 68, Grey), (50, 5, Black), (50, 95, Black));
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void StretchUniformToFillCoversAndCropsByAlignment(float scale)
    {
        // 133.3 x 100 from the start: the red-green edge is at 66.7 instead of 50, and nothing is black.
        Image image = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Stretch(Stretch.UniformToFill).ImageAlignment(Align.Start, Align.Center).Width(100).Height(100));
        Expect(image, scale, (2, 2, Red), (60, 25, Red), (72, 25, Green), (60, 75, Blue), (97, 97, Grey));
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void StartAlignmentFollowsTheLayoutDirection(float scale)
    {
        // 150 x 50: the image is 66.7 x 50, at the start edge.
        Func<ImageNode> image = () => UI.Image(ImageSource.File(Quadrants)).ImageAlignment(Align.Start, Align.Center).Width(150).Height(50);
        Image ltr = Render(scale, new Size(150, 50), image);
        Expect(ltr, scale, (10, 10, Red), (55, 10, Green), (100, 25, Black), (140, 25, Black));
        Image rtl = Render(scale, new Size(150, 50), image, LayoutDirection.RightToLeft);
        Expect(rtl, scale, (10, 25, Black), (50, 25, Black), (94, 10, Red), (140, 10, Green), (140, 40, Grey));
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TheCornerRadiusRoundsTheImage(float scale)
    {
        Image filled = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Stretch(Stretch.Fill).Width(100).Height(100).CornerRadius(20));
        Expect(filled, scale, (1, 1, Black), (98, 98, Black), (20, 20, Red), (80, 80, Grey), (30, 1, Red));

        // Letterboxed: clipped to the node's rounded bounds, so the image's own corners (at y 12.5) stay square.
        Image letterboxed = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Width(100).Height(100).CornerRadius(20));
        Expect(letterboxed, scale, (1, 14, Red), (50, 5, Black), (25, 31, Red));
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void AMonochromeImageIsDrawnInTheInheritedForeground(float scale)
    {
        // Coverage only: the three opaque quadrants in the foreground, the half-transparent one at half its alpha.
        Image image = Render(scale, new Size(100, 100), () => UI.Image(ImageSource.File(Quadrants)).Stretch(Stretch.Fill).Monochrome().Width(100).Height(100).Foreground(new Color(0, 128 / 255f, 1, 1)));
        Expect(image, scale, (25, 25, new Rgba(0, 128, 255, 255)), (75, 25, new Rgba(0, 128, 255, 255)), (25, 75, new Rgba(0, 128, 255, 255)), (75, 75, new Rgba(0, 64, 128, 255)));
    }
}
