using System.Diagnostics;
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

        TextTestSupport.AppendMeasurement($"600 text systems created and disposed: private bytes {growth / 1024:+#;-#;0} KiB, handles {(long)ProcessMemory.HandleCount() - handles:+#;-#;0}");
        Assert.IsTrue(growth < 1024 * 1024, $"private bytes grew by {growth}");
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
        TextTestSupport.AppendMeasurement(
            $"managed allocation per call: ShapeLine(\"Hello\") {shapeBytes} B (results ~{shapeExpected}), " +
            $"ShapeLine(\"Clicked 3 次\") {fallbackBytes} B (results ~{fallbackExpected}), ShapeLine(\"abc שלום def\") {bidiBytes} B (results ~{bidiExpected}), " +
            $"RasterizeGlyph('H' 24px x2, {warm.Width}x{warm.Height}) {rasterBytes} B (results ~{rasterExpected}), colour glyph {emojiBytes} B, ResolveFont (cached) {resolveBytes} B");

        Assert.IsTrue(shapeBytes <= shapeExpected + 16, $"ShapeLine allocated {shapeBytes} bytes");
        Assert.IsTrue(fallbackBytes <= fallbackExpected + 16, $"ShapeLine with fallback allocated {fallbackBytes} bytes");
        Assert.IsTrue(bidiBytes <= bidiExpected + 16, $"ShapeLine with bidi allocated {bidiBytes} bytes");
        Assert.IsTrue(rasterBytes <= rasterExpected + 16, $"RasterizeGlyph allocated {rasterBytes} bytes");
        Assert.IsTrue(emojiBytes <= 24 + 16, $"RasterizeGlyph of a colour glyph allocated {emojiBytes} bytes");
        Assert.AreEqual(0, resolveBytes);
    }

    /// <summary>Reports time per call. Not an assertion of speed: the machine is shared.</summary>
    [TestMethod]
    public void MeasureCostPerCall()
    {
        var first = Stopwatch.StartNew();
        using var text = new DirectWriteTextSystem();
        double create = first.Elapsed.TotalMilliseconds;
        FontId font = text.ResolveFont(new FontDescriptor());
        FontId segoe = text.ResolveFont(new FontDescriptor("Segoe UI"));
        long t = Stopwatch.GetTimestamp();
        text.ShapeLine("Fallback 次 שלום \U0001F600", segoe, 16);
        double firstFallback = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        TextTestSupport.AppendMeasurement($"text system creation {create:F2} ms; first line needing CJK, Hebrew and emoji fallback {firstFallback:F2} ms");

        string[] lines = ["Hello, World!", "Clicked 3 次", "The quick brown fox jumps over the lazy dog. 0123456789", "abc שלום مرحبا def"];
        foreach (FontId f in (FontId[])[font, segoe])
        {
            foreach (string line in lines)
            {
                text.ShapeLine(line, f, 16);
                const int n = 5000;
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < n; i++)
                {
                    text.ShapeLine(line, f, 16);
                }

                double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds / n;
                TextTestSupport.AppendMeasurement($"ShapeLine \"{line}\" ({line.Length} chars) in {text.GetPostScriptName(f)} at 16 px: {us:F2} us/call");
            }
        }

        ShapedLine shaped = text.ShapeLine("The quick brown fox jumps over the lazy dog", segoe, 16);
        foreach (float scale in (float[])[1, 2])
        {
            int count = 0;
            long start = Stopwatch.GetTimestamp();
            for (int repeat = 0; repeat < 100; repeat++)
            {
                foreach (ShapedGlyph g in shaped.Glyphs)
                {
                    text.RasterizeGlyph(g.Font, g.Glyph, 16, scale, (repeat % 4) * 0.25f);
                    count++;
                }
            }

            double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds / count;
            TextTestSupport.AppendMeasurement($"RasterizeGlyph Segoe UI 16 px at scale {scale}: {us:F2} us/glyph over {count} glyphs");
        }

        ShapedGlyph cjk = text.ShapeLine("次", font, 16).Glyphs[0];
        {
            const int n = 2000;
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < n; i++)
            {
                text.RasterizeGlyph(cjk.Font, cjk.Glyph, 16, 2, (i % 4) * 0.25f);
            }

            double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds / n;
            TextTestSupport.AppendMeasurement($"RasterizeGlyph CJK 16 px at scale 2: {us:F2} us/glyph");
        }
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
}
