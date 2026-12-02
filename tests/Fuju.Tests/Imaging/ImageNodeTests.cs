using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>The image node: sizing, stretch modes, alignment, mirroring, corners, animation, retained paint and allocation.</summary>
[TestClass]
public sealed class ImageNodeTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Red = new(1, 0, 0, 1);

    private static ImageSource Fake(string key, int width, int height) =>
        ImageSource.FromBytes(FakeImageDecoder.Encode(width, height, Red), key);

    private static ImageSource Animated(string key) => ImageSource.FromBytes(
        FakeImageDecoder.Encode(8, 8, (100, new Color(1, 0, 0, 1)), (200, new Color(0, 1, 0, 1)), (300, new Color(0, 0, 1, 1))), key);

    private static Harness Loaded(Func<Node> content, float scale = 1)
    {
        var ui = Harness.Open(content, scale: scale);
        ui.PumpUntil(() => ui.All<ImageNode>().TrueForAll(n => n.LoadState == ImageLoadState.Loaded));
        return ui;
    }

    private static PolySprite Sprite(Harness ui)
    {
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        return ui.Scene.PolySprites[0];
    }

    // ---- Sizing ----

    [TestMethod]
    public void TheNaturalSizeIsScaledToFitAndToWhatTheConstraintsDemand()
    {
        var natural = new Size(40, 20);
        Assert.AreEqual(natural, ImageNode.Natural(natural, Constraints.Loose(new Size(float.PositiveInfinity, float.PositiveInfinity)), Stretch.Uniform));
        Assert.AreEqual(new Size(20, 10), ImageNode.Natural(natural, Constraints.Loose(new Size(20, 100)), Stretch.Uniform), "scaled down to fit");
        Assert.AreEqual(natural, ImageNode.Natural(natural, Constraints.Loose(new Size(400, 300)), Stretch.Uniform), "not enlarged by room alone");
        Assert.AreEqual(new Size(100, 50), ImageNode.Natural(natural, new Constraints(100, 100, 0, float.PositiveInfinity), Stretch.Uniform), "a demanded width gives the height of the aspect ratio");
        Assert.AreEqual(new Size(100, 20), ImageNode.Natural(natural, new Constraints(100, 100, 0, float.PositiveInfinity), Stretch.Fill), "Fill fills the constrained dimension on its own");
        Assert.AreEqual(natural, ImageNode.Natural(natural, Constraints.Tight(new Size(5, 5)), Stretch.None), "None keeps the natural size (constrained by the node)");
    }

    [TestMethod]
    public void AFixedWidthGivesTheHeightOfTheAspectRatioAndAStretchedColumnChildTheColumnsWidth()
    {
        using var ui = Loaded(() => Column(Image(Fake("w", 40, 20)).Width(100), Column(Image(Fake("s", 40, 20))).AlignItems(Align.Stretch).Width(200)));
        List<ImageNode> nodes = ui.All<ImageNode>();
        Assert.AreEqual(new Size(100, 50), nodes[0].Size);
        Assert.AreEqual(new Size(200, 100), nodes[1].Size);
    }

    // ---- Stretch, alignment, mirroring ----

    private static (Rect Bounds, Rect Source) Draw(Stretch stretch, Align x = Align.Center, Align y = Align.Center, bool rtl = false, float padding = 0)
    {
        ImageNode? node = null;
        using var ui = Loaded(() => Column(node = Image(Fake("m", 40, 20)).Stretch(stretch).ImageAlignment(x, y).Width(100).Height(100).Padding(padding))
            .Direction(rtl ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight));
        PolySprite sprite = Sprite(ui);
        Rect source = sprite.Source;
        Point at = node!.Position; // The column fills the window; mirrored, the node is at its right edge.
        sprite.Bounds = new Rect(sprite.Bounds.X - at.X, sprite.Bounds.Y - at.Y, sprite.Bounds.Width, sprite.Bounds.Height);
        Rect slot = ui.Host.Images!.Get(node!.ShownRendition!.Frames[0]).Source;
        return (sprite.Bounds, new Rect(source.X - slot.X, source.Y - slot.Y, source.Width, source.Height));
    }

    [TestMethod]
    public void EachStretchModePlacesTheImageAsItsDefinitionSays()
    {
        Assert.AreEqual((new Rect(30, 40, 40, 20), new Rect(0, 0, 40, 20)), Draw(Stretch.None));
        Assert.AreEqual((new Rect(0, 0, 100, 100), new Rect(0, 0, 40, 20)), Draw(Stretch.Fill));
        Assert.AreEqual((new Rect(0, 25, 100, 50), new Rect(0, 0, 40, 20)), Draw(Stretch.Uniform));
        // Covering: 200 x 100, the middle half of the image shows.
        Assert.AreEqual((new Rect(0, 0, 100, 100), new Rect(10, 0, 20, 20)), Draw(Stretch.UniformToFill));
    }

    [TestMethod]
    public void AlignmentPlacesAndCropsAndStartAndEndFollowTheDirection()
    {
        Assert.AreEqual(new Rect(0, 0, 40, 20), Draw(Stretch.None, Align.Start, Align.Start).Bounds);
        Assert.AreEqual(new Rect(60, 80, 40, 20), Draw(Stretch.None, Align.End, Align.End).Bounds);
        Assert.AreEqual(new Rect(60, 0, 40, 20), Draw(Stretch.None, Align.Start, Align.Start, rtl: true).Bounds, "start is the right edge, mirrored");
        Assert.AreEqual(new Rect(0, 50, 100, 50), Draw(Stretch.Uniform, Align.Start, Align.End).Bounds);
        // Covering, aligned to the start: the left half of the image shows; mirrored, the right half.
        Assert.AreEqual(new Rect(0, 0, 20, 20), Draw(Stretch.UniformToFill, Align.Start).Source);
        Assert.AreEqual(new Rect(20, 0, 20, 20), Draw(Stretch.UniformToFill, Align.Start, rtl: true).Source);
        // Padding is inside the node.
        Assert.AreEqual(new Rect(10, 30, 80, 40), Draw(Stretch.Uniform, padding: 10).Bounds);
    }

    [TestMethod]
    public void TheCornerRadiusRoundsAFilledImageAndClipsALetterboxedOne()
    {
        using var ui = Loaded(() => Column(
            Image(Fake("r", 40, 20)).Stretch(Stretch.UniformToFill).Width(100).Height(100).CornerRadius(8),
            Image(Fake("r", 40, 20)).Width(100).Height(100).CornerRadius(8)), scale: 2);
        ReadOnlySpan<PolySprite> sprites = ui.Scene.PolySprites;
        Assert.AreEqual(2, sprites.Length);
        Assert.AreEqual(new CornerRadii(16), sprites[0].CornerRadii, "the sprite itself is rounded");
        Assert.AreEqual(0u, sprites[0].Clip);
        Assert.AreEqual(default, sprites[1].CornerRadii);
        Assert.AreNotEqual(0u, sprites[1].Clip, "clipped to the node's rounded bounds");
    }

    // ---- Animation ----

    [TestMethod]
    public void AnAnimatedImagePlaysItsFramesByTimerAndStopsWhereNothingShowsIt()
    {
        var visible = new Signal<bool>(true);
        ImageNode? node = null;
        using var ui = Loaded(() => Column(node = Image(Animated("anim")).Visible(visible)));
        Assert.AreEqual(3, node!.ShownRendition!.Frames.Length);
        Assert.AreEqual(0, node.FrameIndex);
        Assert.IsTrue(node.IsAnimating);
        Assert.IsFalse(ui.Window.FramePending, "no frames between frame changes");

        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.AreEqual(1, node.FrameIndex);
        AssertShows(ui, node, 1);
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        ui.Pump();
        Assert.AreEqual(2, node.FrameIndex);
        ui.Window.Wait(TimeSpan.FromMilliseconds(300));
        ui.Pump();
        Assert.AreEqual(0, node.FrameIndex, "loops forever");

        // Hidden: the next frame change finds nothing painted and arms nothing.
        visible.Value = false;
        ui.Pump();
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.IsFalse(node.IsAnimating);
        int requests = ui.Window.FrameRequests;
        ui.Window.Wait(TimeSpan.FromSeconds(5));
        ui.Pump();
        Assert.AreEqual(requests, ui.Window.FrameRequests, "a hidden image asks for no frames");

        // Shown again: it resumes at the timeline's position (5.7 s is 0.3 s into a 0.6 s cycle: frame 2).
        visible.Value = true;
        ui.Pump();
        Assert.IsTrue(node.IsAnimating);
        Assert.AreEqual(2, node.FrameIndex);
    }

    /// <summary>Asserts that the node's sprite draws its animation bitmap, whose texture holds the frame's pixels.</summary>
    private static void AssertShows(Harness ui, ImageNode node, int frame, int sprite = 0)
    {
        PolySprite drawn = ui.Scene.PolySprites[sprite];
        Bitmap shown = node.AnimationBitmap!;
        (TextureId texture, Rect slot) = ui.Host.Images!.Get(shown);
        Assert.AreEqual((texture, slot), (drawn.Texture, drawn.Source), "the sprite draws the animation's one bitmap");
        Assert.AreSame(node.ShownRendition!.Frames[frame].PixelArray, shown.PixelArray, "showing frame " + frame);
        TextureContents contents = ui.Renderer.GetTexture(texture);
        int w = shown.Width, rowBytes = w * 4;
        for (int y = 0; y < shown.Height; y++)
        {
            ReadOnlySpan<byte> uploaded = contents.Pixels.AsSpan(((((int)slot.Y + y) * contents.Size.Width) + (int)slot.X) * 4, rowBytes);
            Assert.IsTrue(uploaded.SequenceEqual(shown.PixelArray.AsSpan(y * rowBytes, rowBytes)), "the texture holds frame " + frame + ", row " + y);
        }
    }

    [TestMethod]
    public void AnAnimatedImageUsesOneTextureWrittenAgainAtEachFrameAndTwoNodesKeepTheirOwnTimelines()
    {
        var second = new Signal<bool>(false);
        ImageNode? a = null, b = null;
        using var ui = Loaded(() => Column(a = Image(Animated("one-texture")), Show(() => second.Value, () => b = Image(Animated("one-texture")))));
        int textures = ui.Renderer.LiveTextures;
        PolySprite first = ui.Scene.PolySprites[0];
        int uploads = ui.Renderer.UploadCount;
        for (int i = 1; i <= 6; i++)
        {
            ui.Window.Wait(TimeSpan.FromMilliseconds(i % 3 == 1 ? 100 : i % 3 == 2 ? 200 : 300));
            ui.Pump();
            AssertShows(ui, a!, i % 3);
            Assert.AreEqual((first.Texture, first.Source), (ui.Scene.PolySprites[0].Texture, ui.Scene.PolySprites[0].Source), "the same texture and slot");
        }

        Assert.AreEqual(textures, ui.Renderer.LiveTextures, "no texture per frame");
        Assert.AreEqual(uploads + 6, ui.Renderer.UploadCount, "one upload per frame change");

        // A second node of the same image starts its own timeline: the two show different frames from one rendition.
        second.Value = true;
        ui.PumpUntil(() => b is { LoadState: ImageLoadState.Loaded });
        Assert.AreSame(a!.ShownRendition, b!.ShownRendition);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.AreEqual(1, a.FrameIndex);
        Assert.AreEqual(1, b.FrameIndex);
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        ui.Pump();
        Assert.AreEqual(2, a.FrameIndex);
        Assert.AreEqual(2, b.FrameIndex);
        second.Value = false;
        ui.Pump();
        second.Value = true; // A new node: frame 0 while the first is at 2.
        ui.PumpUntil(() => b is { LoadState: ImageLoadState.Loaded, IsAnimating: true });
        Assert.AreEqual(2, a.FrameIndex);
        Assert.AreEqual(0, b.FrameIndex);
        AssertShows(ui, a, 2, 0);
        AssertShows(ui, b, 0, 1);
    }

    [TestMethod]
    public void AnAnimatedImageClippedAwayAsksForNoFramesUntilItShowsAgain()
    {
        var offset = new Signal<float>(0);
        ImageNode? node = null;
        using var ui = Loaded(() => Column(Column(node = Image(Animated("clip")).Translate(() => new Point(0, offset.Value))).Height(20).Clip()));
        Assert.IsTrue(node!.IsAnimating);

        offset.Value = 50; // Entirely outside the clipping column.
        ui.Pump();
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.IsFalse(node.IsAnimating, "paused while clipped away");
        int requests = ui.Window.FrameRequests;
        ui.Window.Wait(TimeSpan.FromSeconds(3));
        ui.Pump();
        Assert.AreEqual(requests, ui.Window.FrameRequests);

        offset.Value = 0;
        ui.Pump();
        Assert.IsTrue(node.IsAnimating, "resumed when it shows");
    }

    [TestMethod]
    public void WithReducedMotionTheFirstFrameShows()
    {
        Fuju.Theming.AppTheme.ReducesMotion = true;
        try
        {
            ImageNode? node = null;
            using var ui = Loaded(() => Column(node = Image(Animated("still"))));
            ui.Window.Wait(TimeSpan.FromMilliseconds(150));
            ui.Pump();
            Assert.AreEqual(0, node!.FrameIndex);
            Assert.IsFalse(node.IsAnimating);
        }
        finally
        {
            Fuju.Theming.AppTheme.ReducesMotion = null;
        }
    }

    // ---- Retained paint and allocation ----

    [TestMethod]
    public void RetainedFramesWithImagesEqualAFullRepaint()
    {
        var hovered = new Signal<Color>(new Color(0, 0, 0, 1));
        using var ui = Loaded(() => Column(
            Image(Fake("a", 40, 20)).Stretch(Stretch.UniformToFill).Width(30).Height(30).CornerRadius(4),
            Image(Animated("b")),
            Column(Image(Fake("mono", 10, 10)).Monochrome()).Foreground(hovered),
            Text("label")));

        for (int step = 0; step < 6; step++)
        {
            int patched = ui.Host.PatchedFrames;
            if (step % 2 == 0)
                ui.Window.Wait(TimeSpan.FromMilliseconds(100 * (step / 2 + 1))); // To the end of the frame showing.
            else
                hovered.Value = new Color(step / 10f, 0, 0, 1);
            ui.Pump();
            Snapshot retained = Snapshot.Of(ui.Scene);
            Assert.IsTrue(ui.Host.PaintContext!.ReplayedNodes > 0 || ui.Host.PatchedFrames > patched,
                $"something was replayed or kept at step {step}: painted {ui.Host.PaintContext!.PaintedNodes}");
            ui.Host.InvalidatePaint();
            Assert.IsTrue(ui.Window.FrameAtSameTime());
            Snapshot.Of(ui.Scene).AssertSameAs(retained, "step " + step);
        }
    }

    [TestMethod]
    public void AFrameShowingLoadedImagesAllocatesNothing()
    {
        using var ui = Loaded(() => Column(
            Image(Fake("x", 400, 300)).Width(200),
            Image(Fake("y", 40, 20)).Stretch(Stretch.UniformToFill).Width(30).Height(30).CornerRadius(4),
            Image(Fake("mono", 10, 10)).Monochrome(),
            Image(Animated("z"))));

        // Full repaints (every node paints) and frames of the animation, each site warmed first.
        long bytes = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++)
            {
                ui.Host.InvalidatePaint();
                ui.Window.Frame();
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        TestContext.WriteLine($"full repaint with four images: {bytes / 50} bytes a frame");
        Assert.AreEqual(0, bytes);
    }

    /// <summary>What a scene draws, for comparing a retained frame with a full repaint.</summary>
    private sealed class Snapshot
    {
        private readonly PolySprite[] _sprites;
        private readonly Quad[] _quads;
        private readonly MonoSprite[] _glyphs;

        private Snapshot(Scene scene)
        {
            _sprites = scene.PolySprites.ToArray();
            _quads = scene.Quads.ToArray();
            _glyphs = scene.MonoSprites.ToArray();
        }

        public static Snapshot Of(Scene scene) => new(scene);

        public void AssertSameAs(Snapshot other, string what)
        {
            CollectionAssert.AreEqual(other._sprites, _sprites, what + ": image sprites");
            CollectionAssert.AreEqual(other._quads, _quads, what + ": quads");
            CollectionAssert.AreEqual(other._glyphs, _glyphs, what + ": glyphs");
        }
    }

    [TestMethod]
    public void AnImageIsNotMirroredInARightToLeftLayout()
    {
        const int width = 20, height = 10;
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

        byte[] png = Png.Encode(new Fuju.Testing.Image(width, height, pixels));
        using var ui = UITest.Mount(
            () => Column(Image(ImageSource.FromBytes(png, "halves")).Width(20)).AlignItems(Align.Start),
            new Size(40, 20),
            new TestOptions { ImageDecoder = new PngDecoder() });
        ImageNode image = ui.Find<ImageNode>();
        ui.RunUntil(() => image.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed);
        Assert.AreEqual(ImageLoadState.Loaded, image.LoadState, image.LoadError?.ToString());

        ui.Direction = LayoutDirection.RightToLeft;

        Rect bounds = UITest.BoundsOf(image);
        Fuju.Testing.Image capture = ui.Capture();
        Assert.AreEqual(Pixel.Of(Red), capture[(int)bounds.X + 2, 5]);
        Assert.AreEqual(Pixel.Of(new Color(0, 0, 1, 1)), capture[(int)bounds.Right - 2, 5]);
    }
}
