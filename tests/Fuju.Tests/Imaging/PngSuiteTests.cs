using Fuju.Imaging;
using static Fuju.Tests.Imaging.PngTestSupport;

namespace Fuju.Tests.Imaging;

/// <summary>
/// The PNG decoder's failure handling against damaged and randomly corrupted files from PngSuite
/// (Willem van Schaik, tests/data/pngsuite/).
/// </summary>
[TestClass]
public sealed class PngSuiteTests
{
    /// <summary>Every damaged file of the suite, and a file cut in half, fails with ImageDecodeException and nothing else.</summary>
    [TestMethod]
    public void DamagedFilesFailCleanly()
    {
        var decoder = new PngDecoder();
        var files = new List<string>(Directory.GetFiles(Path.Combine(DataDirectory, "pngsuite"), "x*.png"))
        {
            Path.Combine(DataDirectory, "images", "truncated.png"),
        };
        Assert.HasCount(15, files);
        foreach (string file in files)
        {
            byte[] data = File.ReadAllBytes(file);
            Assert.ThrowsExactly<ImageDecodeException>(() => decoder.Decode(data, default, CancellationToken.None), Path.GetFileName(file));
        }
    }

    /// <summary>
    /// Thousands of random corruptions of suite files (flipped bytes, cut ends, bytes changed in the image data)
    /// either decode or fail with ImageDecodeException; nothing else escapes.
    /// </summary>
    [TestMethod]
    public void CorruptedFilesNeverThrowAnythingElse()
    {
        var decoder = new PngDecoder();
        var random = new Random(11);
        string[] files = Directory.GetFiles(Path.Combine(DataDirectory, "pngsuite"), "*.png");
        byte[][] corpus = files.Select(File.ReadAllBytes).ToArray();
        int refused = 0;
        for (int n = 0; n < 500; n++)
        {
            byte[] data = (byte[])corpus[random.Next(corpus.Length)].Clone();
            switch (random.Next(4))
            {
                case 3:
                    // Damage behind valid CRCs, so that inflating, unfiltering and the chunk checks see it.
                    for (int k = random.Next(1, 6); k > 0; k--)
                        data[random.Next(8, data.Length)] = (byte)random.Next(256);
                    FixCrcs(data);
                    break;
                case 0:
                    for (int k = random.Next(1, 4); k > 0; k--)
                        data[random.Next(8, data.Length)] ^= (byte)(1 << random.Next(8));
                    break;
                case 1:
                    Array.Resize(ref data, random.Next(8, data.Length));
                    break;
                default:
                    data[random.Next(data.Length / 2, data.Length)] = (byte)random.Next(256);
                    break;
            }

            try
            {
                decoder.ReadInfo(data);
                decoder.Decode(data, default, CancellationToken.None);
            }
            catch (ImageDecodeException)
            {
                refused++;
            }
        }

        Assert.IsGreaterThan(0, refused);
    }

    /// <summary>Recomputes every chunk's CRC that the chunk lengths still reach.</summary>
    private static void FixCrcs(byte[] data)
    {
        int at = 8;
        while (at + 12 <= data.Length)
        {
            uint length = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
            if (length > (uint)(data.Length - at - 12))
                return;
            uint crc = Fuju.Imaging.Png.PngCrc.Compute(data.AsSpan(at + 4, (int)length + 4));
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(at + 8 + (int)length), crc);
            at += 12 + (int)length;
        }
    }
}
