using Fuju.Typography;
using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed class RobustnessTests
{
    private static readonly string[] Lines =
    [
        "Hello, World!",
        "Clicked 3 次",
        "abc שלום مرحبا def",
        "e\u0301 q\u0301 x\U0001D400y a\U0001F600b",
    ];

    /// <summary>Creating and disposing text systems releases what each one holds.</summary>
    [TestMethod]
    public void CreatingAndDisposingTextSystemsDoesNotGrowMemory()
    {
        void Cycle(int count)
        {
            for (int i = 0; i < count; i++)
            {
                using var text = new DirectWriteTextSystem();
                ShapedLine line = text.ShapeLine(Lines[i % Lines.Length], default, 16);
                text.RasterizeGlyph(line.Glyphs[0].Font, line.Glyphs[0].Glyph, 16, 2, 0);
            }
        }

        Cycle(50);
        Settle();
        ulong before = ProcessMemory.PrivateBytes();
        uint handles = ProcessMemory.HandleCount();
        long growth = long.MaxValue;
        for (int round = 0; round < 3; round++)
        {
            Cycle(200);
            Settle();
            growth = Math.Min(growth, (long)ProcessMemory.PrivateBytes() - (long)before);
        }

        Assert.IsTrue(growth < 1024 * 1024, $"private bytes grew by {growth}");
        Assert.IsLessThan(100L, (long)ProcessMemory.HandleCount() - handles, "handles did not leak");
    }

    [TestMethod]
    public void RepeatedCallsReturnIdenticalResults()
    {
        using var text = new DirectWriteTextSystem();
        foreach (string str in Lines)
        {
            ShapedLine first = text.ShapeLine(str, default, 17);
            var bitmaps = new GlyphBitmap[first.Glyphs.Length];
            for (int i = 0; i < bitmaps.Length; i++)
            {
                bitmaps[i] = text.RasterizeGlyph(first.Glyphs[i].Font, first.Glyphs[i].Glyph, 17, 2, 0.25f);
            }

            for (int repeat = 0; repeat < 50; repeat++)
            {
                ShapedLine again = text.ShapeLine(str, default, 17);
                AssertSameLine(first, again);
                for (int i = 0; i < bitmaps.Length; i++)
                {
                    GlyphBitmap b = text.RasterizeGlyph(again.Glyphs[i].Font, again.Glyphs[i].Glyph, 17, 2, 0.25f);
                    Assert.IsTrue(RasterizationTests.Same(bitmaps[i], b));
                }
            }
        }

        // A second instance assigns the same results for the same sequence of calls.
        using var other = new DirectWriteTextSystem();
        AssertSameLine(text.ShapeLine(Lines[1], default, 17), other.ShapeLine(Lines[1], default, 17));
    }

    /// <summary>
    /// Measures managed allocation per call. Shaping may allocate only the <see cref="ShapedLine"/> and its glyph
    /// array; rasterising only the coverage array. Exact object sizes are a runtime detail, so the bounds allow for
    /// object headers and alignment.
    /// </summary>
    [TestMethod]
    public void CallsAllocateOnlyTheirResults()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));
        ShapedGlyph h = text.ShapeLine("H", font, 24).Glyphs[0];
        ShapedGlyph emoji = text.ShapeLine("\U0001F600", font, 24).Glyphs[0];
        text.ShapeLine("Hello", font, 24);
        text.ShapeLine("Clicked 3 次", font, 24);
        text.ShapeLine("abc שלום def", font, 24);
        GlyphBitmap warm = text.RasterizeGlyph(h.Font, h.Glyph, 24, 2, 0.5f);
        text.RasterizeGlyph(emoji.Font, emoji.Glyph, 24, 2, 0.5f);

        const int n = 1000;
        long Measure(Action action)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < n; i++)
            {
                action();
            }

            return (GC.GetAllocatedBytesForCurrentThread() - before) / n;
        }

        long shapeBytes = Measure(() => text.ShapeLine("Hello", font, 24));
        long fallbackBytes = Measure(() => text.ShapeLine("Clicked 3 次", font, 24));
        long bidiBytes = Measure(() => text.ShapeLine("abc שלום def", font, 24));
        long rasterBytes = Measure(() => text.RasterizeGlyph(h.Font, h.Glyph, 24, 2, 0.5f));
        long emojiBytes = Measure(() => text.RasterizeGlyph(emoji.Font, emoji.Glyph, 24, 2, 0.5f));
        long resolveBytes = Measure(() => text.ResolveFont(new FontDescriptor("Segoe UI", 700)));

        // ShapedLine: 16-byte header + 8-byte reference + 3 floats. Glyph array: 24-byte header + 20 bytes per glyph.
        // The empty coverage array of a colour glyph is 24 bytes.
        long shapeExpected = 40 + 24 + (5 * 20);
        long fallbackExpected = 40 + 24 + (11 * 20);
        long bidiExpected = 40 + 24 + (12 * 20);
        long rasterExpected = 24 + (warm.Width * warm.Height);

        Assert.IsTrue(shapeBytes <= shapeExpected + 16, $"ShapeLine allocated {shapeBytes} bytes");
        Assert.IsTrue(fallbackBytes <= fallbackExpected + 16, $"ShapeLine with fallback allocated {fallbackBytes} bytes");
        Assert.IsTrue(bidiBytes <= bidiExpected + 16, $"ShapeLine with bidi allocated {bidiBytes} bytes");
        Assert.IsTrue(rasterBytes <= rasterExpected + 16, $"RasterizeGlyph allocated {rasterBytes} bytes");
        Assert.IsTrue(emojiBytes <= 24 + 16, $"RasterizeGlyph of a colour glyph allocated {emojiBytes} bytes");
        Assert.AreEqual(0, resolveBytes);
    }

    internal static void AssertSameLine(ShapedLine expected, ShapedLine actual)
    {
        Assert.AreEqual(expected.Width, actual.Width);
        Assert.AreEqual(expected.Ascent, actual.Ascent);
        Assert.AreEqual(expected.Descent, actual.Descent);
        Assert.AreEqual(expected.Glyphs.Length, actual.Glyphs.Length);
        for (int i = 0; i < expected.Glyphs.Length; i++)
        {
            ShapedGlyph a = expected.Glyphs[i];
            ShapedGlyph b = actual.Glyphs[i];
            Assert.IsTrue(a.Font == b.Font && a.Glyph == b.Glyph && a.X == b.X && a.Y == b.Y && a.Cluster == b.Cluster, $"glyph {i} differs");
        }
    }

    private static void Settle()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    [TestMethod]
    public void ShapeRunAllocatesNothingAfterWarmUp()
    {
        using var text = new DirectWriteTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor("Segoe UI"));
        var buffer = new GlyphBuffer(64);
        ReadOnlySpan<char> ascii = "Hello world".AsSpan();
        ReadOnlySpan<char> fallback = "Clicked 3 次".AsSpan();
        ReadOnlySpan<char> rtl = "שלום".AsSpan();

        for (int i = 0; i < 5; i++)
        {
            buffer.Clear();
            text.ShapeRun(ascii, new ShapingRun(0, ascii.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(fallback, new ShapingRun(0, fallback.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(rtl, new ShapingRun(0, rtl.Length, font, 24, 1), buffer);
        }

        const int iterations = 200;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++)
        {
            buffer.Clear();
            text.ShapeRun(ascii, new ShapingRun(0, ascii.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(fallback, new ShapingRun(0, fallback.Length, font, 24, 0), buffer);
            buffer.Clear();
            text.ShapeRun(rtl, new ShapingRun(0, rtl.Length, font, 24, 1), buffer);
        }
        long allocated = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;
        Assert.AreEqual(0L, allocated);
    }
}
