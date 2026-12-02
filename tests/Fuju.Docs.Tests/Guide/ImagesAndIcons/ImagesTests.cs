using Fuju;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Testing;
using static Fuju.UI;
using TestImage = Fuju.Testing.Image;

namespace ImagesAndIcons.Tests;

[TestClass]
public sealed class ImagesTests
{
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Blue = Color.Rgb(0, 0, 255);

    // Fuju.Testing's platform has no image decoder (a real platform's would be ImageIO or WIC); the C# PNG decoder
    // stands in for it, so these tests decode PNG files on every system.
    private static TestOptions Options(float scale = 1) => new() { ImageDecoder = new PngDecoder(), Scale = scale };

    /// <summary>Writes a PNG beside the test executable: left half red, right half blue.</summary>
    private static byte[] WritePng(string name, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                bool left = x < width / 2;
                pixels[i] = left ? (byte)255 : (byte)0;
                pixels[i + 2] = left ? (byte)0 : (byte)255;
                pixels[i + 3] = 255;
            }
        }

        string path = Path.Combine(AppContext.BaseDirectory, name);
        new TestImage(width, height, pixels).Save(path);
        return File.ReadAllBytes(path);
    }

    private static ImageNode Loaded(UITest ui)
    {
        ImageNode image = ui.Find<ImageNode>();
        ui.RunUntil(() => image.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
        Assert.AreEqual(ImageLoadState.Loaded, image.LoadState, image.LoadError?.ToString());
        return image;
    }

    [TestMethod]
    public void AFileIsShownAtItsNaturalSizeAndTheTwoTimesVariantOnAScaleTwoDisplay()
    {
        WritePng("logo.png", 40, 20);
        WritePng("logo@2x.png", 100, 40); // not twice logo.png, so the test sees which one is read

        using (var ui = UITest.Mount(() => Column(Images.Logo()), Options(scale: 1)))
        {
            ImageNode image = Loaded(ui);
            Assert.AreEqual(new Size(40, 20), image.NaturalSize);
        }

        using (var ui = UITest.Mount(() => Column(Images.Logo()), Options(scale: 2)))
        {
            ImageNode image = Loaded(ui);
            // 100 by 40 pixels read from logo@2x.png are 50 by 20 logical pixels.
            Assert.AreEqual(new Size(50, 20), image.NaturalSize);
        }
    }

    [TestMethod]
    public void AFixedSizeIsFilledAndAWidthAloneKeepsTheAspectRatio()
    {
        WritePng("banner.png", 200, 50);
        using var ui = UITest.Mount(() => Column(Images.Banner(), Images.Thumbnail()).AlignItems(Align.Start), Options());
        List<ImageNode> images = ui.FindAll<ImageNode>();
        ui.RunUntil(() => images.TrueForAll(i => i.LoadState == ImageLoadState.Loaded));

        Assert.AreEqual(Stretch.UniformToFill, images[0].StretchMode);
        Assert.AreEqual(new Size(320, 120), images[0].Bounds.Size);
        Assert.AreEqual(new Size(160, 40), images[1].Bounds.Size);
    }

    [TestMethod]
    public void SourcesAreValuesAndBytesLoad()
    {
        Assert.AreEqual(Images.FromFile(), ImageSource.File("images/photo.jpg"));
        Assert.AreEqual(Images.FromAddress(), Images.FromAddress());
        Assert.AreEqual(Images.FromResource(), Images.FromResource());

        byte[] png = WritePng("avatar.png", 8, 8);
        using var ui = UITest.Mount(() => Column(Image(Images.FromMemory(png))), Options());
        Assert.AreEqual(new Size(8, 8), Loaded(ui).NaturalSize);
    }

    [TestMethod]
    public void AnImageThatCannotBeLoadedShowsItsErrorContent()
    {
        using var ui = UITest.Mount(() => Column(Images.Avatar(ImageSource.File("missing.png"))), Options());
        ImageNode image = ui.Find<ImageNode>();
        ui.RunUntil(() => image.LoadState == ImageLoadState.Failed);

        Assert.IsNotNull(image.LoadError);
        Assert.AreEqual("No picture", ui.FindByTestId<TextNode>("avatar-error").Content);
    }

    [TestMethod]
    public void ThePlaceholderShowsWhileTheImageLoads()
    {
        byte[] png = WritePng("avatar-wait.png", 48, 48);
        // Kept from decoding: a hidden image is not laid out, so it reads only its header.
        using var ui = UITest.Mount(() => Column(Images.Avatar(ImageSource.FromBytes(png)).Visible(false)), Options());
        ImageNode image = ui.Find<ImageNode>();
        Assert.AreEqual(ImageLoadState.Loading, image.LoadState);
        Assert.HasCount(1, ui.FindAll<ProgressRingNode>());
    }

    [TestMethod]
    public void TheErrorContentGoesWhenTheImageLoads()
    {
        byte[] png = WritePng("avatar-ok.png", 48, 48);
        using var ui = UITest.Mount(() => Column(Images.Avatar(ImageSource.FromBytes(png))), Options());
        Loaded(ui);
        Assert.IsEmpty(ui.FindAllContainingText("No picture"));
        Assert.IsEmpty(ui.FindAll<ProgressRingNode>());
    }

    [TestMethod]
    public void ATrackedSourceChangesTheImage()
    {
        byte[] small = WritePng("small.png", 10, 10);
        byte[] large = WritePng("large.png", 30, 10);
        using var ui = UITest.Mount(() => new Gallery(), Options());
        var gallery = ui.Find<Gallery>();
        ImageNode image = ui.Find<ImageNode>();
        Assert.AreEqual(ImageLoadState.Empty, image.LoadState);

        gallery.Selected = ImageSource.FromBytes(small, "small");
        ui.RunUntil(() => image.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(new Size(10, 10), image.NaturalSize);

        gallery.Selected = ImageSource.FromBytes(large, "large");
        ui.RunUntil(() => image.NaturalSize == new Size(30, 10));
    }

    [TestMethod]
    public void AFadingImageFadesInOnceLoaded()
    {
        byte[] png = WritePng("fade.png", 10, 10);
        ImageNode? image = null;
        using var ui = UITest.Mount(() => Column(image = Images.FadingPhoto(ImageSource.FromBytes(png))), Options());
        ui.RunUntil(() => image!.LoadState == ImageLoadState.Loaded);
        Assert.AreNotEqual(Pixel.Of(Red), ui.Capture()[2, 5], "The image is still fading in.");

        Assert.AreNotEqual(TimeSpan.Zero, ui.RunAnimations());
        Assert.AreEqual(1f, image!.GroupOpacity);
        Assert.AreEqual(Pixel.Of(Red), ui.Capture()[2, 5]);
    }

    [TestMethod]
    public void APreloadedImageShowsWithoutWaiting()
    {
        byte[] png = WritePng("next.png", 64, 48);
        ImageSource next = ImageSource.FromBytes(png, "next");
        var showing = new Signal<bool>(false);
        ImageNode? image = null;
        using var ui = UITest.Mount(() => Column(Text("Current").TestId("current"), Show(() => showing.Value, () => image = Image(next).Width(320))), Options());
        ui.Await(Images.PreloadNext(next, ui.FindByTestId("current")));

        showing.Value = true;
        ui.RunUntilIdle();
        Assert.AreEqual(ImageLoadState.Loaded, image!.LoadState, "taken from the cache in the frame that shows it");
    }

    private static void CopyAnimation()
    {
        // tests/data/images/anim.png: an APNG of three whole frames, red 100 ms, green 200 ms, blue 300 ms, looping.
        string root = Fuju.Docs.Tests.Snippets.SnippetSync.FindRoot(AppContext.BaseDirectory);
        File.Copy(Path.Combine(root, "tests", "data", "images", "anim.png"), Path.Combine(AppContext.BaseDirectory, "loading.png"), overwrite: true);
    }

    [TestMethod]
    public void AnAnimatedImagePlaysItsFrames()
    {
        CopyAnimation();
        using var ui = UITest.Mount(() => Column(Images.Loading()).AlignItems(Align.Start), Options());
        Loaded(ui);
        Assert.AreEqual(Pixel.Of(Red), ui.Capture()[8, 8]);

        // Animated images wait on the window's frame clock, so the test's time moves them.
        ui.AdvanceTime(TimeSpan.FromMilliseconds(150));
        Assert.AreEqual(Pixel.Of(Color.Rgb(0, 255, 0)), ui.Capture()[8, 8]);
    }

    [TestMethod]
    public void WithReducedMotionAnAnimatedImageShowsItsFirstFrame()
    {
        CopyAnimation();
        var options = new TestOptions { ImageDecoder = new PngDecoder(), Appearance = new SystemAppearance(IsDark: false, ReducesMotion: true) };
        using var ui = UITest.Mount(() => Column(Images.Loading()).AlignItems(Align.Start), options);
        Loaded(ui);

        ui.AdvanceTime(TimeSpan.FromMilliseconds(250)); // past the first frame's 100 ms
        Assert.AreEqual(Pixel.Of(Red), ui.Capture()[8, 8]);
    }

    [TestMethod]
    public void AnImageIsNotMirroredInARightToLeftLayout()
    {
        WritePng("halves.png", 20, 10);
        using var ui = UITest.Mount(() => Column(Image("halves.png").Width(20)).AlignItems(Align.Start), new Size(40, 20), Options());
        ImageNode image = Loaded(ui);
        ui.Direction = LayoutDirection.RightToLeft;

        Rect bounds = UITest.BoundsOf(image);
        TestImage capture = ui.Capture();
        // The node moves to the right edge, but the image's left half is still red.
        Assert.AreEqual(Pixel.Of(Red), capture[(int)bounds.X + 2, 5]);
        Assert.AreEqual(Pixel.Of(Blue), capture[(int)bounds.Right - 2, 5]);
    }

    [TestMethod]
    public void TheCacheCapacityCanBeChanged()
    {
        long before = ImageCache.Capacity;
        try
        {
            Assert.AreEqual(128L * 1024 * 1024, before);
            Cache.Configure();
            Assert.AreEqual(64L * 1024 * 1024, ImageCache.Capacity);
        }
        finally
        {
            ImageCache.Capacity = before;
        }
    }
}
