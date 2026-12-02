using System.Globalization;
using Fuju.Testing;
using Gallery;
using Gallery.Pages;

namespace Gallery.Tests;

/// <summary>Behaviour of the media and layout pages: images, SVG, icons, paths, stacks, grid, wrap, scrolling, sizing, direction.</summary>
[TestClass]
public sealed class MediaLayoutTests
{
    private static (UITest Ui, AppState State) Open(string page)
    {
        (UITest ui, AppState state) = GalleryHarness.Mount();
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    /// <summary>The shell with an image decoder: Fuju's own (PNG in C#; JPEG, GIF and WebP through the native library).</summary>
    private static (UITest Ui, AppState State) OpenWithImages(string page)
    {
        AppState state = null!;
        UITest ui = UITest.Mount(() => new GalleryShell(state = GalleryHarness.NewState()), GalleryHarness.WindowSize, new TestOptions { ImageDecoder = GalleryHarness.ImageDecoder });
        GalleryHarness.Show(ui, state, page);
        return (ui, state);
    }

    /// <summary>Inconclusive when a load failed only because the test process cannot load Fuju's native library.</summary>
    private static void SkipWithoutNativeLibrary(ImageNode image)
    {
        if (GalleryHarness.ImageDecoder is null && image.LoadState == ImageLoadState.Failed)
            Assert.Inconclusive("No image decoder on this system's test platform (Windows decodes with WIC in the application).");
        if (image.LoadError is DllNotFoundException || image.LoadError?.InnerException is DllNotFoundException)
            Assert.Inconclusive("Fuju's native library is not linked into this test process (JPEG, GIF, WebP and SVG need it).");
        if (image.LoadError is EntryPointNotFoundException || image.LoadError?.InnerException is EntryPointNotFoundException)
            Assert.Inconclusive("This system's native library has no image decoders (Windows decodes with WIC in the application, which the test platform does not use).");
    }

    [TestMethod]
    public void TheImagesFromResourcesLoadAtTheirNaturalSizeAndTheExifOrientedJpegIsUpright()
    {
        (UITest ui, _) = OpenWithImages("images");
        using (ui)
        {
            ImageNode png = ui.FindAll<ImageNode>()[0];
            ImageNode jpeg = ui.FindAll<ImageNode>()[1];
            ui.RunUntil(() => png.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed && jpeg.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
            SkipWithoutNativeLibrary(png);
            Assert.AreEqual(ImageLoadState.Loaded, png.LoadState, png.LoadError?.Message);
            Assert.AreEqual(new Size(320, 200), png.NaturalSize);
            SkipWithoutNativeLibrary(jpeg);
            Assert.AreEqual(ImageLoadState.Loaded, jpeg.LoadState, jpeg.LoadError?.Message);
            Assert.AreEqual(new Size(320, 200), jpeg.NaturalSize, "The JPEG is stored on its side with EXIF orientation 6.");
        }
    }

    [TestMethod]
    public void AMissingImageShowsItsErrorContentAndTryingAgainLoadsAgain()
    {
        (UITest ui, _) = OpenWithImages("images");
        using (ui)
        {
            var missing = ui.FindByTestId<ImageNode>("images-missing");
            ui.RunUntil(() => missing.LoadState == ImageLoadState.Failed);
            Assert.IsNotNull(missing.LoadError);
            Assert.IsNotEmpty(ui.FindAllContainingText("Could not load"));
            ui.Click(ui.FindByText("Try again"));
            ui.RunUntil(() => missing.LoadState == ImageLoadState.Failed);
            Assert.IsNotEmpty(ui.FindAllContainingText("Could not load"));
        }
    }

    [TestMethod]
    public void TheSvgDocumentsRender()
    {
        (UITest ui, _) = Open("svg");
        using (ui)
        {
            // An image loads once it is laid out in view: each is scrolled to in turn.
            foreach (ImageNode each in ui.FindAll<ImageNode>())
            {
                GalleryHarness.Reveal(ui, each);
                ui.RunUntil(() => each.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
            }

            SkipWithoutNativeLibrary(ui.FindAll<ImageNode>()[0]);
            foreach (ImageNode image in ui.FindAll<ImageNode>())
                Assert.AreEqual(ImageLoadState.Loaded, image.LoadState, image.LoadError?.ToString());
            Assert.AreEqual(new Size(160, 96), ui.FindAll<ImageNode>()[1].NaturalSize);
        }
    }

    [TestMethod]
    public void TheIconBrowserListsEveryIconFiltersAndShowsTheChosenOne()
    {
        (UITest ui, _) = Open("icons");
        using (ui)
        {
            Assert.AreEqual(FluentIconCatalog.Count + " icons", ui.FindByTestId<TextNode>("icons-count").Content);
            Assert.IsGreaterThan(21800, FluentIconCatalog.Count);

            Scroller.BringIntoView(ui.FindByTestId("icons-browser"), ScrollAlignment.Start);
            ui.RunUntilIdle();
            ui.Type(ui.FindByTestId("icons-filter"), "mail 48 filled");
            ui.RunUntilIdle();
            int count = int.Parse(ui.FindByTestId<TextNode>("icons-count").Content.Split(' ')[0], CultureInfo.InvariantCulture);
            Assert.IsGreaterThan(0, count);
            Assert.IsLessThan(100, count);

            Node first = ui.FindAll(n => n.TestIdentifier is null && n is StackLayout && IsInside(n, ui.FindByTestId("icons-list")) && n.Children.Length == 1 && n.Children[0] is IconNode)[0];
            ui.Click(first);
            ui.RunUntilIdle();
            string name = ui.FindByTestId<TextNode>("icons-selected").Content;
            StringAssert.Contains(name, "Mail");
            StringAssert.Contains(name, "48Filled");
            Assert.IsNotEmpty(ui.FindAllContainingText("Icon(FluentIcons." + name + ")"));
        }
    }

    [TestMethod]
    public void IconNamesDescribeTheirSizeStyleAndLocale()
    {
        Assert.AreEqual("20 px, regular", IconsPage.Browser.Describe("Add20Regular"));
        Assert.AreEqual("16 px, regular, ko", IconsPage.Browser.Describe("TextBold16Regular_ko"));
        Assert.AreEqual("32 px, light", IconsPage.Browser.Describe("Mail32Light"));
        Assert.AreEqual("20 px, color", IconsPage.Browser.Describe("AddCircle20Color"));
    }

    [TestMethod]
    public void APreloadedPictureShowsAtOnceAndFadesInFromNothing()
    {
        if (GalleryHarness.ImageDecoder is null)
            Assert.Inconclusive("No image decoder on this system's test platform (Windows decodes with WIC in the application).");
        (UITest ui, _) = Open("images");
        using (ui)
        {
            ui.Click(ui.FindByTestId("images-preload-button"));
            ui.RunUntil(() => ui.FindByTestId<TextNode>("images-preload-status").Content == "Preloaded");
            ui.Click(ui.FindByTestId("images-show-button"));
            ui.RunUntilIdle();
            var picture = ui.FindByTestId<ImageNode>("images-preload-picture");
            Assert.AreEqual(ImageLoadState.Loaded, picture.LoadState, "it came from the cache, though it started at opacity 0");
        }
    }

    [TestMethod]
    public void TheChartIsRedrawnFromItsState()
    {
        (UITest ui, _) = Open("paths");
        using (ui)
        {
            var chart = ui.Find<PathsPage.Chart>();
            Node canvas = ui.FindByTestId("paths-chart-canvas");
            Scroller.BringIntoView(canvas);
            ui.RunUntilIdle();
            string before = PathsOf(ui.Scene);
            chart.Phase = 3;
            ui.RunUntilIdle();
            Assert.AreNotEqual(before, PathsOf(ui.Scene), "the series is drawn again from the new state");

            // The colours are tokens resolved when the canvas paints: a theme switch recolours it without a rebuild.
            string light = PathsOf(ui.Scene);
            ui.SetThemeMode(Fuju.Theming.ThemeMode.Dark);
            ui.RunAnimations();
            ui.RunUntilIdle();
            Assert.AreSame(chart, ui.Find<PathsPage.Chart>());
            Assert.AreNotEqual(light, PathsOf(ui.Scene));
        }
    }

    /// <summary>The scene's paths: where each is, its colour and its triangles.</summary>
    private static string PathsOf(Fuju.Graphics.Scene scene)
    {
        var text = new System.Text.StringBuilder();
        foreach (Fuju.Graphics.PathFill path in scene.PathFills)
            text.Append(CultureInfo.InvariantCulture, $"{path.Bounds.X},{path.Bounds.Y},{path.Bounds.Width},{path.Bounds.Height} {path.Color.R},{path.Color.G},{path.Color.B},{path.Color.A};");
        foreach (Fuju.Point point in scene.PathVertices)
            text.Append(CultureInfo.InvariantCulture, $"{point.X},{point.Y};");
        return text.ToString();
    }

    [TestMethod]
    public void TheScrollButtonsMoveTheScroller()
    {
        (UITest ui, _) = Open("scroll-view");
        using (ui)
        {
            ui.Click(ui.FindByText("Bottom, at once"));
            ui.RunUntilIdle();
            string text = ui.FindByTestId<TextNode>("scroll-offset").Content;
            string[] parts = text.Split(' ');
            Assert.AreEqual(parts[3], parts[1], text);
            Assert.AreNotEqual("0", parts[1]);
            ui.Click(ui.FindByText("Top"));
            ui.RunAnimations();
            StringAssert.StartsWith(ui.FindByTestId<TextNode>("scroll-offset").Content, "Offset 0 of");
        }
    }

    [TestMethod]
    public void ScrollingOverTheZoomBoxZooms()
    {
        (UITest ui, _) = Open("scroll-view");
        using (ui)
        {
            Node box = ui.FindByTestId("scroll-zoom");
            ui.Scroll(box, 0, -100);
            ui.RunUntilIdle();
            Assert.IsNotEmpty(ui.FindAllContainingText("Zoom 1.25"));
        }
    }

    [TestMethod]
    public void AnAspectRatioSetsTheHeightFromTheWidth()
    {
        (UITest ui, _) = Open("sizing");
        using (ui)
        {
            Node box = ui.FindByTestId("sizing-aspect-box");
            Assert.AreEqual(135, box.Bounds.Size.Height, 0.5);
            ui.Click(ui.FindByText("1:1"));
            ui.RunUntilIdle();
            Assert.AreEqual(240, box.Bounds.Size.Height, 0.5);
        }
    }

    [TestMethod]
    public void AStarColumnStaysWithinItsLimits()
    {
        (UITest ui, _) = Open("grid");
        using (ui)
        {
            var limits = ui.Find<GridPage.Limits>();
            Node limited = ui.FindByText("120 to 240").Parent!;
            limits.Width = 600;
            ui.RunUntilIdle();
            Assert.AreEqual(240, limited.Bounds.Size.Width, 0.5);
            limits.Width = 200;
            ui.RunUntilIdle();
            Assert.AreEqual(120, limited.Bounds.Size.Width, 0.5);
        }
    }

    [TestMethod]
    public void NarrowingTheTagsWrapsThemOntoMoreLines()
    {
        (UITest ui, _) = Open("wrap");
        using (ui)
        {
            var tags = ui.Find<WrapPage.Tags>();
            Node last = ui.FindAll<TextNode>().Find(t => t.Content == "Async" && IsInside(t, tags))!.Parent!;
            tags.Width = 640;
            ui.RunUntilIdle();
            float wide = UITest.BoundsOf(last).Y;
            tags.Width = 160;
            ui.RunUntilIdle();
            Assert.IsGreaterThan(wide + 40, UITest.BoundsOf(last).Y);
        }
    }

    [TestMethod]
    public void TheRightToLeftSampleIsTheMirrorOfTheLeftToRightOne()
    {
        (UITest ui, _) = Open("direction");
        using (ui)
        {
            List<TextNode> ends = ui.FindAll<TextNode>().FindAll(t => t.Content == "End");
            List<TextNode> titles = ui.FindAll<TextNode>().FindAll(t => t.Content == "Message");
            Assert.HasCount(2, ends);
            // Left to right: the title before the box; right to left: the box (at the end, the left) before the title.
            Assert.IsLessThan(UITest.BoundsOf(ends[0]).X, UITest.BoundsOf(titles[0]).X);
            Assert.IsGreaterThan(UITest.BoundsOf(ends[1]).X, UITest.BoundsOf(titles[1]).X);
        }
    }

    private static bool IsInside(Node node, Node ancestor)
    {
        for (Node? n = node; n is not null; n = n.Parent)
        {
            if (n == ancestor)
                return true;
        }

        return false;
    }
}
