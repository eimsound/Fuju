using System.Text;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Typography.Rasterization;

/// <summary>
/// Real outlines read from system font files (TrueType 'glyf' outlines), compared with the exact
/// non-zero reference. Inconclusive where the fonts are missing.
/// </summary>
[TestClass]
public sealed class RealGlyphTests
{
    private const string Arial = "/System/Library/Fonts/Supplemental/Arial.ttf";
    private const string ArialUnicode = "/System/Library/Fonts/Supplemental/Arial Unicode.ttf";

    // A variable font whose default instance keeps overlapping contours (stems and bars drawn separately).
    private const string SanFrancisco = "/System/Library/Fonts/SFNS.ttf";

    // As OutlineRasterizerTests.CurveBound: polygon error plus the flattening tolerance.
    private const double Bound = 2.75;

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(Arial, "agR@&%e8é")]
    [DataRow(ArialUnicode, "鬱永國あ한")]
    [DataRow(SanFrancisco, "agHEBR@&e8kx")]
    public void GlyphsMatchTheExactReference(string file, string text)
    {
        (double worst, int beyond, int edges) = Compare(Open(file), text, new OutlineRasterizer());
        TestContext.WriteLine($"{Path.GetFileName(file)}: worst {worst:F2} levels; {beyond} of {edges} edge pixels beyond {Bound}");
        Assert.IsLessThanOrEqualTo(Bound, worst);
    }

    [TestMethod]
    public void OverlapsOfAVariableFontNeedTheExactPass()
    {
        // Without it, the pixels where SF's overlapping strokes meet come out too dark.
        (double worst, int beyond, int edges) = Compare(Open(SanFrancisco), "agHEBR@&e8kx", new OutlineRasterizer { ResolvesOverlaps = false });
        TestContext.WriteLine($"SFNS.ttf without the exact pass: worst {worst:F2} levels; {beyond} of {edges} edge pixels beyond {Bound}");
        Assert.IsGreaterThan(Bound, worst);
    }

    [TestMethod]
    public void VectorAndScalarPassesAgreeOnRealGlyphs()
    {
        TrueTypeOutlines font = Open(ArialUnicode);
        var vector = new OutlineRasterizer { UseVectors = true };
        var scalar = new OutlineRasterizer { UseVectors = false };
        foreach (Rune rune in "鬱永國あ한Ag".EnumerateRunes())
        {
            TestPath path = PathOf(font, rune);
            foreach (float size in (float[])[9, 16, 48, 200])
            {
                var transform = OutlineTransform.ForFontUnits(font.UnitsPerEm, size, 1.5f, 0.6f);
                CollectionAssert.AreEqual(path.Rasterize(scalar, transform).Coverage, path.Rasterize(vector, transform).Coverage);
            }
        }
    }

    private static (double Worst, int Beyond, int Edges) Compare(TrueTypeOutlines font, string text, OutlineRasterizer rasterizer)
    {
        double worst = 0;
        int beyond = 0, edges = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            TestPath path = PathOf(font, rune);
            foreach (float size in (float[])[12, 16, 48])
            {
                foreach (float scale in (float[])[1, 2])
                {
                    var transform = OutlineTransform.ForFontUnits(font.UnitsPerEm, size, scale, 0.3f);
                    GlyphBitmap mask = path.Rasterize(rasterizer, transform);
                    Assert.AreNotEqual(0, mask.Width, $"{rune} has no ink");
                    var contours = path.Flatten(transform);
                    int left = mask.Left - 1, top = mask.Top - 1, width = mask.Width + 2, height = mask.Height + 2;
                    double[] reference = ReferenceRasterizer.Coverage(contours, left, top, width, height);
                    for (int i = 0; i < reference.Length; i++)
                    {
                        double expected = 255 * Math.Min(1, reference[i]);
                        double error = Math.Abs(expected - ReferenceRasterizer.Sample(mask, left + (i % width), top + (i / width)));
                        worst = Math.Max(worst, error);
                        beyond += error > Bound ? 1 : 0;
                        edges += expected is > 0 and < 255 ? 1 : 0;
                    }
                }
            }
        }

        return (worst, beyond, edges);
    }

    private static TestPath PathOf(TrueTypeOutlines font, Rune rune)
    {
        int glyph = font.GlyphFor(rune.Value);
        Assert.AreNotEqual(0, glyph, $"no glyph for {rune}");
        (OutlineVerb[] verbs, float[] coordinates) = font.Outline(glyph);
        var path = new TestPath();
        path.Verbs.AddRange(verbs);
        path.Coordinates.AddRange(coordinates);
        return path;
    }

    private static TrueTypeOutlines Open(string file)
    {
        TrueTypeOutlines? font = TrueTypeOutlines.TryOpen(file);
        if (font is null)
        {
            Assert.Inconclusive($"{file} is not available");
        }

        return font!;
    }
}
