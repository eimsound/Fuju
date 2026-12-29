using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>The image node: stretch modes, alignment, mirroring, corners, animation.</summary>
[TestClass]
public sealed class ImageNodeTests
{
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

        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.AreEqual(1, node.FrameIndex);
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
        int delivered = ui.Window.FramesDelivered;
        ui.Window.Wait(TimeSpan.FromSeconds(5));
        ui.Pump();
        Assert.AreEqual(delivered, ui.Window.FramesDelivered, "a hidden image asks for no frames");

        // Shown again: it resumes at the timeline's position (5.7 s is 0.3 s into a 0.6 s cycle: frame 2).
        visible.Value = true;
        ui.Pump();
        Assert.IsTrue(node.IsAnimating);
        Assert.AreEqual(2, node.FrameIndex);
    }

    [TestMethod]
    public void AnAnimatedImageHeldKeepsItsFrameAndGoesOnFromIt()
    {
        var playing = new Signal<bool>(false);
        ImageNode? node = null;
        using var ui = Loaded(() => Column(node = Image(Animated("held")).Playing(() => playing.Value)));
        int delivered = ui.Window.FramesDelivered;
        ui.Window.Wait(TimeSpan.FromSeconds(5));
        ui.Pump();
        Assert.AreEqual(0, node!.FrameIndex, "the first frame until it plays");
        Assert.AreEqual(delivered, ui.Window.FramesDelivered, "a held image asks for no frames");

        playing.Value = true;
        ui.Pump();
        Assert.AreEqual(0, node.FrameIndex);
        ui.Window.Wait(TimeSpan.FromMilliseconds(100));
        ui.Pump();
        Assert.AreEqual(1, node.FrameIndex);

        playing.Value = false;
        ui.Pump();
        ui.Window.Wait(TimeSpan.FromSeconds(5));
        ui.Pump();
        Assert.AreEqual(1, node.FrameIndex, "held where it was");
        playing.Value = true;
        ui.Pump();
        Assert.AreEqual(1, node.FrameIndex);
        ui.Window.Wait(TimeSpan.FromMilliseconds(200));
        ui.Pump();
        Assert.AreEqual(2, node.FrameIndex, "and on from there");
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
    public void AClippedAnimationStopsReceivingFramesUntilItShowsAgain()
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
        int delivered = ui.Window.FramesDelivered;
        ui.Window.Wait(TimeSpan.FromSeconds(3));
        ui.Pump();
        Assert.AreEqual(delivered, ui.Window.FramesDelivered);

        offset.Value = 0;
        ui.Pump();
        Assert.IsTrue(node.IsAnimating, "resumed when it shows");
    }

    [TestMethod]
    public void ReplacingTheErrorContentOrThePlaceholderWhileItShowsShowsTheNewOne()
    {
        ImageNode node = null!;
        // The load is off the UI thread, and nothing waits for it: it fails only when the test says.
        using var fail = new ManualResetEventSlim();
        ImageSource source = ImageSource.FromStream(() => fail.Wait(TimeSpan.FromSeconds(30)) ? throw new IOException() : Stream.Null, "fails-when-told");
        using var ui = UITest.Mount(() => Column(node = Image(source)
            .Placeholder(() => Text("loading")).ErrorContent(_ => Text("first"))));
        Assert.AreEqual(ImageLoadState.Loading, node.LoadState);
        node.Placeholder(() => Text("still loading"));
        CollectionAssert.AreEqual(new[] { "still loading" }, ui.FindAll<TextNode>().ConvertAll(t => t.Content));

        fail.Set();
        ui.RunUntil(() => node.LoadState == ImageLoadState.Failed);
        Assert.IsNotNull(ui.FindByText("first"));
        node.ErrorContent(_ => Text("second"));
        ui.RunUntilIdle();
        CollectionAssert.AreEqual(new[] { "second" }, ui.FindAll<TextNode>().ConvertAll(t => t.Content));
    }
}
