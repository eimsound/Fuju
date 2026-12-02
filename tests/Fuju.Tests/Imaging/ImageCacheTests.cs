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
    public void WithNoCapacityAnImageStillShowsAndIsEvictedWhenNothingShowsIt()
    {
        ImageCache.Capacity = 0;
        var shown = new Signal<bool>(true);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => node = Image(Fake("zero", 20, 20)))));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(1, ImageCache.Count);

        shown.Value = false;
        ui.Pump();
        ImageCache.TrimForTest(); // As a second later: a rendition just decoded is spared for that long.
        Assert.AreEqual(0, ImageCache.Count);
        Assert.AreEqual(0, ImageCache.Size);
        Assert.AreEqual(0, ImageCache.EntryCount, "nothing is kept of the source either");
    }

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
    public void FailedAndEvictedSourcesAreForgotten()
    {
        ImageCache.Capacity = 0;
        var items = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(For(() => Enumerable.Range(0, items.Value), i => i,
            i => Image(ImageSource.FromBytes(i % 2 == 0 ? FakeImageDecoder.Encode(4, 4, Red) : [1, 2, 3])))));
        for (int round = 0; round < 3; round++)
        {
            items.Value = 6;
            try
            {
                ui.PumpUntil(() => ui.All<ImageNode>().TrueForAll(n => n.LoadState is ImageLoadState.Loaded or ImageLoadState.Failed), 3);
            }
            catch (TimeoutException)
            {
                Assert.Fail("round " + round + ": " + string.Join(", ", ui.All<ImageNode>().Select(n => n.LoadState + "/" + n.NeededPixels.Width + "/" + (n.LoadError?.GetType().Name ?? "-"))));
            }

            items.Value = 0;
            ui.Pump();
        }

        ImageCache.TrimForTest();
        Assert.AreEqual(0, ImageCache.EntryCount, "neither failed loads nor evicted keyless sources accumulate");
        Assert.AreEqual(0, ImageCache.Size);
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
    public void PlayingAnAnimatedImageAllocatesNothingPerFrame()
    {
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(ImageSource.FromBytes(
            FakeImageDecoder.Encode(8, 8, (100, Red), (100, new Color(0, 1, 0, 1)), (100, new Color(0, 0, 1, 1))), "anim"))));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);

        long bytes = 0;
        int frames = 0;
        for (int pass = 0; pass < 3; pass++)
        {
            int before = node!.FrameIndex;
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 30; i++)
            {
                ui.Window.Wait(TimeSpan.FromMilliseconds(100));
                ui.Platform.DrainPosted();
                ui.Window.Frame();
            }

            bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            frames = node.FrameIndex - before;
        }

        Assert.IsTrue(node!.IsAnimating);
        Assert.AreEqual(0, frames % 3, "the timeline advanced a whole number of cycles");
        Assert.AreEqual(0, bytes, "frames of a playing animation allocate nothing");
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
}
