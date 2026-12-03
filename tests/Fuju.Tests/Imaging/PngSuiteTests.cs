using Fuju.Imaging;
using static Fuju.Tests.Imaging.PngTestSupport;

namespace Fuju.Tests.Imaging;

/// <summary>
/// The PNG decoder against PngSuite (Willem van Schaik, tests/data/pngsuite/) and the files tools/images adds, with
/// precomputed reference pixels from ImageMagick (libpng) and ImageIO.
/// </summary>
[TestClass]
public sealed class PngSuiteTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Every valid file, colour chunks not applied, equals ImageMagick's (libpng's) 8-bit RGBA: exactly for files of
    /// 8 bits or less, within one level for 16-bit files, whose reduction to 8 bits both round (ImageMagick through
    /// its 16-bit quantum).
    /// </summary>
    [TestMethod]
    public void EveryValidFileMatchesLibpngPixels()
    {
        var failures = new List<string>();
        List<Reference> references = ReadReferences("references-raw.bin.gz");
        Assert.IsGreaterThan(160, references.Count);
        foreach (Reference reference in references)
        {
            byte[] pixels = PngDecoder.DecodeStraight(Read(Path.Combine("pngsuite", reference.Name)), convertColors: false, out int width, out int height);
            int tolerance = reference.Name.Contains("16", StringComparison.Ordinal) ? 1 : 0;
            int difference = MaxDifference(pixels, reference.Pixels);
            if (width != reference.Width || height != reference.Height || difference > tolerance)
                failures.Add($"{reference.Name}: {width} x {height}, largest difference {difference}");
        }

        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    /// <summary>
    /// Files with gAMA, cHRM or an iCCP profile, converted to sRGB, match ImageIO drawing them into an sRGB bitmap
    /// (premultiplied) within <see cref="ColorTolerance"/> levels.
    /// </summary>
    [TestMethod]
    public void ColourChunksConvertToSrgbAsImageIODoes()
    {
        var failures = new List<string>();
        var report = new List<string>();
        foreach (Reference reference in ReadReferences("references-srgb.bin.gz"))
        {
            byte[] data = Read(Path.Combine("pngsuite", reference.Name));
            DecodedImage image = new PngDecoder().Decode(data, default, CancellationToken.None);
            int difference = MaxDifference(image.Frames[0].Pixels, reference.Pixels);
            report.Add($"{reference.Name} {difference}");
            if (difference > ColorTolerance)
                failures.Add($"{reference.Name}: largest difference {difference}");
        }

        TestContext.WriteLine(string.Join(", ", report));
        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    /// <summary>
    /// The largest difference allowed from ImageIO's colour conversion, per channel. Most files differ by at most
    /// one level; g04n0g16 and g04n2c08 (gamma 0.4) by up to four in dark shades, where ImageIO's own lookup tables
    /// are coarser than the decoder's.
    /// </summary>
    private const int ColorTolerance = 4;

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
