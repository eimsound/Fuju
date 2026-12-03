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
}
#endif
