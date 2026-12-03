using System.Buffers.Binary;
using System.IO.Compression;
using Fuju.Apple.Imaging;
using Fuju.Imaging;

namespace Fuju.Apple.Tests.Imaging;

/// <summary>
/// <see cref="ImageIODecoder"/> against the corpus in <c>tests/data/images</c> (made by
/// <c>tools/images/make-corpus.sh</c>, which states every expected value). Lossless files are compared exactly;
/// JPEG within <see cref="JpegTolerance"/> per channel, sampled away from edges where the quantisation ringing is.
/// </summary>
[TestClass]
public sealed class ImageIODecoderTests
{
    /// <summary>Quality 95 to 100 JPEG of flat colours: the decoded values stay within this of the source.</summary>
    private const int JpegTolerance = 4;

    private static readonly ImageIODecoder Decoder = new();

    internal static byte[] Load(string name) => File.ReadAllBytes(Path.Combine(TestPaths.ImageDirectory, name));

    internal static (int R, int G, int B, int A) Pixel(DecodedImage image, int frame, int x, int y)
    {
        byte[] p = image.Frames[frame].Pixels;
        int i = (y * image.Width + x) * 4;
        return (p[i], p[i + 1], p[i + 2], p[i + 3]);
    }

    private static void Near((int R, int G, int B, int A) actual, int r, int g, int b, int a, int tolerance, string what)
    {
        bool ok = Math.Abs(actual.R - r) <= tolerance && Math.Abs(actual.G - g) <= tolerance &&
                  Math.Abs(actual.B - b) <= tolerance && Math.Abs(actual.A - a) <= tolerance;
        Assert.IsTrue(ok, $"{what}: expected ({r}, {g}, {b}, {a}) ±{tolerance}, got {actual}");
    }

    [TestMethod]
    public void PngDecodesExactlyAtFullSize()
    {
        DecodedImage image = Decoder.Decode(Load("quadrants.png"), default, CancellationToken.None);
        Assert.AreEqual(64, image.Width);
        Assert.AreEqual(48, image.Height);
        Assert.AreEqual(64, image.IntrinsicWidth);
        Assert.AreEqual(48, image.IntrinsicHeight);
        Assert.AreEqual(1, image.Frames.Length);
        Assert.AreEqual(0, image.Frames[0].DurationMilliseconds);
        for (int y = 0; y < 48; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                (int r, int g, int b, int a) = (x < 32, y < 24) switch
                {
                    (true, true) => (255, 0, 0, 255),
                    (false, true) => (0, 255, 0, 255),
                    (true, false) => (0, 0, 255, 255),
                    _ => (128, 128, 128, 128), // White at alpha 128, premultiplied.
                };
                Near(Pixel(image, 0, x, y), r, g, b, a, 0, $"({x}, {y})");
            }
        }
    }

    [TestMethod]
    public void ReadInfoReportsTheUprightSize()
    {
        Assert.AreEqual(new ImageInfo(64, 48, false), Decoder.ReadInfo(Load("quadrants.png")));
        Assert.AreEqual(new ImageInfo(32, 16, false), Decoder.ReadInfo(Load("orient-1.jpg")));
        Assert.AreEqual(new ImageInfo(16, 32, false), Decoder.ReadInfo(Load("orient-6.jpg")));
        Assert.AreEqual(new ImageInfo(16, 16, true), Decoder.ReadInfo(Load("anim.gif")));
        Assert.AreEqual(new ImageInfo(16, 16, true), Decoder.ReadInfo(Load("anim.png")));
        Assert.AreEqual(new ImageInfo(16, 16, true), Decoder.ReadInfo(Load("anim.webp")));
        Assert.AreEqual(new ImageInfo(64, 48, false), Decoder.ReadInfo(Load("still.webp")));
    }

    [TestMethod]
    public void DecodingAtACoveringSizeAveragesTheQuadrants()
    {
        DecodedImage image = Decoder.Decode(Load("quadrants.png"), new PixelSize(16, 12), CancellationToken.None);
        Assert.AreEqual(16, image.Width);
        Assert.AreEqual(12, image.Height);
        Assert.AreEqual(64, image.IntrinsicWidth);
        Assert.AreEqual(0.25f, image.Scale);
        // Inside each quadrant, away from the boundary where the filter mixes neighbours.
        Near(Pixel(image, 0, 2, 2), 255, 0, 0, 255, 2, "red");
        Near(Pixel(image, 0, 13, 2), 0, 255, 0, 255, 2, "green");
        Near(Pixel(image, 0, 2, 9), 0, 0, 255, 255, 2, "blue");
        Near(Pixel(image, 0, 13, 9), 128, 128, 128, 128, 2, "white at half alpha");
    }

    [TestMethod]
    public void TheResultCoversTheDesiredSizeInBothDimensions()
    {
        byte[] data = Load("quadrants.png");
        for (int w = 1; w <= 64; w += 3)
        {
            for (int h = 1; h <= 48; h += 5)
            {
                var desired = new PixelSize(w, h);
                PixelSize cover = ImagePixels.CoverSize(new PixelSize(64, 48), desired);
                DecodedImage image = Decoder.Decode(data, desired, CancellationToken.None);
                Assert.IsTrue(image.Width >= cover.Width && image.Height >= cover.Height,
                    $"desired {w} x {h}: cover {cover.Width} x {cover.Height}, got {image.Width} x {image.Height}");
                Assert.IsTrue(image.Width <= 64 && image.Height <= 48);
            }
        }
    }

    [TestMethod]
    public void JpegDecodesWithinTolerance()
    {
        DecodedImage image = Decoder.Decode(Load("quadrants.jpg"), default, CancellationToken.None);
        Assert.AreEqual(64, image.Width);
        Near(Pixel(image, 0, 8, 8), 255, 0, 0, 255, JpegTolerance, "red");
        Near(Pixel(image, 0, 56, 8), 0, 255, 0, 255, JpegTolerance, "green");
        Near(Pixel(image, 0, 8, 40), 0, 0, 255, 255, JpegTolerance, "blue");
        Near(Pixel(image, 0, 56, 40), 255, 255, 255, 255, JpegTolerance, "white");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    [DataRow(8)]
    public void OrientationIsApplied(int orientation)
    {
        // Stored: 32 x 16, red left half, blue right half, a green 4 x 4 block at the stored top-left corner.
        DecodedImage image = Decoder.Decode(Load($"orient-{orientation}.jpg"), default, CancellationToken.None);
        bool swap = orientation >= 5;
        Assert.AreEqual(swap ? 16 : 32, image.Width);
        Assert.AreEqual(swap ? 32 : 16, image.Height);

        // Where the stored point (x, y) is in the upright image: the inverse of the EXIF transform, as in ImagePixels.Orient.
        (int X, int Y) Upright(int x, int y) => orientation switch
        {
            1 => (x, y),
            2 => (31 - x, y),
            3 => (31 - x, 15 - y),
            4 => (x, 15 - y),
            5 => (y, x),
            6 => (15 - y, x),
            7 => (15 - y, 31 - x),
            _ => (y, 31 - x),
        };

        (int gx, int gy) = Upright(1, 1);
        Near(Pixel(image, 0, gx, gy), 0, 255, 0, 255, JpegTolerance * 2, "green corner");
        (int rx, int ry) = Upright(9, 10);
        Near(Pixel(image, 0, rx, ry), 255, 0, 0, 255, JpegTolerance * 2, "red half");
        (int bx, int by) = Upright(24, 8);
        Near(Pixel(image, 0, bx, by), 0, 0, 255, 255, JpegTolerance * 2, "blue half");
    }

    [TestMethod]
    public void OrientationIsAppliedWhenDecodingSmaller()
    {
        DecodedImage image = Decoder.Decode(Load("orient-6.jpg"), new PixelSize(8, 16), CancellationToken.None);
        Assert.AreEqual(8, image.Width);
        Assert.AreEqual(16, image.Height);
        Assert.AreEqual(16, image.IntrinsicWidth);
        Assert.AreEqual(32, image.IntrinsicHeight);
        Near(Pixel(image, 0, 4, 2), 255, 0, 0, 255, 8, "red half upright on top");
        Near(Pixel(image, 0, 4, 13), 0, 0, 255, 255, 8, "blue half upright below");
    }

    [TestMethod]
    public void DisplayP3IsConvertedToSrgb()
    {
        // Display P3 (200, 100, 50); in sRGB (215, 93, 31) by ImageMagick with the system's sRGB profile:
        // magick p3.jpg -profile '/System/Library/ColorSync/Profiles/sRGB Profile.icc' txt:
        DecodedImage image = Decoder.Decode(Load("p3.jpg"), default, CancellationToken.None);
        Near(Pixel(image, 0, 8, 8), 215, 93, 31, 255, 2, "P3 (200, 100, 50) in sRGB");
    }

    [TestMethod]
    public void GreyAndCmykAreConvertedToRgb()
    {
        DecodedImage gray = Decoder.Decode(Load("gray.jpg"), default, CancellationToken.None);
        Near(Pixel(gray, 0, 8, 8), 128, 128, 128, 255, 2, "grey 128");

        // CMYK (0, 255, 255, 0) through the Generic CMYK profile: a red, not exactly (255, 0, 0).
        DecodedImage cmyk = Decoder.Decode(Load("cmyk.jpg"), default, CancellationToken.None);
        (int r, int g, int b, int a) = Pixel(cmyk, 0, 8, 8);
        Assert.IsTrue(r > 200 && g < 80 && b < 80 && a == 255, $"CMYK red: {(r, g, b, a)}");
    }

    [TestMethod]
    public void LosslessWebPDecodesExactly()
    {
        DecodedImage image = Decoder.Decode(Load("still.webp"), default, CancellationToken.None);
        Near(Pixel(image, 0, 8, 8), 255, 0, 0, 255, 0, "red");
        Near(Pixel(image, 0, 56, 40), 128, 128, 128, 128, 0, "white at half alpha");
    }

    [TestMethod]
    [DataRow("anim.gif")]
    [DataRow("anim.png")]
    [DataRow("anim.webp")]
    public void AnimationsReturnCompositedFramesWithTheirDurations(string name)
    {
        DecodedImage image = Decoder.Decode(Load(name), default, CancellationToken.None);
        Assert.AreEqual(3, image.Frames.Length, name);
        Assert.IsTrue(image.IsAnimated);
        Assert.AreEqual(0, image.LoopCount, "loops forever");
        Assert.AreEqual(100, image.Frames[0].DurationMilliseconds);
        Assert.AreEqual(200, image.Frames[1].DurationMilliseconds);
        Assert.AreEqual(300, image.Frames[2].DurationMilliseconds);
        Near(Pixel(image, 0, 4, 8), 255, 0, 0, 255, 0, "frame 1");
        Near(Pixel(image, 1, 4, 8), 0, 255, 0, 255, 0, "frame 2, left");
        if (name == "anim.gif")
            Near(Pixel(image, 1, 12, 8), 255, 0, 0, 255, 0, "frame 2, right: frame 1 kept under the partial frame");
        else
            Near(Pixel(image, 1, 12, 8), 0, 255, 0, 255, 0, "frame 2, right");
        Near(Pixel(image, 2, 12, 8), 0, 0, 255, 255, 0, "frame 3");
    }

    [TestMethod]
    [DataRow("truncated.png")]
    [DataRow("empty")]
    [DataRow("random")]
    [DataRow("text")]
    public void BadDataThrowsImageDecodeException(string kind)
    {
        byte[] data = kind switch
        {
            "truncated.png" => Load(kind),
            "empty" => [],
            "random" => RandomBytes(4096),
            _ => "<svg xmlns='http://www.w3.org/2000/svg'/> not an image"u8.ToArray(),
        };
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(data, default, CancellationToken.None));
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.ReadInfo(data));
    }

    [TestMethod]
    public void EveryPrefixOfAFileFailsCleanlyOrDecodes()
    {
        foreach (string name in new[] { "quadrants.png", "quadrants.jpg", "anim.gif", "anim.webp" })
        {
            byte[] data = Load(name);
            for (int length = 0; length < data.Length; length += Math.Max(1, data.Length / 40))
            {
                try
                {
                    DecodedImage image = Decoder.Decode(data.AsSpan(0, length), default, CancellationToken.None);
                    Assert.IsTrue(image.Width > 0 && image.Frames.Length > 0);
                }
                catch (ImageDecodeException)
                {
                }
            }
        }
    }

    [TestMethod]
    public void CancellationStopsBetweenFrames()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsExactly<OperationCanceledException>(() => Decoder.Decode(Load("anim.gif"), default, source.Token));
    }

    [TestMethod]
    public void ConcurrentDecodesAgree()
    {
        byte[] png = Load("quadrants.png");
        byte[] gif = Load("anim.gif");
        byte[] expected = Decoder.Decode(png, new PixelSize(32, 24), CancellationToken.None).Frames[0].Pixels;
        Parallel.For(0, 64, i =>
        {
            if (i % 2 == 0)
                CollectionAssert.AreEqual(expected, Decoder.Decode(png, new PixelSize(32, 24), CancellationToken.None).Frames[0].Pixels);
            else
                Assert.AreEqual(3, Decoder.Decode(gif, default, CancellationToken.None).Frames.Length);
        });
    }

    [TestMethod]
    public void RepeatedDecodingDoesNotGrowMallocMemory()
    {
        byte[] jpeg = Load("quadrants.jpg");
        byte[] gif = Load("anim.gif");
        void Round()
        {
            for (int i = 0; i < 200; i++)
            {
                Decoder.Decode(jpeg, new PixelSize(32, 24), CancellationToken.None);
                Decoder.Decode(gif, default, CancellationToken.None);
                Decoder.ReadInfo(jpeg);
            }
        }

        Round();
        GC.Collect();
        long before = (long)Fuju.Apple.Tests.Typography.ProcessMemory.MallocInUse().Bytes;
        for (int i = 0; i < 5; i++)
            Round();
        GC.Collect();
        long growth = (long)Fuju.Apple.Tests.Typography.ProcessMemory.MallocInUse().Bytes - before;
        // 3,000 decodes: a leaked image source, CGImage or data object per decode would be well over this.
        Assert.IsTrue(growth < 4 << 20, $"malloc memory grew by {growth} bytes over 3,000 decodes");
    }

    [TestMethod]
    public void ThePlatformExposesTheDecoder()
    {
        using var platform = new ApplePlatform();
        Fuju.Platform.IPlatform contract = platform;
        IImageDecoder? first = contract.ImageDecoder;
        IImageDecoder? second = contract.ImageDecoder;
        Assert.IsInstanceOfType<ImageIODecoder>(first);
        Assert.AreSame(first, second);
    }

    [TestMethod]
    public void IsTruncatedDetectsIncompleteJpegAndGifAndToleratesTrailingPadding()
    {
        byte[] jpeg = Load("quadrants.jpg");
        Assert.IsFalse(ImageIODecoder.IsTruncated(jpeg));
        Assert.IsTrue(ImageIODecoder.IsTruncated(jpeg.AsSpan(0, jpeg.Length - 2)), "JPEG missing EOI marker");
        byte[] paddedJpeg = [.. jpeg, 0, 0, 0, 0];
        Assert.IsFalse(ImageIODecoder.IsTruncated(paddedJpeg), "JPEG allows trailing padding bytes after EOI");
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(jpeg[..^2], default, CancellationToken.None));

        byte[] gif = Load("anim.gif");
        Assert.IsFalse(ImageIODecoder.IsTruncated(gif));
        Assert.IsTrue(ImageIODecoder.IsTruncated(gif.AsSpan(0, gif.Length - 1)), "GIF missing 0x3B trailer");
        byte[] paddedGif = [.. gif, 0, 0];
        Assert.IsFalse(ImageIODecoder.IsTruncated(paddedGif), "GIF allows trailing NUL padding after trailer");
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(gif[..^1], default, CancellationToken.None));
    }

    [TestMethod]
    public void ImagesExceedingMaxPixelsAreRejected()
    {
        byte[] hugePng = BuildOversizedPngHeader(32768, 32768);
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.ReadInfo(hugePng));
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(hugePng, default, CancellationToken.None));
    }

    private static byte[] BuildOversizedPngHeader(int width, int height)
    {
        using var idat = new MemoryStream();
        using (var zlib = new ZLibStream(idat, CompressionLevel.Fastest, leaveOpen: true))
            zlib.WriteByte(0);

        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8;
        ihdr[9] = 6;
        WriteChunk(png, "IHDR"u8, ihdr);
        WriteChunk(png, "IDAT"u8, idat.ToArray());
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();

        static void WriteChunk(Stream s, ReadOnlySpan<byte> type, ReadOnlySpan<byte> payload)
        {
            Span<byte> len = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(len, (uint)payload.Length);
            s.Write(len);
            s.Write(type);
            s.Write(payload);
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in type)
                crc = CrcByte(crc, b);
            foreach (byte b in payload)
                crc = CrcByte(crc, b);
            BinaryPrimitives.WriteUInt32BigEndian(len, crc ^ 0xFFFFFFFFu);
            s.Write(len);
        }

        static uint CrcByte(uint crc, byte b)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            return crc;
        }
    }

    private static byte[] RandomBytes(int length)
    {
        var bytes = new byte[length];
        new Random(42).NextBytes(bytes);
        return bytes;
    }
}
