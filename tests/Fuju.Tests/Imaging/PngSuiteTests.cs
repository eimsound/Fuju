using Fuju.Imaging;
using static Fuju.Tests.Imaging.PngTestSupport;

namespace Fuju.Tests.Imaging;

/// <summary>
/// The PNG decoder against PngSuite (Willem van Schaik, tests/data/pngsuite/) and the files tools/images adds, with
/// reference pixels from other decoders (tools/images/pngsuite_references.py).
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

    /// <summary>Interlaced files decode to the same pixels as their non-interlaced twins.</summary>
    [TestMethod]
    public void InterlacedFilesEqualTheirNonInterlacedTwins()
    {
        foreach (string file in Directory.GetFiles(Path.Combine(DataDirectory, "pngsuite"), "basi*.png"))
        {
            string twin = Path.Combine(Path.GetDirectoryName(file)!, "basn" + Path.GetFileName(file).Substring(4));
            byte[] a = PngDecoder.DecodeStraight(File.ReadAllBytes(file), false, out _, out _);
            byte[] b = PngDecoder.DecodeStraight(File.ReadAllBytes(twin), false, out _, out _);
            Assert.AreEqual(0, MaxDifference(a, b), Path.GetFileName(file));
        }
    }

    /// <summary>
    /// Files with gAMA, cHRM or an iCCP profile, converted to sRGB, match ImageIO drawing them into an sRGB bitmap
    /// (premultiplied) within <see cref="ColorTolerance"/> levels, and differ from their stored values where the
    /// conversion changes them.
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

    /// <summary>The conversions actually change pixels: gamma 0.35 and Display P3 differ from their stored values.</summary>
    [TestMethod]
    public void ConversionChangesWhatItShould()
    {
        foreach (string name in new[] { "g03n2c08.png", "g25n0g16.png", "ccwn2c08.png", "extra/iccp-p3.png", "extra/iccp-adobe.png", "extra/iccp-p3-16.png" })
        {
            byte[] data = Read(Path.Combine("pngsuite", name));
            byte[] raw = PngDecoder.DecodeStraight(data, false, out _, out _);
            byte[] converted = PngDecoder.DecodeStraight(data, true, out _, out _);
            Assert.IsGreaterThan(4, MaxDifference(raw, converted), name);
        }

        // An sRGB-tagged file, and gamma 1/2.2 without chromaticities, are left alone.
        byte[] tagged = Read(Path.Combine("pngsuite", "extra", "iccp-srgb.png"));
        Assert.AreEqual(0, MaxDifference(PngDecoder.DecodeStraight(tagged, false, out _, out _), PngDecoder.DecodeStraight(tagged, true, out _, out _)));
        byte[] pixels = Photograph(16, 16, 3);
        byte[] gamma = new Writer().Header(16, 16, 8, 2).Chunk("gAMA", [0, 0, 0xB1, 0x8F]).Data(Writer.Compress(pixels, 16, 16, 3, 1)).End();
        byte[] decoded = PngDecoder.DecodeStraight(gamma, true, out _, out _);
        for (int i = 0, j = 0; i < pixels.Length; i += 3, j += 4)
            Assert.AreEqual(pixels[i], decoded[j]);
    }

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
        int decoded = 0, refused = 0;
        for (int n = 0; n < 3000; n++)
        {
            byte[] data = File.ReadAllBytes(files[random.Next(files.Length)]);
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
                decoded++;
            }
            catch (ImageDecodeException)
            {
                refused++;
            }
        }

        TestContext.WriteLine($"{decoded} decoded, {refused} refused");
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
