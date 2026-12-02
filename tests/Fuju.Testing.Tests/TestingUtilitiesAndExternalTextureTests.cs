using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Testing;

namespace Fuju.Testing.Tests;

[TestClass]
public sealed class TestingUtilitiesAndExternalTextureTests
{
    [TestMethod]
    public void PngEncodeDecodeRoundTripsAndRejectsCorruptInputs()
    {
        byte[] bytes =
        [
            255, 0, 0, 255,
            0, 128, 0, 128,
            0, 0, 0, 0,
            64, 128, 192, 255,
        ];
        var source = new Image(2, 2, bytes);
        byte[] encoded = Png.Encode(source);
        Image decoded = Png.Decode(encoded);
        ImageComparison.AssertMatches(source, decoded, tolerance: 1);

        Assert.ThrowsExactly<InvalidDataException>(() => Png.Decode([]));
        Assert.ThrowsExactly<InvalidDataException>(() => Png.Decode("not a png"u8));

        // Corrupt a CRC byte inside the IHDR chunk.
        byte[] badCrc = (byte[])encoded.Clone();
        badCrc[30] ^= 0xFF;
        Assert.ThrowsExactly<InvalidDataException>(() => Png.Decode(badCrc));
    }

    [TestMethod]
    public void ImageComparisonReportsToleranceMetricsAndDimensionMismatch()
    {
        var expected = new Image(2, 2, new byte[16]);
        byte[] actualBytes = new byte[16];
        actualBytes[0] = 3; // (0, 0) differs by 3 in R
        actualBytes[8] = 1; // (0, 1) differs by 1 in R (within default tolerance 1)
        var actual = new Image(2, 2, actualBytes);

        ImageDifference withinZero = ImageComparison.Compare(expected, actual, tolerance: 0);
        Assert.IsTrue(withinZero.SizeMatches);
        Assert.AreEqual(3, withinZero.MaxDifference);
        Assert.AreEqual(2, withinZero.DifferentPixels);
        Assert.AreEqual((0, 0), (withinZero.FirstDifferenceX, withinZero.FirstDifferenceY));
        Assert.IsFalse(withinZero.IsWithin());

        ImageDifference withinOne = ImageComparison.Compare(expected, actual, tolerance: 1);
        Assert.AreEqual(1, withinOne.DifferentPixels);
        Assert.IsTrue(withinOne.IsWithin(allowedPixels: 1));
        Assert.ThrowsExactly<UITestException>(() => ImageComparison.AssertMatches(expected, actual, tolerance: 1));

        ImageDifference withinThree = ImageComparison.Compare(expected, actual, tolerance: 3);
        Assert.IsTrue(withinThree.IsWithin());

        var otherSize = new Image(3, 2, new byte[24]);
        ImageDifference mismatch = ImageComparison.Compare(expected, otherSize);
        Assert.IsFalse(mismatch.SizeMatches);
        Assert.ThrowsExactly<UITestException>(() => ImageComparison.AssertMatches(expected, otherSize));
    }

    [TestMethod]
    public void SoftwareRendererSupportsExternalTextureLifecycleAndRejectsUpdateTexture()
    {
        using var renderer = new SoftwareRenderer();
        Assert.AreEqual(NativeGraphicsApi.Software, renderer.NativeDevice.Api);
        Assert.IsTrue(renderer.SupportsExternalTexture(ExternalTextureKind.SoftwarePixels));
        Assert.IsFalse(renderer.SupportsExternalTexture(ExternalTextureKind.D3D11SharedHandle));

        var firstDesc = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, handle: 1, width: 4, height: 4, pixelFormat: ExternalTexturePixelFormat.Rgba8Premultiplied);
        TextureId id = renderer.ImportExternalTexture(in firstDesc);
        Assert.AreNotEqual(default, id);

        var replaceDesc = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, handle: 2, width: 6, height: 6, pixelFormat: ExternalTexturePixelFormat.Rgba8Unorm);
        renderer.ReplaceExternalTexture(id, in replaceDesc);

        Assert.ThrowsExactly<InvalidOperationException>(() => renderer.UpdateTexture(id, 0, 0, 1, 1, new byte[4]));

        renderer.DestroyTexture(id);
        TextureId reused = renderer.ImportExternalTexture(in firstDesc);
        Assert.AreEqual(id, reused, "freed external texture slots are reused");
    }

    [TestMethod]
    public void TestWindowDeduplicatesSafeAreaAndKeyboardInsetsNotifications()
    {
        using var platform = new TestPlatform();
        var events = new SafeAreaRecorder();
        var window = (TestWindow)platform.CreateWindow(new WindowOptions("Insets", new Size(320, 240)), events);

        window.SetSafeAreaInsets(new Edges(10, 20, 10, 0));
        window.SetSafeAreaInsets(new Edges(10, 20, 10, 0));
        Assert.AreEqual(1, events.SafeAreaChanges);
        Assert.AreEqual(new Edges(10, 20, 10, 0), window.SafeAreaInsets);

        window.SetKeyboardInsets(new Edges(0, 0, 0, 200));
        window.SetKeyboardInsets(new Edges(0, 0, 0, 200));
        Assert.AreEqual(2, events.SafeAreaChanges);
        Assert.AreEqual(new Edges(0, 0, 0, 200), window.KeyboardInsets);
        window.Close();
    }

    private sealed class SafeAreaRecorder : IWindowEvents
    {
        public int SafeAreaChanges { get; private set; }
        public void OnFrame(TimeSpan timestamp) { }
        public void OnResize(Size size, float scale) { }
        public void OnPointer(in PointerEvent pointerEvent) { }
        public void OnCloseRequested() { }
        public void OnClosed() { }
        public void OnSafeAreaChanged() => SafeAreaChanges++;
    }
}
