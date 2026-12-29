using Fuju;
using Fuju.Imaging;
using Fuju.Platform;
using Fuju.Testing;
using Fuju.Theming;
using static Fuju.UI;
using TestImage = Fuju.Testing.Image;

namespace ImagesAndIcons.Tests;

[TestClass]
public sealed class ImagesTests
{
    private const string SquareSvg =
        "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='12' viewBox='0 0 24 12'>" +
        "<rect width='12' height='12' fill='#ff0000'/><rect x='12' width='12' height='12' fill='#0000ff'/></svg>";

    // Fuju.Testing's platform has no image decoder (a real platform's would be ImageIO or WIC); the C# PNG decoder
    // stands in for it, so these tests decode PNG files on every system.
    private static TestOptions Options(float scale = 1) => new() { ImageDecoder = new PngDecoder(), Scale = scale };

    /// <summary>Encodes an RGBA PNG in memory: left half red, right half blue.</summary>
    private static byte[] PngBytes(int width, int height)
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

        return Png.Encode(new TestImage(width, height, pixels));
    }

    private static void WritePng(string name, int width, int height) =>
        File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, name), PngBytes(width, height));

    private static void WriteSvg(string name) =>
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, name), SquareSvg);

    [TestCleanup]
    public void CleanUpWrittenFiles()
    {
        foreach (string name in new[] { "logo.png", "logo@2x.png", "banner.png", "loading.png", "logo.svg", "glyph.svg" })
        {
            string path = Path.Combine(AppContext.BaseDirectory, name);
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    private static ImageNode Loaded(UITest ui)
    {
        ImageNode image = ui.Find<ImageNode>();
        ui.RunUntil(() => image.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
        Assert.AreEqual(ImageLoadState.Loaded, image.LoadState, image.LoadError?.ToString());
        return image;
    }

    private static void CopyAnimation()
    {
        // tests/data/images/anim.png: an APNG of three whole frames, red 100 ms, green 200 ms, blue 300 ms, looping.
        string root = Fuju.Docs.Tests.Snippets.SnippetSync.FindRoot(AppContext.BaseDirectory);
        File.Copy(Path.Combine(root, "tests", "data", "images", "anim.png"), Path.Combine(AppContext.BaseDirectory, "loading.png"), overwrite: true);
    }

    [TestMethod]
    public void EveryExampleRuns()
    {
        WritePng("logo.png", 40, 20);
        WritePng("logo@2x.png", 100, 40);
        using (var ui = UITest.Mount(() => Column(Images.Logo()), Options(scale: 1)))
            Assert.AreEqual(new Size(40, 20), Loaded(ui).NaturalSize);
        using (var ui = UITest.Mount(() => Column(Images.Logo()), Options(scale: 2)))
            Assert.AreEqual(new Size(50, 20), Loaded(ui).NaturalSize);

        WritePng("banner.png", 200, 50);
        using (var ui = UITest.Mount(() => Column(Images.Banner(), Images.Thumbnail()).AlignItems(Align.Start), Options()))
            ui.RunUntil(() => ui.FindAll<ImageNode>().TrueForAll(i => i.LoadState == ImageLoadState.Loaded));

        _ = Images.FromFile();
        _ = Images.FromAddress();
        _ = Images.FromResource();
        byte[] png = PngBytes(8, 8);
        using (var ui = UITest.Mount(() => Column(Image(Images.FromMemory(png)), new Stamp(Images.FromMemory(png))), Options()))
            Assert.AreEqual(new Size(8, 8), Loaded(ui).NaturalSize);

        using (var ui = UITest.Mount(() => Column(Images.Avatar(ImageSource.File("missing.png"))), Options()))
        {
            ImageNode image = ui.Find<ImageNode>();
            ui.RunUntil(() => image.LoadState == ImageLoadState.Failed);
        }

        using (var ui = UITest.Mount(() => new Gallery(), Options()))
        {
            ui.Find<Gallery>().Selected = ImageSource.FromBytes(PngBytes(10, 10), "small");
            ui.RunUntil(() => ui.Find<ImageNode>().LoadState == ImageLoadState.Loaded);
        }

        ImageNode? fading = null;
        using (var ui = UITest.Mount(() => Column(fading = Images.FadingPhoto(ImageSource.FromBytes(PngBytes(10, 10)))), Options()))
        {
            ui.RunUntil(() => fading!.LoadState == ImageLoadState.Loaded);
            ui.RunAnimations();
            Assert.AreEqual(1f, fading!.GroupOpacity);
        }

        ImageSource next = ImageSource.FromBytes(PngBytes(64, 48), "next");
        var showing = new Signal<bool>(false);
        using (var ui = UITest.Mount(() => Column(Text("Current").TestId("current"), Show(() => showing.Value, () => Image(next).Width(320))), Options()))
        {
            ui.Await(Images.PreloadNext(next, ui.FindByTestId("current")));
            showing.Value = true;
            ui.RunUntilIdle();
        }

        CopyAnimation();
        using (var ui = UITest.Mount(() => Column(Images.Loading()).AlignItems(Align.Start), Options()))
        {
            Loaded(ui);
            ui.AdvanceTime(TimeSpan.FromMilliseconds(150));
        }

        var plays = new Signal<bool>(false);
        using (var ui = UITest.Mount(() => Images.Sticker(ImageSource.File("loading.png"), plays), Options()))
        {
            Assert.IsFalse(Loaded(ui).IsPlaying);
            plays.Value = true;
            ui.RunUntilIdle();
            Assert.IsTrue(ui.Find<ImageNode>().IsPlaying);
        }

        long capacityBefore = ImageCache.Capacity;
        try
        {
            Cache.Configure();
        }
        finally
        {
            ImageCache.Capacity = capacityBefore;
        }

        var sparkline = new Sparkline();
        using (var ui = UITest.Mount(() => Column(sparkline).AlignItems(Align.Stretch).Width(200)))
        {
            sparkline.Values = [9, 1, 9, 1, 9, 1];
            ui.SetThemeMode(ThemeMode.Dark);
            ui.RunAnimations();
        }

        WriteSvg("logo.svg");
        using (var ui = UITest.Mount(() => Column(Vectors.Logo()).AlignItems(Align.Start), new Size(200, 100), new TestOptions()))
            Assert.AreEqual(new Size(24, 12), Loaded(ui).NaturalSize);

        WriteSvg("glyph.svg");
        using (var ui = UITest.Mount(() => Column(Vectors.Glyph()).AlignItems(Align.Start).Foreground(Color.Rgb(0, 128, 0)), new TestOptions()))
            Loaded(ui);

        using (var ui = UITest.Mount(() => Column(Vectors.NotAnSvg()), Options()))
        {
            ImageNode image = ui.Find<ImageNode>();
            ui.RunUntil(() => image.LoadState == ImageLoadState.Failed);
            Assert.IsInstanceOfType<ImageDecodeException>(image.LoadError);
        }

        using (var ui = UITest.Mount(() => Column(Vectors.Row2()).AlignItems(Align.Start)))
            Assert.HasCount(2, ui.FindAll<IconNode>());

        using (var ui = UITest.Mount(() => Column(Vectors.Toolbar()).AlignItems(Align.Start)))
            Assert.IsNotEmpty(ui.FindAll<IconNode>());

        using (var ui = UITest.Mount(() => Column(Vectors.SavedIcon("Heart20Filled"), Vectors.SavedIcon("NoSuchIcon")).AlignItems(Align.Start)))
            Assert.HasCount(2, ui.FindAll<IconNode>());
        Assert.Contains("Add20Regular", Vectors.Regular20());

        using (var ui = UITest.Mount(() => Column(Vectors.Warning()).AlignItems(Align.Start)))
            ui.Find<IconNode>();
    }
}
