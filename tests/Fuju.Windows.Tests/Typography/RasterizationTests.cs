using Fuju.Typography;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed class RasterizationTests
{
    [TestMethod]
    public void CapitalLetterHasFullAndPartialCoverageWithinFontMetrics()
    {
        using var text = new DirectWriteTextSystem();
        foreach (FontDescriptor descriptor in (FontDescriptor[])[new(), new("Segoe UI")])
        {
            FontId font = text.ResolveFont(descriptor);
            ShapedGlyph h = text.ShapeLine("H", font, 24).Glyphs[0];
            GlyphBitmap bitmap = text.RasterizeGlyph(h.Font, h.Glyph, 24, 2, 0);

            Assert.IsTrue(bitmap.Width > 0 && bitmap.Height > 0);
            Assert.AreEqual(bitmap.Width * bitmap.Height, bitmap.Coverage.Length);
            int full = 0, partial = 0;
            foreach (byte c in bitmap.Coverage)
            {
                full += c == 255 ? 1 : 0;
                partial += c is > 0 and < 255 ? 1 : 0;
            }

            Assert.IsTrue(full > 40, $"full {full}");
            Assert.IsTrue(partial > 10, $"partial {partial}");
            AssertTight(bitmap);

            // H stands on the baseline and rises to the cap height; its sides are its outline bounds.
            var metrics = TextTestSupport.Metrics(text, font);
            var glyph = TextTestSupport.GlyphMetrics(text, font, h.Glyph);
            double perUnit = 24.0 * 2 / metrics.DesignUnitsPerEm;
            double capHeight = metrics.CapHeight * perUnit;
            double left = glyph.LeftSideBearing * perUnit;
            double right = (glyph.AdvanceWidth - glyph.RightSideBearing) * perUnit;

            // One pixel of anti-aliasing on each edge, and up to one more where grid fitting moves a horizontal edge.
            const double edge = 2;
            Assert.AreEqual(-capHeight, bitmap.Top, edge, "top");
            Assert.AreEqual(0, bitmap.Top + bitmap.Height, edge, "bottom");
            Assert.AreEqual(left, bitmap.Left, edge, "left");
            Assert.AreEqual(right, bitmap.Left + bitmap.Width, edge, "right");
        }
    }

    [TestMethod]
    public void SpaceGivesEmptyBitmap()
    {
        using var text = new DirectWriteTextSystem();
        ShapedGlyph space = text.ShapeLine(" ", default, 24).Glyphs[0];
        GlyphBitmap bitmap = text.RasterizeGlyph(space.Font, space.Glyph, 24, 2, 0.5f);

        Assert.AreEqual(0, bitmap.Width);
        Assert.AreEqual(0, bitmap.Height);
        Assert.AreEqual(0, bitmap.Coverage.Length);
    }

    [TestMethod]
    public void SubpixelOffsetsGiveDifferentBitmaps()
    {
        using var text = new DirectWriteTextSystem();
        foreach (float scale in (float[])[1, 2])
        {
            ShapedGlyph o = text.ShapeLine("o", default, 14).Glyphs[0];
            GlyphBitmap[] variants = new GlyphBitmap[4];
            for (int i = 0; i < 4; i++)
            {
                variants[i] = text.RasterizeGlyph(o.Font, o.Glyph, 14, scale, i * 0.25f);
            }

            for (int i = 0; i < 4; i++)
            {
                for (int j = i + 1; j < 4; j++)
                {
                    Assert.IsFalse(Same(variants[i], variants[j]), $"scale {scale}: offsets {i * 0.25} and {j * 0.25} rasterise identically.");
                }
            }

            // The ink moves right with the offset: its horizontal centroid increases by about the offset.
            Assert.AreEqual(0.5, CentroidX(variants[2]) - CentroidX(variants[0]), 0.1, $"scale {scale}");
            Assert.AreEqual(0.25, CentroidX(variants[1]) - CentroidX(variants[0]), 0.1, $"scale {scale}");
        }
    }

    [TestMethod]
    public void OutOfRangeSubpixelOffsetsAreClamped()
    {
        using var text = new DirectWriteTextSystem();
        ShapedGlyph o = text.ShapeLine("o", default, 14).Glyphs[0];

        Assert.IsTrue(Same(text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, 0), text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, -0.25f)));
        Assert.IsTrue(Same(text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, 0.99999994f), text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, 1f)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, 14, 0, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, -1, 2, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(new FontId(9999), o.Glyph, 14, 2, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, float.MaxValue, 2, 0));
    }

    /// <summary>
    /// Doubling the scale doubles the outline; each of a mask's two edges is rounded out to a whole pixel at
    /// either scale, so the doubled scale-1 width and the scale-2 width can differ by up to two pixels. Vertically,
    /// grid fitting (which the font's <c>gasp</c> table asks for at small sizes) snaps horizontal edges to pixels
    /// at each size: Microsoft YaHei UI's 次 is 18 pixels tall at 20 ppem and 40 at 40 ppem.
    /// </summary>
    [TestMethod]
    public void ScaleTwoDoublesTheDimensions()
    {
        using var text = new DirectWriteTextSystem();
        ShapedLine line = text.ShapeLine("HAgW次", default, 20);
        foreach (ShapedGlyph g in line.Glyphs)
        {
            GlyphBitmap one = text.RasterizeGlyph(g.Font, g.Glyph, 20, 1, 0);
            GlyphBitmap two = text.RasterizeGlyph(g.Font, g.Glyph, 20, 2, 0);
            Assert.AreEqual(one.Width * 2, two.Width, 2, "width");
            Assert.AreEqual(one.Left * 2, two.Left, 2, "left");

            // Hinting may move a horizontal edge by up to a pixel at either scale, so up to two more each way.
            Assert.AreEqual(one.Height * 2, two.Height, 6, "height");
            Assert.AreEqual(one.Top * 2, two.Top, 4, "top");
        }
    }

    [TestMethod]
    public void FallbackGlyphRasterisesFromItsOwnFace()
    {
        using var text = new DirectWriteTextSystem();
        ShapedGlyph cjk = text.ShapeLine("次", text.ResolveFont(new FontDescriptor("Segoe UI")), 24).Glyphs[0];
        Assert.AreNotEqual(text.ResolveFont(new FontDescriptor("Segoe UI")), cjk.Font);

        GlyphBitmap bitmap = text.RasterizeGlyph(cjk.Font, cjk.Glyph, 24, 2, 0);
        Assert.IsTrue(bitmap.Width > 30 && bitmap.Height > 30, $"{bitmap.Width}x{bitmap.Height}");
        AssertTight(bitmap);
    }

    /// <summary>Colour emoji have no mask: they are colour glyphs, drawn from <see cref="ITextSystem.RasterizeColorGlyph"/>.</summary>
    [TestMethod]
    public void ColourEmojiAreColourGlyphsWithoutAMask()
    {
        using var text = new DirectWriteTextSystem();
        foreach (string emoji in (string[])["\U0001F600", "\u2764\uFE0F", "\U0001F44D\U0001F3FD"])
        {
            ShapedLine line = text.ShapeLine(emoji, default, 24);
            foreach (ShapedGlyph g in line.Glyphs)
            {
                Assert.IsTrue(text.IsColorFont(g.Font), $"{emoji}: {text.GetPostScriptName(g.Font)}");
                GlyphBitmap bitmap = text.RasterizeGlyph(g.Font, g.Glyph, 24, 2, 0);
                Assert.IsTrue(bitmap.IsColor, $"{emoji}: glyph {g.Glyph}");
                Assert.AreEqual(0, bitmap.Width, $"{emoji}: glyph {g.Glyph}");
                Assert.AreEqual(0, bitmap.Coverage.Length);
            }
        }
    }

    /// <summary>
    /// DirectWrite produces no texture beyond about 2^19 pixels; such glyphs are rasterised smaller and scaled up.
    /// The result must sit where a direct rendering would: compared with the largest size DirectWrite still renders
    /// directly, scaled by the size ratio.
    /// </summary>
    /// <summary>
    /// The colour check is per glyph: a glyph of Segoe UI Emoji that is a plain outline (the digits, which emoji
    /// keycap sequences start with, and the regional indicator letters, which Windows draws in place of flags) is
    /// rasterised. This also shows that the check does not simply fail for every
    /// glyph, which would blank whole faces.
    /// </summary>
    [TestMethod]
    public unsafe void PlainGlyphsOfAColourFaceAreRasterised()
    {
        using var text = new DirectWriteTextSystem();
        FontId emojiFont = text.ResolveFont(new FontDescriptor("Segoe UI Emoji"));
        Assert.IsTrue(text.IsColorFont(emojiFont));
        ShapedLine digits = text.ShapeLine("1#\U0001F1EF\U0001F1F5", emojiFont, 24);
        ShapedGlyph smile = text.ShapeLine("\U0001F600", default, 24).Glyphs[0];
        Assert.AreEqual(0, text.TranslateColorGlyph(text.GetFontFace(smile.Font), smile.Glyph, 48), "S_OK for a colour glyph");
        foreach (ShapedGlyph g in digits.Glyphs)
        {
            Assert.AreEqual(Fuju.Windows.Typography.Interop.DW.DWRITE_E_NOCOLOR, text.TranslateColorGlyph(text.GetFontFace(g.Font), g.Glyph, 48), $"glyph {g.Glyph}");
            Assert.AreEqual(emojiFont, g.Font);
            GlyphBitmap bitmap = text.RasterizeGlyph(g.Font, g.Glyph, 24, 2, 0);
            Assert.IsTrue(bitmap.Width > 5 && bitmap.Height > 10, $"glyph {g.Glyph}: {bitmap.Width}x{bitmap.Height}");
        }
    }

    [TestMethod]
    public void LargeGlyphsRasterise()
    {
        using var text = new DirectWriteTextSystem();
        foreach (string s in (string[])["W", "次"])
        {
            ShapedGlyph w = text.ShapeLine(s, default, 500).Glyphs[0];
            GlyphBitmap big = text.RasterizeGlyph(w.Font, w.Glyph, 500, 3, 0.5f);
            Assert.IsTrue(big.Width > 1000, $"{s}: width {big.Width}");
            AssertTight(big);

            GlyphBitmap direct = text.RasterizeGlyph(w.Font, w.Glyph, 100, 3, 0.1f);
            Assert.AreEqual(direct.Left * 5.0, big.Left, 8, $"{s}: left");
            Assert.AreEqual(direct.Top * 5.0, big.Top, 8, $"{s}: top");
            Assert.AreEqual(direct.Width * 5.0, big.Width, 10, $"{s}: width");
            Assert.AreEqual(direct.Height * 5.0, big.Height, 10, $"{s}: height");
        }

        // The buffer still works for small glyphs afterwards.
        ShapedGlyph h = text.ShapeLine("W", default, 12).Glyphs[0];
        GlyphBitmap small = text.RasterizeGlyph(h.Font, h.Glyph, 12, 2, 0);
        Assert.IsTrue(small.Width is > 10 and < 40);
    }

    /// <summary>
    /// The coverage correction (see <see cref="GlyphRendering"/>) keeps the ends fixed, is monotonic, and for the
    /// default gamma 1.8 and contrast 1.0 reproduces DirectWrite's grayscale blend for black text.
    /// </summary>
    [TestMethod]
    public void CoverageCorrectionIsDirectWritesBlackTextBlend()
    {
        byte[] table = new byte[256];
        GlyphRendering.BuildCorrection(1.8f, 1.0f, table);
        Assert.AreEqual(0, table[0]);
        Assert.AreEqual(255, table[255]);
        for (int i = 1; i < 256; i++)
        {
            Assert.IsTrue(table[i] >= table[i - 1], $"not monotonic at {i}");
            Assert.IsTrue(table[i] > 0, $"coverage {i} vanishes");
        }

        // DWrite_GrayscaleBlend for black: contrast 1 turns 0.5 into 2/3, then the alpha correction with the
        // published 1.8 ratios (-0.894594550, -0.324668258) gives 2/3 + 2/9 * (-0.8946 * 2/3 - 0.3247).
        double c = 2.0 / 3;
        double expected = c + (c * (1 - c) * ((-0.894594550 * c) - 0.324668258));
        Assert.AreEqual(expected * 255, table[128], 1.0);

        // With gamma 1.0 and no contrast the correction is the identity.
        GlyphRendering.BuildCorrection(1.0f, 0f, table);
        for (int i = 0; i < 256; i++)
        {
            Assert.AreEqual(i, table[i]);
        }

        using var text = new DirectWriteTextSystem();
        TextTestSupport.AppendMeasurement($"system rendering parameters: gamma {text.Rendering.Gamma}, grayscale enhanced contrast {text.Rendering.GrayscaleEnhancedContrast}; coverage 128 -> {text.Rendering.Correct[128]}");
    }

    /// <summary>
    /// Rasterises every glyph of a line, composites the masks at the positions shaping reported, and compares with
    /// DirectWrite rasterising each of the layout's glyph runs in one piece at its exact position. A sign error, a
    /// misplaced origin, a wrong right-to-left conversion or a wrong subpixel convention moves glyphs by whole or
    /// fractional pixels and produces differences of up to 255.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Tolerance: both images use the same rendering mode, grid fitting, anti-aliasing and correction table, and
    /// glyphs at the same fractional positions (DirectWrite's pen positions computed in float on one side, the
    /// shaped positions in double on the other, which differ by far less than DirectWrite's own subpixel
    /// resolution). So wherever only one glyph has ink the images must agree to within one level (8-bit rounding).
    /// </para>
    /// <para>
    /// Where the ink of two glyphs overlaps (joined Arabic letters, a mark over its base) they cannot agree exactly,
    /// and no glyph-cache renderer can: DirectWrite fills the union of a run's outlines in one pass, while composited
    /// masks combine with source-over. Those pixels are checked against the bound that relation implies (applied to
    /// corrected coverage, which the correction's monotonicity preserves up to rounding), and must be rare.
    /// </para>
    /// <para>
    /// A glyph whose device-pixel <see cref="ShapedGlyph.Y"/> is fractional has to be placed at a rounded row,
    /// because the contract has no vertical subpixel offset; DirectWrite draws it at the exact position. Around such
    /// glyphs only the ink total is compared.
    /// </para>
    /// </remarks>
    [TestMethod]
    public void CompositedGlyphsReproduceDirectWriteLineRendering()
    {
        using var text = new DirectWriteTextSystem();
        var cases = new (string Name, string Text, FontDescriptor Font, float Size, float Scale, double OriginX)[]
        {
            ("latin", "Hello, World! fi ffl AVAWAY 0123", new FontDescriptor("Segoe UI"), 24, 2, 7.3),
            ("system", "Hello, World! 你好，世界 0123", new FontDescriptor(), 16, 1.5f, 3.7),
            ("cjk", "Clicked 3 次 — 点击了三次", new FontDescriptor("Segoe UI"), 16, 2, 5.6),
            ("rtl", "abc שלום مرحبا بالعالم def", new FontDescriptor(), 20, 2, 3.0),
            ("rtl-paragraph", "مرحبا بالعالم! abc 123", new FontDescriptor(), 20, 1, 2.2),
            ("marks", "e\u0301 q\u0301 n\u0303 x\U0001D400y", new FontDescriptor("Segoe UI"), 24, 1, 2.45),
            ("bold-italic", "Bold Italic Weight", new FontDescriptor("Segoe UI", 700, true), 18, 3, 11.9),
            ("consolas", "Consolas 1.25x {}[]", new FontDescriptor("Consolas"), 15, 1.25f, 4.2),
        };

        foreach (var c in cases)
        {
            FontId font = text.ResolveFont(c.Font);
            ShapedLine line = text.ShapeLine(c.Text, font, c.Size);
            int width = (int)Math.Ceiling(c.OriginX + ((line.Width + 4) * c.Scale));
            int height = (int)Math.Ceiling((line.Ascent + line.Descent + 8) * c.Scale);
            int baseline = (int)Math.Round((line.Ascent + 4) * c.Scale);

            CoverageImage composed = TextTestSupport.ComposeLine(text, line, c.Size, c.Scale, c.OriginX, baseline, width, height);
            CoverageImage reference = TextTestSupport.DrawReference(text, c.Text, font, c.Size, c.Scale, c.OriginX, baseline, width, height);
            composed.WritePgm(Path.Combine(TextTestSupport.SamplesDirectory, $"line-{c.Name}.pgm"));
            reference.WritePgm(Path.Combine(TextTestSupport.SamplesDirectory, $"line-{c.Name}-directwrite.pgm"));

            int singleMaxError = 0, overlapPixels = 0, overlapMaxError = 0, roundedPixels = 0, roundedMaxError = 0;
            long roundedInk = 0, roundedReferenceInk = 0;
            for (int i = 0; i < composed.Pixels.Length; i++)
            {
                int ours = composed.Pixels[i];
                int directWrite = reference.Pixels[i];
                int layers = composed.Layers[i];
                if (composed.Rounded[i])
                {
                    roundedPixels++;
                    roundedMaxError = Math.Max(roundedMaxError, Math.Abs(ours - directWrite));
                    roundedInk += ours;
                    roundedReferenceInk += directWrite;
                    continue;
                }

                if (layers <= 1)
                {
                    singleMaxError = Math.Max(singleMaxError, Math.Abs(ours - directWrite));
                    continue;
                }

                // Where n glyphs' ink overlaps, DirectWrite fills the union of their outlines (coverage u, at least
                // each glyph's own), while compositing applies source-over n times. So u <= ours, and since each
                // glyph's coverage is at most u, ours <= 1 - (1 - u)^n.
                overlapPixels++;
                overlapMaxError = Math.Max(overlapMaxError, Math.Abs(ours - directWrite));
                double unionBound = 255 * (1 - Math.Pow(1 - (directWrite / 255.0), layers));
                Assert.IsTrue(ours >= (directWrite * 0.6) - 2 && ours <= unionBound + 2, $"{c.Name}: overlap pixel {i % width},{i / width}: {ours} vs DirectWrite {directWrite} with {layers} layers");
            }

            TextTestSupport.AppendMeasurement(
                $"composite {c.Name}: {width}x{height}, {line.Glyphs.Length} glyphs, max error {singleMaxError} where one glyph has ink, " +
                $"{overlapPixels} pixels where glyph inks overlap (max difference {overlapMaxError}), " +
                $"{roundedPixels} pixels near vertically rounded glyphs (max difference {roundedMaxError}, ink {roundedInk} vs {roundedReferenceInk}), " +
                $"ink {composed.Ink} vs {reference.Ink}");
            Assert.IsTrue(reference.Ink > 1000, $"{c.Name}: the reference has no ink.");
            Assert.AreEqual(roundedReferenceInk, roundedInk, (roundedReferenceInk * 0.02) + 255, $"{c.Name}: a rounded glyph lost or gained ink");
            Assert.IsTrue(singleMaxError <= 1, $"{c.Name}: max error {singleMaxError} where one glyph has ink");
            Assert.IsTrue(overlapPixels * 100 < composed.Pixels.Length, $"{c.Name}: {overlapPixels} overlap pixels is implausibly many");
        }
    }

    /// <summary>A few glyph masks and lines written as PGM samples, for inspection.</summary>
    [TestMethod]
    public void WriteSampleImages()
    {
        using var text = new DirectWriteTextSystem();
        const string str = "Fuju 浮具 — Hello, World! שלום مرحبا";
        foreach (float scale in (float[])[1, 2])
        {
            ShapedLine line = text.ShapeLine(str, default, 18);
            int width = (int)Math.Ceiling((line.Width + 8) * scale);
            int height = (int)Math.Ceiling((line.Ascent + line.Descent + 8) * scale);
            CoverageImage image = TextTestSupport.ComposeLine(text, line, 18, scale, 4 * scale, (int)Math.Round((line.Ascent + 4) * scale), width, height);
            string path = Path.Combine(TextTestSupport.SamplesDirectory, $"sample-system-18px-x{scale}.pgm");
            image.WritePgm(path);
            Assert.IsTrue(File.Exists(path) && image.Ink > 1000);
        }
    }

    internal static bool Same(GlyphBitmap a, GlyphBitmap b) =>
        a.Width == b.Width && a.Height == b.Height && a.Left == b.Left && a.Top == b.Top && a.Coverage.AsSpan().SequenceEqual(b.Coverage);

    private static double CentroidX(GlyphBitmap bitmap)
    {
        double sum = 0, weighted = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                byte c = bitmap.Coverage[(y * bitmap.Width) + x];
                sum += c;
                weighted += c * (bitmap.Left + x + 0.5);
            }
        }

        return weighted / sum;
    }

    /// <summary>A tight mask has ink in its first and last row and column.</summary>
    internal static void AssertTight(GlyphBitmap bitmap)
    {
        bool top = false, bottom = false, left = false, right = false;
        for (int x = 0; x < bitmap.Width; x++)
        {
            top |= bitmap.Coverage[x] != 0;
            bottom |= bitmap.Coverage[((bitmap.Height - 1) * bitmap.Width) + x] != 0;
        }

        for (int y = 0; y < bitmap.Height; y++)
        {
            left |= bitmap.Coverage[y * bitmap.Width] != 0;
            right |= bitmap.Coverage[(y * bitmap.Width) + bitmap.Width - 1] != 0;
        }

        Assert.IsTrue(top && bottom && left && right, "The mask is not tight.");
    }
}
