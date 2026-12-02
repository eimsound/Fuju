using System.Diagnostics;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Typography;
using Fuju.Windows.Interop;
using Fuju.Windows.Tests.Support;
using Fuju.Windows.Typography;
using Fuju.Windows.Win32;

namespace Fuju.Windows.Tests.Win32;

/// <summary>
/// The routes taken where Windows lacks what Windows 11 has (Windows 10), forced on Windows 11 through their seams:
/// frame pacing without the compositor clock, text without <c>IDWriteFactory8</c>, colour glyphs without
/// <c>ID2D1DeviceContext7</c>, and a window with every fallback.
/// </summary>
/// <remarks>
/// Everything but the window runs in session 0; there <c>DwmFlush</c> fails, so the pacer test covers the wait taken
/// when the desktop window manager is not composing, and in the desktop session the composition it follows.
/// </remarks>
[TestClass]
public sealed unsafe class Windows10FallbackTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ThisSystemHasTheCompositorClock()
    {
        // Windows 11: the pacer's own choice is the compositor clock, resolved from dcomp.dll at run time.
        Assert.IsTrue(DComp.WaitForCompositorClock != null);
    }

    [TestMethod]
    public void WithoutTheCompositorClockFramesArePacedAndNeverSpin()
    {
        const int ticks = 30;
        List<double> intervals = [];
        using (var pacer = new FramePacer(0, User32.WM_APP, withoutCompositorClock: true))
        {
            long previous = 0;
            for (int i = 0; i < ticks; i++)
            {
                int before = pacer.Ticks;
                pacer.Wake();
                var wait = Stopwatch.StartNew();
                while (pacer.Ticks == before)
                {
                    Assert.IsLessThan(1000, wait.ElapsedMilliseconds, "tick " + i + " arrives");
                    Thread.Sleep(0);
                }

                long now = Stopwatch.GetTimestamp();
                if (previous != 0)
                    intervals.Add((now - previous) * 1000.0 / Stopwatch.Frequency);
                previous = now;
            }

            Thread.Sleep(100);
            Assert.AreEqual(ticks, pacer.Ticks, "one tick per wake, none while idle");
        }

        double mean = intervals.Average();
        TestContext.WriteLine("Intervals without the compositor clock: " + Statistics.Describe(intervals));
        Assert.IsTrue(mean > 3 && mean < 50, "paced at a display refresh, not spinning (" + mean + " ms)");
    }

    [TestMethod]
    public void WithoutFactory8TextShapesAndRastersAsWithIt()
    {
        using var usual = new DirectWriteTextSystem();
        using var fallback = new DirectWriteTextSystem(withoutFactory8: true, withoutDeviceContext7: true);
        const string text = "Fuju shapes text: fi ffl, AV.";
        FontId usualFont = usual.ResolveFont(new FontDescriptor("Segoe UI"));
        FontId fallbackFont = fallback.ResolveFont(new FontDescriptor("Segoe UI"));
        Assert.AreEqual(usual.GetPostScriptName(usualFont), fallback.GetPostScriptName(fallbackFont));
        Assert.AreEqual(usual.SystemFamilyName, fallback.SystemFamilyName);

        ShapedGlyph[] a = usual.ShapeLine(text, usualFont, 15).Glyphs;
        ShapedGlyph[] b = fallback.ShapeLine(text, fallbackFont, 15).Glyphs;
        Assert.AreEqual(a.Length, b.Length, "glyph count");
        for (int i = 0; i < a.Length; i++)
        {
            Assert.AreEqual(a[i].Glyph, b[i].Glyph, "glyph " + i);
            Assert.AreEqual(a[i].X, b[i].X, 0.001f, "position " + i);

            GlyphBitmap x = usual.RasterizeGlyph(a[i].Font, a[i].Glyph, 15, 1.5f, 0.25f);
            GlyphBitmap y = fallback.RasterizeGlyph(b[i].Font, b[i].Glyph, 15, 1.5f, 0.25f);
            Assert.AreEqual((x.Width, x.Height, x.Left, x.Top), (y.Width, y.Height, y.Left, y.Top), "mask of glyph " + i);
            Assert.IsTrue(x.Coverage.AsSpan().SequenceEqual(y.Coverage), "coverage of glyph " + i);
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WithoutDeviceContext7ColourGlyphsDrawInOlderFormatsOrAsOutlines(bool withoutFactory8)
    {
        using var text = new DirectWriteTextSystem(withoutFactory8, withoutDeviceContext7: true);
        FontId emoji = text.ResolveFont(new FontDescriptor("Segoe UI Emoji"));
        Assert.AreEqual("SegoeUIEmoji", text.GetPostScriptName(emoji));
        const float size = 24;
        int colour = 0, outlines = 0;
        foreach ((int first, int last) in (ReadOnlySpan<(int, int)>)[(0x2600, 0x27BF), (0x1F300, 0x1FAFF)])
        {
            for (int c = first; c <= last && (colour < 3 || outlines < 3); c++)
            {
                ShapedGlyph[] glyphs = text.ShapeLine(char.ConvertFromUtf32(c), emoji, size).Glyphs;
                if (glyphs.Length != 1 || glyphs[0].Font.Value != emoji.Value || glyphs[0].Glyph == 0)
                    continue;
                ushort glyph = glyphs[0].Glyph;
                GlyphBitmap mask = text.RasterizeGlyph(emoji, glyph, size, 1, 0);
                if (mask.IsColor)
                {
                    if (colour++ >= 3)
                        continue;
                    ColorGlyphBitmap bitmap = text.RasterizeColorGlyph(emoji, glyph, size, 1, 0, new Color(0, 0, 0, 1));
                    Assert.IsNotNull(bitmap.Pixels, $"U+{c:X} draws");
                    Assert.IsTrue(HasPaletteColour(bitmap.Pixels), $"U+{c:X} draws in its own colours, not only the text colour");
                }
                else if (outlines++ < 3)
                {
                    Assert.IsTrue(mask.Coverage.AsSpan().ContainsAnyExcept((byte)0), $"U+{c:X}: its outline has ink");
                }
            }
        }

        TestContext.WriteLine($"Colour glyphs: {colour}, outlines: {outlines} (scanned until three of each)");
        Assert.IsGreaterThan(0, colour, "some glyphs draw in an older colour format");
        Assert.IsGreaterThan(0, outlines, "glyphs with only a paint graph are outlines");
    }

    /// <summary>
    /// Whether a premultiplied RGBA image drawn with black text has a mostly opaque pixel that is not black: a colour of
    /// the font's palette (Windows 10's emoji include grey ones, such as the cloud).
    /// </summary>
    private static bool HasPaletteColour(byte[] p)
    {
        for (int i = 0; i < p.Length; i += 4)
        {
            if (p[i + 3] > 0x80 && Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) >= 0x40)
                return true;
        }

        return false;
    }

    [TestMethod]
    public void AWindowOpensAndDrawsWithEveryFallback()
    {
        InteractiveSession.Require();
        const int frameCount = 60;
        Recorder events = new();
        MaterialSupport mica = MaterialSupport.Full;
        int glyphs = 0;
        UiThread.Run(() =>
        {
            using WindowsPlatform platform = new(null, SystemFallbacks.All);
            Scene scene = new();
            IPlatformWindow? window = null;
            Backdrop backdrop = new() { Windows = WindowsBackdrop.Mica };
            Loop.Run(platform, () =>
            {
                window = platform.CreateWindow(WindowTests.SmallWindow with { Backdrop = backdrop }, events);
                mica = window.GetMaterialSupport(backdrop);
                var text = (DirectWriteTextSystem)platform.TextSystem;
                glyphs = text.ShapeLine("Fuju \U0001F600", text.ResolveFont(default), 14).Glyphs.Length;
                events.Frame = _ =>
                {
                    WindowTests.DrawSomething(window, scene);
                    if (events.Frames.Count < frameCount)
                        window.RequestFrame();
                    else
                        window.Close();
                };
                window.RequestFrame();
            });
            window!.Dispose();
        });

        Assert.AreEqual(MaterialSupport.None, mica, "without the system backdrop the window is filled");
        Assert.IsGreaterThan(4, glyphs, "the text system shapes");
        Assert.AreEqual(frameCount, events.Frames.Count);
        Assert.AreEqual(1, events.Closed, "OnClosed once");
        List<double> intervals = [];
        for (int i = 1; i < events.Frames.Count; i++)
            intervals.Add((events.Frames[i] - events.Frames[i - 1]).TotalMilliseconds);
        TestContext.WriteLine("Frame intervals with every fallback: " + Statistics.Describe(intervals));
        double median = Statistics.Percentile(intervals, 50);
        Assert.IsTrue(median > 3 && median < 34, "the median interval is one display refresh (" + median + " ms)");
    }
}
