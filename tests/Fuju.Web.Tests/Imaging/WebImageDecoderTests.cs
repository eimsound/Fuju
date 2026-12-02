using System.Buffers.Binary;
using System.IO.Compression;
using Fuju.Imaging;
using Fuju.Web.Imaging;

namespace Fuju.Web.Tests.Imaging;

[TestClass]
public sealed class WebImageDecoderTests
{
    [TestMethod]
    public async Task PngDecodesSynchronouslyAndAsynchronously()
    {
        var decoder = new WebImageDecoder();
        Assert.IsTrue(decoder.IsAsynchronous);

        byte[] png = MakeSolidRgbaPng(4, 3, r: 200, g: 100, b: 50, a: 128);
        ImageInfo info = await decoder.ReadInfoAsync(png, CancellationToken.None);
        Assert.AreEqual(4, info.Width);
        Assert.AreEqual(3, info.Height);
        Assert.IsFalse(info.IsAnimated);

        DecodedImage decoded = await decoder.DecodeAsync(png, default, CancellationToken.None);
        Assert.AreEqual(4, decoded.Width);
        Assert.AreEqual(3, decoded.Height);
        Assert.HasCount(1, decoded.Frames);
        byte[] px = decoded.Frames[0].Pixels;
        Assert.HasCount(4 * 3 * 4, px);
        // Premultiplied alpha: round(200 * 128 / 255) = 100, round(100 * 128 / 255) = 50, round(50 * 128 / 255) = 25.
        Assert.AreEqual(100, px[0]);
        Assert.AreEqual(50, px[1]);
        Assert.AreEqual(25, px[2]);
        Assert.AreEqual(128, px[3]);
    }

    [TestMethod]
    public async Task CorruptAndUnsupportedInputsThrowExpectedExceptions()
    {
        var decoder = new WebImageDecoder();

        await Assert.ThrowsExactlyAsync<ImageDecodeException>(async () =>
            await decoder.ReadInfoAsync(new byte[] { 1, 2 }, CancellationToken.None));

        byte[] badPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
        await Assert.ThrowsExactlyAsync<ImageDecodeException>(async () =>
            await decoder.DecodeAsync(badPng, default, CancellationToken.None));

        byte[] fakeJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
        Assert.ThrowsExactly<NotSupportedException>(() => decoder.ReadInfo(fakeJpeg));
        Assert.ThrowsExactly<NotSupportedException>(() => decoder.Decode(fakeJpeg, default, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
            await decoder.ReadInfoAsync(fakeJpeg, CancellationToken.None));
    }

    private static byte[] MakeSolidRgbaPng(int width, int height, byte r, byte g, byte b, byte a)
    {
        byte[] raw = new byte[height * (1 + width * 4)];
        for (int y = 0; y < height; y++)
        {
            int row = y * (1 + width * 4);
            raw[row] = 0;
            for (int x = 0; x < width; x++)
            {
                int px = row + 1 + x * 4;
                raw[px] = r;
                raw[px + 1] = g;
                raw[px + 2] = b;
                raw[px + 3] = a;
            }
        }

        byte[] compressed;
        using (var zlibOut = new MemoryStream())
        {
            using (var zlib = new ZLibStream(zlibOut, CompressionLevel.Optimal, leaveOpen: true))
                zlib.Write(raw);
            compressed = zlibOut.ToArray();
        }

        byte[] ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA

        using var ms = new MemoryStream();
        ms.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(ms, "IHDR"u8, ihdr);
        WriteChunk(ms, "IDAT"u8, compressed);
        WriteChunk(ms, "IEND"u8, []);
        return ms.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        output.Write(len);
        output.Write(type);
        output.Write(data);
        uint crc = Crc32(type, data);
        BinaryPrimitives.WriteUInt32BigEndian(len, crc);
        output.Write(len);
    }

    private static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFF_FFFFu;
        crc = UpdateCrc(crc, type);
        crc = UpdateCrc(crc, data);
        return crc ^ 0xFFFF_FFFFu;

        static uint UpdateCrc(uint c, ReadOnlySpan<byte> bytes)
        {
            foreach (byte b in bytes)
            {
                c ^= b;
                for (int i = 0; i < 8; i++)
                    c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB8_8320u : c >> 1;
            }
            return c;
        }
    }
}
