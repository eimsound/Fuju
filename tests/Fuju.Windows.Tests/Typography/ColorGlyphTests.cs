using System.Diagnostics;
using Fuju.Tests.TextComparison;
using Fuju.Typography;
using Fuju.Windows.Tests.EndToEnd;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Interop;
using Fuju.Windows.Typography;
using Fuju.Windows.Typography.Interop;
using static Fuju.UI;

namespace Fuju.Windows.Tests.Typography;

/// <summary>
/// Colour glyphs on DirectWrite: Segoe UI Emoji's COLRv1 glyphs drawn by Direct2D's colour-font renderer, placed by the
/// core and drawn by the Direct3D 11 renderer (WARP in session 0); and emoji sequences as single clusters for hit
/// testing, selection, caret movement and ellipsis.
/// </summary>
/// <remarks>
/// What Windows 11's Segoe UI Emoji draws in colour and what it does not (checked here, as Windows' own applications
/// draw it): smileys, hearts with U+FE0F, keycaps, skin tones and joined sequences are COLRv1 colour glyphs; a family
/// is several colour glyphs positioned in one cluster; a heart with U+FE0E is an outline from Segoe UI Symbol; flags
/// (regional indicator pairs) are two letters, drawn in the text colour, since the font has no flags.
/// <para>
/// Independent of the machine's display language and interface font: text is shaped in Segoe UI, which every
/// Windows 11 installation has (not in the interface font, which is Microsoft YaHei UI on a Chinese system), the
/// colour glyphs are checked to come from Segoe UI Emoji, and the assertions are on that font's pixels.
/// </para>
/// </remarks>
[TestClass]
public sealed unsafe class ColorGlyphTests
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

    private const string EmojiFace = "SegoeUIEmoji";

    private static DirectWriteTextSystem s_text = null!;

    /// <summary>Segoe UI, the font text is shaped in here, whatever the interface font of the machine is.</summary>
    private static FontId s_latin;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        s_text = new DirectWriteTextSystem();
        s_latin = s_text.ResolveFont(new FontDescriptor("Segoe UI"));
        Assert.AreEqual("SegoeUI", s_text.GetPostScriptName(s_latin), "Segoe UI is installed");
    }

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    private static ShapedGlyph[] Shape(string text, float size) => s_text.ShapeLine(text, s_latin, size).Glyphs;

    /// <summary>The glyphs of a sequence shaped in Segoe UI that are colour glyphs at a size and scale; every one from Segoe UI Emoji.</summary>
    private static List<ShapedGlyph> ColorGlyphs(string text, float size, float scale)
    {
        var result = new List<ShapedGlyph>();
        foreach (ShapedGlyph g in Shape(text, size))
        {
            if (s_text.RasterizeGlyph(g.Font, g.Glyph, size, scale, 0).IsColor)
            {
                Assert.AreEqual(EmojiFace, s_text.GetPostScriptName(g.Font), $"{text}: the colour glyph's face");
                result.Add(g);
            }
        }

        return result;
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

        Assert.IsGreaterThan(p.Length / 4 / 4, opaque, $"{what}: mostly opaque ink");
        Assert.IsGreaterThan(p.Length / 4 / 50, colourful, $"{what}: in colour");
    }

    // ---- Rasterisation ----

    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void EmojiAreColourGlyphsInTheirOwnColoursAtTheirSize(float scale)
    {
        const float size = 18;
        float em = size * scale;
        foreach (string emoji in (string[])[Grin, ThumbsUpMedium, HeartEmoji, Astronaut, RainbowFlag, Family])
        {
            List<ShapedGlyph> glyphs = ColorGlyphs(emoji, size, scale);
            Assert.IsGreaterThan(0, glyphs.Count, $"{emoji} has colour glyphs");
            foreach (ShapedGlyph g in glyphs)
            {
                ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(g.Font, g.Glyph, size, scale, 0, new Color(0, 0, 0, 1));
                string what = $"{emoji} glyph {g.Glyph} at {scale}";
                AssertPremultipliedAndColourful(bitmap, what);
                Assert.IsFalse(bitmap.UsesForeground, what);
                float most = emoji == Family ? 1.2f : 1.4f, least = emoji == Family ? 0.4f : 0.7f;
                Assert.IsTrue(bitmap.Width <= em * most && bitmap.Height <= em * most && Math.Max(bitmap.Width, bitmap.Height) >= em * least, $"{what}: {bitmap.Width}x{bitmap.Height} for an em of {em}");
                Assert.IsTrue(bitmap.Left >= -em * 0.3f && bitmap.Left + bitmap.Width <= em * 1.4f, $"{what}: left {bitmap.Left}");
                Assert.IsTrue(bitmap.Top < -em * (emoji == Family ? 0.2f : 0.4f) && bitmap.Top >= -em * 1.2f && bitmap.Top + bitmap.Height <= em * 0.4f, $"{what}: top {bitmap.Top}, height {bitmap.Height}");
            }

            if (emoji != Family)
                Assert.AreEqual(1, Shape(emoji, size).Length, $"{emoji} is one glyph");
        }
    }

    [TestMethod]
    public void ASkinToneIsAGlyphOfItsOwn()
    {
        ShapedGlyph plain = ColorGlyphs(ThumbsUp, 24, 1).Single();
        ShapedGlyph toned = ColorGlyphs(ThumbsUpMedium, 24, 1).Single();
        Assert.AreNotEqual(plain.Glyph, toned.Glyph);
        byte[] a = s_text.RasterizeColorGlyph(plain.Font, plain.Glyph, 24, 1, 0, new Color(0, 0, 0, 1)).Pixels!;
        byte[] b = s_text.RasterizeColorGlyph(toned.Font, toned.Glyph, 24, 1, 0, new Color(0, 0, 0, 1)).Pixels!;
        Assert.IsFalse(a.AsSpan().SequenceEqual(b));
    }

    /// <summary>
    /// The variation selectors choose the presentation, which DirectWrite's system fallback alone does not: U+FE0F sets
    /// the sequence in Segoe UI Emoji (a heart, a keycap in colour; without it the interface font's own outline keycap
    /// is used), U+FE0E in Segoe UI Symbol (an outline heart; without it every heart is the colour one).
    /// </summary>
    [TestMethod]
    public void VariationSelectorsChooseThePresentation()
    {
        Assert.HasCount(1, ColorGlyphs(HeartEmoji, 24, 1), "U+FE0F: emoji presentation, in colour");
        ShapedGlyph[] text = Shape(HeartText, 24);
        Assert.HasCount(1, text, "U+FE0E: one glyph");
        Assert.AreEqual("SegoeUISymbol", s_text.GetPostScriptName(text[0].Font), "U+FE0E: text presentation");
        Assert.IsEmpty(ColorGlyphs(HeartText, 24, 1), "an outline");
        Assert.IsGreaterThan(0, s_text.RasterizeGlyph(text[0].Font, text[0].Glyph, 24, 1, 0).Width, "drawn as a mask");
        foreach (string keycap in (string[])[Keycap, "#\uFE0F\u20E3"])
        {
            ShapedGlyph[] glyphs = Shape(keycap, 24);
            Assert.HasCount(1, glyphs, keycap + ": one glyph");
            Assert.HasCount(1, ColorGlyphs(keycap, 24, 1), keycap + ": Segoe UI Emoji's colour keycap");
        }
    }

    [TestMethod]
    public void FlagsAreOutlinesInSegoeUIEmoji()
    {
        // Segoe UI Emoji has no flags: Windows draws a pair of regional indicators as two letters.
        Assert.IsEmpty(ColorGlyphs(Flag, 24, 1), Flag);
        int ink = 0;
        foreach (ShapedGlyph g in Shape(Flag, 24))
        {
            Assert.AreEqual(EmojiFace, s_text.GetPostScriptName(g.Font), "the regional indicators are Segoe UI Emoji's letters");
            ink += s_text.RasterizeGlyph(g.Font, g.Glyph, 24, 1, 0).Width;
        }

        Assert.IsGreaterThan(0, ink, "drawn as masks");
    }

    [TestMethod]
    public void TheTextColourDoesNotChangeAGlyphThatDoesNotUseIt()
    {
        ShapedGlyph g = ColorGlyphs(Grin, 24, 1).Single();
        ColorGlyphBitmap black = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, new Color(0, 0, 0, 1));
        ColorGlyphBitmap red = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, new Color(1, 0, 0, 1));
        Assert.IsFalse(black.UsesForeground);
        CollectionAssert.AreEqual(black.Pixels, red.Pixels);
    }

    /// <summary>
    /// COLRv1 glyphs are drawn with <c>DrawPaintGlyphRun</c>; Direct2D's general entry point for every colour format,
    /// <c>DrawGlyphRunWithColorSupport</c> (which Direct2D's text drawing with colour fonts uses), drawn here on a
    /// target of the test's own at the rasteriser's geometry, must give the same pixels.
    /// </summary>
    [TestMethod]
    public void ThePaintGraphIsDrawnAsDirect2DsGeneralColourFontPathDrawsIt()
    {
        foreach (string emoji in (string[])[Grin, Astronaut, RainbowFlag])
        {
            ShapedGlyph g = ColorGlyphs(emoji, 20, 2).Single();
            ColorGlyphBitmap paint = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 20, 2, 0, new Color(0, 0, 0, 1));

            // The rasteriser's box: a margin of half an em around the em, the origin at (margin, em + margin).
            const float Em = 40;
            float margin = MathF.Max(Em * 0.5f, 4);
            int left = (int)MathF.Ceiling(margin), top = (int)MathF.Ceiling(Em + margin);
            int side = (int)MathF.Ceiling(Em + (2 * margin)) + 1;
            byte[] general = DrawWithColorSupport(s_text.GetFontFace(g.Font), g.Glyph, Em, left, top, side);

            int max = 0, outside = 0;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    int i = ((y * side) + x) * 4;
                    int bx = x - left - paint.Left, by = y - top - paint.Top;
                    if (bx < 0 || by < 0 || bx >= paint.Width || by >= paint.Height)
                    {
                        outside = Math.Max(outside, general[i + 3]);
                        continue;
                    }

                    // BGRA against RGBA.
                    int j = ((by * paint.Width) + bx) * 4;
                    max = Math.Max(max, Math.Abs(general[i + 2] - paint.Pixels![j]));
                    max = Math.Max(max, Math.Abs(general[i + 1] - paint.Pixels[j + 1]));
                    max = Math.Max(max, Math.Abs(general[i] - paint.Pixels[j + 2]));
                    max = Math.Max(max, Math.Abs(general[i + 3] - paint.Pixels[j + 3]));
                }
            }

            Assert.IsLessThanOrEqualTo(1, max, emoji);
            Assert.AreEqual(0, outside, $"{emoji}: no ink outside the rasterised box");
        }
    }

    /// <summary>One glyph drawn with <c>DrawGlyphRunWithColorSupport</c> in black on a software target of its own: premultiplied BGRA, <paramref name="side"/> pixels square.</summary>
    private static byte[] DrawWithColorSupport(IDWriteFontFace5* face, ushort glyph, float em, int left, int top, int side)
    {
        Guid iid = Iids.ID2D1Factory1;
        ID2D1Factory1* d2d;
        Com.Check(D2D1.D2D1CreateFactory(DW.D2D1_FACTORY_TYPE_SINGLE_THREADED, &iid, null, (void**)&d2d), "D2D1CreateFactory");
        Guid clsid = WicGuids.CLSID_WICImagingFactory2;
        Guid wicIid = WicIids.IWICImagingFactory;
        void* wic = null, bitmap = null, target = null;
        ID2D1DeviceContext7* context = null;
        ID2D1SolidColorBrush* brush = null;
        try
        {
            Com.Check(Ole32.CoCreateInstance(&clsid, null, WicConstants.CLSCTX_INPROC_SERVER, &wicIid, &wic), "CoCreateInstance(WICImagingFactory)");
            Guid format = WicGuids.GUID_WICPixelFormat32bppPBGRA;
            Com.Check(Wic.CreateBitmap(wic, (uint)side, (uint)side, &format, WicConstants.WICBitmapCacheOnLoad, &bitmap), "CreateBitmap");
            var properties = new D2D1_RENDER_TARGET_PROPERTIES
            {
                Type = DW.D2D1_RENDER_TARGET_TYPE_SOFTWARE,
                Format = DW.DXGI_FORMAT_B8G8R8A8_UNORM,
                AlphaMode = DW.D2D1_ALPHA_MODE_PREMULTIPLIED,
            };
            Com.Check(d2d->CreateWicBitmapRenderTarget(bitmap, &properties, &target), "CreateWicBitmapRenderTarget");
            context = (ID2D1DeviceContext7*)Com.Query(target, Iids.ID2D1DeviceContext7);
            Assert.IsTrue(context != null, "ID2D1DeviceContext7");
            var common = (ID2D1RenderTarget*)context;
            common->SetTextAntialiasMode(DW.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
            var black = new D2D1_COLOR_F { A = 1 };
            Com.Check(common->CreateSolidColorBrush(&black, null, &brush), "CreateSolidColorBrush");
            float advance = 0;
            var run = new DWRITE_GLYPH_RUN { FontFace = face->AsFontFace, FontEmSize = em, GlyphCount = 1, GlyphIndices = &glyph, GlyphAdvances = &advance };
            var clear = default(D2D1_COLOR_F);
            common->BeginDraw();
            common->Clear(&clear);
            context->DrawGlyphRunWithColorSupport(new D2D1_POINT_2F { X = left, Y = top }, &run, null, brush, null, 0, GlyphRendering.MeasuringMode, DW.D2D1_COLOR_BITMAP_GLYPH_SNAP_OPTION_DEFAULT);
            Com.Check(common->EndDraw(null, null), "EndDraw");
            byte[] pixels = new byte[side * side * 4];
            var rect = new WICRect { Width = side, Height = side };
            fixed (byte* p = pixels)
                Com.Check(Wic.CopyPixels(bitmap, &rect, (uint)(side * 4), (uint)pixels.Length, p), "CopyPixels");
            return pixels;
        }
        finally
        {
            Com.Release(brush);
            Com.Release(context);
            Com.Release(target);
            Com.Release(bitmap);
            Com.Release(wic);
            Com.Release(d2d);
        }
    }

    /// <summary>
    /// The colour check, which asks the paint reader first, agrees for every glyph of Segoe UI Emoji with
    /// <c>TranslateColorGlyphRun</c> in every colour format (a wrong verdict would blank a glyph or draw an emoji as a
    /// mask).
    /// </summary>
    [TestMethod]
    public void TheColourCheckAgreesWithTranslateColorGlyphRunForEveryGlyphOfSegoeUIEmoji()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI Emoji"));
        Assert.AreEqual(EmojiFace, text.GetPostScriptName(font));
        IDWriteFontFace5* face = text.GetFontFace(font);
        int count = face->GetGlyphCount(), colour = 0;
        for (int glyph = 0; glyph < count; glyph++)
        {
            bool expected = text.TranslateColorGlyph(face, (ushort)glyph, 24) == 0;
            Assert.AreEqual(expected, text.RasterizeGlyph(font, (ushort)glyph, 24, 1, 0).IsColor, $"glyph {glyph}");
            if (expected)
                colour++;
        }

        Assert.IsGreaterThan(3000, colour, $"{colour} colour glyphs of {count}");
    }

    [TestMethod]
    public void WarmColourRasterisationAllocatesOnlyTheResult()
    {
        ShapedGlyph g = ColorGlyphs(Grin, 24, 1).Single();
        for (int i = 0; i < 3; i++)
            s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, new Color(0, 0, 0, 1));
        long before = GC.GetAllocatedBytesForCurrentThread();
        ColorGlyphBitmap bitmap = s_text.RasterizeColorGlyph(g.Font, g.Glyph, 24, 1, 0, new Color(0, 0, 0, 1));
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsLessThanOrEqualTo(bitmap.Pixels!.Length + 64L, bytes, $"{bytes} bytes for a {bitmap.Pixels.Length}-byte result");
    }

    /// <summary>Glyphs of Segoe UI Emoji for distinct emoji code points from U+1F300 on, in code point order.</summary>
    private static List<ushort> DistinctEmojiGlyphs(DirectWriteTextSystem text, FontId font, int count)
    {
        var result = new List<ushort>();
        IDWriteFontFace5* face = text.GetFontFace(font);
        for (uint c = 0x1F300; c < 0x1FAFF && result.Count < count; c++)
        {
            uint codePoint = c;
            ushort glyph;
            Com.Check(face->GetGlyphIndices(&codePoint, 1, &glyph), "GetGlyphIndices");
            if (glyph != 0 && !result.Contains(glyph))
                result.Add(glyph);
        }

        return result;
    }

    /// <summary>
    /// What a new emoji costs: the colour check and the drawing, for 200 distinct emoji of Segoe UI Emoji at 24 px
    /// on a 1.5 scale, on a text system of their own (Direct2D keeps what it realised, per factory).
    /// </summary>
    [TestMethod]
    public void RasterisationTimes()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI Emoji"));
        List<ushort> glyphs = DistinctEmojiGlyphs(text, font, 201);
        var watch = Stopwatch.StartNew();
        Assert.IsTrue(text.RasterizeGlyph(font, glyphs[^1], 24, 1.5f, 0).IsColor);
        text.RasterizeColorGlyph(font, glyphs[^1], 24, 1.5f, 0, new Color(0, 0, 0, 1));
        double first = watch.Elapsed.TotalMilliseconds;
        int count = 0;
        double check = 0;
        watch.Restart();
        for (int i = 0; i < glyphs.Count - 1; i++)
        {
            long start = Stopwatch.GetTimestamp();
            bool isColor = text.RasterizeGlyph(font, glyphs[i], 24, 1.5f, 0).IsColor;
            check += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (isColor)
            {
                text.RasterizeColorGlyph(font, glyphs[i], 24, 1.5f, 0, new Color(0, 0, 0, 1));
                count++;
            }
        }

        double each = watch.Elapsed.TotalMilliseconds / count;
        watch.Restart();
        for (int i = 0; i < 20; i++)
            text.RasterizeColorGlyph(font, glyphs[i], 24, 1.5f, 0, new Color(0, 0, 0, 1));
        double again = watch.Elapsed.TotalMilliseconds / 20;
        Assert.IsGreaterThan(150, count);
    }

    // ---- Clusters ----

    private static TextLayout Lay(string text, float width = float.PositiveInfinity, int maxLines = 0, bool ellipsis = false)
    {
        var source = new StringTextSource();
        source.SetText(text);
        var layout = new TextLayout(source);
        layout.Layout(s_text, new TextLayoutParams
        {
            DefaultFont = s_latin,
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
        foreach (string emoji in (string[])[Grin, ThumbsUpMedium, HeartEmoji, Family, Astronaut, RainbowFlag, Keycap, Flag])
        {
            string text = "a" + emoji + "b";
            int end = 1 + emoji.Length;
            TextLayout layout = Lay(text);
            Rect before = layout.CaretRect(1, upstream: false);
            Rect after = layout.CaretRect(end, upstream: false);
            Assert.IsGreaterThan(before.X + 5, after.X, $"{emoji}: the caret after it is right of the caret before it");

            // The layout's caret stops are grapheme boundaries, whatever clusters the shaper made (a flag drawn as two
            // letters, a keycap from two faces): no hit lands inside the sequence.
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

    // ---- The Direct3D 11 renderer ----

    /// <summary>
    /// A line with an emoji drawn through the whole stack: the emoji's pixels in the frame are the rasterised glyph's,
    /// composited over white, within one step per channel.
    /// </summary>
    [TestMethod]
    [DataRow(1f)]
    [DataRow(1.5f)]
    [DataRow(2f)]
    public void TheRendererDrawsTheRasterisedEmojiPixelForPixel(float scale)
    {
        using var platform = new OffscreenPlatform { Scale = scale };
        WindowHost.Open(platform, new Window("Emoji", new Size(120, 40), () => Column(Text("ab" + Grin).FontSize(20).Color(Color.Black)).Background(Color.White)));
        OffscreenWindow window = platform.Windows[0];
        window.Settle(400);
        Image image = window.Image;

        ShapedGlyph g = platform.DirectWrite.ShapeLine(Grin, default, 20).Glyphs[0];
        Assert.AreEqual(EmojiFace, platform.DirectWrite.GetPostScriptName(g.Font), "the emoji, whatever the interface font");
        ColorGlyphBitmap bitmap = platform.DirectWrite.RasterizeColorGlyph(g.Font, g.Glyph, 20, scale, 0, new Color(0, 0, 0, 1));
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

    /// <summary>Where the bitmap's top-left lands in the image: its colourful bounding box against the image's (the only colour in the frame is the emoji).</summary>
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
