using Fuju.Graphics;
using Fuju.Imaging;
using Fuju.Imaging.Svg;
using Fuju.Tests.Fakes;
using Fuju.Tests.TestFonts;
using static Fuju.UI;

namespace Fuju.Tests.Imaging;

/// <summary>SVG through resvg in Fuju's native library: rasterising, sizing, recolouring, and the image node.</summary>
[TestClass]
public sealed class SvgTests
{
    private const string Square =
        """<svg xmlns="http://www.w3.org/2000/svg" width="20" height="10" viewBox="0 0 20 10"><rect x="0" y="0" width="10" height="10" fill="#ff0000"/><rect x="10" y="0" width="10" height="10" fill="#0000ff" fill-opacity="0.5"/></svg>""";

    private static readonly byte[] SquareBytes = System.Text.Encoding.UTF8.GetBytes(Square);

    private static (byte R, byte G, byte B, byte A) At(byte[] pixels, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    [TestMethod]
    public void ADocumentIsRasterisedAtExactlyTheSizeAskedForPremultiplied()
    {
        Assert.AreEqual(new Size(20, 10), SvgRasterizer.ReadSize(SquareBytes));
        byte[] pixels = SvgRasterizer.Render(SquareBytes, 80, 40, monochrome: false, out Size size);
        Assert.AreEqual(new Size(20, 10), size);
        Assert.AreEqual(80 * 40 * 4, pixels.Length);
        Assert.AreEqual(((byte)255, (byte)0, (byte)0, (byte)255), At(pixels, 80, 10, 20));
        // Blue at half opacity, premultiplied.
        (byte r, byte g, byte b, byte a) = At(pixels, 80, 60, 20);
        Assert.AreEqual((0, 0), (r, g));
        Assert.IsTrue(Math.Abs(a - 128) <= 1 && b == a, $"premultiplied blue at half alpha, got {b}, {a}");

        // Stretched: each axis on its own, still sharp at the edge between the two halves.
        pixels = SvgRasterizer.Render(SquareBytes, 40, 40, monochrome: false, out _);
        Assert.AreEqual((byte)255, At(pixels, 40, 19, 39).R);
        Assert.AreEqual((byte)0, At(pixels, 40, 20, 39).R);
    }

    [TestMethod]
    public void MonochromeKeepsOnlyCoverage()
    {
        byte[] pixels = SvgRasterizer.Render(SquareBytes, 20, 10, monochrome: true, out _);
        Assert.AreEqual(((byte)255, (byte)255, (byte)255, (byte)255), At(pixels, 20, 5, 5));
        (byte r, byte g, byte b, byte a) = At(pixels, 20, 15, 5);
        Assert.AreEqual((a, a, a), (r, g, b));
    }

    [TestMethod]
    public void InvalidDocumentsThrowTheDecodeException()
    {
        Assert.ThrowsExactly<ImageDecodeException>(() => SvgRasterizer.ReadSize([]));
        Assert.ThrowsExactly<ImageDecodeException>(() => SvgRasterizer.ReadSize("not svg"u8.ToArray()));
        Assert.ThrowsExactly<ImageDecodeException>(() => SvgRasterizer.ReadSize("<svg xmlns='http://www.w3.org/2000/svg'><rect"u8.ToArray()));
        Assert.ThrowsExactly<ImageDecodeException>(() => SvgRasterizer.ReadSize([0xFF, 0xFE, 0x00, 0x3C]));
    }

    [TestMethod]
    public void TextIsDrawnWithTheSystemsFontsWhenTheLibraryHasText()
    {
        string? previous = SvgFontFamilies.SansSerif;
        try
        {
            SvgFontFamilies.AddFontData(TestFontBuilder.Face("FujuSansFallbackTestFont"));
            SvgFontFamilies.SansSerif = "FujuSansFallbackTestFont";
            byte[] svg = """<svg xmlns="http://www.w3.org/2000/svg" width="100" height="40"><text x="5" y="30" font-family="sans-serif" font-size="30">Hi</text></svg>"""u8.ToArray();
            byte[] pixels = SvgRasterizer.Render(svg, 100, 40, monochrome: false, out _);
            int covered = 0;
            for (int i = 3; i < pixels.Length; i += 4)
            {
                if (pixels[i] > 0)
                    covered++;
            }

            Assert.IsGreaterThan(50, covered, "the text was drawn");
        }
        finally
        {
            SvgFontFamilies.SansSerif = previous;
        }
    }

    [TestMethod]
    public void AnSvgImageIsRasterisedAtTheSizeAndScaleShownAndAgainWhenThatChanges()
    {
        var width = new Signal<float>(40);
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(SvgSource.FromText(Square)).Width(width)), scale: 2);
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);

        Assert.AreEqual(new Size(20, 10), node!.NaturalSize);
        Assert.AreEqual(new Size(40, 20), node.Size);
        AssertSharp(ui, 80, 40);

        width.Value = 61;
        ui.PumpUntil(() => node.ShownRendition!.Width == 122);
        Assert.AreEqual(new Size(61, 30.5f), node.Size);
        AssertSharp(ui, 122, 61);

        // Smaller too: never a scaled bitmap.
        width.Value = 10;
        ui.PumpUntil(() => node.ShownRendition!.Width == 20);
        AssertSharp(ui, 20, 10);

        static void AssertSharp(Harness ui, int width, int height)
        {
            ReadOnlySpan<PolySprite> sprites = ui.Scene.PolySprites;
            Assert.AreEqual(1, sprites.Length);
            Assert.AreEqual(new Rect(0, 0, width, height), sprites[0].Bounds, "drawn at the device size");
            // The source is in the atlas page's texels: only its size says how large the raster is.
            Assert.AreEqual(new Size(width, height), sprites[0].Source.Size, "from a raster of exactly that size");
        }
    }

    [TestMethod]
    public void AMonochromeSvgFollowsTheInheritedForegroundWithoutRasterisingAgain()
    {
        var color = new Signal<Color>(new Color(0, 0.5f, 0, 1));
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(SvgSource.FromText(Square)).Monochrome()).Foreground(color));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(new Color(0, 0.5f, 0, 1), ui.Scene.PolySprites[0].Tint);
        ImageRendition rendition = node!.ShownRendition!;
        Assert.IsTrue(rendition.Monochrome);

        color.Value = new Color(1, 0, 1, 1);
        ui.Pump();
        Assert.AreEqual(new Color(1, 0, 1, 1), ui.Scene.PolySprites[0].Tint);
        Assert.AreSame(rendition, node.ShownRendition, "recoloured by the tint, not rasterised again");
    }

    [TestMethod]
    public void AnSvgWithoutAForegroundUsesTheThemesTextColour()
    {
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(SvgSource.FromText(Square)).Monochrome()));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);
        Assert.AreEqual(ui.Host.Theme.Get(Fuju.Fluent.FluentColors.TextFillColorPrimary), ui.Scene.PolySprites[0].Tint);
    }

    [TestMethod]
    public void ABrokenSvgFails()
    {
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(node = Image(SvgSource.FromText("<svg"))));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Failed);
        Assert.IsInstanceOfType<ImageDecodeException>(node!.LoadError);
    }

    [TestMethod]
    public void RetainedFramesWithAMonochromeSvgEqualAFullRepaint()
    {
        var colour = new Signal<Color>(new Color(0, 0, 0, 1));
        ImageNode? node = null;
        using var ui = Harness.Open(() => Column(Column(node = Image(SvgSource.FromText(Square)).Monochrome()).Foreground(colour), Text("label")));
        ui.PumpUntil(() => node!.LoadState == ImageLoadState.Loaded);

        for (int step = 1; step <= 3; step++)
        {
            int patched = ui.Host.PatchedFrames;
            colour.Value = new Color(step / 10f, 0, 0, 1);
            ui.Pump();
            PolySprite[] retained = ui.Scene.PolySprites.ToArray();
            Assert.IsTrue(ui.Host.PaintContext!.ReplayedNodes > 0 || ui.Host.PatchedFrames > patched, "the text was replayed or kept");
            ui.Host.InvalidatePaint();
            Assert.IsTrue(ui.Window.FrameAtSameTime());
            CollectionAssert.AreEqual(retained, ui.Scene.PolySprites.ToArray(), "step " + step);
        }
    }

    [TestMethod]
    public void AddFontDataLoadsInMemoryFontForSvgTextRendering()
    {
        Assert.ThrowsExactly<ArgumentException>(() => SvgFontFamilies.AddFontData([]));

        byte[] customFont = TestFontBuilder.Face("FujuCustomSvgTestFont");
        SvgFontFamilies.AddFontData(customFont);
        SvgFontFamilies.AddFontData(customFont); // Duplicate payload is ignored safely.

        byte[] svg = System.Text.Encoding.UTF8.GetBytes(
            """<svg xmlns="http://www.w3.org/2000/svg" width="64" height="24" viewBox="0 0 64 24"><text x="2" y="18" font-family="FujuCustomSvgTestFont" font-size="16" fill="#00ff00">AB</text></svg>""");
        byte[] pixels = SvgRasterizer.Render(svg, 64, 24, monochrome: false, out Size size);
        Assert.AreEqual(new Size(64, 24), size);

        bool hasGreenPixel = false;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 1] > 0 && pixels[i + 3] > 0)
            {
                hasGreenPixel = true;
                break;
            }
        }

        Assert.IsTrue(hasGreenPixel, "Expected resvg to render glyphs from the in-memory font registered via AddFontData.");
    }

    [TestMethod]
    public void GzippedSvgWithTextRasterisesWhenTheLibraryHasSvgText()
    {
        string? previous = SvgFontFamilies.SansSerif;
        try
        {
            SvgFontFamilies.AddFontData(TestFontBuilder.Face("FujuSvgzTextTestFont"));
            SvgFontFamilies.SansSerif = "FujuSvgzTextTestFont";
            byte[] plain = """<svg xmlns="http://www.w3.org/2000/svg" width="80" height="32"><text x="4" y="24" font-family="sans-serif" font-size="22" fill="#ffffff">Hi</text></svg>"""u8.ToArray();
            using var compressed = new MemoryStream();
            using (var gzip = new System.IO.Compression.GZipStream(compressed, System.IO.Compression.CompressionLevel.SmallestSize, leaveOpen: true))
                gzip.Write(plain);
            byte[] svgz = compressed.ToArray();
            Assert.IsGreaterThan(2, svgz.Length);
            Assert.AreEqual((byte)0x1F, svgz[0]);
            Assert.AreEqual((byte)0x8B, svgz[1]);

            Assert.AreEqual(new Size(80, 32), SvgRasterizer.ReadSize(svgz));
            byte[] pixels = SvgRasterizer.Render(svgz, 80, 32, monochrome: false, out _);
            int covered = 0;
            for (int i = 3; i < pixels.Length; i += 4)
            {
                if (pixels[i] > 0)
                    covered++;
            }

            Assert.IsGreaterThan(30, covered, "gzipped SVG with <text> rendered glyphs");
        }
        finally
        {
            SvgFontFamilies.SansSerif = previous;
        }
    }

    [TestMethod]
    public void AnEmbeddedRasterImageInsideSvgRasterises()
    {
        byte[] rgba = new byte[4 * 4 * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i + 1] = 255;
            rgba[i + 3] = 255;
        }
        byte[] png = PngTestSupport.Writer.Rgba(rgba, 4, 4);
        string b64 = Convert.ToBase64String(png);
        byte[] svg = System.Text.Encoding.UTF8.GetBytes(
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="16" height="16"><image x="0" y="0" width="16" height="16" href="data:image/png;base64,{b64}"/></svg>""");

        byte[] pixels = SvgRasterizer.Render(svg, 16, 16, monochrome: false, out Size size);
        Assert.AreEqual(new Size(16, 16), size);
        Assert.AreEqual(((byte)0, (byte)255, (byte)0, (byte)255), At(pixels, 16, 8, 8));
    }

    [TestMethod]
    public void LoadedFontsInvalidatesTheCachedSvgTextOptions()
    {
        const string Family = "FujuLoadedFontInvalidationTest";
        byte[] svg = System.Text.Encoding.UTF8.GetBytes(
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="80" height="24"><text x="2" y="18" font-family="{Family}" font-size="16" fill="#ffffff">AB</text></svg>""");

        byte[] before = SvgRasterizer.Render(svg, 80, 24, monochrome: false, out _);
        int beforeCovered = 0;
        for (int i = 3; i < before.Length; i += 4)
        {
            if (before[i] > 0)
                beforeCovered++;
        }
        // System fallback fonts (Windows/macOS) cover < 30 px horizontally for "AB"; the synthetic advance=2000 box glyphs reach x ~= 65.
        Assert.AreEqual((byte)0, At(before, 80, 50, 12).A, "unloaded synthetic family should not cover x=50 before LoadedFonts.Add");

        Assert.IsTrue(Fuju.Typography.LoadedFonts.Add(TestFontBuilder.Face(Family, advance: 2000)));
        byte[] after = SvgRasterizer.Render(svg, 80, 24, monochrome: false, out _);
        int afterCovered = 0;
        for (int i = 3; i < after.Length; i += 4)
        {
            if (after[i] > 0)
                afterCovered++;
        }
        Assert.IsFalse(before.AsSpan().SequenceEqual(after), "LoadedFonts.Add should change the rendered pixels");
        Assert.AreEqual((byte)255, At(after, 80, 50, 12).A, "synthetic advance=2000 box glyph covers (50, 12) after LoadedFonts.Add");
        Assert.IsGreaterThan(beforeCovered + 250, afterCovered, "LoadedFonts.Add invalidates the cached FontOptionsEntry so resvg picks up the wide box font");
    }
}
