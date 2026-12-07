using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>The decoded-image cache at its limits: no capacity, cancelled shared work, the texture limit, forgetting.</summary>
[TestClass]
public sealed class ImageCacheTests
{
    private static readonly Color Red = new(1, 0, 0, 1);

    private static ImageSource Fake(string key, int width, int height) =>
        ImageSource.FromBytes(FakeImageDecoder.Encode(width, height, Red), key);

    [TestMethod]
    public void ASourceShownAgainWhileItsCancelledDecodeIsStillRunningLoads()
    {
        var shown = new Signal<bool>(true);
        var gate = new ManualResetEventSlim(false);
        ImageSource source = Fake("again", 40, 40);
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => Image(source))));
        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        decoder.Gate = gate;
        decoder.WaitUntilWaiting(ui);

        // Hidden and shown again before the cancelled decode has finished, as a recycled list item is.
        shown.Value = false;
        ui.Pump();
        shown.Value = true;
        ui.Pump();
        gate.Set();
        ui.PumpUntil(() => ui.All<ImageNode>().Count == 1 && ui.One<ImageNode>().LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(2, decoder.DecodeCalls, "the cancelled decode is not joined; a new one runs");
    }

    [TestMethod]
    public void NoRenditionIsLargerThanTheWindowsLargestTexture()
    {
        ImageNode? square = null, tall = null;
        using var ui = Harness.Open(() => Column(
            square = Image(Fake("square", 100, 100)).Stretch(Stretch.None),
            tall = Image(Fake("tall", 50, 300)).Stretch(Stretch.None)), maxTextureSize: 64);
        ui.PumpUntil(() => square!.LoadState == ImageLoadState.Loaded && tall!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual((64, 64), (square!.ShownRendition!.Width, square.ShownRendition.Height));
        Assert.IsLessThanOrEqualTo(64, tall!.ShownRendition!.Height);
        Assert.IsLessThanOrEqualTo(64, tall.ShownRendition.Width);
        Assert.AreEqual(2, ui.Scene.PolySprites.Length, "both drawn, at their natural size");
    }

    [TestMethod]
    public void EncodedBytesOfStreamsCountAgainstTheCapacityAndAreDropped()
    {
        byte[] data = FakeImageDecoder.Encode(10, 10, Red);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(ImageSource.FromStream(() => new MemoryStream(data), "s"))));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(10 * 10 * 4 + data.Length, ImageCache.Size, "the decoded pixels and the stream's bytes, kept for another size");

        ImageCache.Capacity = 10 * 10 * 4;
        Assert.AreEqual(10 * 10 * 4, ImageCache.Size, "over the capacity, the encoded bytes go first");
    }

    [TestMethod]
    public void ARenditionClearedBeforeItsNodeTookItIsLoadedAgain()
    {
        var gate = new ManualResetEventSlim(false);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(Fake("cleared", 30, 30))));
        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        decoder.Gate = gate;
        decoder.WaitUntilWaiting(ui);
        decoder.Gate = null;
        gate.Set();

        // The decode's result reaches the UI thread (posted work), but no frame has let the node take it yet.
        SpinWait.SpinUntil(() => ImageCache.Count == 1 || ui.Platform.PendingPosts > 0, TimeSpan.FromSeconds(10));
        for (int i = 0; i < 100 && ImageCache.Count == 0; i++)
        {
            ui.Platform.DrainPosted();
            ui.Platform.WaitForPost(TimeSpan.FromMilliseconds(20));
        }

        ui.Platform.DrainPosted();
        Assert.AreEqual(1, ImageCache.Count, "decoded and added");
        Assert.AreEqual(ImageLoadState.Loading, node!.LoadState, "not yet taken by the node");
        ImageCache.Clear();
        Assert.AreEqual(0, ImageCache.Count);

        ui.PumpUntil(() => node.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(2, decoder.DecodeCalls, "loaded again");
        Assert.IsFalse(node.ShownRendition!.IsEvicted);
    }

    [TestMethod]
    public void AReadStartedForAPlatformWithoutTheDecoderIsNotSharedWithOneThatHasIt()
    {
        // Two platforms in one application: the second's windows may have no decoder, or another one.
        using var ui = Harness.Open(() => Column());
        using var other = new Fuju.Testing.TestPlatform();
        ImageSource source = Fake("two platforms", 20, 20);

        Task<ImageLoad> without = ImageCache.LoadAsync(source, 1, new PixelSize(20, 20), false, 4096, other, CancellationToken.None);
        Task<ImageLoad> with = ImageCache.LoadAsync(source, 1, new PixelSize(20, 20), false, 4096, ui.Platform, CancellationToken.None);
        ui.PumpUntil(() => without.IsCompleted && with.IsCompleted);

        Assert.IsTrue(without.IsFaulted, "the platform without a decoder cannot decode it");
        Assert.IsTrue(with.IsCompletedSuccessfully, "the platform with one does");
        Assert.AreEqual((20, 20), (with.Result.Rendition!.Width, with.Result.Rendition.Height));
    }

    [TestMethod]
    public void ARenditionDecodedForALargerTextureLimitIsNotGivenToAWindowWithASmallerOne()
    {
        // A window painting into a sink beside one with a GPU renderer: their limits differ.
        using var ui = Harness.Open(() => Column());
        ImageSource source = Fake("limits", 100, 100);

        Task<ImageLoad> large = ImageCache.LoadAsync(source, 1, new PixelSize(100, 100), false, 4096, ui.Platform, CancellationToken.None);
        ui.PumpUntil(() => large.IsCompleted);
        Task<ImageLoad> small = ImageCache.LoadAsync(source, 1, new PixelSize(100, 100), false, 64, ui.Platform, CancellationToken.None);
        ui.PumpUntil(() => small.IsCompleted);

        Assert.AreEqual((100, 100), (large.Result.Rendition!.Width, large.Result.Rendition.Height));
        Assert.AreEqual((64, 64), (small.Result.Rendition!.Width, small.Result.Rendition.Height));
    }
}
