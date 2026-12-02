using Fuju.Apple.Typography;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed unsafe class ShapingTests
{
    [TestMethod]
    public void HelloShapesToFiveGlyphsInOrder()
    {
        using var text = new CoreTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        ShapedLine line = text.ShapeLine("Hello", font, 24);

        Assert.AreEqual(5, line.Glyphs.Length);
        for (int i = 0; i < 5; i++)
        {
            ShapedGlyph g = line.Glyphs[i];
            Assert.AreEqual(i, g.Cluster);
            Assert.AreEqual(font, g.Font);
            Assert.AreEqual(0f, g.Y);
            Assert.AreNotEqual((ushort)0, g.Glyph, "No glyph may be .notdef.");
            if (i > 0)
            {
                Assert.IsTrue(g.X > line.Glyphs[i - 1].X, "Pen positions increase.");
            }
        }

        Assert.AreEqual(0f, line.Glyphs[0].X);
        ShapedGlyph last = line.Glyphs[^1];
        double advance = Advance(text, last, 24);
        Assert.AreEqual(last.X + advance, line.Width, 0.01, "The width is the last pen position plus its advance.");
    }

    [TestMethod]
    public void WidthScalesLinearlyWithSize()
    {
        using var text = new CoreTextSystem();

        // Helvetica has no optical sizes and no size-dependent tracking: widths are exactly proportional.
        FontId helvetica = text.ResolveFont(new FontDescriptor("Helvetica"));
        float h12 = text.ShapeLine("Hello, World", helvetica, 12).Width;
        Assert.AreEqual(h12 * 2, text.ShapeLine("Hello, World", helvetica, 24).Width, h12 * 2 * 1e-4);
        Assert.AreEqual(h12 * 4, text.ShapeLine("Hello, World", helvetica, 48).Width, h12 * 4 * 1e-4);

        // San Francisco tracks by point size (looser when small, tighter when large) and switches optical size,
        // so it is not proportional: "Hello, World" at 48 px is 12% narrower than four times 12 px. That this
        // is Core Text's own behaviour is checked by ResizedSystemFontMatchesNativeInterfaceFont.
        // What holds is that width grows with size and stays within 15% of proportional.
        float perPixelAt12 = text.ShapeLine("Hello, World", default, 12).Width / 12;
        float previous = 0;
        for (float size = 8; size <= 64; size += 4)
        {
            float width = text.ShapeLine("Hello, World", default, size).Width;
            Assert.IsTrue(width > previous, $"size {size}");
            Assert.AreEqual(1.0, width / (size * perPixelAt12), 0.15, $"size {size}");
            previous = width;
        }
    }

    [TestMethod]
    public void AscentAndDescentArePlausible()
    {
        using var text = new CoreTextSystem();
        ShapedLine line = text.ShapeLine("Hxgp", default, 20);

        Assert.IsTrue(line.Ascent is > 14 and < 24, $"ascent {line.Ascent}");
        Assert.IsTrue(line.Descent is > 2 and < 8, $"descent {line.Descent}");
        Assert.AreEqual(line.Ascent * 2, text.ShapeLine("Hxgp", default, 40).Ascent, 0.01);
    }

    [TestMethod]
    public void LatinAndCjkShapeWithFallbackFont()
    {
        using var text = new CoreTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        const string str = "Clicked 3 次";
        ShapedLine line = text.ShapeLine(str, font, 16);

        Assert.AreEqual(str.Length, line.Glyphs.Length);
        var fonts = new HashSet<FontId>();
        for (int i = 0; i < line.Glyphs.Length; i++)
        {
            ShapedGlyph g = line.Glyphs[i];
            Assert.AreNotEqual((ushort)0, g.Glyph, $"Glyph {i} is .notdef.");
            Assert.AreEqual(i, g.Cluster);
            fonts.Add(g.Font);
        }

        Assert.IsTrue(fonts.Count >= 2, "The CJK character comes from a fallback font.");
        FontId cjk = line.Glyphs[^1].Font;
        Assert.AreNotEqual(font, cjk);
        Assert.AreNotEqual("LastResort", text.GetPostScriptName(cjk));
        Assert.IsTrue(line.Width > line.Glyphs[^1].X);

        // The fallback face is registered once, not per call or per size. (At large sizes Core Text switches
        // to PingFang's separate Display face, which is a different face and gets its own id.)
        int count = text.FontCount;
        Assert.AreEqual(cjk, text.ShapeLine(str, font, 16).Glyphs[^1].Font);
        Assert.AreEqual(cjk, text.ShapeLine(str, font, 15).Glyphs[^1].Font, "A face is the same at every size.");
        Assert.AreEqual(count, text.FontCount);
    }

    [TestMethod]
    public void CombiningMarksReportClusterOfTheirBase()
    {
        using var text = new CoreTextSystem();

        // A decomposed é: whether Core Text composes it or positions a mark, nothing maps beyond index 1.
        ShapedLine composed = text.ShapeLine("éx", default, 24);
        Assert.AreEqual(0, composed.Glyphs[0].Cluster);
        Assert.AreEqual(2, composed.Glyphs[^1].Cluster);
        foreach (ShapedGlyph g in composed.Glyphs)
        {
            Assert.IsTrue(g.Cluster is 0 or 1 or 2);
        }

        // q with an acute has no precomposed form: the mark is its own glyph, attached at its own index.
        ShapedLine marked = text.ShapeLine("q́z", default, 24);
        Assert.AreEqual(0, marked.Glyphs[0].Cluster);
        Assert.AreEqual(2, marked.Glyphs[^1].Cluster);
        AssertClustersNonDecreasing(marked);
        Assert.IsTrue(marked.Glyphs[^1].X > marked.Glyphs[0].X);
    }

    [TestMethod]
    public void SurrogatePairsReportTheIndexOfTheHighSurrogate()
    {
        using var text = new CoreTextSystem();

        // U+1D400 MATHEMATICAL BOLD CAPITAL A, outside the BMP.
        ShapedLine math = text.ShapeLine("x\U0001D400y", default, 24);
        CollectionAssert.AreEqual(new[] { 0, 1, 3 }, Clusters(math));

        // U+1F600 GRINNING FACE, a colour emoji.
        ShapedLine emoji = text.ShapeLine("a\U0001F600b", default, 24);
        CollectionAssert.AreEqual(new[] { 0, 1, 3 }, Clusters(emoji));
        Assert.IsTrue(text.IsColorFont(emoji.Glyphs[1].Font));
        Assert.IsFalse(text.IsColorFont(emoji.Glyphs[0].Font));
        Assert.IsTrue(emoji.Glyphs[2].X > emoji.Glyphs[1].X + 10, "The emoji has a real advance.");
    }

    [TestMethod]
    public void HebrewComesBackInVisualOrder()
    {
        using var text = new CoreTextSystem();
        ShapedLine line = text.ShapeLine("שלום", default, 24);

        CollectionAssert.AreEqual(new[] { 3, 2, 1, 0 }, Clusters(line), "The leftmost glyph is the last character.");
        AssertXIncreasing(line);
        Assert.AreEqual(0f, line.Glyphs[0].X);
    }

    [TestMethod]
    public void MixedDirectionLineIsInVisualOrder()
    {
        using var text = new CoreTextSystem();
        ShapedLine line = text.ShapeLine("abc שלום def", default, 24);

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 7, 6, 5, 4, 8, 9, 10, 11 }, Clusters(line));
        AssertXIncreasing(line);
    }

    [TestMethod]
    public void ArabicComesBackInVisualOrder()
    {
        using var text = new CoreTextSystem();
        const string str = "مرحبا";
        ShapedLine line = text.ShapeLine(str, default, 24);

        Assert.AreEqual(str.Length - 1, line.Glyphs[0].Cluster, "The leftmost glyph belongs to the last letter.");
        Assert.AreEqual(0, line.Glyphs[^1].Cluster, "The rightmost glyph belongs to the first letter.");
        Assert.IsTrue(line.Glyphs[^1].X > line.Glyphs[0].X);
        for (int i = 1; i < line.Glyphs.Length; i++)
        {
            Assert.IsTrue(line.Glyphs[i].Cluster <= line.Glyphs[i - 1].Cluster, "Clusters fall from left to right.");
        }
    }

    [TestMethod]
    public void EmptyTextHasNoGlyphsAndZeroWidth()
    {
        using var text = new CoreTextSystem();
        ShapedLine line = text.ShapeLine("", default, 24);
        ShapedLine reference = text.ShapeLine("H", default, 24);

        Assert.AreEqual(0, line.Glyphs.Length);
        Assert.AreEqual(0f, line.Width);
        Assert.AreEqual(reference.Ascent, line.Ascent, "An empty line keeps the font's height.");
        Assert.AreEqual(reference.Descent, line.Descent);
    }

    [TestMethod]
    public void LineBreaksAreNotInterpreted()
    {
        using var text = new CoreTextSystem();
        ShapedLine line = text.ShapeLine("a\nb", default, 24);

        Assert.AreEqual(0, line.Glyphs[0].Cluster);
        Assert.AreEqual(2, line.Glyphs[^1].Cluster);
        Assert.AreEqual(0f, line.Glyphs[^1].Y, "Everything stays on one baseline.");
        Assert.IsTrue(line.Glyphs[^1].X > line.Glyphs[0].X);
    }

    [TestMethod]
    public void InvalidArgumentsThrow()
    {
        using var text = new CoreTextSystem();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", new FontId(9999), 12));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", new FontId(-1), 12));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", default, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", default, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", default, float.PositiveInfinity));

        var buffer = new GlyphBuffer();
        Assert.ThrowsExactly<ArgumentNullException>(() => text.ShapeRun("a", new ShapingRun(0, 1, default, 12, 0), null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("a", new ShapingRun(0, 1, new FontId(9999), 12, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("a", new ShapingRun(0, 1, default, 0, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("a", new ShapingRun(2, 1, default, 12, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("a", new ShapingRun(0, 2, default, 12, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.GetFontMetrics(new FontId(9999), 12));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.GetFontMetrics(default, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeColorGlyph(new FontId(9999), 0, 12, 1, 0, Color.Black));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeColorGlyph(default, 0, 12, 0, 0, Color.Black));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.RasterizeColorGlyph(default, 0, 12, 1, float.NaN, Color.Black));
    }

    [TestMethod]
    public void DisposedSystemThrows()
    {
        var text = new CoreTextSystem();
        text.Dispose();
        text.Dispose();
        var buffer = new GlyphBuffer();
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ShapeLine("a", default, 12));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ShapeRun("a", new ShapingRun(0, 1, default, 12, 0), buffer));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.GetFontMetrics(default, 12));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.RasterizeGlyph(default, 0, 12, 1, 0));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.RasterizeColorGlyph(default, 0, 12, 1, 0, Color.Black));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.AddFont([]));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ResolveFont(new FontDescriptor()));
    }

    internal static double Advance(CoreTextSystem text, ShapedGlyph glyph, float size)
    {
        ushort id = glyph.Glyph;
        return CoreText.CTFontGetAdvancesForGlyphs(text.GetCoreTextFont(glyph.Font, size), CoreText.kCTFontOrientationHorizontal, &id, null, 1);
    }

    private static int[] Clusters(ShapedLine line)
    {
        var clusters = new int[line.Glyphs.Length];
        for (int i = 0; i < clusters.Length; i++)
        {
            clusters[i] = line.Glyphs[i].Cluster;
        }

        return clusters;
    }

    private static void AssertXIncreasing(ShapedLine line)
    {
        for (int i = 1; i < line.Glyphs.Length; i++)
        {
            Assert.IsTrue(line.Glyphs[i].X > line.Glyphs[i - 1].X, $"Glyph {i} is not right of glyph {i - 1}.");
        }
    }

    private static void AssertClustersNonDecreasing(ShapedLine line)
    {
        for (int i = 1; i < line.Glyphs.Length; i++)
        {
            Assert.IsTrue(line.Glyphs[i].Cluster >= line.Glyphs[i - 1].Cluster);
        }
    }
}
