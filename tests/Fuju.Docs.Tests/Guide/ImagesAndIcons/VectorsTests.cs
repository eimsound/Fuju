using Fuju;
using Fuju.Imaging;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;
using TestImage = Fuju.Testing.Image;

namespace ImagesAndIcons.Tests;

[TestClass]
public sealed class VectorsTests
{
    private const string Square =
        "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='12' viewBox='0 0 24 12'>" +
        "<rect width='12' height='12' fill='#ff0000'/><rect x='12' width='12' height='12' fill='#0000ff'/></svg>";

    private static void WriteSvg(string name) =>
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, name), Square);

    private static ImageNode Settled(UITest ui)
    {
        ImageNode image = ui.Find<ImageNode>();
        ui.RunUntil(() => image.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
        return image;
    }

    /// <summary>
    /// SVG is drawn by resvg in Fuju's native library; a JIT test run loads it from libfuju_native next to the tests,
    /// which exists only when the library has been built (sh native/build.sh). Native AOT links it statically.
    /// </summary>
    private static void RequireNativeLibrary(ImageNode image)
    {
        if (image.LoadError is DllNotFoundException or EntryPointNotFoundException)
            Assert.Inconclusive("This test project does not link Fuju's native library, which draws SVG (" + image.LoadError.GetType().Name + ").");
    }

    [TestMethod]
    public void AnSvgDocumentIsDrawnAtItsSizeAndScaledToTheWidth()
    {
        WriteSvg("logo.svg");
        using var ui = UITest.Mount(() => Column(Vectors.Logo()).AlignItems(Align.Start), new Size(200, 100), new TestOptions());
        ImageNode image = Settled(ui);
        RequireNativeLibrary(image);
        Assert.AreEqual(ImageLoadState.Loaded, image.LoadState, image.LoadError?.ToString());
        Assert.AreEqual(new Size(24, 12), image.NaturalSize);
        Assert.AreEqual(new Size(120, 60), image.Bounds.Size);

        TestImage capture = ui.Capture();
        Assert.AreEqual(Pixel.Of(Color.Rgb(255, 0, 0)), capture[30, 30]);
        Assert.AreEqual(Pixel.Of(Color.Rgb(0, 0, 255)), capture[90, 30]);
    }

    [TestMethod]
    public void AMonochromeSvgTakesTheForeground()
    {
        WriteSvg("glyph.svg");
        Color green = Color.Rgb(0, 128, 0);
        using var ui = UITest.Mount(() => Column(Vectors.Glyph()).AlignItems(Align.Start).Foreground(green), new TestOptions());
        ImageNode image = Settled(ui);
        RequireNativeLibrary(image);
        Assert.AreEqual(ImageLoadState.Loaded, image.LoadState, image.LoadError?.ToString());
        Assert.AreEqual(Pixel.Of(green), ui.Capture()[4, 8]);
    }

    [TestMethod]
    public void AnSvgFileShownAsARasterSourceFails()
    {
        WriteSvg("logo.svg");
        // The PNG decoder stands in for a platform decoder: neither reads SVG.
        using var ui = UITest.Mount(() => Column(Vectors.NotAnSvg()), new TestOptions { ImageDecoder = new PngDecoder() });
        ImageNode image = Settled(ui);
        Assert.AreEqual(ImageLoadState.Failed, image.LoadState);
        Assert.IsInstanceOfType<ImageDecodeException>(image.LoadError);
    }

    [TestMethod]
    public void PathsHaveAViewBoxAndAMirroringFlag()
    {
        Assert.AreEqual(VectorPath.DefaultViewBox, Vectors.Check.ViewBox);
        Assert.AreEqual(new Rect(0, 0, 16, 16), Vectors.Check.ViewBox);
        Assert.IsFalse(Vectors.Check.MirroredWhenRightToLeft);
        Assert.AreEqual(new Rect(0, 0, 24, 24), Vectors.Next.ViewBox);
        Assert.IsTrue(Vectors.Next.MirroredWhenRightToLeft);

        using var ui = UITest.Mount(() => Column(Vectors.Row2()).AlignItems(Align.Start));
        List<IconNode> icons = ui.FindAll<IconNode>();
        Assert.AreEqual(new Size(IconNode.DefaultSize, IconNode.DefaultSize), icons[0].Bounds.Size);
        Assert.AreEqual(new Size(24, 24), icons[1].Bounds.Size);
    }

    [TestMethod]
    public void AMirroredPathPointsTheOtherWayInARightToLeftLayout()
    {
        using var ui = UITest.Mount(() => Column(Icon(Vectors.Next).Width(24).Height(24)).AlignItems(Align.Start), new Size(24, 24));
        // At mid-height the chevron covers x = 13 to 16 of its 24 units; mirrored, x = 8 to 11.
        TestImage ltr = ui.Capture();
        Pixel background = ltr[0, 0];
        Assert.AreNotEqual(background, ltr[15, 12]);
        Assert.AreEqual(background, ltr[9, 12]);

        ui.Direction = LayoutDirection.RightToLeft;
        TestImage rtl = ui.Capture();
        Assert.AreEqual(background, rtl[15, 12]);
        Assert.AreNotEqual(background, rtl[9, 12]);
    }

    [TestMethod]
    public void FluentIconsAreDrawnInTheirOwnSizeAndColour()
    {
        Assert.AreEqual(new Rect(0, 0, 20, 20), FluentIcons.Add20Regular.ViewBox);
        using var ui = UITest.Mount(() => Column(Vectors.Toolbar()).AlignItems(Align.Start));
        List<IconNode> icons = ui.FindAll<IconNode>();
        Assert.AreEqual(new Size(20, 20), icons[0].Bounds.Size);
        Assert.AreEqual(FluentIcons.Delete20Regular, icons[1].IconPath);
    }

    [TestMethod]
    public void TheCatalogueFindsIconsByNameAndListsThem()
    {
        using var ui = UITest.Mount(() => Column(Vectors.SavedIcon("Heart20Filled"), Vectors.SavedIcon("NoSuchIcon")).AlignItems(Align.Start));
        List<IconNode> icons = ui.FindAll<IconNode>();
        Assert.AreEqual(FluentIcons.Heart20Filled, icons[0].IconPath);
        Assert.AreEqual(FluentIcons.Question20Regular, icons[1].IconPath);

        List<string> regular20 = Vectors.Regular20();
        Assert.Contains("Add20Regular", regular20);
        Assert.IsGreaterThan(2000, regular20.Count);
    }

    [TestMethod]
    public void AnIconFollowsTheForegroundAroundIt()
    {
        using var ui = UITest.Mount(() => Column(Vectors.Warning()).AlignItems(Align.Start));
        Color caution = ui.Theme.Get(FluentColors.SystemFillColorCaution);
        IconNode icon = ui.Find<IconNode>();

        // Some pixel of the filled warning triangle is drawn in exactly the caution colour.
        TestImage capture = ui.Capture();
        Rect b = UITest.BoundsOf(icon);
        bool found = false;
        for (int y = (int)b.Y; y < (int)b.Bottom && !found; y++)
            for (int x = (int)b.X; x < (int)b.Right && !found; x++)
                found = capture[x, y] == Pixel.Of(caution);
        Assert.IsTrue(found, "The icon is drawn in the caution colour.");
    }
}
