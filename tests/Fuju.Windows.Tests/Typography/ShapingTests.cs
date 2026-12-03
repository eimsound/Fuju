using Fuju.Typography;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed class ShapingTests
{
    [TestMethod]
    public void HelloShapesToFiveGlyphsInOrder()
    {
        using var text = new DirectWriteTextSystem();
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
        Assert.AreEqual(last.X + TextTestSupport.Advance(text, last, 24), line.Width, 0.01, "The width is the last pen position plus its advance.");
    }

    [TestMethod]
    public void WidthScalesLinearlyWithSize()
    {
        using var text = new DirectWriteTextSystem();

        // Natural measuring mode: advances are unhinted design advances, so widths are exactly proportional
        // (DirectWrite applies no optical sizes or size-dependent tracking).
        foreach (FontDescriptor descriptor in (FontDescriptor[])[new(), new("Segoe UI"), new("Consolas")])
        {
            FontId font = text.ResolveFont(descriptor);
            float w12 = text.ShapeLine("Hello, World", font, 12).Width;
            Assert.AreEqual(w12 * 2, text.ShapeLine("Hello, World", font, 24).Width, w12 * 2 * 1e-4, descriptor.Family);
            Assert.AreEqual(w12 * 4, text.ShapeLine("Hello, World", font, 48).Width, w12 * 4 * 1e-4, descriptor.Family);
            Assert.AreEqual(w12 * 0.75, text.ShapeLine("Hello, World", font, 9).Width, w12 * 1e-4, descriptor.Family);
        }
    }

    [TestMethod]
    public void AscentAndDescentArePlausible()
    {
        using var text = new DirectWriteTextSystem();
        foreach (FontDescriptor descriptor in (FontDescriptor[])[new(), new("Segoe UI")])
        {
            FontId font = text.ResolveFont(descriptor);
            ShapedLine line = text.ShapeLine("Hxgp", font, 20);
            Assert.IsTrue(line.Ascent is > 14 and < 26, $"{descriptor.Family}: ascent {line.Ascent}");
            Assert.IsTrue(line.Descent is > 2 and < 8, $"{descriptor.Family}: descent {line.Descent}");
            Assert.AreEqual(line.Ascent * 2, text.ShapeLine("Hxgp", font, 40).Ascent, 0.01);

            // The font's own ascent and descent (DWRITE_FONT_METRICS, the OS/2 Windows metrics).
            var metrics = TextTestSupport.Metrics(text, font);
            Assert.AreEqual(metrics.Ascent * 20.0 / metrics.DesignUnitsPerEm, line.Ascent, 1e-3);
            Assert.AreEqual(metrics.Descent * 20.0 / metrics.DesignUnitsPerEm, line.Descent, 1e-3);
        }
    }

    [TestMethod]
    public void LatinAndCjkShapeWithFallbackFont()
    {
        using var text = new DirectWriteTextSystem();

        // Segoe UI has no CJK; the system interface font may (Microsoft YaHei UI on a Chinese system).
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));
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
        Assert.AreEqual(font, line.Glyphs[0].Font);
        Assert.IsTrue(line.Width > line.Glyphs[^1].X + 10);

        // The line is as tall as the tallest font on it.
        Assert.IsTrue(line.Ascent >= text.ShapeLine("Clicked", font, 16).Ascent);

        // The fallback face is registered once, not per call or per size.
        int count = text.FontCount;
        Assert.AreEqual(cjk, text.ShapeLine(str, font, 16).Glyphs[^1].Font);
        Assert.AreEqual(cjk, text.ShapeLine(str, font, 15).Glyphs[^1].Font, "A face is the same at every size.");
        Assert.AreEqual(cjk, text.ShapeLine(str, font, 64).Glyphs[^1].Font);
        Assert.AreEqual(count, text.FontCount);

        // A fallback id can be shaped with directly.
        ShapedLine direct = text.ShapeLine("次", cjk, 16);
        Assert.AreEqual(cjk, direct.Glyphs[0].Font);
        Assert.AreEqual(line.Glyphs[^1].Glyph, direct.Glyphs[0].Glyph);
    }

    [TestMethod]
    public void CombiningMarksReportClusterOfTheirBase()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));

        // A decomposed é: whether DirectWrite composes it or positions a mark, nothing maps beyond index 1.
        ShapedLine composed = text.ShapeLine("e\u0301x", font, 24);
        Assert.AreEqual(0, composed.Glyphs[0].Cluster);
        Assert.AreEqual(2, composed.Glyphs[^1].Cluster);
        foreach (ShapedGlyph g in composed.Glyphs)
        {
            Assert.IsTrue(g.Cluster is 0 or 2, $"cluster {g.Cluster}");
        }

        // q with an acute has no precomposed form: the mark is its own glyph, in its base's cluster.
        ShapedLine marked = text.ShapeLine("q\u0301z", font, 24);
        Assert.AreEqual(3, marked.Glyphs.Length);
        CollectionAssert.AreEqual(new[] { 0, 0, 2 }, TextTestSupport.Clusters(marked));
        Assert.IsTrue(marked.Glyphs[^1].X > marked.Glyphs[0].X);
        Assert.IsTrue(marked.Glyphs[1].X >= marked.Glyphs[0].X && marked.Glyphs[1].X < marked.Glyphs[2].X, "The mark sits over its base.");
    }

    [TestMethod]
    public void SurrogatePairsReportTheIndexOfTheHighSurrogate()
    {
        using var text = new DirectWriteTextSystem();

        // U+1D400 MATHEMATICAL BOLD CAPITAL A, outside the BMP.
        ShapedLine math = text.ShapeLine("x\U0001D400y", default, 24);
        CollectionAssert.AreEqual(new[] { 0, 1, 3 }, TextTestSupport.Clusters(math));
        Assert.AreNotEqual((ushort)0, math.Glyphs[1].Glyph);

        // U+1F600 GRINNING FACE, a colour emoji.
        ShapedLine emoji = text.ShapeLine("a\U0001F600b", default, 24);
        CollectionAssert.AreEqual(new[] { 0, 1, 3 }, TextTestSupport.Clusters(emoji));
        Assert.IsTrue(text.IsColorFont(emoji.Glyphs[1].Font), text.GetPostScriptName(emoji.Glyphs[1].Font));
        Assert.IsFalse(text.IsColorFont(emoji.Glyphs[0].Font));
        Assert.IsTrue(emoji.Glyphs[2].X > emoji.Glyphs[1].X + 10, "The emoji has a real advance.");
    }

    [TestMethod]
    public void HebrewComesBackInVisualOrder()
    {
        using var text = new DirectWriteTextSystem();
        ShapedLine line = text.ShapeLine("שלום", default, 24);

        CollectionAssert.AreEqual(new[] { 3, 2, 1, 0 }, TextTestSupport.Clusters(line), "The leftmost glyph is the last character.");
        AssertXIncreasing(line);
        Assert.AreEqual(0f, line.Glyphs[0].X);
    }

    [TestMethod]
    public void MixedDirectionLineIsInVisualOrder()
    {
        using var text = new DirectWriteTextSystem();
        ShapedLine line = text.ShapeLine("abc שלום def", default, 24);

        CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 7, 6, 5, 4, 8, 9, 10, 11 }, TextTestSupport.Clusters(line));
        AssertXIncreasing(line);
    }

    /// <summary>A line whose first strong character is right to left has a right-to-left paragraph, as on macOS.</summary>
    [TestMethod]
    public void RightToLeftParagraphPutsTheLatinRunOnTheLeft()
    {
        using var text = new DirectWriteTextSystem();
        ShapedLine line = text.ShapeLine("שלום abc!", default, 24);

        // Visually, right to left: "שלום" at the right end, then " ", then "abc!" (with the neutral "!" taking
        // the paragraph direction, so it ends up left of "abc").
        CollectionAssert.AreEqual(new[] { 8, 5, 6, 7, 4, 3, 2, 1, 0 }, TextTestSupport.Clusters(line));
        AssertXIncreasing(line);
        Assert.AreEqual(0f, line.Glyphs[0].X);
        Assert.AreEqual(line.Width, line.Glyphs[^1].X + TextTestSupport.Advance(text, line.Glyphs[^1], 24), 0.01);
    }

    [TestMethod]
    public void ArabicComesBackInVisualOrder()
    {
        using var text = new DirectWriteTextSystem();
        const string str = "مرحبا";
        ShapedLine line = text.ShapeLine(str, default, 24);

        Assert.AreEqual(str.Length - 1, line.Glyphs[0].Cluster, "The leftmost glyph belongs to the last letter.");
        Assert.AreEqual(0, line.Glyphs[^1].Cluster, "The rightmost glyph belongs to the first letter.");
        Assert.IsTrue(line.Glyphs[^1].X > line.Glyphs[0].X);
        for (int i = 1; i < line.Glyphs.Length; i++)
        {
            Assert.IsTrue(line.Glyphs[i].Cluster <= line.Glyphs[i - 1].Cluster, "Clusters fall from left to right.");
            Assert.AreNotEqual((ushort)0, line.Glyphs[i].Glyph);
        }
    }

    [TestMethod]
    public void LigaturesAndKerningAreApplied()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));

        // Arabic letters take their contextual forms: beh joined to a following letter is not the isolated beh.
        ushort isolated = text.ShapeLine("\u0628", font, 24).Glyphs[0].Glyph;
        ShapedLine joined = text.ShapeLine("\u0628\u0628", font, 24);
        Assert.AreEqual(2, joined.Glyphs.Length);
        Assert.AreNotEqual(isolated, joined.Glyphs[1].Glyph, "The initial form (rightmost, so last in visual order) differs.");

        // Segoe UI has no "fi" ligature, Gabriola (shipped with Windows) does.
        ShapedLine fi = text.ShapeLine("fi", text.ResolveFont(new FontDescriptor("Gabriola")), 24);
        Assert.AreEqual(1, fi.Glyphs.Length, "Gabriola's fi ligature");

        // "AV" is kerned: narrower than "A" and "V" shaped apart.
        float apart = text.ShapeLine("A", font, 24).Width + text.ShapeLine("V", font, 24).Width;
        Assert.IsTrue(text.ShapeLine("AV", font, 24).Width < apart - 0.5f);
    }

    [TestMethod]
    public void EmptyTextHasNoGlyphsAndZeroWidth()
    {
        using var text = new DirectWriteTextSystem();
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
        using var text = new DirectWriteTextSystem();
        foreach (string str in (string[])["a\nb", "a\r\nb", "a\u2028b"])
        {
            ShapedLine line = text.ShapeLine(str, default, 24);
            Assert.AreEqual(0, line.Glyphs[0].Cluster);
            Assert.AreEqual(str.Length - 1, line.Glyphs[^1].Cluster);
            Assert.AreEqual(0f, line.Glyphs[^1].Y, "Everything stays on one baseline.");
            Assert.IsTrue(line.Glyphs[^1].X > line.Glyphs[0].X);
        }
    }

    [TestMethod]
    public void InvalidArgumentsThrow()
    {
        using var text = new DirectWriteTextSystem();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", new FontId(9999), 12));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", new FontId(-1), 12));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", default, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", default, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("a", default, float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeLine("", new FontId(9999), 12));
    }

    [TestMethod]
    public void DisposedSystemThrows()
    {
        var text = new DirectWriteTextSystem();
        text.Dispose();
        text.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ShapeLine("a", default, 12));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ResolveFont(new FontDescriptor()));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.RasterizeGlyph(default, 1, 12, 1, 0));
    }

    [TestMethod]
    public void ParagraphDirectionFollowsTheFirstStrongCharacter()
    {
        Assert.IsFalse(ParagraphDirection.IsRightToLeft(""));
        Assert.IsFalse(ParagraphDirection.IsRightToLeft("abc שלום"));
        Assert.IsTrue(ParagraphDirection.IsRightToLeft("שלום abc"));
        Assert.IsTrue(ParagraphDirection.IsRightToLeft("123 (مرحبا)"), "Numbers and neutrals are not strong.");
        Assert.IsFalse(ParagraphDirection.IsRightToLeft("123 !?"), "No strong character: left to right.");
        Assert.IsTrue(ParagraphDirection.IsRightToLeft("\u200Fabc"), "RLM is strong.");
        Assert.IsFalse(ParagraphDirection.IsRightToLeft("\u05B0\u200Eשלום"), "A Hebrew point is a mark; LRM is strong.");
        Assert.IsTrue(ParagraphDirection.IsRightToLeft("\u2066abc\u2069 שלום"), "Isolated text is skipped.");
        Assert.IsTrue(ParagraphDirection.IsRightToLeft("\U00010900"), "Phoenician, outside the BMP.");
        Assert.IsFalse(ParagraphDirection.IsRightToLeft("次"));
    }

    private static void AssertXIncreasing(ShapedLine line)
    {
        for (int i = 1; i < line.Glyphs.Length; i++)
        {
            Assert.IsTrue(line.Glyphs[i].X > line.Glyphs[i - 1].X, $"Glyph {i} is not right of glyph {i - 1}.");
        }
    }

    [TestMethod]
    public void ShapeRunValidatesArgumentsHandlesEmptyAndThrowsAfterDisposal()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));
        var buffer = new GlyphBuffer();

        Assert.ThrowsExactly<ArgumentNullException>(() => text.ShapeRun("abc", new ShapingRun(0, 3, font, 16, 0), null!));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("abc", new ShapingRun(-1, 1, font, 16, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("abc", new ShapingRun(2, 2, font, 16, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("abc", new ShapingRun(0, 1, font, 0, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("abc", new ShapingRun(0, 1, font, float.NaN, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => text.ShapeRun("abc", new ShapingRun(0, 1, new FontId(9999), 16, 0), buffer));

        text.ShapeRun("abc", new ShapingRun(1, 0, font, 16, 0), buffer);
        Assert.AreEqual(0, buffer.Count);
        Assert.AreEqual(1, buffer.RunCount);
        Assert.AreEqual(0f, buffer.RunWidths[0]);

        buffer.Clear();
        text.ShapeRun("xab", new ShapingRun(1, 2, font, 16, 0), buffer);
        Assert.IsGreaterThan(0, buffer.Count);
        Assert.AreEqual(1, buffer.RunCount);
        Assert.AreEqual(1, buffer.Glyphs[0].Cluster, "clusters stay in paragraph coordinates");

        text.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ShapeRun("abc", new ShapingRun(0, 3, font, 16, 0), buffer));
    }
}
