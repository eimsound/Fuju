using Fuju.Imaging;

#if FUJU_NATIVE_IMAGE_DECODERS
namespace Fuju.Tests.Imaging;

/// <summary>
/// <see cref="NativeImageDecoder"/>, the Linux decoder (the C# PNG decoder and the Rust JPEG, WebP and GIF decoders
/// in Fuju's native library), tested on macOS against the corpus: the test project links the "images" variant of
/// the library there, which has the Linux decoders, so that Linux only links the same binding. (The Windows library
/// has no image decoders, so these tests are compiled on macOS only.)
/// </summary>
[TestClass]
public sealed class NativeImageDecoderTests
{
    private const int JpegTolerance = 4;

    private static readonly NativeImageDecoder Decoder = new();

    private static byte[] Load(string name) => PngTestSupport.Read(Path.Combine("images", name));

    private static (int R, int G, int B, int A) Pixel(DecodedImage image, int frame, int x, int y)
    {
        byte[] p = image.Frames[frame].Pixels;
        int i = (y * image.Width + x) * 4;
        return (p[i], p[i + 1], p[i + 2], p[i + 3]);
    }

    private static void Near(DecodedImage image, int frame, int x, int y, int r, int g, int b, int a, int tolerance)
    {
        (int R, int G, int B, int A) p = Pixel(image, frame, x, y);
        bool ok = Math.Abs(p.R - r) <= tolerance && Math.Abs(p.G - g) <= tolerance && Math.Abs(p.B - b) <= tolerance && Math.Abs(p.A - a) <= tolerance;
        Assert.IsTrue(ok, $"frame {frame} ({x}, {y}): expected ({r}, {g}, {b}, {a}) ±{tolerance}, got {p}");
    }

    [TestMethod]
    public void ReadInfoReportsTheUprightSizeOfEveryFormat()
    {
        Assert.AreEqual(new ImageInfo(64, 48, false), Decoder.ReadInfo(Load("quadrants.png")));
        Assert.AreEqual(new ImageInfo(64, 48, false), Decoder.ReadInfo(Load("quadrants.jpg")));
        Assert.AreEqual(new ImageInfo(32, 16, false), Decoder.ReadInfo(Load("orient-1.jpg")));
        Assert.AreEqual(new ImageInfo(16, 32, false), Decoder.ReadInfo(Load("orient-6.jpg")));
        Assert.AreEqual(new ImageInfo(16, 16, true), Decoder.ReadInfo(Load("anim.gif")));
        Assert.AreEqual(new ImageInfo(16, 16, true), Decoder.ReadInfo(Load("anim.png")));
        Assert.AreEqual(new ImageInfo(16, 16, true), Decoder.ReadInfo(Load("anim.webp")));
        Assert.AreEqual(new ImageInfo(64, 48, false), Decoder.ReadInfo(Load("still.webp")));
    }

    [TestMethod]
    public void JpegAndLosslessWebPDecodeToTheQuadrants()
    {
        DecodedImage jpeg = Decoder.Decode(Load("quadrants.jpg"), default, CancellationToken.None);
        Near(jpeg, 0, 8, 8, 255, 0, 0, 255, JpegTolerance);
        Near(jpeg, 0, 56, 8, 0, 255, 0, 255, JpegTolerance);
        Near(jpeg, 0, 8, 40, 0, 0, 255, 255, JpegTolerance);
        Near(jpeg, 0, 56, 40, 255, 255, 255, 255, JpegTolerance);

        DecodedImage webp = Decoder.Decode(Load("still.webp"), default, CancellationToken.None);
        Near(webp, 0, 8, 8, 255, 0, 0, 255, 0);
        Near(webp, 0, 56, 40, 128, 128, 128, 128, 0);
    }

    [TestMethod]
    public void EveryExifOrientationIsApplied()
    {
        // Stored: red left half, blue right half, a green 4 x 4 block at the stored top-left. Where the green block
        // and the red half end up in the upright image, for each orientation:
        (int GreenX, int GreenY, int RedX, int RedY)[] expected =
        [
            (1, 1, 8, 8),     // 1: as stored
            (30, 1, 24, 8),   // 2: mirrored horizontally
            (30, 14, 24, 8),  // 3: rotated 180
            (1, 14, 8, 8),    // 4: mirrored vertically
            (1, 1, 8, 8),     // 5: transposed (16 x 32): stored x becomes y
            (14, 1, 8, 8),    // 6: rotated 90 clockwise
            (14, 30, 8, 24),  // 7: transverse
            (1, 30, 8, 24),   // 8: rotated 90 counter-clockwise
        ];
        for (int o = 1; o <= 8; o++)
        {
            DecodedImage image = Decoder.Decode(Load($"orient-{o}.jpg"), default, CancellationToken.None);
            bool swapped = o >= 5;
            Assert.AreEqual(swapped ? 16 : 32, image.Width, $"orientation {o}");
            Assert.AreEqual(swapped ? 32 : 16, image.Height, $"orientation {o}");
            (int gx, int gy, int rx, int ry) = expected[o - 1];
            Near(image, 0, gx, gy, 0, 255, 0, 255, JpegTolerance + 8);
            Near(image, 0, rx, ry, 255, 0, 0, 255, JpegTolerance + 8);
        }
    }

    [TestMethod]
    public void GreyAndCmykJpegsBecomeRgb()
    {
        DecodedImage grey = Decoder.Decode(Load("gray.jpg"), default, CancellationToken.None);
        Near(grey, 0, 8, 8, 128, 128, 128, 255, 2);
        DecodedImage cmyk = Decoder.Decode(Load("cmyk.jpg"), default, CancellationToken.None);
        (int r, int g, int b, int a) = Pixel(cmyk, 0, 8, 8);
        Assert.IsTrue(r > 200 && g < 60 && b < 60 && a == 255, $"CMYK red comes out red, got ({r}, {g}, {b}, {a})");
    }

    [TestMethod]
    public void AProfileIsNotAppliedByTheRustDecoders()
    {
        // Documented: no colour management on this path; the stored values are taken as sRGB.
        DecodedImage p3 = Decoder.Decode(Load("p3.jpg"), default, CancellationToken.None);
        Near(p3, 0, 8, 8, 200, 100, 50, 255, JpegTolerance);
    }

    [TestMethod]
    public void AnimatedGifAndWebPReturnCompositedFramesWithTheirTiming()
    {
        foreach (string name in new[] { "anim.gif", "anim.webp", "anim.png" })
        {
            DecodedImage image = Decoder.Decode(Load(name), default, CancellationToken.None);
            Assert.AreEqual(3, image.Frames.Length, name);
            Assert.AreEqual(0, image.LoopCount, name + ": forever");
            CollectionAssert.AreEqual(new[] { 100, 200, 300 }, Array.ConvertAll(image.Frames, f => f.DurationMilliseconds), name);
            // ImageMagick's GIF palette holds the green as 254.
            Near(image, 0, 8, 8, 255, 0, 0, 255, 1);
            Near(image, 1, 2, 8, 0, 255, 0, 255, 1);
            Near(image, 2, 8, 8, 0, 0, 255, 255, 1);
        }

        // The GIF's second frame covers only the left half; the first frame shows through on the right.
        DecodedImage gif = Decoder.Decode(Load("anim.gif"), default, CancellationToken.None);
        Near(gif, 1, 13, 8, 255, 0, 0, 255, 0);
    }

    [TestMethod]
    public void DecodingAtACoveringSizeDownsamples()
    {
        DecodedImage jpeg = Decoder.Decode(Load("quadrants.jpg"), new PixelSize(16, 12), CancellationToken.None);
        Assert.AreEqual((16, 12, 64, 48), (jpeg.Width, jpeg.Height, jpeg.IntrinsicWidth, jpeg.IntrinsicHeight));
        Near(jpeg, 0, 2, 2, 255, 0, 0, 255, JpegTolerance);
        DecodedImage turned = Decoder.Decode(Load("orient-6.jpg"), new PixelSize(8, 16), CancellationToken.None);
        Assert.AreEqual((8, 16), (turned.Width, turned.Height), "the covering size is upright");
        DecodedImage gif = Decoder.Decode(Load("anim.gif"), new PixelSize(8, 8), CancellationToken.None);
        Assert.AreEqual((8, 8, 3), (gif.Width, gif.Height, gif.Frames.Length));
    }

    [TestMethod]
    public void DamagedOrUnknownDataThrowsTheDecodeException()
    {
        byte[][] bad =
        [
            [],
            [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12],
            Load("truncated.png"),
            Load("quadrants.jpg").AsSpan(0, 40).ToArray(),
            Load("anim.gif").AsSpan(0, 20).ToArray(),
            Load("still.webp").AsSpan(0, 30).ToArray(),
        ];
        foreach (byte[] data in bad)
        {
            Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(data, default, CancellationToken.None), $"{data.Length} bytes");
        }
    }
}
#endif
