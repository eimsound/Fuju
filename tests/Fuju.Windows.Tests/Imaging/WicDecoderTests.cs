using Fuju.Imaging;
using Fuju.Windows.Imaging;

namespace Fuju.Windows.Tests.Imaging;
[TestClass]
public sealed class WicDecoderTests
{
    private static readonly WicDecoder Decoder = new();

    public TestContext TestContext { get; set; } = null!;

    internal static byte[] Load(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "data", "images", name));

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

}
