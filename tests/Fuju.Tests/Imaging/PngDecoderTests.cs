using System.Buffers.Binary;
using Fuju.Imaging;
using static Fuju.Tests.Imaging.PngTestSupport;

namespace Fuju.Tests.Imaging;

/// <summary>The PNG decoder's contract: sizes, orientation, animation, limits and failures.</summary>
[TestClass]
public sealed class PngDecoderTests
{
    private static readonly PngDecoder Decoder = new();

    private static uint Pixel(DecodedImage image, int frame, int x, int y) =>
        BinaryPrimitives.ReadUInt32BigEndian(image.Frames[frame].Pixels.AsSpan((y * image.Width + x) * 4));

    [TestMethod]
    public void DecodesTheCorpusQuadrantsPremultiplied()
    {
        byte[] data = Read("images/quadrants.png");
        Assert.AreEqual(new ImageInfo(64, 48, false), Decoder.ReadInfo(data));
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.AreEqual(64, image.Width);
        Assert.AreEqual(48, image.Height);
        Assert.AreEqual(1f, image.Scale);
        Assert.HasCount(1, image.Frames);
        Assert.AreEqual(0, image.Frames[0].DurationMilliseconds);
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 0, 0, 0));
        Assert.AreEqual(0x00FF00FFu, Pixel(image, 0, 63, 0));
        Assert.AreEqual(0x0000FFFFu, Pixel(image, 0, 0, 47));
        Assert.AreEqual(0x80808080u, Pixel(image, 0, 63, 47));
    }

    [TestMethod]
    public void DecodesAtTheSizeThatCoversTheRequest()
    {
        byte[] data = Read("images/quadrants.png");
        DecodedImage image = Decoder.Decode(data, new PixelSize(32, 0), CancellationToken.None);
        Assert.AreEqual(32, image.Width);
        Assert.AreEqual(24, image.Height);
        Assert.AreEqual(64, image.IntrinsicWidth);
        Assert.AreEqual(0.5f, image.Scale);
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 0, 8, 6));
        Assert.AreEqual(0x80808080u, Pixel(image, 0, 24, 18));

        // Covering: 10 x 30 needs the height, so the width follows at the image's aspect ratio.
        image = Decoder.Decode(data, new PixelSize(10, 30), CancellationToken.None);
        Assert.AreEqual(40, image.Width);
        Assert.AreEqual(30, image.Height);

        // Never larger than the image.
        image = Decoder.Decode(data, new PixelSize(1000, 1000), CancellationToken.None);
        Assert.AreEqual(64, image.Width);
    }

    /// <summary>eXIf orientation 6 (rotate 90° clockwise): stored 32 x 16 with a green block at the stored top left.</summary>
    [TestMethod]
    public void AppliesTheExifOrientation()
    {
        byte[] data = Read("pngsuite/extra/exif-6.png");
        Assert.AreEqual(new ImageInfo(16, 32, false), Decoder.ReadInfo(data));
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.AreEqual(16, image.Width);
        Assert.AreEqual(32, image.Height);
        Assert.AreEqual(0x00FF00FFu, Pixel(image, 0, 14, 1)); // The stored top-left corner is now the top right.
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 0, 2, 8)); // The red left half is now the top half.
        Assert.AreEqual(0x0000FFFFu, Pixel(image, 0, 8, 28));

        // The requested size is in upright pixels.
        image = Decoder.Decode(data, new PixelSize(8, 16), CancellationToken.None);
        Assert.AreEqual(8, image.Width);
        Assert.AreEqual(16, image.Height);
        Assert.AreEqual(0x0000FFFFu, Pixel(image, 0, 4, 14));
    }

    [TestMethod]
    public void DecodesTheCorpusAnimation()
    {
        byte[] data = Read("images/anim.png");
        Assert.IsTrue(Decoder.ReadInfo(data).IsAnimated);
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.AreEqual(0, image.LoopCount);
        Assert.IsGreaterThanOrEqualTo(3, image.Frames.Length);
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 0, 8, 8));
        Assert.AreEqual(0x00FF00FFu, Pixel(image, 1, 8, 8));
        Assert.AreEqual(0x0000FFFFu, Pixel(image, 2, 8, 8));

        // The corpus asks for 100, 200 and 300 ms; how exactly depends on its writer (ffmpeg rounds to its time base).
        Assert.IsGreaterThan(image.Frames[0].DurationMilliseconds, image.Frames[1].DurationMilliseconds);
        Assert.IsGreaterThan(image.Frames[1].DurationMilliseconds, image.Frames[2].DurationMilliseconds);
        Assert.IsGreaterThanOrEqualTo(100, image.Frames[0].DurationMilliseconds);
    }

    /// <summary>
    /// A 4 x 4 APNG exercising every blend and disposal: red; blue at alpha 128 over its middle, disposed to the
    /// previous; green replacing the top left, disposed to the background; a transparent pixel at the bottom right.
    /// </summary>
    [TestMethod]
    public void CompositesApngFramesByBlendAndDisposal()
    {
        DecodedImage image = Decoder.Decode(Animation(firstFrameIsImage: true), default, CancellationToken.None);
        Assert.HasCount(4, image.Frames);
        Assert.AreEqual(2, image.LoopCount);
        Assert.AreEqual(100, image.Frames[0].DurationMilliseconds);
        Assert.AreEqual(50, image.Frames[1].DurationMilliseconds);
        Assert.AreEqual(100, image.Frames[2].DurationMilliseconds); // A zero delay shows for 100 ms.
        Assert.AreEqual(20, image.Frames[3].DurationMilliseconds);

        Assert.AreEqual(0xFF0000FFu, Pixel(image, 0, 1, 1));
        Assert.AreEqual(0x7F0080FFu, Pixel(image, 1, 1, 1)); // Premultiplied blue at 128 over red.
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 1, 0, 0));
        Assert.AreEqual(0x00FF00FFu, Pixel(image, 2, 0, 0));
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 2, 1, 2)); // Frame 1 was disposed to what was before it.
        Assert.AreEqual(0x00000000u, Pixel(image, 3, 0, 0)); // Frame 2 was disposed to the background.
        Assert.AreEqual(0x00000000u, Pixel(image, 3, 3, 3)); // Source blend writes transparency.
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 3, 2, 2));

        // Downsampled: every frame at the covering size.
        image = Decoder.Decode(Animation(firstFrameIsImage: true), new PixelSize(2, 2), CancellationToken.None);
        Assert.AreEqual(2, image.Width);
        Assert.HasCount(4, image.Frames);
        Assert.AreEqual(0x00FF00FFu, Pixel(image, 2, 0, 0));
    }

    [TestMethod]
    public void ADefaultImageIsNotPartOfTheAnimation()
    {
        DecodedImage image = Decoder.Decode(Animation(firstFrameIsImage: false), default, CancellationToken.None);
        Assert.HasCount(3, image.Frames);
        Assert.AreEqual(0x00008080u, Pixel(image, 0, 1, 1)); // Blue at 128 over the transparent canvas, not over red.
        Assert.AreEqual(0x00000000u, Pixel(image, 0, 0, 0));
    }

    [TestMethod]
    public void ADamagedAnimationShowsAsTheStillImage()
    {
        byte[] data = Animation(firstFrameIsImage: true, sequenceOffset: 1);
        Assert.IsFalse(Decoder.ReadInfo(data).IsAnimated);
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.HasCount(1, image.Frames);
        Assert.AreEqual(0xFF0000FFu, Pixel(image, 0, 1, 1));
    }

    [TestMethod]
    public void HonoursCancellation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        byte[] data = Read("images/quadrants.png");
        Assert.ThrowsExactly<OperationCanceledException>(() => Decoder.Decode(data, default, source.Token));
    }

    [TestMethod]
    public void RefusesHugeImagesBeforeInflatingThem()
    {
        byte[] data = new Writer().Header(70_000, 70_000, 8, 6).Data(Writer.Compress(new byte[4], 1, 1, 4, 0)).End();
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.ReadInfo(data));
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(data, default, CancellationToken.None));
    }

    [TestMethod]
    public void RefusesUnknownCriticalChunksAndIgnoresDamagedAncillaryOnes()
    {
        byte[] zlib = Writer.Compress([1, 2, 3, 255], 1, 1, 4, 0);
        byte[] critical = new Writer().Header(1, 1, 8, 6).Chunk("ABCD", [1]).Data(zlib).End();
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(critical, default, CancellationToken.None));

        byte[] ancillary = new Writer().Header(1, 1, 8, 6).Chunk("gAMA", [0, 0, 0x3A, 0x98]).Data(zlib).End();
        ancillary[8 + 25 + 8 + 4] ^= 1; // Damage gAMA's CRC: the chunk is ignored, so no gamma is applied.
        DecodedImage image = Decoder.Decode(ancillary, default, CancellationToken.None);
        Assert.AreEqual(0x010203FFu, Pixel(image, 0, 0, 0));

        using var raw = new MemoryStream();
        using (var z = new System.IO.Compression.ZLibStream(raw, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            z.Write([5, 1, 2, 3, 255]); // Filter type 5 does not exist.
        byte[] badFilter = new Writer().Header(1, 1, 8, 6).Data(raw.ToArray()).End();
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(badFilter, default, CancellationToken.None));
    }

    [TestMethod]
    public void EveryFilterTypeRoundTrips()
    {
        byte[] pixels = Photograph(37, 19, 4);
        for (int filter = 0; filter <= 4; filter++)
        {
            DecodedImage image = Decoder.Decode(Writer.Rgba(pixels, 37, 19, filter), default, CancellationToken.None);
            Assert.AreEqual(0, MaxDifference(image.Frames[0].Pixels, Premultiplied(pixels)), $"filter {filter}");
        }

        byte[] rgb = Photograph(37, 19, 3);
        DecodedImage opaque = Decoder.Decode(Writer.Rgb(rgb, 37, 19, 3), default, CancellationToken.None);
        for (int i = 0, j = 0; i < rgb.Length; i += 3, j += 4)
        {
            Assert.AreEqual(rgb[i + 2], opaque.Frames[0].Pixels[j + 2]);
            Assert.AreEqual(255, opaque.Frames[0].Pixels[j + 3]);
        }
    }

    [TestMethod]
    public void PaletteIndicesPastThePaletteAreOpaqueBlack()
    {
        byte[] zlib = Writer.Compress([0, 5], 2, 1, 1, 0);
        byte[] data = new Writer().Header(2, 1, 8, 3).Chunk("PLTE", [10, 20, 30]).Data(zlib).End();
        DecodedImage image = Decoder.Decode(data, default, CancellationToken.None);
        Assert.AreEqual(0x0A141EFFu, Pixel(image, 0, 0, 0));
        Assert.AreEqual(0x000000FFu, Pixel(image, 0, 1, 0));
    }

    /// <summary>The 4 x 4 animation of <see cref="CompositesApngFramesByBlendAndDisposal"/>.</summary>
    private static byte[] Animation(bool firstFrameIsImage, int sequenceOffset = 0)
    {
        static byte[] Solid(int w, int h, uint rgba)
        {
            var p = new byte[w * h * 4];
            for (int i = 0; i < p.Length; i += 4)
                BinaryPrimitives.WriteUInt32BigEndian(p.AsSpan(i), rgba);
            return p;
        }

        static byte[] Control(int sequence, int w, int h, int x, int y, int num, int den, byte dispose, byte blend)
        {
            var b = new byte[26];
            BinaryPrimitives.WriteInt32BigEndian(b, sequence);
            BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(4), w);
            BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(8), h);
            BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(12), x);
            BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(16), y);
            BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(20), (ushort)num);
            BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(22), (ushort)den);
            b[24] = dispose;
            b[25] = blend;
            return b;
        }

        static byte[] FrameData(int sequence, byte[] zlib)
        {
            var b = new byte[4 + zlib.Length];
            BinaryPrimitives.WriteInt32BigEndian(b, sequence);
            zlib.CopyTo(b, 4);
            return b;
        }

        byte[] red = Writer.Compress(Solid(4, 4, 0xFF0000FF), 4, 4, 4, 0);
        byte[] blue = Writer.Compress(Solid(2, 2, 0x0000FF80), 2, 2, 4, 1);
        byte[] green = Writer.Compress(Solid(2, 2, 0x00FF00FF), 2, 2, 4, 2);
        byte[] clear = Writer.Compress(Solid(1, 1, 0), 1, 1, 4, 0);
        int s = 0;
        var w = new Writer().Header(4, 4, 8, 6);
        w.Chunk("acTL", [0, 0, 0, (byte)(firstFrameIsImage ? 4 : 3), 0, 0, 0, 2]);
        if (firstFrameIsImage)
            w.Chunk("fcTL", Control(s++, 4, 4, 0, 0, 1, 10, 0, 0));
        w.Data(red);
        w.Chunk("fcTL", Control(s++ + sequenceOffset, 2, 2, 1, 1, 5, 100, 2, 1));
        w.Chunk("fdAT", FrameData(s++ + sequenceOffset, blue));
        w.Chunk("fcTL", Control(s++ + sequenceOffset, 2, 2, 0, 0, 0, 0, 1, 0));
        w.Chunk("fdAT", FrameData(s++ + sequenceOffset, green));
        w.Chunk("fcTL", Control(s++ + sequenceOffset, 1, 1, 3, 3, 1, 50, 0, 0));
        w.Chunk("fdAT", FrameData(s++ + sequenceOffset, clear));
        return w.End();
    }
}
