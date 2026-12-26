using System.Buffers.Binary;
using Fuju.Imaging;
using static Fuju.Tests.Imaging.PngTestSupport;

namespace Fuju.Tests.Imaging;

/// <summary>The PNG decoder's contract: limits and failures.</summary>
[TestClass]
public sealed class PngDecoderTests
{
    private static readonly PngDecoder Decoder = new();

    [TestMethod]
    public void RefusesHugeImagesBeforeInflatingThem()
    {
        byte[] data = File.ReadAllBytes(Path.Combine(DataDirectory, "pngsuite", "basn6a08.png"));
        // Only the width and height in IHDR change. A bad checksum would hide a missing size limit.
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(16), 70_000);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(20), 70_000);
        FixCrcs(data);
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.ReadInfo(data));
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(data, default, CancellationToken.None));
    }
}
