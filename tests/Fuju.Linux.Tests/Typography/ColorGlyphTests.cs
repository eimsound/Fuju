using System.Diagnostics;
using Fuju.HarfRust;
using Fuju.Linux.Tests.Support;
using Fuju.Linux.Typography;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Linux.Tests.Typography;

/// <summary>
/// Colour glyphs on Linux: the system's emoji font (Noto Color Emoji: COLR version 1 on Fedora,
/// CBDT bitmaps on Ubuntu) painted by <see cref="ColorGlyphPainter"/> and compared with cairo; the
/// COLR version 1 test font (every paint and composite mode) and an sbix font compared with cairo; the wgpu renderer
/// drawing them; and emoji sequences as single clusters for hit testing, selection, the caret and ellipsis.
/// </summary>
[TestClass]
public sealed class ColorGlyphTests
{
    private const string Grin = "\U0001F600";
    private const string ThumbsUp = "\U0001F44D";
    private const string ThumbsUpMedium = "\U0001F44D\U0001F3FD";
    private const string HeartEmoji = "❤️";
    private const string HeartText = "❤︎";
    private const string Family = "\U0001F469‍\U0001F469‍\U0001F467‍\U0001F466";
    private const string Astronaut = "\U0001F9D1\U0001F3FF‍\U0001F680";
    private const string RainbowFlag = "\U0001F3F3️‍\U0001F308";
    private const string Keycap = "1️⃣";
    private const string Flag = "\U0001F1EF\U0001F1F5";
    private static readonly string[] Sequences = [Grin, ThumbsUpMedium, HeartEmoji, Family, Astronaut, RainbowFlag, Keycap, Flag];

    private static LinuxTextSystem s_text = null!;
    private static string s_fonts = null!;

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        s_text = new LinuxTextSystem();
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
        s_text.Dispose();
        Directory.Delete(s_fonts, recursive: true);
    }

    private static readonly Color Black = new(0, 0, 0, 1);

    private static GlyphBuffer Shape(string text, float size = 24) => TextSystemTests.Shape(s_text, text, default, size);

    /// <summary>The colour glyphs of a shaped sequence.</summary>
    private static List<ShapedGlyph> ColorGlyphs(string text, float size, float scale)
    {
        var result = new List<ShapedGlyph>();
        foreach (ShapedGlyph g in Shape(text, size).Glyphs)
        {
            if (s_text.RasterizeGlyph(g.Font, g.Glyph, size, scale, 0).IsColor)
                result.Add(g);
        }

        return result;
    }

    /// <summary>The system's emoji face and its format, failing (not skipping) when there is none.</summary>
    private static (FontId Font, string Format) EmojiFace()
    {
        ShapedGlyph g = Shape(Grin).Glyphs[0];
        Assert.AreEqual("Noto Color Emoji", s_text.FamilyOf(g.Font), "the system has an emoji font");
        string path = s_text.Describe(g.Font).Path!;
        using FontFace face = FontFace.Open(path, 0)!;
        string format = face.HasBitmapStrikes ? "CBDT" : "COLRv1";
        return (g.Font, format);
    }

    private static void AssertPremultipliedAndColourful(in ColorGlyphBitmap bitmap, string what)
    {
        byte[] p = bitmap.Pixels!;
        Assert.AreEqual(bitmap.Width * bitmap.Height * 4, p.Length, what);
        int opaque = 0, colourful = 0;
        for (int i = 0; i < p.Length; i += 4)
        {
            Assert.IsTrue(p[i] <= p[i + 3] && p[i + 1] <= p[i + 3] && p[i + 2] <= p[i + 3], $"{what}: premultiplied at {i / 4}");
            if (p[i + 3] == 255)
                opaque++;
            if (Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])) >= 0x30)
                colourful++;
        }

        Assert.IsGreaterThan(p.Length / 4 / 5, opaque, $"{what}: mostly opaque ink");
        Assert.IsGreaterThan(p.Length / 4 / 50, colourful, $"{what}: in colour");
    }

    // ---- The system's emoji ----

    [TestMethod]
    public void TheEmojiFontIsColrVersion1OnFedoraAndCbdtOnUbuntu()
    {
        (_, string format) = EmojiFace();
        string os = File.Exists("/etc/fedora-release") ? "Fedora" : "Ubuntu";
        Assert.AreEqual(os == "Fedora" ? "COLRv1" : "CBDT", format, os);
        TestContext.WriteLine($"{os}: Noto Color Emoji is {format}");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void EmojiAreColourGlyphsInTheirOwnColoursAtTheirSize(float scale)
    {
        const float size = 18;
        float em = size * scale;
        foreach (string emoji in Sequences)
        {
            List<ShapedGlyph> glyphs = ColorGlyphs(emoji, size, scale);
            Assert.HasCount(1, glyphs, $"{emoji} is one colour glyph");
            Assert.HasCount(1, Shape(emoji, size).Glyphs, $"{emoji} is one glyph");
            ShapedGlyph g = glyphs[0];
            ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(g.Font, g.Glyph, size, scale, 0, Black);
            string what = $"{emoji} glyph {g.Glyph} at {scale}";
            // Noto's family is a grey silhouette (Unicode 15.1's neutral family), and the astronaut's suit is grey with a
            // dark skin tone; the others are clearly in colour. All of them match cairo (TheSystemsEmojiMatchCairo).
            if (emoji is Family or Astronaut)
                Assert.IsGreaterThan(bitmap.Width * bitmap.Height / 4, bitmap.Pixels!.Where((_, i) => i % 4 == 3).Count(a => a == 255), $"{what}: ink");
            else
                AssertPremultipliedAndColourful(bitmap, what);
            Assert.IsFalse(bitmap.UsesForeground, what);
            Assert.IsTrue(bitmap.Width <= em * 1.4f && bitmap.Height <= em * 1.4f && Math.Max(bitmap.Width, bitmap.Height) >= em * 0.7f, $"{what}: {bitmap.Width}x{bitmap.Height} for an em of {em}");
            Assert.IsTrue(bitmap.Left >= -em * 0.3f && bitmap.Left + bitmap.Width <= em * 1.5f, $"{what}: left {bitmap.Left}");
            Assert.IsTrue(bitmap.Top < -em * 0.4f && bitmap.Top >= -em * 1.2f && bitmap.Top + bitmap.Height <= em * 0.5f, $"{what}: top {bitmap.Top}, height {bitmap.Height}");
        }
    }

    [TestMethod]
    public void ASkinToneIsAGlyphOfItsOwn()
    {
        ShapedGlyph plain = ColorGlyphs(ThumbsUp, 24, 1).Single();
        ShapedGlyph toned = ColorGlyphs(ThumbsUpMedium, 24, 1).Single();
        Assert.AreNotEqual(plain.Glyph, toned.Glyph);
        byte[] a = s_text.RasterizeColorGlyph(plain.Font, plain.Glyph, 24, 1, 0, Black).Pixels!;
        byte[] b = s_text.RasterizeColorGlyph(toned.Font, toned.Glyph, 24, 1, 0, Black).Pixels!;
        Assert.IsFalse(a.AsSpan().SequenceEqual(b));
    }

    [TestMethod]
    public void VariationSelectorsChooseEmojiOrTextPresentation()
    {
        Assert.HasCount(1, ColorGlyphs(HeartEmoji, 24, 1), "U+FE0F: emoji presentation, in colour");
        ShapedGlyph[] text = Shape(HeartText).Glyphs.ToArray();
        Assert.IsEmpty(ColorGlyphs(HeartText, 24, 1), $"U+FE0E: text presentation, from {s_text.FamilyOf(text[0].Font)}");
        Assert.IsGreaterThan(0, s_text.RasterizeGlyph(text[0].Font, text[0].Glyph, 24, 1, 0).Width, "drawn as a mask");
    }

    [TestMethod]
    public void TheTextColourDoesNotChangeAGlyphThatDoesNotUseIt()
    {
        ShapedGlyph g = ColorGlyphs(Grin, 24, 1).Single();
        ColorGlyphBitmap black = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, Black);
        ColorGlyphBitmap red = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, new Color(1, 0, 0, 1));
        Assert.IsFalse(black.UsesForeground);
        CollectionAssert.AreEqual(black.Pixels, red.Pixels);
    }

    [TestMethod]
    public void WarmColourRasterisationAllocatesOnlyTheResult()
    {
        (FontId font, string format) = EmojiFace();
        ShapedGlyph g = ColorGlyphs(Grin, 24, 1).Single();
        for (int i = 0; i < 3; i++)
            s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, Black);
        long before = GC.GetAllocatedBytesForCurrentThread();
        ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, Black);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine($"{format}: {bytes} bytes for a {bitmap.Pixels!.Length}-byte result");
        // A COLR glyph allocates its result only (an array header and the pixels); a CBDT strike also its decoded PNG.
        if (format == "COLRv1")
            Assert.IsLessThanOrEqualTo(bitmap.Pixels.Length + ResultOverhead, bytes, $"{bytes} bytes for a {bitmap.Pixels.Length}-byte result");
        else
            Assert.IsLessThanOrEqualTo(bitmap.Pixels.Length + (136 * 128 * 4 * 2) + 65536L, bytes, "the result and the decoded strike");
        _ = font;
    }

    /// <summary>What a result array costs beyond its pixels: the object header and length, and alignment.</summary>
    private const long ResultOverhead = 32;

    /// <summary>
    /// Every call site of the compositor warmed, then painted again: every glyph of the COLR version 1 test font (clips by
    /// glyph, rectangle and path, nested clips and groups, solid fills, every gradient and extend, every composite mode,
    /// transforms, foreground colours, PaintColrGlyph references) at two sizes and two subpixel offsets, and the system's
    /// emoji through the text system at several sizes and scales. The second pass allocates the results and nothing else:
    /// layers, clip masks, the clip shapes' coverage (<see cref="Fuju.Typography.Rasterization.OutlineRasterizer.FinishInto"/>),
    /// colour stops and the transform and clip stacks are all kept.
    /// </summary>
    [TestMethod]
    public void WarmColrRasterisationAllocatesNothingButTheResults()
    {
        string path = Path.Combine(s_fonts, "test_glyphs-glyf_colr_1.ttf");
        using FontFace face = FontFace.Open(path, 0)!;
        var glyphs = new List<ushort>();
        for (int glyph = 1; glyph < face.GlyphCount; glyph++)
        {
            if (face.IsDrawnInColour((ushort)glyph))
                glyphs.Add((ushort)glyph);
        }

        (_, string format) = EmojiFace();
        var emoji = new List<ShapedGlyph>();
        foreach (string sequence in Sequences)
            emoji.Add(ColorGlyphs(sequence, 18, 1).Single());

        // Outside the measured passes: a collection expression of an array type allocates.
        float[] ppems = [24, 64], subpixels = [0, 0.5f], sizes = [13, 18, 32], scales = [1, 1.5f, 2];
        using var painter = new ColorGlyphPainter();
        (long Allocated, long Results, int Count) PaintAll()
        {
            long results = 0;
            int count = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            foreach (float ppem in ppems)
            {
                foreach (float subpixel in subpixels)
                {
                    foreach (ushort glyph in glyphs)
                    {
                        ColorGlyphBitmap bitmap = painter.Paint(face.DefaultFont, face, glyph, ppem, subpixel, Black);
                        results += (bitmap.Pixels?.Length ?? -ResultOverhead) + ResultOverhead;
                        count++;
                    }
                }
            }

            if (format == "COLRv1")
            {
                foreach (float size in sizes)
                {
                    foreach (float scale in scales)
                    {
                        foreach (ShapedGlyph g in emoji)
                        {
                            ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(g.Font, g.Glyph, size, scale, 0, Black);
                            results += (bitmap.Pixels?.Length ?? -ResultOverhead) + ResultOverhead;
                            count++;
                        }
                    }
                }
            }

            return (GC.GetAllocatedBytesForCurrentThread() - before, results, count);
        }

        (long cold, _, _) = PaintAll();
        (long allocated, long expected, int painted) = PaintAll();
        TestContext.WriteLine($"{painted} glyphs ({format} emoji included: {format == "COLRv1"}): warming {cold} bytes, then {allocated} bytes for {expected} bytes of results");
        Assert.IsGreaterThan(600, painted, "the glyphs painted");
        Assert.IsLessThanOrEqualTo(expected, allocated, "nothing but the results");
    }

    [TestMethod]
    public void RasterisationTimes()
    {
        (_, string format) = EmojiFace();
        using var text = new LinuxTextSystem();
        ShapedGlyph first = TextSystemTests.Shape(text, Grin, default, 24).Glyphs[0];
        var watch = Stopwatch.StartNew();
        text.RasterizeColorGlyph(first.Font, first.Glyph, 24, 1, 0, Black);
        double start = watch.Elapsed.TotalMilliseconds;
        string[] emoji = [Grin, ThumbsUpMedium, HeartEmoji, Astronaut, RainbowFlag, Family, Flag, Keycap];
        var glyphs = new List<ShapedGlyph>();
        foreach (string e in emoji)
            glyphs.Add(TextSystemTests.Shape(text, e, default, 16).Glyphs[0]);
        int count = 0;
        watch.Restart();
        foreach (float size in (float[])[13, 16, 20, 24, 32])
        {
            foreach (ShapedGlyph g in glyphs)
            {
                text.RasterizeColorGlyph(g.Font, g.Glyph, size, 2, 0, Black);
                count++;
            }
        }

        double each = watch.Elapsed.TotalMilliseconds / count;
        string line = $"linux colour glyph ({format}): first {start:0.0} ms, then {each:0.00} ms per new emoji and size ({count}, 26 to 64 px)";
        TestContext.WriteLine(line);
        string file = Environment.GetEnvironmentVariable("FUJU_TIMINGS_FILE") is { Length: > 0 } path
            ? path
            : Path.Combine(Path.GetTempPath(), "fuju-text-timings.txt");
        File.AppendAllText(file, line + Environment.NewLine);
    }

    // ---- Against cairo ----

    /// <summary>
    /// Compares a painted glyph with cairo's rendering of it at the same size and origin. Returns the mean absolute
    /// difference per channel over the pixels either draws, and the share of those pixels differing by more than 48.
    /// </summary>
    private static (double Mean, double Far, int Pixels) Compare(CairoReference cairo, in ColorGlyphBitmap bitmap, ushort glyph, float ppem)
    {
        int size = (int)(ppem * 3) + 16, ox = (int)ppem, oy = (int)(ppem * 2);
        byte[] reference = cairo.Draw(glyph, ppem, size, size, ox, oy);
        byte[] ours = new byte[size * size * 4];
        if (bitmap.Pixels is { } p)
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    int tx = ox + bitmap.Left + x, ty = oy + bitmap.Top + y;
                    if (tx >= 0 && ty >= 0 && tx < size && ty < size)
                        Array.Copy(p, ((y * bitmap.Width) + x) * 4, ours, ((ty * size) + tx) * 4, 4);
                }
            }
        }

        long sum = 0;
        int pixels = 0, far = 0;
        for (int i = 0; i < ours.Length; i += 4)
        {
            if (ours[i + 3] == 0 && reference[i + 3] == 0)
                continue;
            pixels++;
            int worst = 0;
            for (int c = 0; c < 4; c++)
            {
                int d = Math.Abs(ours[i + c] - reference[i + c]);
                sum += d;
                worst = Math.Max(worst, d);
            }

            if (worst > 48)
                far++;
        }

        return pixels == 0 ? (0, 0, 0) : (sum / (pixels * 4.0), far / (double)pixels, pixels);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void TheSystemsEmojiMatchCairo(float scale)
    {
        (FontId font, string format) = EmojiFace();
        using var cairo = new CairoReference(s_text.Describe(font).Path!);
        const float size = 20;
        foreach (string emoji in Sequences)
        {
            ShapedGlyph g = ColorGlyphs(emoji, size, scale).Single();
            ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(g.Font, g.Glyph, size, scale, 0, Black);
            (double mean, double far, int pixels) = Compare(cairo, bitmap, g.Glyph, size * scale);
            TestContext.WriteLine($"{format} {emoji} at {scale}: mean {mean:0.00}, {far:P1} of {pixels} pixels off by more than 48");
            Assert.IsLessThan(format == "CBDT" ? 6.0 : 4.0, mean, $"{emoji} at {scale}: mean difference");
            Assert.IsLessThan(0.04, far, $"{emoji} at {scale}: pixels far off");
        }
    }

    /// <summary>The glyph names of a font's <c>post</c> table (version 2), by glyph index.</summary>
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
    /// mode, foreground colours, nested and cyclic glyphs) against cairo at 64 pixels per em.
    /// </summary>
    /// <remarks>
    /// Tolerances: a mean difference of 4 per channel (anti-aliasing and gradient rounding) and 5 % of pixels off by
    /// more than 48 (the hard edges of repeating gradients are anti-aliased differently), except for sweep gradients that repeat or reflect over a narrow angle, which cairo approximates with
    /// mesh patches (stripes a few pixels wide shift by a fraction of a pixel): a mean of 32. Glyphs that HarfRust refuses
    /// are allowed only where the COLR specification draws nothing: cyclic PaintColrGlyph references, and sweeps whose
    /// start and end coincide with a repeating or reflecting extend.
    /// </remarks>
    [TestMethod]
    public void EveryGlyphOfTheColrVersion1TestFontMatchesCairo()
    {
        string path = Path.Combine(s_fonts, "test_glyphs-glyf_colr_1.ttf");
        string[] names = GlyphNames(path);
        using FontFace face = FontFace.Open(path, 0)!;
        using var painter = new ColorGlyphPainter();
        using var cairo = new CairoReference(path);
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
                continue; // cairo recurses on the cycles until its stack overflows
            }

            (double mean, double far, int pixels) = Compare(cairo, bitmap, (ushort)glyph, ppem);
            tested++;
            TestContext.WriteLine($"{glyph} {name}: mean {mean:0.00}, {far:P1} of {pixels} pixels off by more than 48");
            bool stripes = name.StartsWith("sweep_", StringComparison.Ordinal) && (name.Contains("_repeat", StringComparison.Ordinal) || name.Contains("_reflect", StringComparison.Ordinal));
            if (stripes ? mean > 32 : mean > 4 || far > 0.05)
                failures.Add($"{name}: mean {mean:0.00}, far {far:P1}");
        }

        Assert.IsGreaterThan(150, tested, "the test font's glyphs");
        Assert.IsEmpty(failures, string.Join("; ", failures));
    }

    [TestMethod]
    public void AnSbixStrikeIsScaledLikeCairosAndCbdt()
    {
        string path = Path.Combine(s_fonts, "noto_handwriting-sbix.ttf");
        using FontFace face = FontFace.Open(path, 0)!;
        Assert.IsTrue(face.HasBitmapStrikes);
        using var painter = new ColorGlyphPainter();
        using var cairo = new CairoReference(path);
        int tested = 0;
        for (int glyph = 1; glyph < face.GlyphCount; glyph++)
        {
            foreach (float ppem in (float[])[18, 27, 36, 72])
            {
                ColorGlyphBitmap bitmap = painter.Paint(face.DefaultFont, face, (ushort)glyph, ppem, 0, Black);
                if (bitmap.Width == 0)
                    continue;
                (double mean, double far, int pixels) = Compare(cairo, bitmap, (ushort)glyph, ppem);
                TestContext.WriteLine($"sbix glyph {glyph} at {ppem}: mean {mean:0.00}, {far:P1} of {pixels} off by more than 48");
                Assert.IsLessThan(6.0, mean, $"glyph {glyph} at {ppem}");
                tested++;
            }
        }

        Assert.IsGreaterThan(0, tested, "the sbix font has a painted glyph");
    }

    // ---- Clusters ----

    private static TextLayout Lay(string text, float width = float.PositiveInfinity, int maxLines = 0, bool ellipsis = false)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(s_text, new TextLayoutParams
        {
            DefaultFont = s_text.ResolveFont(default),
            DefaultSize = 20,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Breaker = UnicodeTextBreaker.Instance,
                MaxLines = maxLines,
                Ellipsis = ellipsis,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        });
        layout.AlignWidth = float.IsFinite(width) ? width : layout.Width;
        return layout;
    }

    [TestMethod]
    public void AnEmojiSequenceIsOneClusterForHitTestingSelectionAndTheCaret()
    {
        Span<Rect> rects = stackalloc Rect[8];
        foreach (string emoji in Sequences)
        {
            string text = "a" + emoji + "b";
            int end = 1 + emoji.Length;
            TextLayout layout = Lay(text);
            Rect before = layout.CaretRect(1, upstream: false);
            Rect after = layout.CaretRect(end, upstream: false);
            Assert.IsGreaterThan(before.X + 5, after.X, $"{emoji}: the caret after it is right of the caret before it");

            // Only grapheme boundaries are caret stops: no hit lands inside the sequence.
            for (float x = before.X + 0.5f; x < after.X; x += 1)
            {
                int hit = layout.HitTest(new Point(x, before.Y + (before.Height / 2)), out _);
                Assert.IsTrue(hit == 1 || hit == end, $"{emoji}: hit at {x} is {hit}, inside the cluster");
            }

            Assert.AreEqual(1, layout.GetRangeRects(1, end, rects), emoji);
            Assert.AreEqual(after.X - before.X, rects[0].Width, 0.5f, $"{emoji}: the selection covers the cluster");
            Assert.AreEqual(end, UnicodeTextBreaker.Instance.NextGrapheme(text, 1), $"{emoji}: the caret steps over it");
            Assert.AreEqual(1, UnicodeTextBreaker.Instance.PreviousGrapheme(text, end), $"{emoji}: and back");
        }
    }

    [TestMethod]
    public void AnEllipsisNeverCutsAnEmojiSequence()
    {
        string[] sequences = [Family, Astronaut, RainbowFlag, Flag, Keycap, ThumbsUpMedium];
        string text = string.Join(" ", sequences) + " " + string.Join(string.Empty, sequences);
        var boundaries = new HashSet<int> { 0 };
        for (int i = 0; i < text.Length;)
        {
            i = UnicodeTextBreaker.Instance.NextGrapheme(text, i);
            boundaries.Add(i);
        }

        for (float width = 30; width < 400; width += 7)
        {
            TextLayout layout = Lay(text, width, maxLines: 1, ellipsis: true);
            LayoutLine line = layout.Paragraph(0).Lines[0];
            Assert.Contains(line.End, boundaries, $"width {width}: the line ends at {line.End}, inside a sequence");
        }
    }

    // ---- The wgpu renderer ----

    /// <summary>A line with an emoji through the whole stack: the emoji's pixels in the frame are the rasterised glyph's over white, within one step.</summary>
    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void TheRendererDrawsTheRasterisedEmojiPixelForPixel(float scale)
    {
        using var text = new LinuxTextSystem();
        using var platform = new OffscreenPlatform(OffscreenRenderer.Vulkan) { Scale = scale, TextSystem = text };
        WindowHost.Open(platform, new Window("Emoji", new Size(120, 40), () => Column(Text("ab" + Grin).FontSize(20).Color(Color.Black)).Background(Color.White)));
        OffscreenWindow window = platform.Windows[0];
        window.Settle(400);
        Image image = window.Image;

        ShapedGlyph g = TextSystemTests.Shape(text, Grin, default, 20).Glyphs[0];
        ColorGlyphBitmap bitmap = text.RasterizeColorGlyph(g.Font, g.Glyph, 20, scale, 0, Black);
        byte[] p = bitmap.Pixels!;
        (int x0, int y0) = Locate(image, bitmap);
        int worst = 0;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                int i = ((y * bitmap.Width) + x) * 4;
                Rgba actual = image[x0 + x, y0 + y];
                worst = Math.Max(worst, Math.Abs(actual.R - (p[i] + 255 - p[i + 3])));
                worst = Math.Max(worst, Math.Abs(actual.G - (p[i + 1] + 255 - p[i + 3])));
                worst = Math.Max(worst, Math.Abs(actual.B - (p[i + 2] + 255 - p[i + 3])));
            }
        }

        Assert.IsLessThanOrEqualTo(1, worst, $"at {scale}: the emoji at ({x0}, {y0})");
        window.Close();
    }

    /// <summary>Where the bitmap's top-left lands in the image: its colourful box against the image's (the only colour in the frame is the emoji).</summary>
    private static (int X, int Y) Locate(Image image, in ColorGlyphBitmap bitmap)
    {
        static (int MinX, int MinY) Box(Func<int, int, (int R, int G, int B)> at, int width, int height)
        {
            int minX = int.MaxValue, minY = int.MaxValue;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    (int r, int g, int b) = at(x, y);
                    if (Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) >= 0x40)
                    {
                        minX = Math.Min(minX, x);
                        minY = Math.Min(minY, y);
                    }
                }
            }

            return (minX, minY);
        }

        byte[] p = bitmap.Pixels!;
        int w = bitmap.Width;
        (int bx, int by) = Box((x, y) => { int i = ((y * w) + x) * 4; return (p[i] + 255 - p[i + 3], p[i + 1] + 255 - p[i + 3], p[i + 2] + 255 - p[i + 3]); }, bitmap.Width, bitmap.Height);
        (int ix, int iy) = Box((x, y) => { Rgba c = image[x, y]; return (c.R, c.G, c.B); }, image.Width, image.Height);
        return (ix - bx, iy - by);
    }
}
