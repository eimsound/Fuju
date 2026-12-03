using Fuju.HarfRust;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

[TestClass]
public sealed class ColorGlyphTests
{
    private static string s_fonts = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        s_fonts = Path.Combine(Path.GetTempPath(), "fuju-color-fonts-" + Environment.ProcessId);
        Directory.CreateDirectory(s_fonts);
        foreach (string name in (string[])["test_glyphs-glyf_colr_1.ttf", "noto_handwriting-sbix.ttf"])
        {
            using Stream stream = typeof(ColorGlyphTests).Assembly.GetManifestResourceStream("ColorFonts." + name)!;
            using FileStream file = File.Create(Path.Combine(s_fonts, name));
            stream.CopyTo(file);
        }
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        Directory.Delete(s_fonts, recursive: true);
    }

    private static readonly Color Black = new(0, 0, 0, 1);

    private static string[] GlyphNames(string path)
    {
        byte[] font = File.ReadAllBytes(path);
        static int U16(byte[] b, int at) => (b[at] << 8) | b[at + 1];
        static int U32(byte[] b, int at) => (b[at] << 24) | (b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3];
        int tables = U16(font, 4), post = -1;
        for (int i = 0; i < tables; i++)
        {
            if (font[12 + (16 * i)] == 'p' && font[13 + (16 * i)] == 'o' && font[14 + (16 * i)] == 's' && font[15 + (16 * i)] == 't')
                post = U32(font, 12 + (16 * i) + 8);
        }

        Assert.AreEqual(0x20000, U32(font, post), "a version 2 post table");
        int count = U16(font, post + 32);
        var custom = new List<string>();
        int at = post + 34 + (2 * count);
        while (at < font.Length && custom.Count < count)
        {
            int length = font[at];
            custom.Add(System.Text.Encoding.ASCII.GetString(font, at + 1, length));
            at += 1 + length;
        }

        string[] names = new string[count];
        for (int g = 0; g < count; g++)
        {
            int index = U16(font, post + 34 + (2 * g));
            names[g] = index < 258 ? "standard" + index : index - 258 < custom.Count ? custom[index - 258] : "?";
        }

        return names;
    }

    /// <summary>
    /// Every glyph of the COLR version 1 test font (gradients with every extend mode, transforms, clips, every composite
    /// mode, foreground colours, nested and cyclic glyphs) paints valid premultiplied pixels at 64 pixels per em.
    /// Glyphs that HarfRust refuses are allowed only where the COLR specification draws nothing: cyclic PaintColrGlyph
    /// references, and sweeps whose start and end coincide with a repeating or reflecting extend.
    /// </summary>
    [TestMethod]
    public void EveryGlyphOfTheColrVersion1TestFontPaintsValidPremultipliedGlyphs()
    {
        string path = Path.Combine(s_fonts, "test_glyphs-glyf_colr_1.ttf");
        string[] names = GlyphNames(path);
        using FontFace face = FontFace.Open(path, 0)!;
        using var painter = new ColorGlyphPainter();
        const float ppem = 64;
        int tested = 0;
        var failures = new List<string>();
        for (int glyph = 1; glyph < face.GlyphCount; glyph++)
        {
            if (!face.IsDrawnInColour((ushort)glyph))
                continue;
            string name = names[glyph];
            ColorGlyphBitmap bitmap = painter.Paint(face.DefaultFont, face, (ushort)glyph, ppem, 0, Black);
            if (bitmap.Width == 0)
            {
                bool nothing = name.Contains("cycle", StringComparison.Ordinal)
                    || (name.StartsWith("sweep_coincident", StringComparison.Ordinal) && !name.EndsWith("_pad", StringComparison.Ordinal));
                if (!nothing)
                    failures.Add($"{name}: nothing drawn");
                continue;
            }

            byte[]? p = bitmap.Pixels;
            if (p is null || bitmap.Height <= 0 || p.Length != bitmap.Width * bitmap.Height * 4)
            {
                failures.Add($"{name}: invalid bitmap {bitmap.Width}x{bitmap.Height}");
                continue;
            }

            int nonZeroAlpha = 0;
            for (int i = 0; i < p.Length; i += 4)
            {
                byte a = p[i + 3];
                if (p[i] > a || p[i + 1] > a || p[i + 2] > a)
                {
                    failures.Add($"{name}: non-premultiplied pixel at {i / 4}");
                    break;
                }

                if (a > 0)
                    nonZeroAlpha++;
            }

            if (nonZeroAlpha == 0)
                failures.Add($"{name}: transparent");
            tested++;
        }

        Assert.IsGreaterThan(150, tested, "the test font's glyphs");
        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    [TestMethod]
    public void AnSbixStrikeScalesProportionallyWithPpem()
    {
        string path = Path.Combine(s_fonts, "noto_handwriting-sbix.ttf");
        using FontFace face = FontFace.Open(path, 0)!;
        Assert.IsTrue(face.HasBitmapStrikes);
        using var painter = new ColorGlyphPainter();
        int tested = 0;
        for (int glyph = 1; glyph < face.GlyphCount; glyph++)
        {
            ColorGlyphBitmap small = painter.Paint(face.DefaultFont, face, (ushort)glyph, 18, 0, Black);
            ColorGlyphBitmap large = painter.Paint(face.DefaultFont, face, (ushort)glyph, 72, 0, Black);
            if (small.Width == 0 && large.Width == 0)
                continue;
            Assert.IsGreaterThan(0, small.Width, $"glyph {glyph} at 18");
            Assert.IsGreaterThan(small.Width * 2, large.Width, $"glyph {glyph} scaled width");
            Assert.IsGreaterThan(small.Height * 2, large.Height, $"glyph {glyph} scaled height");
            byte[] pixels = large.Pixels!;
            for (int i = 0; i < pixels.Length; i += 4)
                Assert.IsTrue(pixels[i] <= pixels[i + 3] && pixels[i + 1] <= pixels[i + 3] && pixels[i + 2] <= pixels[i + 3], $"glyph {glyph}: premultiplied");
            Assert.IsTrue(pixels.Where((_, i) => i % 4 == 3).Any(a => a > 0), $"glyph {glyph}: ink");
            tested++;
        }

        Assert.IsGreaterThan(0, tested, "the sbix font has a painted glyph");
    }
}
