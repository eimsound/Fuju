using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>Loading that does not wait for paint: an image at opacity 0, and preloading.</summary>
[TestClass]
public sealed class ImagePreloadTests
{
    private static readonly Color Red = new(1, 0, 0, 1);

    [TestCleanup]
    public void Cleanup() => ImageCache.Clear();

    private static ImageSource Fake(string key, int width, int height) =>
        ImageSource.FromBytes(FakeImageDecoder.Encode(width, height, Red), key);

    [TestMethod]
    public void AnImageAtOpacityZeroLoadsSoThatAFadeInCanStartFromNothing()
    {
        var opacity = new Signal<float>(0);
        ImageNode image = null!;
        using var ui = Harness.Open(() => Column(image = Image(Fake("fade", 40, 20)).Opacity(opacity)));
        ui.PumpUntil(() => image.LoadState == ImageLoadState.Loaded);
        Assert.IsNotNull(image.ShownRendition, "decoded although never painted");
        Assert.AreEqual(0, ui.Scene.PolySprites.Length, "and still not drawn");

        opacity.Value = 1;
        ui.Pump();
        Assert.AreEqual(1, ui.Scene.PolySprites.Length, "drawn in the first frame it shows");
    }

    [TestMethod]
    public void AHiddenImageReadsOnlyItsHeaderUntilShown()
    {
        var shown = new Signal<bool>(false);
        ImageNode image = null!;
        using var ui = Harness.Open(() => Column(image = Image(Fake("hidden", 40, 20)).Visible(shown)));
        ui.PumpUntil(() => ui.Platform.FakeDecoder!.InfoCalls > 0);
        ui.Pump();
        Assert.AreEqual(0, ui.Platform.FakeDecoder!.DecodeCalls, "a hidden node takes no space and decodes nothing");

        shown.Value = true;
        ui.PumpUntil(() => image.LoadState == ImageLoadState.Loaded);
    }

    [TestMethod]
    public void APreloadedImageShowsInTheFirstFrameWithoutAnotherDecode()
    {
        ImageSource source = Fake("preload", 40, 20);
        var showing = new Signal<bool>(false);
        StackLayout anchor = null!;
        ImageNode image = null!;
        using var ui = Harness.Open(() => Column(anchor = Stack(), Show(() => showing.Value, () => image = Image(source))));

        Task preload = ImageCache.PreloadAsync(source, anchor);
        ui.PumpUntil(() => preload.IsCompleted);
        Assert.IsTrue(preload.IsCompletedSuccessfully);
        int decodes = ui.Platform.FakeDecoder!.DecodeCalls;
        Assert.AreEqual(1, decodes);

        showing.Value = true;
        ui.PumpUntil(() => image.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(decodes, ui.Platform.FakeDecoder!.DecodeCalls, "the shown image came from the cache");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);

        Task again = ImageCache.PreloadAsync(source, anchor, new Size(20, 10));
        Assert.IsTrue(again.IsCompletedSuccessfully, "a size the cache covers already costs a lookup");
    }

    [TestMethod]
    public void PreloadingNeedsANodeInAWindowAndReportsAFailure()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => ImageCache.PreloadAsync(Fake("x", 4, 4), Stack()).GetAwaiter().GetResult());

        StackLayout anchor = null!;
        using var ui = Harness.Open(() => anchor = Stack());
        Task bad = ImageCache.PreloadAsync(ImageSource.FromBytes(new byte[] { 1, 2, 3 }, "broken"), anchor);
        ui.PumpUntil(() => bad.IsCompleted);
        Assert.IsTrue(bad.IsFaulted);
    }
}
