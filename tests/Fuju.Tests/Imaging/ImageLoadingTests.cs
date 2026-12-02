using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>Loading, sizing, caching and cancellation of images on the fake platform, with the fake decoder.</summary>
[TestClass]
public sealed class ImageLoadingTests
{
    private static readonly Color Red = new(1, 0, 0, 1);
    private static readonly Color Blue = new(0, 0, 1, 1);

    private static ImageSource Fake(string key, int width, int height, Color? color = null) =>
        ImageSource.FromBytes(FakeImageDecoder.Encode(width, height, color ?? Red), key);

    private static PolySprite OnlySprite(Harness ui)
    {
        ReadOnlySpan<PolySprite> sprites = ui.Scene.PolySprites;
        Assert.AreEqual(1, sprites.Length, "one image sprite");
        return sprites[0];
    }

    [TestMethod]
    public void AnImageLoadsOffTheUIThreadAndTakesItsNaturalSize()
    {
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(Fake("a", 40, 20))));
        Assert.AreEqual(ImageLoadState.Loading, node!.LoadState);
        ui.PumpUntil(() => node.LoadState == ImageLoadState.Loaded);

        Assert.AreEqual(new Size(40, 20), node.NaturalSize);
        Assert.AreEqual(new Size(40, 20), node.Size);
        PolySprite sprite = OnlySprite(ui);
        Assert.AreEqual(new Rect(0, 0, 40, 20), sprite.Bounds);
        Assert.AreEqual(new Rect(0, 0, 40, 20), sprite.Source);
        Assert.AreEqual(1, ui.Platform.FakeDecoder!.DecodeCalls);
    }

    [TestMethod]
    public void AnImageIsDecodedAtTheSizeItIsShownNotTheSizeOfTheFile()
    {
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(Fake("big", 4000, 3000)).Width(100)), scale: 2);
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);

        // 100 x 75 logical pixels at scale 2: 200 x 150 device pixels, a twentieth of the file, rounded up to the next
        // quarter octave (0.0526 of the file), so that the displayed size can grow a little without another decode.
        Assert.AreEqual(new Size(100, 75), node!.Size);
        PixelSize asked = ui.Platform.FakeDecoder!.Requests[^1];
        Assert.AreEqual((211, 158), (asked.Width, asked.Height));
        Assert.AreEqual(211, node.ShownRendition!.Width);
        Assert.AreEqual(159, node.ShownRendition.Height, "the decoder covers the request");
        Assert.AreEqual(new Rect(0, 0, 200, 150), OnlySprite(ui).Bounds);
    }

    [TestMethod]
    public void GrowingBeyondTheDecodeDecodesAgainAndShrinkingDoesNot()
    {
        var width = new Signal<float>(100);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(Fake("grow", 4000, 3000)).Width(width)));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        Assert.AreEqual(1, decoder.DecodeCalls);
        int first = node!.ShownRendition!.Width;

        // Within the decode's margin (it is rounded up to a quarter octave): no new decode.
        width.Value = first - 1;
        ui.Pump();
        Assert.AreEqual(1, decoder.DecodeCalls);

        // Materially larger: decoded again; the old rendition shows until the new one is ready.
        width.Value = first * 1.5f;
        ui.Pump();
        ui.PumpUntil(() => node.ShownRendition!.Width >= first * 1.5f);
        Assert.AreEqual(2, decoder.DecodeCalls);

        // Smaller again: the larger rendition serves it.
        width.Value = 50;
        ui.Pump();
        Assert.AreEqual(2, decoder.DecodeCalls);
        Assert.IsGreaterThanOrEqualTo(first * 1.5f, node.ShownRendition!.Width);
    }

    [TestMethod]
    public void NodesShowingTheSameSourceShareOneDecode()
    {
        ImageSource source = Fake("shared", 30, 30);
        using var ui = Harness.Open(() => Column(Image(source), Image(Fake("shared", 30, 30)), Image(source)));
        ui.PumpUntil(() => ui.All<ImageNode>().TrueForAll(n => n.LoadState == ImageLoadState.Loaded));

        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        Assert.AreEqual(1, decoder.InfoCalls);
        Assert.AreEqual(1, decoder.DecodeCalls);
        List<ImageNode> nodes = ui.All<ImageNode>();
        Assert.AreSame(nodes[0].ShownRendition, nodes[1].ShownRendition);
        Assert.AreSame(nodes[0].ShownRendition, nodes[2].ShownRendition);
        Assert.AreEqual(3, nodes[0].ShownRendition!.References);
        Assert.AreEqual(1, ImageCache.Count);
    }

    [TestMethod]
    public void ACachedImageShowsInTheFirstFrameOfANewNode()
    {
        ImageSource source = Fake("again", 30, 30);
        var shown = new Signal<bool>(true);
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => Image(source))));
        ui.PumpUntil(() => ui.All<ImageNode>().Count == 1 && ui.One<ImageNode>().LoadState == ImageLoadState.Loaded);

        shown.Value = false;
        ui.Pump();
        Assert.AreEqual(0, ui.Scene.PolySprites.Length);
        Assert.AreEqual(1, ImageCache.Count, "kept, unused, within the capacity");

        shown.Value = true;
        ui.Settle();
        Assert.AreEqual(ImageLoadState.Loaded, ui.One<ImageNode>().LoadState);
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        Assert.AreEqual(1, ui.Platform.FakeDecoder!.DecodeCalls);
    }

    [TestMethod]
    public void RemovingTheComponentCancelsItsLoad()
    {
        var shown = new Signal<bool>(true);
        var gate = new ManualResetEventSlim(false);
        using var ui = Harness.Open(() => Column(Show(() => shown.Value, () => Image(Fake("slow", 50, 50)))));
        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        decoder.Gate = gate;
        decoder.WaitUntilWaiting(ui);

        shown.Value = false;
        ui.Pump();
        SpinWait.SpinUntil(() => Volatile.Read(ref decoder.Cancelled) == 1, TimeSpan.FromSeconds(10));
        Assert.AreEqual(1, Volatile.Read(ref decoder.Cancelled), "the decode saw its token cancelled");
        ui.Pump();
        Assert.AreEqual(0, ImageCache.Count);
        gate.Set();
    }

    [TestMethod]
    public void SharedWorkIsCancelledOnlyWhenEveryNodeWaitingForItIsGone()
    {
        var first = new Signal<bool>(true);
        var gate = new ManualResetEventSlim(false);
        ImageSource source = Fake("both", 50, 50);
        using var ui = Harness.Open(() => Column(Show(() => first.Value, () => Image(source)), Image(source)));
        FakeImageDecoder decoder = ui.Platform.FakeDecoder!;
        decoder.Gate = gate;
        decoder.WaitUntilWaiting(ui);
        // Both nodes have joined the decode: the second may reach it a few turns of the UI thread after the first.
        ImageEntry entry = ImageCache.Entry(source, 1);
        ui.PumpUntil(() => entry.WaitersForTest == 2);

        first.Value = false;
        ui.Pump();
        Thread.Yield();
        ui.Pump();
        Assert.AreEqual(0, Volatile.Read(ref decoder.Cancelled), "the other node still waits");

        gate.Set();
        ImageNode remaining = ui.One<ImageNode>();
        ui.PumpUntil(() => remaining.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(1, decoder.DecodeCalls, "decodes asked for " + string.Join(", ", decoder.Requests.Select(static r => r.Width + "x" + r.Height)));
    }

    [TestMethod]
    public void AChangedSourceCancelsTheRunningLoadAndShowsTheNewImage()
    {
        var which = new Signal<ImageSource?>(Fake("one", 20, 20, Red));
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(() => which.Value)));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);

        which.Value = Fake("two", 30, 10, Blue);
        ui.PumpUntil(() => node!.NaturalSize == new Size(30, 10) && node.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(new Size(30, 10), node!.Size);

        which.Value = null;
        ui.Pump();
        Assert.AreEqual(ImageLoadState.Empty, node.LoadState);
        Assert.AreEqual(0, ui.Scene.PolySprites.Length);
    }

    [TestMethod]
    public void AFailedLoadShowsTheErrorContentAndThePlaceholderShowsWhileLoading()
    {
        var gate = new ManualResetEventSlim(false);
        ImageNode? good = null, bad = null;
        using var ui = Harness.Open(() => Column(
            good = Image(Fake("good", 20, 20)).Placeholder(() => Text("loading")).Width(20),
            bad = Image(ImageSource.FromBytes(new byte[] { 1, 2, 3 }, "bad")).ErrorContent(e => Text("failed: " + e.GetType().Name))));
        ui.Platform.FakeDecoder!.Gate = gate;
        ui.PumpUntil(() => bad!.LoadState == ImageLoadState.Failed);

        Assert.IsInstanceOfType<ImageDecodeException>(bad!.LoadError);
        Assert.AreEqual("failed: ImageDecodeException", ((TextNode)bad.Children[0]).Content);
        Assert.AreEqual(ImageLoadState.Loading, good!.LoadState);
        Assert.AreEqual("loading", ((TextNode)good.Children[0]).Content);

        gate.Set();
        ui.PumpUntil(() => good.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(0, good.Children.Length, "the placeholder is gone");
    }

    [TestMethod]
    public void FilesHaveHighDpiVariants()
    {
        string dir = Directory.CreateTempSubdirectory("fuju-images").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "logo.png"), FakeImageDecoder.Encode(10, 10, Red));
            File.WriteAllBytes(Path.Combine(dir, "logo@2x.png"), FakeImageDecoder.Encode(20, 20, Blue));
            ImageNode? node = null;
            using (var ui = Harness.Open(() => Column(node = Image(Path.Combine(dir, "logo.png"))), scale: 2))
            {
                ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
                Assert.AreEqual(new Size(10, 10), node!.NaturalSize, "20 pixels at scale 2");
                Assert.AreEqual(20, node.ShownRendition!.Width);
            }

            ImageCache.Reset();
            using (var ui = Harness.Open(() => Column(node = Image(Path.Combine(dir, "logo.png"))), scale: 1))
            {
                ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
                Assert.AreEqual(new Size(10, 10), node!.NaturalSize);
                Assert.AreEqual(10, node.ShownRendition!.Width, "the plain file at scale 1");
            }

            // At scale 3 the largest variant below is read.
            ImageCache.Reset();
            using (var ui = Harness.Open(() => Column(node = Image(Path.Combine(dir, "logo.png"))), scale: 3))
            {
                ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
                Assert.AreEqual(new Size(10, 10), node!.NaturalSize);
                Assert.AreEqual(20, node.ShownRendition!.Width);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [TestMethod]
    public void StreamsAndResourcesAreSources()
    {
        ImageNode? fromStream = null, missing = null;
        using var ui = Harness.Open(() => Column(
            fromStream = Image(ImageSource.FromStream(() => new MemoryStream(FakeImageDecoder.Encode(12, 8, Red)), "stream")),
            missing = Image(ImageSource.FromResource(typeof(ImageLoadingTests).Assembly, "Fuju.Tests.missing.png"))));
        ui.PumpUntil(() => fromStream!.LoadState == ImageLoadState.Loaded && missing!.LoadState == ImageLoadState.Failed);
        Assert.AreEqual(new Size(12, 8), fromStream!.NaturalSize);
        Assert.IsInstanceOfType<FileNotFoundException>(missing!.LoadError);
    }

    [TestMethod]
    public void TheCacheEvictsUnusedRenditionsBeyondItsCapacityAndNeverOnesInUse()
    {
        var shown = new Signal<int>(0);
        using var ui = Harness.Open(() => Column(For(() => Enumerable.Range(0, shown.Value), i => i, i => Image(Fake("e" + i, 100, 100)))));
        shown.Value = 3;
        ui.PumpUntil(() => ui.All<ImageNode>().Count == 3 && ui.All<ImageNode>().TrueForAll(n => n.LoadState == ImageLoadState.Loaded));
        Assert.AreEqual(3, ImageCache.Count);
        Assert.AreEqual(3 * 100 * 100 * 4, ImageCache.Size);

        ImageCache.Capacity = 0;
        Assert.AreEqual(3, ImageCache.Count, "all in use");

        Bitmap firstBitmap = ui.All<ImageNode>()[0].ShownRendition!.Frames[0];
        shown.Value = 1;
        ui.Pump();
        ImageCache.TrimForTest(); // As a second later: renditions just decoded are spared for that long.
        Assert.AreEqual(1, ImageCache.Count);
        Assert.IsFalse(firstBitmap.IsDisposed, "the rendition still shown stays");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
    }

    [TestMethod]
    public void AnImageWithoutAPlatformDecoderFails()
    {
        ImageNode? node = null;
        var platform = new TestPlatform { ImageDecoder = null };
        WindowHost host = WindowHost.Open(platform, new Window("Test", new Size(100, 100), () => Column(node = Image(Fake("none", 5, 5)))));
        try
        {
            for (int i = 0; i < 200 && node!.LoadState != ImageLoadState.Failed; i++)
            {
                platform.DrainPosted();
                platform.Windows[0].Settle();
                platform.WaitForPost(TimeSpan.FromMilliseconds(50));
            }

            Assert.IsInstanceOfType<NotSupportedException>(node!.LoadError);
        }
        finally
        {
            platform.Windows[0].Close();
        }
    }

    [TestMethod]
    public void AnAsynchronousDecoderLoadsAndSupportsMonochromeAndCancellation()
    {
        var decoder = new AsyncFakeDecoder { InfoGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var color = new Color(1, 0, 0, 0.5f);
        ImageSource source = Fake("async-cancel-one", 32, 16, color);
        var which = new Signal<ImageSource?>(source);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(() => which.Value).Monochrome()), configure: p => p.ImageDecoder = decoder);
        ui.PumpUntil(() => Volatile.Read(ref decoder.ReadInfoAsyncCalls) == 1);
        Assert.AreEqual(ImageLoadState.Loading, node!.LoadState);

        // Cancel while ReadInfoAsync is pending and confirm recovery when requested again.
        which.Value = null;
        ui.Pump();
        SpinWait.SpinUntil(() => Volatile.Read(ref decoder.Cancelled) == 1, TimeSpan.FromSeconds(10));
        Assert.AreEqual(1, Volatile.Read(ref decoder.Cancelled));
        ui.PumpUntil(() => node.LoadState == ImageLoadState.Empty);

        decoder.InfoGate = null;
        which.Value = source;
        ui.PumpUntil(() => node.LoadState == ImageLoadState.Loaded);

        Assert.AreEqual(new Size(32, 16), node.NaturalSize);
        Assert.IsNotNull(node.ShownRendition);
        Assert.IsGreaterThanOrEqualTo(2, Volatile.Read(ref decoder.ReadInfoAsyncCalls));
        Assert.IsGreaterThanOrEqualTo(1, Volatile.Read(ref decoder.DecodeAsyncCalls));

        ReadOnlySpan<byte> pixels = node.ShownRendition!.Frames[0].Pixels;
        // Monochrome ToCoverage converts pixels to premultiplied white (a, a, a, a).
        byte a = pixels[3];
        Assert.IsGreaterThan((byte)0, a);
        Assert.AreEqual(a, pixels[0]);
        Assert.AreEqual(a, pixels[1]);
        Assert.AreEqual(a, pixels[2]);
    }

    private sealed class AsyncFakeDecoder : IImageDecoder
    {
        private readonly FakeImageDecoder _inner = new();
        public int ReadInfoAsyncCalls;
        public int DecodeAsyncCalls;
        public int Cancelled;
        public TaskCompletionSource? InfoGate;

        public bool IsAsynchronous => true;

        public ImageInfo ReadInfo(ReadOnlySpan<byte> data) =>
            throw new InvalidOperationException("Sync ReadInfo must not be called when IsAsynchronous is true.");

        public DecodedImage Decode(ReadOnlySpan<byte> data, PixelSize desiredSize, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Sync Decode must not be called when IsAsynchronous is true.");

        public async ValueTask<ImageInfo> ReadInfoAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref ReadInfoAsyncCalls);
            if (InfoGate is { } gate)
            {
                using CancellationTokenRegistration _ = cancellationToken.Register(() =>
                {
                    Interlocked.Increment(ref Cancelled);
                    gate.TrySetCanceled(cancellationToken);
                });
                await gate.Task.ConfigureAwait(false);
            }
            else
            {
                await Task.Yield();
            }

            cancellationToken.ThrowIfCancellationRequested();
            return _inner.ReadInfo(data.Span);
        }

        public async ValueTask<DecodedImage> DecodeAsync(ReadOnlyMemory<byte> data, PixelSize desiredSize, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref DecodeAsyncCalls);
            await Task.Yield();
            return _inner.Decode(data.Span, desiredSize, cancellationToken);
        }
    }
}
