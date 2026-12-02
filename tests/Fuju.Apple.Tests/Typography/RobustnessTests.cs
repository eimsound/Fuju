using System.Diagnostics;
using Fuju.Apple.Typography;
using Fuju.Typography;

namespace Fuju.Apple.Tests.Typography;

[TestClass]
public sealed partial class RobustnessTests
{
    private const int RTLD_NOLOAD = 0x10;

    [System.Runtime.InteropServices.LibraryImport(Fuju.Apple.Interop.Libraries.System, StringMarshalling = System.Runtime.InteropServices.StringMarshalling.Utf8)]
    private static partial nint dlopen(string path, int mode);

    /// <summary>
    /// Core Text fonts created while AppKit is not loaded poison the font cache AppKit shares with it, and
    /// the next window AppKit builds aborts the process. On the JIT runtime nothing else loads AppKit before
    /// the first window, so the text system loads it itself. (Run before any window test, as the end-to-end
    /// tests are, the suite aborted without this.)
    /// </summary>
    [TestMethod]
    public void CreatingTheTextSystemLoadsAppKitFirst()
    {
        using var text = new CoreTextSystem();
        Assert.AreNotEqual(0, dlopen(Fuju.Apple.Interop.Libraries.AppKit, RTLD_NOLOAD), "AppKit is loaded");
    }

    private static readonly string[] Lines =
    [
        "Hello, World!",
        "Clicked 3 次",
        "abc שלום مرحبا def",
        "é q́ x\U0001D400y a\U0001F600b",
    ];

    /// <summary>
    /// Runs 10,000 shape calls and 10,000 rasterise calls after a warm-up and checks that neither the malloc heap
    /// (where every Core Foundation object lives) nor the process footprint grows. A leaked <c>CTLine</c>,
    /// attributed string or <c>CFString</c> per call would add at least 10,000 blocks; the bound is 2,500. Without
    /// the per-call autorelease pool this test measured about 90,000 blocks (11 MB).
    /// </summary>
    [TestMethod]
    public void TenThousandCallsDoNotGrowMemory()
    {
        using var text = new CoreTextSystem();
        FontId[] fonts =
        [
            text.ResolveFont(new FontDescriptor()),
            text.ResolveFont(new FontDescriptor(null, 700)),
            text.ResolveFont(new FontDescriptor("Helvetica Neue", 400, true)),
        ];

        ShapedLine[] expectedLines = new ShapedLine[Lines.Length];
        for (int i = 0; i < Lines.Length; i++)
        {
            expectedLines[i] = text.ShapeLine(Lines[i], fonts[0], 16);
        }

        void Run(int iterations)
        {
            for (int i = 0; i < iterations; i++)
            {
                int which = i % Lines.Length;
                FontId font = fonts[i % fonts.Length];

                // Cycle through 300 sizes so that the sized-font cache (256 entries) is flushed repeatedly.
                float size = font == fonts[0] && i % 3 == 0 ? 16 : 10 + (i % 300 * 0.1f);
                ShapedLine line = text.ShapeLine(Lines[which], font, size);
                if (font == fonts[0] && size == 16)
                {
                    AssertSameLine(expectedLines[which], line);
                }

                ShapedGlyph g = line.Glyphs[i % line.Glyphs.Length];
                text.RasterizeGlyph(g.Font, g.Glyph, size, 1 + (i % 3), (i % 4) * 0.25f);
            }
        }

        // The warm-up is a full pass of the same calls: Core Text's font cache and Core Graphics' glyph cache
        // are bounded but fill while 300 sizes x 3 scales x 4 offsets are first seen (about 7 MB here).
        Settle();
        (ulong mallocStart, _) = ProcessMemory.MallocInUse();
        Run(10_000);
        Settle();
        (ulong mallocBefore, uint blocksBefore) = ProcessMemory.MallocInUse();
        ulong footprintBefore = ProcessMemory.PhysicalFootprint();
        long warmUp = (long)mallocBefore - (long)mallocStart;

        // malloc statistics are process-wide, so the test host's own threads add noise of up to a few
        // thousand blocks, and the bounded caches free and refill megabytes as they cycle. A leak raises the
        // total growth since the start after every round; noise does not. So the total is measured after each
        // of three rounds of 10,000 calls and the smallest is judged: a leak of one block per call would put
        // it above 10,000 blocks.
        long mallocGrowth = long.MaxValue, blockGrowth = long.MaxValue, footprintGrowth = long.MaxValue;
        for (int round = 1; round <= 3; round++)
        {
            Run(10_000);
            Settle();
            (ulong mallocAfter, uint blocksAfter) = ProcessMemory.MallocInUse();
            ulong footprintAfter = ProcessMemory.PhysicalFootprint();
            long totalMalloc = (long)mallocAfter - (long)mallocBefore;
            long totalBlocks = (long)blocksAfter - blocksBefore;
            long totalFootprint = (long)footprintAfter - (long)footprintBefore;
            TextTestSupport.AppendMeasurement(
                $"footprint after {round} x (10,000 shape + 10,000 rasterise calls): malloc {totalMalloc:+#;-#;0} bytes in {totalBlocks:+#;-#;0} blocks, " +
                $"phys_footprint {totalFootprint / 1024:+#;-#;0} KiB (before {footprintBefore / 1024} KiB), fonts registered {text.FontCount}; " +
                $"warm-up pass grew malloc by {warmUp / 1024} KiB");
            mallocGrowth = Math.Min(mallocGrowth, totalMalloc);
            blockGrowth = Math.Min(blockGrowth, totalBlocks);
            footprintGrowth = Math.Min(footprintGrowth, totalFootprint);
        }

        Assert.IsTrue(blockGrowth < 2_500, $"malloc blocks grew by {blockGrowth}");
        Assert.IsTrue(mallocGrowth < 1024 * 1024, $"malloc grew by {mallocGrowth} bytes");
        Assert.IsTrue(footprintGrowth < 4 * 1024 * 1024, $"footprint grew by {footprintGrowth} bytes");
    }

    [TestMethod]
    public void RepeatedCallsReturnIdenticalResults()
    {
        using var text = new CoreTextSystem();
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
        using var other = new CoreTextSystem();
        AssertSameLine(text.ShapeLine(Lines[1], default, 17), other.ShapeLine(Lines[1], default, 17));
    }

    /// <summary>
    /// Measures managed allocation per call. Shaping may allocate only the <see cref="ShapedLine"/> and its glyph
    /// array; rasterising only the coverage array. Exact object sizes are a runtime detail, so the bounds allow
    /// for object headers and alignment.
    /// </summary>
    [TestMethod]
    public void CallsAllocateOnlyTheirResults()
    {
        using var text = new CoreTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        ShapedGlyph h = text.ShapeLine("H", font, 24).Glyphs[0];
        text.ShapeLine("Hello", font, 24);
        text.ShapeLine("Clicked 3 次", font, 24);
        GlyphBitmap warm = text.RasterizeGlyph(h.Font, h.Glyph, 24, 2, 0.5f);

        const int n = 1000;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            text.ShapeLine("Hello", font, 24);
        }

        long shapeBytes = (GC.GetAllocatedBytesForCurrentThread() - before) / n;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            text.ShapeLine("Clicked 3 次", font, 24);
        }

        long fallbackBytes = (GC.GetAllocatedBytesForCurrentThread() - before) / n;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            text.RasterizeGlyph(h.Font, h.Glyph, 24, 2, 0.5f);
        }

        long rasterBytes = (GC.GetAllocatedBytesForCurrentThread() - before) / n;

        before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            text.ResolveFont(new FontDescriptor("Helvetica Neue", 700));
        }

        long resolveBytes = (GC.GetAllocatedBytesForCurrentThread() - before) / n;

        // ShapedLine: 16-byte header + 8-byte reference + 3 floats. Glyph array: 24-byte header + 20 bytes per glyph.
        long shapeExpected = 40 + 24 + (5 * 20);
        long fallbackExpected = 40 + 24 + (11 * 20);
        long rasterExpected = 24 + (warm.Width * warm.Height);
        TextTestSupport.AppendMeasurement(
            $"managed allocation per call: ShapeLine(\"Hello\") {shapeBytes} B (results ~{shapeExpected}), " +
            $"ShapeLine(\"Clicked 3 次\") {fallbackBytes} B (results ~{fallbackExpected}), " +
            $"RasterizeGlyph('H' 24px x2, {warm.Width}x{warm.Height}) {rasterBytes} B (results ~{rasterExpected}), ResolveFont (cached) {resolveBytes} B");

        Assert.IsTrue(shapeBytes <= shapeExpected + 16, $"ShapeLine allocated {shapeBytes} bytes");
        Assert.IsTrue(fallbackBytes <= fallbackExpected + 16, $"ShapeLine with fallback allocated {fallbackBytes} bytes");
        Assert.IsTrue(rasterBytes <= rasterExpected + 16, $"RasterizeGlyph allocated {rasterBytes} bytes");
        Assert.AreEqual(0, resolveBytes);
    }

    /// <summary>Reports time per call. Not an assertion of speed: the machine is shared.</summary>
    [TestMethod]
    public void MeasureCostPerCall()
    {
        using var text = new CoreTextSystem();
        FontId font = text.ResolveFont(new FontDescriptor());
        string[] lines = ["Hello, World!", "Clicked 3 次", "The quick brown fox jumps over the lazy dog. 0123456789", "abc שלום مرحبا def"];
        foreach (string line in lines)
        {
            text.ShapeLine(line, font, 16);
            const int n = 5000;
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < n; i++)
            {
                text.ShapeLine(line, font, 16);
            }

            double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds / n;
            TextTestSupport.AppendMeasurement($"ShapeLine \"{line}\" ({line.Length} chars) at 16 px: {us:F2} us/call");
        }

        ShapedLine shaped = text.ShapeLine("The quick brown fox jumps over the lazy dog", font, 16);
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
            TextTestSupport.AppendMeasurement($"RasterizeGlyph 16 px at scale {scale}: {us:F2} us/glyph over {count} glyphs");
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

    private static void AssertSameLine(ShapedLine expected, ShapedLine actual)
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
