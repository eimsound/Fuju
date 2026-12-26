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
    public void AHiddenImageReadsOnlyItsHeaderUntilShown()
    {
        var shown = new Signal<bool>(false);
        ImageNode image = null!;
        using var ui = Harness.Open(() => Column(image = Image(Fake("hidden", 40, 20)).Visible(shown)));
        ui.PumpUntil(() => image.NaturalSize == new Size(40, 20));
        Assert.AreEqual(0, ui.Platform.FakeDecoder!.DecodeCalls, "a hidden node takes no space and decodes nothing");

        shown.Value = true;
        ui.PumpUntil(() => image.LoadState == ImageLoadState.Loaded);
    }

    [TestMethod]
    public void AShownImageReusesItsPreloadedRendition()
    {
        ImageSource source = Fake("preload", 40, 20);
        var showing = new Signal<bool>(false);
        StackLayout anchor = null!;
        ImageNode image = null!;
        using var ui = Harness.Open(() => Column(anchor = Stack(), Show(() => showing.Value, () => image = Image(source))));

        Task preload = ImageCache.PreloadAsync(source, anchor);
        ui.PumpUntil(() => preload.IsCompleted);
        Assert.IsTrue(preload.IsCompletedSuccessfully);
        Assert.AreEqual(1, ui.Platform.FakeDecoder!.DecodeCalls);

        showing.Value = true;
        ui.PumpUntil(() => image.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(1, ui.Platform.FakeDecoder!.DecodeCalls, "the shown image came from the cache");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);

        Task again = ImageCache.PreloadAsync(source, anchor, new Size(20, 10));
        Assert.IsTrue(again.IsCompletedSuccessfully, "a size the cache covers already costs a lookup");
    }

    // A window outside App.Run leaves its caller's synchronization context installed. A load
    // started between frames must still finish on the window, even with no component scope.
    private sealed class CallerContext : SynchronizationContext
    {
        internal int Posts;
        internal Harness? Window;

        public override void Post(SendOrPostCallback callback, object? state)
        {
            Interlocked.Increment(ref Posts);
            Window!.Platform.Post(() => callback(state));
        }
    }

    [TestMethod]
    public void LoadingBetweenFramesKeepsTheCacheAndRepaintOnTheWindow()
    {
        var caller = new CallerContext();
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(caller);
        try
        {
            StackLayout anchor = null!;
            using var ui = Harness.Open(() => anchor = Stack());
            caller.Window = ui;
            using var handle = ImageCache.Load(Fake("between-frames", 40, 20), anchor);
            Task preload = ImageCache.PreloadAsync(Fake("between-preload", 20, 40), anchor);
            Assert.AreSame(caller, SynchronizationContext.Current);
            ui.PumpUntil(() => handle.IsLoaded && preload.IsCompleted);
            Assert.IsTrue(preload.IsCompletedSuccessfully);
            Assert.AreEqual(0, caller.Posts, "the caller need not pump its own context to show the image");
            Assert.AreSame(caller, SynchronizationContext.Current);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [TestMethod]
    public void AHandleHoldsItsImageRepaintsItsNodeAndGivesItBack()
    {
        ImageSource source = Fake("handle", 40, 20);
        ImageHandle? handle = null;
        int paints = 0;
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() => canvas = Canvas(ctx =>
        {
            paints++;
            if (handle?.Bitmap is { } bitmap)
                ctx.DrawImage(bitmap, new Rect(0, 0, 40, 20));
        }).Width(40).Height(20));

        using var held = handle = ImageCache.Load(source, canvas);
        Assert.IsNull(handle.Bitmap);
        int before = paints;
        ui.PumpUntil(() => handle.IsLoaded);
        ui.Pump();
        Assert.IsTrue(paints > before, "the node is repainted when the image is ready");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        Assert.AreEqual(40, handle.Bitmap!.Width);

        ImageCache.Clear();
        Assert.AreEqual(1, ImageCache.Count, "a held image is not evicted");
        Assert.IsFalse(handle.Bitmap.IsDisposed);

        handle.Dispose();
        Assert.IsNull(handle.Bitmap);
        ImageCache.Clear();
        Assert.AreEqual(0, ImageCache.Count, "a disposed handle gives its image back");
    }

    [TestMethod]
    public void AHandleDisposedWhileLoadingTakesNothingAndAFailedOneSaysWhy()
    {
        CanvasNode canvas = null!;
        using var ui = Harness.Open(() => canvas = Canvas(_ => { }).Width(10).Height(10));
        using var gate = new ManualResetEventSlim();
        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        decoder.Gate = gate;
        using ImageHandle early = ImageCache.Load(Fake("early", 8, 8), canvas);
        decoder.WaitUntilWaiting(ui);
        early.Dispose();
        ui.PumpUntil(() => Volatile.Read(ref decoder.Cancelled) == 1);
        Assert.IsNull(early.Bitmap);

        decoder.Gate = null;
        using ImageHandle bad = ImageCache.Load(ImageSource.FromBytes(new byte[] { 1, 2, 3 }, "bad"), canvas);
        ui.PumpUntil(() => bad.Error is not null);
        Assert.IsNull(bad.Bitmap);
    }
}
