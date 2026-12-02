using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Apple.Typography;
using Fuju.Apple.Typography.Interop;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

/// <summary>
/// Justified text in a real font against Core Text's own justification: each of the core's justified lines, drawn
/// glyph by glyph through the rasteriser, has its ink from the start edge to the end edge as the same line justified
/// by <c>CTLineCreateJustifiedLine</c> and drawn with <c>CTLineDraw</c> does; the last line is not stretched.
/// </summary>
[TestClass]
public sealed unsafe partial class JustifyRenderingTests
{
    private const float Size = 15;
    private const float Width = 300;
    private const int Height = 30;
    private const int Baseline = 21;

    [LibraryImport(Libraries.CoreText)]
    private static partial void* CTLineCreateJustifiedLine(void* line, double justificationFactor, double justificationWidth);

    private static CoreTextSystem s_text = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context) => s_text = new CoreTextSystem();

    [ClassCleanup]
    public static void Cleanup() => s_text.Dispose();

    [TestMethod]
    [DataRow("Justified text fills each line from the start edge to the end edge by widening the spaces between its words, while the last line of the paragraph keeps its natural spacing.")]
    [DataRow("日本語の文章は文字と文字の間を少しずつ広げて行の端まで揃えます。中文也是这样每个字之间的距离稍微加大使每一行两端对齐。")]
    public void EachLineButTheLastSpansTheWidthAsCoreTextJustifiesIt(string paragraph)
    {
        FontId font = s_text.ResolveFont(default);
        var source = new StringTextSource();
        source.SetText(paragraph);
        var layout = new TextLayout(source);
        layout.Layout(s_text, new TextLayoutParams
        {
            DefaultFont = font,
            DefaultSize = Size,
            Lines = new LineOptions
            {
                MaxWidth = Width,
                Wrapping = TextWrapping.Wrap,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
                Justifier = ParagraphLayout.Justifier,
            },
        });
        layout.AlignWidth = Width;
        layout.Alignment = TextAlignment.Justify;
        ParagraphLayout p = layout.Paragraph(0);
        Assert.IsGreaterThan(2, p.LineCount);

        const int Margin = 10;
        for (int l = 0; l < p.LineCount; l++)
        {
            ref readonly LayoutLine line = ref p.LineAt(l);
            var ours = new CoverageImage((int)Width + (2 * Margin), Height);
            float left = layout.LineLeft(p, line);
            foreach (VisualRun run in p.RunsOf(line))
            {
                foreach (ShapedGlyph glyph in p.GlyphsOf(run))
                {
                    double x = Margin + left + run.X + glyph.X;
                    double ix = Math.Floor(x);
                    GlyphBitmap bitmap = s_text.RasterizeGlyph(glyph.Font, glyph.Glyph, Size, 1, (float)(x - ix));
                    ours.Composite(bitmap, (int)ix + bitmap.Left, Baseline + bitmap.Top);
                }
            }

            string text = paragraph[line.Start..line.End].TrimEnd();
            CoverageImage theirs = DrawJustified(text, font, l < p.LineCount - 1, Margin);
            (int ourLeft, int ourRight) = InkExtent(ours);
            (int theirLeft, int theirRight) = InkExtent(theirs);
            string what = $"line {l} \"{text}\": ours {ourLeft}..{ourRight}, Core Text's {theirLeft}..{theirRight}";
            Assert.AreEqual(theirLeft, ourLeft, 2, what);
            Assert.AreEqual(theirRight, ourRight, 2, what);
            if (l < p.LineCount - 1)
                Assert.IsGreaterThan(Margin + Width - 4, ourRight, what + ": stretched to the end edge");
            else
                Assert.IsLessThan(Margin + Width - 20, ourRight, what + ": the last line is not stretched");
        }
    }

    /// <summary>A line drawn by Core Text, justified to the width unless it is the last.</summary>
    private static CoverageImage DrawJustified(string str, FontId font, bool justify, int margin)
    {
        var image = new CoverageImage((int)Width + (2 * margin), Height);
        void* ctFont = s_text.GetCoreTextFont(font, Size);
        void* key = DataSymbols.kCTFontAttributeName;
        void* attributes = CF.CFDictionaryCreate(null, &key, &ctFont, 1, DataSymbols.kCFTypeDictionaryKeyCallBacks, DataSymbols.kCFTypeDictionaryValueCallBacks);
        void* cfString = CF.CreateString(str);
        void* attributed = CF.CFAttributedStringCreate(null, cfString, attributes);
        void* line = CoreText.CTLineCreateWithAttributedString(attributed);
        if (justify)
        {
            void* justified = CTLineCreateJustifiedLine(line, 1.0, Width);
            Assert.IsTrue(justified != null, "CTLineCreateJustifiedLine");
            CF.Release(line);
            line = justified;
        }

        fixed (byte* pixels = image.Pixels)
        {
            void* context = CoreGraphics.CGBitmapContextCreate(pixels, (nuint)image.Width, Height, 8, (nuint)image.Width, null, CoreGraphics.kCGImageAlphaOnly);
            GlyphRendering.Configure(context);
            CoreGraphics.CGContextSetTextPosition(context, margin, Height - Baseline);
            CoreText.CTLineDraw(line, context);
            CoreGraphics.CGContextRelease(context);
        }

        CF.Release(line);
        CF.Release(attributed);
        CF.Release(cfString);
        CF.Release(attributes);
        return image;
    }

    /// <summary>The first and one past the last column with ink.</summary>
    private static (int Left, int Right) InkExtent(CoverageImage image)
    {
        int left = image.Width, right = 0;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                if (image.Pixels[(y * image.Width) + x] > 64)
                {
                    left = Math.Min(left, x);
                    right = Math.Max(right, x + 1);
                }
            }
        }

        return (left, right);
    }
}
