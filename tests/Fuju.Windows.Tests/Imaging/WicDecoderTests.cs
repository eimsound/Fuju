using Fuju.Imaging;
using Fuju.Windows.Imaging;

namespace Fuju.Windows.Tests.Imaging;
[TestClass]
public sealed class WicDecoderTests
{
    private static readonly WicDecoder Decoder = new();

    internal static byte[] Load(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "images", name));

    [TestMethod]
    public void DamagedOrUnknownDataThrowsImageDecodeException()
    {
        byte[] unknown = new byte[4096];
        new Random(7).NextBytes(unknown);
        foreach ((string name, byte[] data) in new[] { ("truncated.png", Load("truncated.png")), ("unknown", unknown), ("empty", Array.Empty<byte>()) })
        {
            Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.Decode(data, default, CancellationToken.None), name);
            Assert.ThrowsExactly<ImageDecodeException>(() => Decoder.ReadInfo(data), name);
        }
    }

}
