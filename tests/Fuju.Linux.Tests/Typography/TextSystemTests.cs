using Fuju.Linux.Typography;
using Fuju.Typography;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Font matching, shaping and rasterisation of <see cref="LinuxTextSystem"/> against the fonts the tests need
/// (Noto Sans and its Hebrew, Arabic, Thai and CJK families, Noto Color Emoji, DejaVu Sans, Liberation Sans and Noto
/// Sans Math, which has only a regular face). The cases follow the Core Text and DirectWrite tests.
/// </summary>
[TestClass]
public sealed class TextSystemTests
{
    private static LinuxTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        s_text = new LinuxTextSystem();
        Assert.IsNull(s_text.UnavailableReason, "fontconfig is installed in the test images");
    }

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    internal static GlyphBuffer Shape(LinuxTextSystem text, string value, FontId font, float size = 16, byte level = 0)
    {
        var buffer = new GlyphBuffer();
        text.ShapeRun(value, new ShapingRun(0, value.Length, font, size, level), buffer);
        return buffer;
    }

    // ---- Fonts ----

    [TestMethod]
    public void TheDefaultDescriptorIsTheInterfaceFontAtIdZero()
    {
        FontId id = s_text.ResolveFont(new FontDescriptor());
        Assert.AreEqual(default, id);
        Assert.IsFalse(string.IsNullOrEmpty(s_text.FamilyOf(id)));
        Assert.IsTrue(File.Exists(s_text.Describe(id).Path));
        Assert.AreEqual(id, s_text.ResolveFont(default(FontDescriptor)), "weight 0 means regular");
        Assert.AreEqual(id, s_text.ResolveFont(new FontDescriptor("")));
        Assert.AreEqual(id, s_text.ResolveFont(new FontDescriptor("sans-serif")), "the interface font is fontconfig's sans-serif");
    }

    [TestMethod]
    public void TheSameDescriptorGivesTheSameId()
    {
        FontId a = s_text.ResolveFont(new FontDescriptor("DejaVu Sans", 700));
        FontId b = s_text.ResolveFont(new FontDescriptor(new string("DejaVu Sans".AsSpan()), 700));
        Assert.AreEqual(a, b);
        Assert.AreEqual(s_text.ResolveFont(new FontDescriptor("DejaVu Sans", 400)), s_text.ResolveFont(new FontDescriptor("DejaVu Sans", 0)));
    }

    [TestMethod]
    public void AnUnknownFamilyFallsBackToTheInterfaceFontKeepingTheWeight()
    {
        Assert.AreEqual(s_text.ResolveFont(new FontDescriptor()), s_text.ResolveFont(new FontDescriptor("No Such Family Fuju")));
        Assert.AreEqual(s_text.ResolveFont(new FontDescriptor(null, 700)), s_text.ResolveFont(new FontDescriptor("No Such Family Fuju", 700)));
        Assert.AreEqual(s_text.ResolveFont(new FontDescriptor("Unknown A")), s_text.ResolveFont(new FontDescriptor("Unknown B")));
    }

    [TestMethod]
    public void AStaticFamilyHonoursWeightAndItalicWithItsOwnFaces()
    {
        // Liberation Sans has four static faces in both test images.
        var regular = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Liberation Sans")));
        var bold = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Liberation Sans", 700)));
        var italic = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Liberation Sans", 400, true)));
        var boldItalic = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Liberation Sans", 700, true)));
        StringAssert.EndsWith(regular.Path, "LiberationSans-Regular.ttf");
        StringAssert.EndsWith(bold.Path, "LiberationSans-Bold.ttf");
        StringAssert.EndsWith(italic.Path, "LiberationSans-Italic.ttf");
        StringAssert.EndsWith(boldItalic.Path, "LiberationSans-BoldItalic.ttf");
        Assert.IsFalse(bold.SyntheticBold || italic.SyntheticItalic || boldItalic.SyntheticBold || boldItalic.SyntheticItalic, "real faces exist");
    }

    [TestMethod]
    public void HeavierWeightsOfTheInterfaceFontShapeNoNarrower()
    {
        // Fedora's variable Noto Sans spans 400 to 700 only, so lighter and heavier requests are clamped to its axis;
        // Ubuntu's Noto Sans is static.
        float previous = 0;
        int wider = 0;
        foreach (int weight in (int[])[100, 300, 400, 500, 700, 900])
        {
            FontId font = s_text.ResolveFont(new FontDescriptor(null, weight));
            float width = Shape(s_text, "Hello, World", font, 24).RunWidths[0];
            Assert.IsGreaterThanOrEqualTo(previous, width, $"weight {weight}");
            if (width > previous && previous > 0)
                wider++;
            previous = width;
        }

        // Variable (Fedora): 400, 500 and 700 differ. Static (Ubuntu: Regular and Bold only): at least bold is wider.
        Assert.IsGreaterThanOrEqualTo(1, wider, "a heavier face is wider");
    }

    [TestMethod]
    public void AVariableFaceIsSetToTheRequestedWeightWithoutSynthesis()
    {
        var family = s_text.FamilyOf(s_text.ResolveFont(new FontDescriptor("Noto Sans")));
        Assert.AreEqual("Noto Sans", family);
        var semibold = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Noto Sans", 600)));
        var bold = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Noto Sans", 700)));
        if (!semibold.Path!.Contains("wght", StringComparison.Ordinal) && !semibold.Path.Contains("VF", StringComparison.Ordinal))
            Assert.Inconclusive("Noto Sans is not installed as a variable font here: " + semibold.Path);
        Assert.AreEqual(600, semibold.Weight);
        Assert.AreEqual(700, bold.Weight);
        Assert.AreEqual(semibold.Path, bold.Path, "one variable file serves both weights");
        Assert.IsFalse(semibold.SyntheticBold || bold.SyntheticBold);
    }

    [TestMethod]
    public void AVariableFacesMetricsFollowItsInstance()
    {
        // Fedora's Noto Sans and Cantarell vary the strikeout position with the weight (MVAR 'stro'); fontTools'
        // instancer gives yStrikeoutPosition 328 (Noto Sans) and 292 (Cantarell) at 700 against 322 and 289 at 400,
        // with a size of 50 units in each, so the centre moves from 297 to 303 and from 264 to 267 units.
        FontId regular = s_text.ResolveFont(new FontDescriptor("Noto Sans"));
        if (!s_text.Describe(regular).Path!.Contains("[wght]", StringComparison.Ordinal))
            Assert.Inconclusive("Noto Sans is not installed as a variable font here.");
        Assert.AreEqual(297f, s_text.GetFontMetrics(regular, 1000).StrikethroughOffset, 0.01f, "the default instance: no deltas");
        Assert.AreEqual(303f, s_text.GetFontMetrics(s_text.ResolveFont(new FontDescriptor("Noto Sans", 700)), 1000).StrikethroughOffset, 0.6f);
        FontMetrics regularMetrics = s_text.GetFontMetrics(regular, 1000), bold = s_text.GetFontMetrics(s_text.ResolveFont(new FontDescriptor("Noto Sans", 700)), 1000);
        Assert.AreEqual(regularMetrics.Ascent, bold.Ascent, "Noto Sans varies no line metric");
        FontId cantarell = s_text.ResolveFont(new FontDescriptor("Cantarell", 700));
        if (s_text.FamilyOf(cantarell) == "Cantarell")
            Assert.AreEqual(267f, s_text.GetFontMetrics(cantarell, 1000).StrikethroughOffset, 0.6f, "a CFF2 face: Cantarell");
    }

    [TestMethod]
    public void SyntheticStylesAreUsedOnlyWhereTheSystemHasNoRealFace()
    {
        FontId regular = s_text.ResolveFont(new FontDescriptor("Noto Sans Math"));
        Assert.AreEqual("Noto Sans Math", s_text.FamilyOf(regular), "Noto Sans Math is installed in the test images");
        var bold = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Noto Sans Math", 700)));
        var italic = s_text.Describe(s_text.ResolveFont(new FontDescriptor("Noto Sans Math", 400, true)));
        Assert.IsTrue(bold.SyntheticBold, "Noto Sans Math has no bold face");
        Assert.IsTrue(italic.SyntheticItalic, "Noto Sans Math has no italic face");
        Assert.IsFalse(s_text.Describe(s_text.ResolveFont(new FontDescriptor("Noto Sans Math", 500))).SyntheticBold, "500 is not bold");

        // Synthetic bold widens each advance by a 24th of an em.
        float plain = Shape(s_text, "abc", regular, 24).RunWidths[0];
        float emboldened = Shape(s_text, "abc", s_text.ResolveFont(new FontDescriptor("Noto Sans Math", 700)), 24).RunWidths[0];
        Assert.AreEqual(plain + 3, emboldened, 0.01f);
    }

    [TestMethod]
    public void ASyntheticObliqueLeansToTheRight()
    {
        FontId upright = s_text.ResolveFont(new FontDescriptor("Noto Sans Math"));
        FontId oblique = s_text.ResolveFont(new FontDescriptor("Noto Sans Math", 400, true));
        ushort l = Shape(s_text, "l", upright, 40).Glyphs[0].Glyph;
        GlyphBitmap a = s_text.RasterizeGlyph(upright, l, 40, 1, 0);
        GlyphBitmap b = s_text.RasterizeGlyph(oblique, l, 40, 1, 0);
        Assert.IsGreaterThan(a.Width, b.Width, "the slanted stem covers more columns");
        Assert.IsGreaterThan(InkCentre(b, b.Height * 3 / 4) + 2, InkCentre(b, b.Height / 4), "the upper part sits right of the lower part");
    }

    private static float InkCentre(GlyphBitmap bitmap, int row)
    {
        float sum = 0, weight = 0;
        for (int x = 0; x < bitmap.Width; x++)
        {
            float c = bitmap.Coverage[(row * bitmap.Width) + x];
            sum += c * x;
            weight += c;
        }

        return weight == 0 ? 0 : sum / weight;
    }

    // ---- Shaping ----

    [TestMethod]
    public void HelloShapesToFiveGlyphsInOrder()
    {
        GlyphBuffer buffer = Shape(s_text, "Hello", default, 16);
        ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
        Assert.AreEqual(5, glyphs.Length);
        for (int i = 0; i < 5; i++)
        {
            Assert.AreEqual(i, glyphs[i].Cluster);
            Assert.AreEqual(default, glyphs[i].Font);
            if (i > 0)
                Assert.IsGreaterThan(glyphs[i - 1].X, glyphs[i].X);
        }

        Assert.AreEqual(1, buffer.RunCount);
        Assert.IsGreaterThan(glyphs[4].X, buffer.RunWidths[0]);
    }

    [TestMethod]
    public void WidthScalesLinearlyWithSize()
    {
        float w12 = Shape(s_text, "Typography", default, 12).RunWidths[0];
        float w48 = Shape(s_text, "Typography", default, 48).RunWidths[0];
        Assert.AreEqual(w12 * 4, w48, 0.01f, "unhinted advances scale exactly");
    }

    [TestMethod]
    public void CombiningMarksReportTheClusterOfTheirBase()
    {
        GlyphBuffer buffer = Shape(s_text, "éx", default);
        foreach (ShapedGlyph glyph in buffer.Glyphs)
            Assert.IsTrue(glyph.Cluster is 0 or 2, $"cluster {glyph.Cluster}");
        Assert.AreEqual(2, buffer.Glyphs[^1].Cluster);
    }

    [TestMethod]
    public void SurrogatePairsReportTheIndexOfTheHighSurrogate()
    {
        GlyphBuffer buffer = Shape(s_text, "a\U0001F600b", default);
        Assert.AreEqual(3, buffer.Glyphs.Length);
        Assert.AreEqual(0, buffer.Glyphs[0].Cluster);
        Assert.AreEqual(1, buffer.Glyphs[1].Cluster);
        Assert.AreEqual(3, buffer.Glyphs[2].Cluster);
    }

    [TestMethod]
    public void IdeographsComeFromAFallbackFace()
    {
        GlyphBuffer buffer = Shape(s_text, "Clicked 3 次", default);
        ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
        Assert.AreEqual(default, glyphs[0].Font);
        FontId cjk = glyphs[^1].Font;
        Assert.AreNotEqual(default, cjk);
        StringAssert.Contains(s_text.FamilyOf(cjk), "CJK");
        Assert.AreNotEqual((ushort)0, glyphs[^1].Glyph, "not .notdef");
        Assert.IsGreaterThan(glyphs[^2].X, glyphs[^1].X);
    }

    [TestMethod]
    public void HanInAParagraphWithKanaComesFromTheJapaneseFace()
    {
        const string japanese = "日本語のテキスト";
        GlyphBuffer buffer = Shape(s_text, japanese, default);
        FontId kana = buffer.Glyphs[3].Font;
        Assert.AreEqual(kana, buffer.Glyphs[0].Font, "Han takes the kana's (Japanese) face");
        StringAssert.Contains(s_text.FamilyOf(kana), "JP");

        GlyphBuffer chinese = Shape(s_text, "文本", default);
        StringAssert.DoesNotMatch(s_text.FamilyOf(chinese.Glyphs[0].Font), new System.Text.RegularExpressions.Regex("JP"));
    }

    [TestMethod]
    public void ARightToLeftRunComesInVisualOrder()
    {
        const string hebrew = "שלום";
        GlyphBuffer buffer = Shape(s_text, hebrew, default, 16, 1);
        ReadOnlySpan<ShapedGlyph> glyphs = buffer.Glyphs;
        Assert.AreEqual(4, glyphs.Length);
        for (int i = 0; i < 4; i++)
            Assert.AreEqual(3 - i, glyphs[i].Cluster, "the last letter is leftmost");
        for (int i = 1; i < 4; i++)
            Assert.IsGreaterThan(glyphs[i - 1].X, glyphs[i].X);
        Assert.AreNotEqual(default, glyphs[0].Font, "Hebrew comes from a fallback face when the interface font lacks it, or from it");
    }

    [TestMethod]
    public void ALevelIsHonouredWhateverTheText()
    {
        GlyphBuffer buffer = Shape(s_text, "ab", default, 16, 1);
        Assert.AreEqual(1, buffer.Glyphs[0].Cluster, "Latin forced right to left comes out reversed");
        var context = new GlyphBuffer();
        s_text.ShapeRun("xab", new ShapingRun(1, 2, default, 16, 0), context);
        Assert.AreEqual(2, context.Glyphs.Length, "only the run is shaped");
        Assert.AreEqual(1, context.Glyphs[0].Cluster, "clusters index the whole paragraph");
    }

    [TestMethod]
    public void ArabicJoinsAcrossAChangeOfStyle()
    {
        // سلام: seen, lam, alef, meem. Cut after the seen, as a change of weight would cut it.
        const string word = "سلام";
        FontId regular = s_text.ResolveFont(new FontDescriptor(null, 400));
        FontId bold = s_text.ResolveFont(new FontDescriptor(null, 700));

        var context = new GlyphBuffer();
        s_text.ShapeRun(word, new ShapingRun(0, 1, regular, 16, 1), context);
        s_text.ShapeRun(word, new ShapingRun(1, 3, bold, 16, 1), context);
        ushort seenInWord = context.Glyphs[0].Glyph;
        ushort lamInWord = Glyph(context.Glyphs, 1);

        ushort seenAlone = Shape(s_text, "س", regular, 16, 1).Glyphs[0].Glyph;
        ushort lamAlone = Glyph(Shape(s_text, "لام", bold, 16, 1).Glyphs, 0);
        Assert.AreNotEqual(seenAlone, seenInWord, "the seen takes its initial form, joined to the lam in the next run");
        Assert.AreNotEqual(lamAlone, lamInWord, "the lam takes a medial form, joined to the seen in the previous run");
    }

    private static ushort Glyph(ReadOnlySpan<ShapedGlyph> glyphs, int cluster)
    {
        foreach (ShapedGlyph glyph in glyphs)
        {
            if (glyph.Cluster == cluster)
                return glyph.Glyph;
        }

        Assert.Fail($"no glyph for cluster {cluster}");
        return 0;
    }

    [TestMethod]
    public void EmojiComeFromTheColourFaceAsColourGlyphs()
    {
        GlyphBuffer buffer = Shape(s_text, "ok \U0001F600 ❤️ \U0001F1EF\U0001F1F5 \U0001F44D\U0001F3FD", default, 24);
        int colourGlyphs = 0;
        foreach (ShapedGlyph glyph in buffer.Glyphs)
        {
            var face = s_text.Describe(glyph.Font);
            if (!face.ColourFace)
                continue;
            colourGlyphs++;
            Assert.AreNotEqual((ushort)0, glyph.Glyph, $"cluster {glyph.Cluster} is not .notdef");
            GlyphBitmap bitmap = s_text.RasterizeGlyph(glyph.Font, glyph.Glyph, 24, 1, 0);
            Assert.IsTrue(bitmap.IsColor, "a colour glyph");
            Assert.AreEqual(0, bitmap.Width, "with no coverage mask");
        }

        Assert.AreEqual(4, colourGlyphs, "a face, a heart with VS16, a flag and a thumb with its skin tone, one glyph each");
        Assert.AreEqual("Noto Color Emoji", s_text.FamilyOf(buffer.Glyphs[3].Font));
    }

    [TestMethod]
    public void AnEmptyRunHasNoGlyphsAndZeroWidth()
    {
        var buffer = new GlyphBuffer();
        s_text.ShapeRun("abc", new ShapingRun(1, 0, default, 16, 0), buffer);
        Assert.AreEqual(0, buffer.Count);
        Assert.AreEqual(0f, buffer.RunWidths[0]);
    }

    [TestMethod]
    public void InvalidArgumentsThrow()
    {
        var buffer = new GlyphBuffer();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => s_text.ShapeRun("abc", new ShapingRun(2, 2, default, 16, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => s_text.ShapeRun("abc", new ShapingRun(0, 3, new FontId(9999), 16, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => s_text.ShapeRun("abc", new ShapingRun(0, 3, default, 0, 0), buffer));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => s_text.GetFontMetrics(default, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => s_text.RasterizeGlyph(default, 1, 16, 0, 0));
    }

    [TestMethod]
    public void ADisposedSystemThrows()
    {
        var text = new LinuxTextSystem();
        text.Dispose();
        text.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.ResolveFont(default));
        Assert.ThrowsExactly<ObjectDisposedException>(() => text.GetFontMetrics(default, 16));
    }

    [TestMethod]
    public void MetricsArePlausibleAndPlaceTheLinesWhereTheyBelong()
    {
        FontMetrics metrics = s_text.GetFontMetrics(default, 16);
        Assert.IsGreaterThan(10, metrics.Ascent);
        Assert.IsGreaterThan(2, metrics.Descent);
        Assert.IsLessThan(24, metrics.Ascent + metrics.Descent);
        Assert.IsGreaterThan(0, metrics.UnderlineOffset);
        Assert.IsLessThan(metrics.Descent, metrics.UnderlineOffset);
        Assert.IsGreaterThan(0, metrics.UnderlineThickness);
        Assert.IsGreaterThan(2, metrics.StrikethroughOffset);
        Assert.IsLessThan(metrics.Ascent, metrics.StrikethroughOffset);
        Assert.AreEqual(metrics.Ascent * 2, s_text.GetFontMetrics(default, 32).Ascent, 1e-3f);
    }

    // ---- Rasterisation ----

    [TestMethod]
    public void ACapitalLetterHasFullAndPartialCoverageWithinTheMetrics()
    {
        ushort h = Shape(s_text, "H", default, 32).Glyphs[0].Glyph;
        GlyphBitmap bitmap = s_text.RasterizeGlyph(default, h, 32, 1, 0);
        FontMetrics metrics = s_text.GetFontMetrics(default, 32);
        Assert.IsGreaterThan(10, bitmap.Width);
        Assert.IsGreaterThan(18, bitmap.Height);
        Assert.IsLessThan(0, bitmap.Top, "the mask's top is above the baseline");
        Assert.IsGreaterThanOrEqualTo(-metrics.Ascent - 1, bitmap.Top);
        Assert.IsLessThanOrEqualTo(1, bitmap.Top + bitmap.Height, "a capital ends at the baseline");
        Assert.Contains((byte)255, bitmap.Coverage);
        Assert.IsTrue(bitmap.Coverage.Any(c => c is > 0 and < 255), "anti-aliased edges");
        Assert.AreEqual(bitmap.Width * bitmap.Height, bitmap.Coverage.Length);
    }

    [TestMethod]
    public void ASpaceHasNoMask()
    {
        ushort space = Shape(s_text, " ", default).Glyphs[0].Glyph;
        Assert.AreEqual(0, s_text.RasterizeGlyph(default, space, 16, 2, 0).Width);
    }

    [TestMethod]
    public void SubpixelOffsetsShiftTheCoverage()
    {
        ushort l = Shape(s_text, "l", default, 20).Glyphs[0].Glyph;
        GlyphBitmap a = s_text.RasterizeGlyph(default, l, 20, 1, 0);
        GlyphBitmap b = s_text.RasterizeGlyph(default, l, 20, 1, 0.5f);
        CollectionAssert.AreNotEqual(a.Coverage, b.Coverage);
        GlyphBitmap clamped = s_text.RasterizeGlyph(default, l, 20, 1, 1.5f);
        GlyphBitmap nearlyOne = s_text.RasterizeGlyph(default, l, 20, 1, 0.99999994f);
        CollectionAssert.AreEqual(nearlyOne.Coverage, clamped.Coverage, "values of one and more are clamped below one");
        CollectionAssert.AreEqual(a.Coverage, s_text.RasterizeGlyph(default, l, 20, 1, -0.25f).Coverage, "negative values are clamped to zero");
    }

    [TestMethod]
    public void ScaleTwoDoublesTheMask()
    {
        ushort g = Shape(s_text, "g", default, 24).Glyphs[0].Glyph;
        GlyphBitmap one = s_text.RasterizeGlyph(default, g, 24, 1, 0);
        GlyphBitmap two = s_text.RasterizeGlyph(default, g, 24, 2, 0);
        Assert.AreEqual(one.Width * 2, two.Width, 2);
        Assert.AreEqual(one.Height * 2, two.Height, 2);
    }

    [TestMethod]
    public void AFallbackGlyphRasterisesFromItsOwnFace()
    {
        ShapedGlyph han = Shape(s_text, "次", default, 24).Glyphs[0];
        Assert.AreNotEqual(default, han.Font);
        GlyphBitmap bitmap = s_text.RasterizeGlyph(han.Font, han.Glyph, 24, 1, 0);
        Assert.IsGreaterThan(15, bitmap.Width);
        Assert.IsGreaterThan(15, bitmap.Height);
    }

    [TestMethod]
    public void TheCoverageCorrectionIsMonotonicAndKeepsTheEnds()
    {
        ReadOnlySpan<byte> table = GlyphRendering.Correction;
        Assert.AreEqual(0, table[0]);
        Assert.AreEqual(255, table[255]);
        Assert.AreEqual(GlyphRendering.BuildCorrection(1.8f, 1.0f)[128], table[128], "Windows' default parameters");
        Assert.AreNotEqual(128, table[128], "not the identity");
        for (int i = 1; i < 256; i++)
            Assert.IsGreaterThanOrEqualTo(table[i - 1], table[i], "monotonic");
    }

    [TestMethod]
    public void SvgTextUsesTheInterfaceFontForSansSerif()
    {
        // The text system names fontconfig's sans-serif family for SVG text; resvg's own default (Arial) is not installed.
        Assert.IsFalse(string.IsNullOrEmpty(Fuju.Imaging.SvgFontFamilies.SansSerif));
        byte[] svg = """<svg xmlns="http://www.w3.org/2000/svg" width="100" height="40"><text x="5" y="30" font-size="30">Hi</text></svg>"""u8.ToArray();
        byte[] pixels = Fuju.Imaging.Svg.SvgRasterizer.Render(svg, 100, 40, monochrome: false, out _);
        int covered = 0;
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] > 0)
                covered++;
        }

        Assert.IsGreaterThan(50, covered, "the text was drawn");
    }

    // ---- Allocation ----

    [TestMethod]
    public void WarmCallsAllocateOnlyTheirResults()
    {
        using var text = new LinuxTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        var buffer = new GlyphBuffer();
        const string latin = "Clicked 3 times";
        const string mixed = "Clicked 3 次 שלום \U0001F600 \U0001F1EF\U0001F1F5 \U0001F44D\U0001F3FD 1️⃣ é";
        void ShapeBoth()
        {
            buffer.Clear();
            text.ShapeRun(latin, new ShapingRun(0, latin.Length, font, 24, 0), buffer);
            text.ShapeRun(mixed, new ShapingRun(0, mixed.Length, font, 24, 0), buffer);
        }

        ShapeBoth();
        ShapeBoth();
        ushort h = Shape(text, "H", font, 24).Glyphs[0].Glyph;
        GlyphBitmap warm = text.RasterizeGlyph(font, h, 24, 2, 0.5f);
        text.GetFontMetrics(buffer.Glyphs[^1].Font, 24);
        text.ResolveFont(new FontDescriptor("DejaVu Sans", 700));

        const int n = 200;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
            ShapeBoth();
        long shapeBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            text.GetFontMetrics(font, 24);
            text.ResolveFont(new FontDescriptor("DejaVu Sans", 700));
        }

        long otherBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
            text.RasterizeGlyph(font, h, 24, 2, 0.5f);
        long rasterBytes = (GC.GetAllocatedBytesForCurrentThread() - before) / n;

        Assert.AreEqual(0, shapeBytes, "shaping, fallback included, allocates nothing once warm");
        Assert.AreEqual(0, otherBytes, "metrics and cached resolution allocate nothing");
        Assert.IsLessThanOrEqualTo(24 + (warm.Width * warm.Height) + 16, rasterBytes, "rasterising allocates only the coverage array");
    }
}
