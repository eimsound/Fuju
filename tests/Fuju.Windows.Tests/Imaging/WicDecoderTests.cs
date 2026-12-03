using System.Buffers.Binary;
using System.IO.Compression;
using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Windows.Imaging;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Imaging;

/// <summary>
/// The WIC decoder against the shared corpus (<c>tests/data/images/</c>, whose expected pixels are stated in
/// <c>tools/images/make-corpus.sh</c>). No window is needed: these run in session 0.
/// </summary>
[TestClass]
public sealed class WicDecoderTests
{
    private static readonly WicDecoder Decoder = new();

    public TestContext TestContext { get; set; } = null!;

    internal static byte[] Load(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "images", name));

    private static (int R, int G, int B, int A) At(DecodedImage image, int x, int y, int frame = 0)
    {
        int i = (y * image.Width + x) * 4;
        byte[] p = image.Frames[frame].Pixels;
        return (p[i], p[i + 1], p[i + 2], p[i + 3]);
    }

    private static void AssertNear((int R, int G, int B, int A) actual, (int R, int G, int B, int A) expected, int tolerance, string what)
    {
        bool ok = Math.Abs(actual.R - expected.R) <= tolerance && Math.Abs(actual.G - expected.G) <= tolerance &&
            Math.Abs(actual.B - expected.B) <= tolerance && Math.Abs(actual.A - expected.A) <= tolerance;
        Assert.IsTrue(ok, what + ": expected " + expected + " within " + tolerance + ", got " + actual);
    }

    [TestMethod]
    public void PngDecodesExactlyAndPremultiplied()
    {
        DecodedImage image = Decoder.Decode(Load("quadrants.png"), default, CancellationToken.None);
        Assert.AreEqual(64, image.Width);
        Assert.AreEqual(48, image.Height);
        Assert.AreEqual(64, image.IntrinsicWidth);
        Assert.HasCount(1, image.Frames);
        Assert.AreEqual(0, image.Frames[0].DurationMilliseconds);
        for (int y = 0; y < 48; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                (int, int, int, int) expected = (x < 32, y < 24) switch
                {
                    (true, true) => (255, 0, 0, 255),
                    (false, true) => (0, 255, 0, 255),
                    (true, false) => (0, 0, 255, 255),
                    _ => (128, 128, 128, 128),
                };
                AssertNear(At(image, x, y), expected, 0, "pixel " + x + "," + y);
            }
        }
    }

    [TestMethod]
    public void JpegDecodesWithinTolerance()
    {
        // Quality 95 without chroma subsampling: solid areas away from the edges are within 3.
        DecodedImage image = Decoder.Decode(Load("quadrants.jpg"), default, CancellationToken.None);
        AssertNear(At(image, 8, 8), (255, 0, 0, 255), 3, "red");
        AssertNear(At(image, 56, 8), (0, 255, 0, 255), 3, "green");
        AssertNear(At(image, 8, 40), (0, 0, 255, 255), 3, "blue");
        AssertNear(At(image, 56, 40), (255, 255, 255, 255), 3, "white");
    }

    [TestMethod]
    [DataRow(1, 32, 16, 0, 0, "left")]
    [DataRow(2, 32, 16, 31, 0, "right")]
    [DataRow(3, 32, 16, 31, 15, "right")]
    [DataRow(4, 32, 16, 0, 15, "left")]
    [DataRow(5, 16, 32, 0, 0, "top")]
    [DataRow(6, 16, 32, 15, 0, "top")]
    [DataRow(7, 16, 32, 15, 31, "bottom")]
    [DataRow(8, 16, 32, 0, 31, "bottom")]
    public void ExifOrientationIsApplied(int orientation, int width, int height, int greenX, int greenY, string redHalf)
    {
        // Stored: red left half, blue right half, a green 4 x 4 block at the stored top-left corner.
        byte[] data = Load("orient-" + orientation + ".jpg");
        ImageInfo info = Decoder.ReadInfo(data);
        Assert.AreEqual(width, info.Width, "info width");
        Assert.AreEqual(height, info.Height, "info height");
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.AreEqual(width, image.Width);
        Assert.AreEqual(height, image.Height);
        int gx = greenX == 0 ? 1 : greenX - 1, gy = greenY == 0 ? 1 : greenY - 1;
        AssertNear(At(image, gx, gy), (0, 255, 0, 255), 12, "green block");
        (int rx, int ry, int bx, int by) = redHalf switch
        {
            "left" => (8, 8, 24, 8),
            "right" => (24, 8, 8, 8),
            "top" => (8, 10, 8, 24),
            _ => (8, 24, 8, 10),
        };
        AssertNear(At(image, rx, ry), (255, 0, 0, 255), 12, "red half");
        AssertNear(At(image, bx, by), (0, 0, 255, 255), 12, "blue half");
    }

    [TestMethod]
    public void DisplayP3IsConvertedToSrgb()
    {
        // Display P3 (200, 100, 50) is sRGB (215, 93, 31): ImageMagick with ColorSync's sRGB profile on macOS,
        // `magick p3.jpg -profile "sRGB Profile.icc" txt:`. Another colour engine may differ by a step or two.
        DecodedImage image = Decoder.Decode(Load("p3.jpg"), default, CancellationToken.None);
        (int R, int G, int B, int A) pixel = At(image, 8, 8);
        TestContext.WriteLine("p3.jpg decodes to " + pixel);
        AssertNear(pixel, (215, 93, 31, 255), 3, "P3 converted to sRGB");
    }

    [TestMethod]
    public void GreyAndCmykJpegs()
    {
        AssertNear(At(Decoder.Decode(Load("gray.jpg"), default, CancellationToken.None), 8, 8), (128, 128, 128, 255), 2, "grey");
        (int R, int G, int B, int A) cmyk = At(Decoder.Decode(Load("cmyk.jpg"), default, CancellationToken.None), 8, 8);
        TestContext.WriteLine("cmyk.jpg decodes to " + cmyk);
        // Without a profile WIC converts CMYK through its default print profile: a printed red, (228, 50, 43),
        // not the naive (255, 0, 0).
        AssertNear(cmyk, (228, 50, 43, 255), 8, "CMYK (0, 255, 255, 0) is a printed red");
    }

    [TestMethod]
    public void DecodesAtTheCoveringSize()
    {
        byte[] data = Load("quadrants.png");
        DecodedImage small = Decoder.Decode(data, new PixelSize(16, 12), CancellationToken.None);
        Assert.AreEqual(16, small.Width);
        Assert.AreEqual(12, small.Height);
        Assert.AreEqual(64, small.IntrinsicWidth);
        Assert.AreEqual(48, small.IntrinsicHeight);
        AssertNear(At(small, 0, 0), (255, 0, 0, 255), 1, "red");
        AssertNear(At(small, 15, 0), (0, 255, 0, 255), 1, "green");
        AssertNear(At(small, 0, 11), (0, 0, 255, 255), 1, "blue");
        AssertNear(At(small, 15, 11), (128, 128, 128, 128), 1, "white at half alpha, premultiplied");
        AssertNear(At(small, 3, 3), (255, 0, 0, 255), 1, "inside red");

        // Only one dimension asked for: the other follows the aspect ratio. Never larger than the image.
        DecodedImage wide = Decoder.Decode(data, new PixelSize(32, 0), CancellationToken.None);
        Assert.AreEqual(32, wide.Width);
        Assert.AreEqual(24, wide.Height);
        DecodedImage large = Decoder.Decode(data, new PixelSize(1000, 1000), CancellationToken.None);
        Assert.AreEqual(64, large.Width);

        // Orientation: the requested size is upright.
        DecodedImage rotated = Decoder.Decode(Load("orient-6.jpg"), new PixelSize(8, 16), CancellationToken.None);
        Assert.AreEqual(8, rotated.Width);
        Assert.AreEqual(16, rotated.Height);
        Assert.AreEqual(16, rotated.IntrinsicWidth);
        Assert.AreEqual(32, rotated.IntrinsicHeight);
    }

    [TestMethod]
    public void AnimatedGifFramesAreComposited()
    {
        byte[] data = Load("anim.gif");
        Assert.IsTrue(Decoder.ReadInfo(data).IsAnimated);
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.AreEqual(16, image.Width);
        Assert.HasCount(3, image.Frames);
        Assert.AreEqual(0, image.LoopCount, "loops forever");
        Assert.AreEqual(100, image.Frames[0].DurationMilliseconds);
        Assert.AreEqual(200, image.Frames[1].DurationMilliseconds);
        Assert.AreEqual(300, image.Frames[2].DurationMilliseconds);
        AssertNear(At(image, 8, 8, 0), (255, 0, 0, 255), 0, "frame 1 red");
        AssertNear(At(image, 2, 8, 1), (0, 255, 0, 255), 0, "frame 2 green on the left");
        AssertNear(At(image, 13, 8, 1), (255, 0, 0, 255), 0, "frame 2 keeps frame 1 on the right");
        AssertNear(At(image, 8, 8, 2), (0, 0, 255, 255), 0, "frame 3 blue");

        DecodedImage small = Decoder.Decode(data, new PixelSize(4, 4), CancellationToken.None);
        Assert.AreEqual(4, small.Width);
        Assert.HasCount(3, small.Frames);
        AssertNear(At(small, 0, 0, 1), (0, 255, 0, 255), 0, "small frame 2 left");
        AssertNear(At(small, 3, 0, 1), (255, 0, 0, 255), 0, "small frame 2 right");
    }

    [TestMethod]
    public void ApngAndWebPAsWicGivesThem()
    {
        // WIC's PNG codec exposes one frame of an APNG (its default image, frame 1); WebP needs the system's WebP
        // codec, which may be absent, and exposes one frame. Either way the result is a still image or a clean failure.
        DecodedImage apng = Decoder.Decode(Load("anim.png"), default, CancellationToken.None);
        TestContext.WriteLine("anim.png: " + apng.Frames.Length + " frame(s)");
        AssertNear(At(apng, 8, 8), (255, 0, 0, 255), 0, "APNG's first frame");
        foreach (string name in new[] { "anim.webp", "still.webp" })
        {
            try
            {
                DecodedImage webp = Decoder.Decode(Load(name), default, CancellationToken.None);
                TestContext.WriteLine(name + ": " + webp.Width + " x " + webp.Height + ", " + webp.Frames.Length + " frame(s), first pixel " + At(webp, 0, 0));
                AssertNear(At(webp, 2, 2), (255, 0, 0, 255), 0, name + " first frame red");
            }
            catch (ImageDecodeException e)
            {
                TestContext.WriteLine(name + ": no WebP codec (" + e.Message + ")");
            }
        }
    }

    [TestMethod]
    public void DamagedOrUnknownDataThrowsImageDecodeException()
    {
        byte[] random = new byte[4096];
        new Random(7).NextBytes(random);
        byte[] jpegHead = Load("quadrants.jpg").AsSpan(0, 200).ToArray();
        foreach ((string name, byte[] data) in new[] { ("truncated.png", Load("truncated.png")), ("random", random), ("empty", Array.Empty<byte>()), ("cut jpeg", jpegHead) })
        {
            bool threw = false;
            try
            {
                Decoder.Decode(data, default, CancellationToken.None);
            }
            catch (ImageDecodeException)
            {
                threw = true;
            }

            bool threwInfo = false;
            try
            {
                Decoder.ReadInfo(data);
            }
            catch (ImageDecodeException)
            {
                threwInfo = true;
            }

            TestContext.WriteLine(name + ": Decode threw " + threw + ", ReadInfo threw " + threwInfo);
            // A cut JPEG may still have a readable header (ReadInfo succeeds); its decode must fail or show what is there.
            if (name != "cut jpeg")
            {
                Assert.IsTrue(threw, name + ": Decode");
                Assert.IsTrue(threwInfo, name + ": ReadInfo");
            }
        }
    }

    [TestMethod]
    public void CancellationIsObservedBeforeDecoding()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.ThrowsExactly<OperationCanceledException>(() => Decoder.Decode(Load("anim.gif"), default, source.Token));
    }

    [TestMethod]
    public void DecodesConcurrentlyOnThreadPoolThreads()
    {
        byte[] png = Load("quadrants.png");
        byte[] gif = Load("anim.gif");
        byte[] jpeg = Load("orient-6.jpg");
        var failures = 0;
        Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            DecodedImage image = (i % 3) switch
            {
                0 => Decoder.Decode(png, new PixelSize(32 + i % 32, 0), CancellationToken.None),
                1 => Decoder.Decode(gif, default, CancellationToken.None),
                _ => Decoder.Decode(jpeg, default, CancellationToken.None),
            };
            bool ok = (i % 3) switch
            {
                0 => image.Frames[0].Pixels[3] == 255 && image.Frames[0].Pixels[0] == 255,
                1 => image.Frames.Length == 3,
                _ => image.Width == 16 && image.Height == 32,
            };
            if (!ok)
                Interlocked.Increment(ref failures);
        });
        Assert.AreEqual(0, failures);
    }

    [TestMethod]
    public void PlatformExposesTheDecoder()
    {
        UiThread.Run(() =>
        {
            using var platform = new WindowsPlatform();
            Fuju.Platform.IPlatform contract = platform;
            IImageDecoder? first = contract.ImageDecoder;
            IImageDecoder? second = contract.ImageDecoder;
            Assert.IsInstanceOfType<WicDecoder>(first);
            Assert.AreSame(first, second);
        });
    }

    [TestMethod]
    public void DownscalingPremultipliesBeforeSamplingAndAvoidsColorBleed()
    {
        // 4x2 RGBA image: left half is opaque white (255,255,255,255), right half is transparent red (255,0,0,0).
        // When premultiplied before downscaling to 2x1:
        //   (0,0) = average of opaque white columns -> (255, 255, 255, 255)
        //   (1,0) = average of transparent red columns -> (0, 0, 0, 0)
        // Checking a 4x4 checkerboard [white, transparentRed, white, transparentRed] reduced to 2x2:
        // without premultiply, transparent R=255 would pull red higher than green/blue.
        byte[] rgba = new byte[4 * 4 * 4];
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
            {
                int i = (y * 4 + x) * 4;
                bool opaque = (x & 1) == 0;
                rgba[i] = 255;
                rgba[i + 1] = opaque ? (byte)255 : (byte)0;
                rgba[i + 2] = opaque ? (byte)255 : (byte)0;
                rgba[i + 3] = opaque ? (byte)255 : (byte)0;
            }
        }

        byte[] png = EncodeRgbaPng(4, 4, rgba);
        DecodedImage scaled = Decoder.Decode(png, new PixelSize(2, 2), CancellationToken.None);
        Assert.AreEqual(2, scaled.Width);
        Assert.AreEqual(2, scaled.Height);
        for (int y = 0; y < 2; y++)
        {
            for (int x = 0; x < 2; x++)
            {
                (int r, int g, int b, int a) = At(scaled, x, y);
                Assert.AreEqual(g, r, 4, $"premultiplied scale should not bleed red at ({x},{y})");
                Assert.AreEqual(b, r, 4, $"channels stay neutral at ({x},{y})");
                Assert.IsLessThanOrEqualTo(a + 2, r, $"output remains premultiplied at ({x},{y})");
            }
        }
    }

    [TestMethod]
    public void AnimatedGifCompositesDisposalRestoreToBackgroundAndRestoreToPrevious()
    {
        byte[] gif = BuildDisposalTestGif();
        Assert.IsTrue(Decoder.ReadInfo(gif).IsAnimated);
        DecodedImage image = Decoder.Decode(gif, default, CancellationToken.None);
        Assert.AreEqual(4, image.Width);
        Assert.AreEqual(4, image.Height);
        Assert.HasCount(3, image.Frames);

        // Frame 0 (4x4 red, Disposal=2): visible frame 0 is solid red.
        AssertNear(At(image, 0, 0, 0), (255, 0, 0, 255), 0, "frame 0 is red");

        // Frame 1 (2x2 green at (0,0), Disposal=3): Frame 0 restored canvas to background (transparent), so (3,3) is transparent.
        AssertNear(At(image, 0, 0, 1), (0, 255, 0, 255), 0, "frame 1 green top-left");
        AssertNear(At(image, 3, 3, 1), (0, 0, 0, 0), 0, "frame 0 disposal=2 cleared background");

        // Frame 2 (2x2 blue at (2,2), Disposal=1): Frame 1 disposal=3 restored canvas to state before frame 1 (transparent), so (0,0) is transparent again.
        AssertNear(At(image, 0, 0, 2), (0, 0, 0, 0), 0, "frame 1 disposal=3 restored transparent previous state");
        AssertNear(At(image, 2, 2, 2), (0, 0, 255, 255), 0, "frame 2 blue bottom-right");
    }

    private static byte[] EncodeRgbaPng(int width, int height, byte[] rgba)
    {
        using var idat = new MemoryStream();
        using (var zlib = new ZLibStream(idat, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                zlib.WriteByte(0); // filter None
                zlib.Write(rgba, y * width * 4, width * 4);
            }
        }

        using var png = new MemoryStream();
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA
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
            crc = UpdateCrc(crc, type);
            crc = UpdateCrc(crc, payload);
            BinaryPrimitives.WriteUInt32BigEndian(len, crc ^ 0xFFFFFFFFu);
            s.Write(len);
        }

        static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
        {
            foreach (byte b in bytes)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return crc;
        }
    }

    private static byte[] BuildDisposalTestGif()
    {
        using var ms = new MemoryStream();
        ms.Write("GIF89a"u8);
        // Screen descriptor: 4x4, GCT flag | color res | 4 colors (size=1 => 2^(1+1)=4)
        ms.Write([4, 0, 4, 0, 0x91, 0, 0]);
        // Global color table: 0=(0,0,0), 1=(255,0,0), 2=(0,255,0), 3=(0,0,255)
        ms.Write([0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255]);
        // NETSCAPE2.0 loop block
        ms.Write([0x21, 0xFF, 0x0B]);
        ms.Write("NETSCAPE2.0"u8);
        ms.Write([0x03, 0x01, 0x00, 0x00, 0x00]);

        WriteFrame(ms, 0, 0, 4, 4, disposal: 2, transparentIndex: 0, colorIndex: 1);
        WriteFrame(ms, 0, 0, 2, 2, disposal: 3, transparentIndex: 0, colorIndex: 2);
        WriteFrame(ms, 2, 2, 2, 2, disposal: 1, transparentIndex: 0, colorIndex: 3);
        ms.WriteByte(0x3B);
        return ms.ToArray();

        static void WriteFrame(Stream s, ushort left, ushort top, ushort width, ushort height, int disposal, byte transparentIndex, byte colorIndex)
        {
            // Graphic Control Extension: packed = (disposal << 2) | 1 (transparent flag)
            s.Write([0x21, 0xF9, 0x04, (byte)((disposal << 2) | 1), 10, 0, transparentIndex, 0x00]);
            // Image Descriptor
            s.WriteByte(0x2C);
            WriteU16(s, left);
            WriteU16(s, top);
            WriteU16(s, width);
            WriteU16(s, height);
            s.WriteByte(0x00);
            // Uncompressed LZW (minCodeSize=2, 3-bit codes: Clear=4, pixel=colorIndex, EOI=5)
            s.WriteByte(2);
            int count = width * height;
            int bitBuf = 0, bitCount = 0;
            using var bits = new MemoryStream();
            void Emit3(int code)
            {
                bitBuf |= code << bitCount;
                bitCount += 3;
                while (bitCount >= 8)
                {
                    bits.WriteByte((byte)(bitBuf & 0xFF));
                    bitBuf >>= 8;
                    bitCount -= 8;
                }
            }
            for (int i = 0; i < count; i++)
            {
                Emit3(4);
                Emit3(colorIndex);
            }
            Emit3(5);
            if (bitCount > 0)
                bits.WriteByte((byte)(bitBuf & 0xFF));
            byte[] data = bits.ToArray();
            s.WriteByte((byte)data.Length);
            s.Write(data);
            s.WriteByte(0x00);
        }

        static void WriteU16(Stream s, ushort v)
        {
            s.WriteByte((byte)(v & 0xFF));
            s.WriteByte((byte)(v >> 8));
        }
    }
}
