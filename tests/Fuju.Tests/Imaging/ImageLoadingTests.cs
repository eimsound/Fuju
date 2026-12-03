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
}
