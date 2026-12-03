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
        byte[] data = new Writer().Header(70_000, 70_000, 8, 6).Data(Writer.Compress(new byte[4], 1, 1, 4, 0)).End();
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.ReadInfo(data));
        Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(data, default, CancellationToken.None));
    }
}
