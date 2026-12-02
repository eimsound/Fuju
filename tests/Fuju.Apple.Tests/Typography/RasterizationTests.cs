using Fuju.Apple.Typography;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed unsafe class RasterizationTests
{
    [TestMethod]
    public void CapitalLetterHasFullAndPartialCoverageWithinFontMetrics()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph h = text.ShapeLine("H", default, 24).Glyphs[0];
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
        void* font = text.GetCoreTextFont(h.Font, 24);
        double capHeight = CoreText.CTFontGetCapHeight(font) * 2;
        CGRect bounds;
        ushort glyph = h.Glyph;
        CoreText.CTFontGetBoundingRectsForGlyphs(font, CoreText.kCTFontOrientationHorizontal, &glyph, &bounds, 1);

        // One pixel of anti-aliasing and one of smoothing dilation on each edge.
        const double edge = 2;
        Assert.AreEqual(-capHeight, bitmap.Top, edge, "top");
        Assert.AreEqual(0, bitmap.Top + bitmap.Height, edge, "bottom");
        Assert.AreEqual(bounds.Origin.X * 2, bitmap.Left, edge, "left");
        Assert.AreEqual((bounds.Origin.X + bounds.Size.Width) * 2, bitmap.Left + bitmap.Width, edge, "right");
    }

    [TestMethod]
    public void SpaceGivesEmptyBitmap()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph space = text.ShapeLine(" ", default, 24).Glyphs[0];
        GlyphBitmap bitmap = text.RasterizeGlyph(space.Font, space.Glyph, 24, 2, 0.5f);

        Assert.AreEqual(0, bitmap.Width);
        Assert.AreEqual(0, bitmap.Height);
        Assert.AreEqual(0, bitmap.Coverage.Length);
    }

    [TestMethod]
    public void SubpixelOffsetsGiveDifferentBitmaps()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph o = text.ShapeLine("o", default, 14).Glyphs[0];
        GlyphBitmap[] variants = new GlyphBitmap[4];
        for (int i = 0; i < 4; i++)
        {
            variants[i] = text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, i * 0.25f);
        }

        for (int i = 0; i < 4; i++)
        {
            for (int j = i + 1; j < 4; j++)
            {
                Assert.IsFalse(Same(variants[i], variants[j]), $"Offsets {i * 0.25} and {j * 0.25} rasterise identically.");
            }
        }

        // The ink moves right with the offset: its horizontal centroid increases by about the offset.
        double c0 = CentroidX(variants[0]);
        double c2 = CentroidX(variants[2]);
        Assert.AreEqual(0.5, c2 - c0, 0.1);
    }

    [TestMethod]
    public void OutOfRangeSubpixelOffsetsAreClamped()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph o = text.ShapeLine("o", default, 14).Glyphs[0];

        Assert.IsTrue(Same(text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, 0), text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, -0.25f)));
        Assert.IsTrue(Same(text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, 0.99999994f), text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, 1f)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, 14, 2, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, 14, 0, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeGlyph(o.Font, o.Glyph, -1, 2, 0));
    }

    /// <summary>
    /// Doubling the scale doubles the outline; each of a mask's two edges is rounded out to a whole pixel at
    /// either scale, so the doubled scale-1 size and the scale-2 size can differ by up to two pixels.
    /// </summary>
    [TestMethod]
    public void ScaleTwoDoublesTheDimensions()
    {
        using var text = new CoreTextSystem();
        ShapedLine line = text.ShapeLine("HAgW", default, 20);
        foreach (ShapedGlyph g in line.Glyphs)
        {
            GlyphBitmap one = text.RasterizeGlyph(g.Font, g.Glyph, 20, 1, 0);
            GlyphBitmap two = text.RasterizeGlyph(g.Font, g.Glyph, 20, 2, 0);
            Assert.AreEqual(one.Width * 2, two.Width, 2, "width");
            Assert.AreEqual(one.Height * 2, two.Height, 2, "height");
            Assert.AreEqual(one.Left * 2, two.Left, 2, "left");
            Assert.AreEqual(one.Top * 2, two.Top, 2, "top");
        }
    }

    [TestMethod]
    public void FallbackGlyphRasterisesFromItsOwnFace()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph cjk = text.ShapeLine("次", default, 24).Glyphs[0];
        Assert.AreNotEqual(default, cjk.Font);

        GlyphBitmap bitmap = text.RasterizeGlyph(cjk.Font, cjk.Glyph, 24, 2, 0);
        Assert.IsTrue(bitmap.Width > 30 && bitmap.Height > 30, $"{bitmap.Width}x{bitmap.Height}");
        AssertTight(bitmap);
    }

    /// <summary>Colour emoji are deliberately left blank until there is a colour-sprite path.</summary>
    [TestMethod]
    public void ColourEmojiGiveEmptyBitmap()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph emoji = text.ShapeLine("\U0001F600", default, 24).Glyphs[0];
        Assert.IsTrue(text.IsColorFont(emoji.Font));

        GlyphBitmap bitmap = text.RasterizeGlyph(emoji.Font, emoji.Glyph, 24, 2, 0);
        Assert.AreEqual(0, bitmap.Width);
        Assert.AreEqual(0, bitmap.Coverage.Length);
    }

    [TestMethod]
    public void LargeGlyphsUseATemporaryContext()
    {
        using var text = new CoreTextSystem();
        ShapedGlyph w = text.ShapeLine("W", default, 500).Glyphs[0];
        GlyphBitmap big = text.RasterizeGlyph(w.Font, w.Glyph, 500, 3, 0);
        Assert.IsTrue(big.Width > 1024, $"width {big.Width}");
        AssertTight(big);

        // The retained context still works afterwards.
        GlyphBitmap small = text.RasterizeGlyph(w.Font, w.Glyph, 12, 2, 0);
        Assert.IsTrue(small.Width is > 10 and < 40);
    }

    /// <summary>
    /// Rasterises every glyph of a line, composites the masks at the positions shaping reported, and compares
    /// with Core Text drawing the whole line itself. A sign error, a misplaced origin or a wrong subpixel
    /// convention moves glyphs by whole or fractional pixels and produces differences of up to 255.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Tolerance: both images come from contexts configured by <see cref="GlyphRendering.Configure"/> and the same
    /// exact fractional glyph positions, so wherever only one glyph has ink the images must agree to within one
    /// level (8-bit rounding); in practice they are identical.
    /// </para>
    /// <para>
    /// Where the ink of two glyphs overlaps (joined Arabic letters, a mark over its base) they cannot agree
    /// exactly, and no glyph-cache renderer can: Core Graphics fills the union of the outlines of a run in one
    /// pass, while composited masks combine with source-over, so a pixel of an anti-aliased edge covered 32% by
    /// both glyphs is 32% in Core Text's image and 54% composited. Those pixels are checked against the bound that
    /// relation implies, and must be rare.
    /// </para>
    /// <para>
    /// A glyph whose device-pixel <see cref="ShapedGlyph.Y"/> is fractional (a combining mark Core Text raises
    /// by 1.22 pixels, say) has to be placed at a rounded row, because the contract has no vertical subpixel
    /// offset; Core Text draws it at the exact position. Around such glyphs only the ink total is compared.
    /// </para>
    /// </remarks>
    [TestMethod]
    public void CompositedGlyphsReproduceCoreTextLineDrawing()
    {
        using var text = new CoreTextSystem();
        var cases = new (string Name, string Text, FontDescriptor Font, float Size, float Scale, double OriginX)[]
        {
            ("latin", "Hello, World! fi ffl AVAWAY 0123", new FontDescriptor(), 24, 2, 7.3),
            ("cjk", "Clicked 3 次 — 点击了三次", new FontDescriptor(), 16, 2, 5.6),
            ("rtl", "abc שלום مرحبا بالعالم def", new FontDescriptor(), 20, 2, 3.0),
            ("marks", "é q́ ñ x\U0001D400y", new FontDescriptor(), 24, 1, 2.45),
            ("bold-italic", "Bold Italic Weight", new FontDescriptor(null, 700, true), 18, 3, 11.9),
            ("helvetica", "Helvetica Neue 1.5x", new FontDescriptor("Helvetica Neue"), 15, 1.5f, 4.2),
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
            reference.WritePgm(Path.Combine(TextTestSupport.SamplesDirectory, $"line-{c.Name}-coretext.pgm"));

            int singleMaxError = 0, overlapPixels = 0, overlapMaxError = 0, roundedPixels = 0, roundedMaxError = 0;
            long roundedInk = 0, roundedReferenceInk = 0;
            for (int i = 0; i < composed.Pixels.Length; i++)
            {
                int ours = composed.Pixels[i];
                int coreText = reference.Pixels[i];
                int layers = composed.Layers[i];
                if (composed.Rounded[i])
                {
                    roundedPixels++;
                    roundedMaxError = Math.Max(roundedMaxError, Math.Abs(ours - coreText));
                    roundedInk += ours;
                    roundedReferenceInk += coreText;
                    continue;
                }

                if (layers <= 1)
                {
                    singleMaxError = Math.Max(singleMaxError, Math.Abs(ours - coreText));
                    continue;
                }

                // Where n glyphs' ink overlaps, Core Graphics fills the union of their outlines (coverage u, at
                // least each glyph's own), while compositing applies source-over n times. So u <= ours, and
                // since each glyph's coverage is at most u, ours <= 1 - (1 - u)^n.
                overlapPixels++;
                overlapMaxError = Math.Max(overlapMaxError, Math.Abs(ours - coreText));
                double unionBound = 255 * (1 - Math.Pow(1 - (coreText / 255.0), layers));
                Assert.IsTrue(ours >= coreText - 1 && ours <= unionBound + 1, $"{c.Name}: overlap pixel {i % width},{i / width}: {ours} vs Core Text {coreText} with {layers} layers");
            }

            TextTestSupport.AppendMeasurement(
                $"composite {c.Name}: {width}x{height}, max error {singleMaxError} where one glyph has ink, " +
                $"{overlapPixels} pixels where glyph inks overlap (max difference {overlapMaxError}), " +
                $"{roundedPixels} pixels near vertically rounded glyphs (max difference {roundedMaxError}, ink {roundedInk} vs {roundedReferenceInk}), " +
                $"ink {composed.Ink} vs {reference.Ink}");
            Assert.IsTrue(reference.Ink > 1000, $"{c.Name}: the reference has no ink.");
            Assert.AreEqual(roundedReferenceInk, roundedInk, (roundedReferenceInk * 0.01) + 255, $"{c.Name}: a rounded glyph lost or gained ink");
            Assert.IsTrue(singleMaxError <= 1, $"{c.Name}: max error {singleMaxError} where one glyph has ink");
            Assert.IsTrue(overlapPixels * 200 < composed.Pixels.Length, $"{c.Name}: {overlapPixels} overlap pixels is implausibly many");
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
    private static void AssertTight(GlyphBitmap bitmap)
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
