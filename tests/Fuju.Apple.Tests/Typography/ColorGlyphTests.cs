using System.Diagnostics;
using Fuju.Apple.Tests.EndToEnd;
using Fuju.Apple.Tests.Support;
using Fuju.Apple.Typography;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Apple.Tests.Typography;

/// <summary>
/// Colour emoji on Core Text and Metal: Apple Color Emoji's sbix glyphs for single emoji, skin tones, joined sequences,
/// flags and keycaps, the variation selectors, at window scales 1, 1.5 and 2; the Metal renderer drawing what Core Text
/// rasterised texel for texel; emoji as single clusters in the core's layout on real fonts.
/// </summary>
[TestClass]
public sealed class ColorGlyphTests
{
    private const string Grin = "\U0001F600";
    private const string ThumbsUp = "\U0001F44D\U0001F3FD";
    private const string Heart = "❤️";
    private const string TextHeart = "❤︎";
    private const string Family = "\U0001F469‍\U0001F469‍\U0001F467‍\U0001F466";
    private const string Astronaut = "\U0001F9D1\U0001F3FF‍\U0001F680";
    private const string RainbowFlag = "\U0001F3F3️‍\U0001F308";
    private const string Flag = "\U0001F1EF\U0001F1F5";
    private const string Keycap = "1️⃣";
    private const string Hash = "#️⃣";

    private static readonly string[] Sequences = [Grin, ThumbsUp, Heart, Family, Astronaut, RainbowFlag, Flag, Keycap, Hash];

    private static CoreTextSystem s_text = null!;

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new CoreTextSystem();

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    private static ShapedGlyph Only(string sequence, float size)
    {
        ShapedLine line = s_text.ShapeLine(sequence, s_text.ResolveFont(default), size);
        Assert.HasCount(1, line.Glyphs, sequence + " is one glyph");
        return line.Glyphs[0];
    }

    private static int Colorful(ColorGlyphBitmap bitmap)
    {
        int count = 0;
        byte[] p = bitmap.Pixels!;
        for (int i = 0; i < p.Length; i += 4)
        {
            int max = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2]));
            int min = Math.Min(p[i], Math.Min(p[i + 1], p[i + 2]));
            count += max - min >= 0x40 ? 1 : 0;
        }

        return count;
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void EverySequenceIsOneColourGlyphInItsOwnColours(float scale)
    {
        const float size = 24;
        foreach (string sequence in Sequences)
        {
            ShapedGlyph glyph = Only(sequence, size);
            Assert.IsTrue(s_text.RasterizeGlyph(glyph.Font, glyph.Glyph, size, scale, 0).IsColor, sequence);
            ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, size, scale, 0, Color.Black);
            Assert.IsGreaterThan(0, bitmap.Width, sequence);
            Assert.HasCount(bitmap.Width * bitmap.Height * 4, bitmap.Pixels!, sequence);
            Assert.IsFalse(bitmap.UsesForeground, sequence + ": sbix bitmaps have no text colour");
            byte[] p = bitmap.Pixels!;
            for (int i = 0; i < p.Length; i += 4)
                Assert.IsTrue(p[i] <= p[i + 3] && p[i + 1] <= p[i + 3] && p[i + 2] <= p[i + 3], sequence + ": premultiplied");
            Assert.IsGreaterThan(8 * scale * scale, (float)Colorful(bitmap), sequence + ": in colour");

            // About an em square on the baseline: within the advance, from above the cap height to just below the baseline.
            float advance = s_text.ShapeLine(sequence, s_text.ResolveFont(default), size).Width * scale;
            Assert.IsLessThanOrEqualTo(advance + 2, (float)bitmap.Width, sequence + ": width");
            Assert.IsGreaterThan(advance * 0.7f, (float)bitmap.Width, sequence + ": width");
            Assert.IsGreaterThanOrEqualTo(-2, bitmap.Left, sequence + ": left");
            Assert.IsLessThan(-size * scale * 0.6f, (float)bitmap.Top, sequence + ": top");
            Assert.IsGreaterThan(-size * scale * 0.2f, (float)(bitmap.Top + bitmap.Height), sequence + ": down to about the baseline");
            Assert.IsLessThan(size * scale * 0.35f, (float)(bitmap.Top + bitmap.Height), sequence + ": bottom");
        }
    }

    [TestMethod]
    public void TheVariationSelectorsChooseTextOrEmojiPresentation()
    {
        ShapedGlyph emoji = Only(Heart, 24);
        ShapedGlyph text = s_text.ShapeLine(TextHeart, s_text.ResolveFont(default), 24).Glyphs[0];
        Assert.IsTrue(s_text.RasterizeGlyph(emoji.Font, emoji.Glyph, 24, 2, 0).IsColor, "U+FE0F: emoji");
        GlyphBitmap mask = s_text.RasterizeGlyph(text.Font, text.Glyph, 24, 2, 0);
        Assert.IsFalse(mask.IsColor, "U+FE0E: text");
        Assert.IsGreaterThan(0, mask.Width, "a text heart has a mask");
    }

    [TestMethod]
    public void AtScaleTwoAnEmojiComesFromTheBitmapStrikeForItsDeviceSize()
    {
        // Apple Color Emoji scales its pictures with the point size (at 18 points the picture is 21 px of a 24 px
        // advance, at 36 points 36 px of 41), so 18 points at scale 2 is not 36 points at scale 1; but Core Text picks
        // the sbix strike for the device size, so it is as sharp as a picture of 42 px, not the 18-point picture enlarged.
        ShapedGlyph glyph = Only(Grin, 18);
        ColorGlyphBitmap small = s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, 18, 1, 0, Color.Black);
        ColorGlyphBitmap scaled = s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, 18, 2, 0, Color.Black);
        Assert.AreEqual(2 * small.Width, scaled.Width, 2, "the same picture at twice the size");
        double sharp = EdgeEnergy(scaled.Pixels!, scaled.Width, scaled.Height);
        byte[] enlarged = new byte[small.Width * 2 * small.Height * 2 * 4];
        for (int y = 0; y < small.Height * 2; y++)
        {
            for (int x = 0; x < small.Width * 2; x++)
                small.Pixels.AsSpan((((y / 2) * small.Width) + (x / 2)) * 4, 4).CopyTo(enlarged.AsSpan(((y * small.Width * 2) + x) * 4));
        }

        double blurred = EdgeEnergy(enlarged, small.Width * 2, small.Height * 2);
        TestContext.WriteLine($"edge energy at 18 pt x 2: {sharp:0.00}; the 18-point picture enlarged: {blurred:0.00}");
        Assert.IsGreaterThan(blurred * 1.15, sharp, "drawn from a larger strike");
    }

    /// <summary>The mean absolute difference between horizontal and vertical neighbours, over the colour channels.</summary>
    private static double EdgeEnergy(byte[] pixels, int width, int height)
    {
        long total = 0;
        for (int y = 0; y + 1 < height; y++)
        {
            for (int x = 0; x + 1 < width; x++)
            {
                int i = ((y * width) + x) * 4;
                for (int c = 0; c < 3; c++)
                    total += Math.Abs(pixels[i + c] - pixels[i + 4 + c]) + Math.Abs(pixels[i + c] - pixels[i + (width * 4) + c]);
            }
        }

        return total / (double)(width * height);
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void MetalDrawsTheRasterisedEmojiTexelForTexel(float scale)
    {
        using var platform = new OffscreenPlatform { Scale = scale };
        WindowHost.Open(platform, new Window("Emoji", new Size(160, 60), () => Column(Text("a" + Grin + "b " + Flag).FontSize(20).Color(Color.Black)).Background(Color.White)));
        OffscreenWindow window = platform.Windows[0];
        window.Settle(100);
        Image image = window.Image;
        foreach (string sequence in new[] { Grin, Flag })
        {
            ShapedGlyph glyph = Only(sequence, 20);
            ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, 20, scale, 0, Color.Black);
            (int x, int y, int max) = BestMatch(image, bitmap);
            TestContext.WriteLine($"{sequence} at {scale}: at ({x}, {y}), largest difference {max}");
            Assert.IsLessThanOrEqualTo(1, max, sequence + ": drawn as rasterised, over white");
        }

        window.Close();
    }

    /// <summary>Where a colour bitmap composited over white best matches an image, and the largest channel difference there.</summary>
    private static (int X, int Y, int Max) BestMatch(Image image, ColorGlyphBitmap bitmap)
    {
        (int X, int Y, int Max) best = (0, 0, int.MaxValue);
        for (int oy = 0; oy + bitmap.Height <= image.Height; oy++)
        {
            for (int ox = 0; ox + bitmap.Width <= image.Width; ox++)
            {
                int max = 0;
                for (int y = 0; y < bitmap.Height && max < best.Max; y++)
                {
                    for (int x = 0; x < bitmap.Width && max < best.Max; x++)
                    {
                        int i = ((y * bitmap.Width) + x) * 4;
                        int a = bitmap.Pixels![i + 3];
                        Rgba p = image[ox + x, oy + y];
                        for (int c = 0; c < 3; c++)
                        {
                            int expected = bitmap.Pixels[i + c] + (255 - a);
                            int actual = c == 0 ? p.R : c == 1 ? p.G : p.B;
                            max = Math.Max(max, Math.Abs(expected - actual));
                        }
                    }
                }

                if (max < best.Max)
                    best = (ox, oy, max);
            }
        }

        return best;
    }

    [TestMethod]
    public void OnRealFontsASequenceIsOneClusterForHitTestingSelectionAndTheEllipsis()
    {
        foreach (string sequence in Sequences)
        {
            string str = "a" + sequence + "b";
            var source = new StringTextSource();
            source.SetText(str);
            var layout = new TextLayout(source);
            layout.Layout(s_text, Parameters(float.PositiveInfinity, 0));
            layout.AlignWidth = layout.Width;
            int end = 1 + sequence.Length;
            for (float x = 0; x <= layout.Width; x += 0.25f)
            {
                int index = layout.HitTest(new Point(x, 5), out _);
                Assert.IsTrue(index is 0 or 1 || index == end || index == end + 1, $"{sequence}: x {x} hit {index}");
            }

            var rects = new Rect[4];
            Assert.AreEqual(1, layout.GetRangeRects(1, end, rects), sequence);
            Assert.AreEqual(layout.CaretRect(end, false).X - layout.CaretRect(1, false).X, rects[0].Width, 0.01f, sequence);
        }

        string text = string.Concat(Enumerable.Repeat(Family + Flag + Keycap + Astronaut + ThumbsUp, 4));
        for (float width = 30; width <= 300; width += 7)
        {
            var source = new StringTextSource();
            source.SetText(text);
            var layout = new TextLayout(source);
            layout.Layout(s_text, Parameters(width, 1));
            LayoutLine line = layout.Paragraph(0).LineAt(0);
            Assert.IsTrue(UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, line.ContentEnd), $"width {width}: cut at {line.ContentEnd}");
        }
    }

    private static TextLayoutParams Parameters(float width, int maxLines) => new()
    {
        DefaultFont = s_text.ResolveFont(default),
        DefaultSize = 16,
        Lines = new LineOptions
        {
            MaxWidth = width,
            Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Breaker = UnicodeTextBreaker.Instance,
            MaxLines = maxLines,
            Ellipsis = maxLines > 0,
            LineHeight = float.NaN,
            TabWidth = float.NaN,
        },
    };

    [TestMethod]
    public void WarmRasterisationAllocatesOnlyTheResultAndItsCostIsMeasured()
    {
        ShapedGlyph glyph = Only(Family, 20);
        s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, 20, 2, 0, Color.Black);
        long before = GC.GetAllocatedBytesForCurrentThread();
        ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, 20, 2, 0, Color.Black);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsLessThanOrEqualTo(bitmap.Pixels!.Length + 64L, bytes, "only the pixel array");

        // Every distinct sequence once at a new size (a cache miss each), then the same again.
        var watch = Stopwatch.StartNew();
        int n = 0;
        foreach (string sequence in Sequences)
        {
            ShapedGlyph g = Only(sequence, 17);
            s_text.RasterizeColorGlyph(g.Font, g.Glyph, 17, 2, 0, Color.Black);
            n++;
        }

        double first = watch.Elapsed.TotalMilliseconds / n;
        watch.Restart();
        for (int i = 0; i < 20; i++)
            s_text.RasterizeColorGlyph(glyph.Font, glyph.Glyph, 20, 2, 0, Color.Black);
        double warm = watch.Elapsed.TotalMilliseconds / 20;
        TextTestSupport.AppendMeasurement($"Core Text colour glyph at 17 pt x 2: {first:0.000} ms each for {n} sequences (shaping included), {warm:0.000} ms again at 20 pt");
    }
}
