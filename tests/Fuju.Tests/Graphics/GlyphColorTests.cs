using System.Numerics;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Text of any colour has the platform's weight: the correction of a mask's coverage for the colour, and the masks of the
/// tones a text system tells apart.
/// </summary>
[TestClass]
public sealed class GlyphColorTests
{
    /// <summary>A text system with two tones and a correction, whose masks are half covered.</summary>
    private sealed class ToneTextSystem : ITextSystem
    {
        private readonly TestTextSystem _inner = new();

        public List<int> Rasterized { get; } = [];

        public GlyphCorrection GlyphCorrection { get; init; }

        public (int Width, int Height)? GlyphSize { set => _inner.GlyphSizeOverride = value; }

        public int GetGlyphTone(Color foreground) => foreground.G > 0.5f ? 1 : 0;

        public FontId ResolveFont(in FontDescriptor descriptor) => _inner.ResolveFont(descriptor);

        public FontMetrics GetFontMetrics(FontId font, float size) => _inner.GetFontMetrics(font, size);

        public void ShapeRun(ReadOnlySpan<char> text, in ShapingRun run, GlyphBuffer output) => _inner.ShapeRun(text, run, output);

        public GlyphBitmap RasterizeGlyph(FontId font, ushort glyph, float size, float scale, float subpixelX, float subpixelY, int tone)
        {
            Rasterized.Add(tone);
            GlyphBitmap mask = _inner.RasterizeGlyph(font, glyph, size, scale, subpixelX, subpixelY, tone);
            mask.Coverage.AsSpan().Fill(128);
            return mask;
        }
    }

    private static readonly ShapedGlyph[] Glyph = [new ShapedGlyph { Font = new FontId(1), Glyph = 'W' }];

    // DWrite_GrayscaleBlend of Windows Terminal's dwrite_helpers.hlsl, without its thin-font boost, at the values its
    // documentation gives for DirectWrite's defaults (gamma 1.8, grayscale enhanced contrast 1.0).
    private static double DirectWrite(double alpha, Color c)
    {
        double lightness = 0.30 * c.R + 0.59 * c.G + 0.11 * c.B;
        double k = 1.0 * Math.Clamp(4 * (0.75 - lightness), 0, 1);
        double f = 0.25 * c.R + 0.5 * c.G + 0.25 * c.B;
        double a = alpha * (k + 1) / (alpha * k + 1);
        return a + a * (1 - a) * ((0.148054421 * f - 0.894594550) * a + (1.47590804 * f - 0.324668258));
    }

    [TestMethod]
    public void TheCorrectionIsDirectWritesForEveryColour()
    {
        GlyphCorrection correction = GlyphCorrection.Create(1.8f, 1);
        foreach (Color color in new[] { Color.Black, Color.White, Color.Rgb(128, 128, 128), Color.Rgb(0, 120, 212), Color.Rgb(255, 220, 0), Color.Rgb(200, 30, 30) })
        {
            for (int i = 0; i <= 255; i++)
                Assert.AreEqual(DirectWrite(i / 255.0, color), correction.Apply(i / 255f, color), 0.001, $"({color.R}, {color.G}, {color.B}) at {i}");
        }

        Assert.AreEqual(0.5f, default(GlyphCorrection).Apply(0.5f, Color.Black), "no correction by default");
    }

    [TestMethod]
    public void AGlyphIsBlendedWithTheTextSystemsCorrectionForItsColour()
    {
        var text = new ToneTextSystem { GlyphCorrection = GlyphCorrection.Create(1.8f, 1) };
        // "W" at 20 px is a box 10 wide and 16 tall.
        foreach (Color color in new[] { Color.Black, Color.White })
        {
            using var ui = Harness.Open(new TestOptions { TextSystem = text },
                () => new TestCanvas(40, 40, c => c.DrawGlyphs(Glyph, new Point(10, 30), 20, color)));
            Color back = color == Color.Black ? Color.White : Color.Black;
            byte[] pixels = new byte[40 * 40 * 4];
            ui.Renderer.RenderToPixels(ui.Scene, new PixelSize(40, 40), back, pixels);

            double covered = Math.Abs(pixels[(22 * 40 + 15) * 4] / 255.0 - back.R);
            Assert.AreEqual(DirectWrite(128 / 255.0, color), covered, 0.004, $"red {color.R}");
        }
    }

    [TestMethod]
    public void ColoursOfOneToneShareTheirMasks()
    {
        var text = new ToneTextSystem();
        Color[] colors = [Color.Black, Color.Rgb(200, 0, 0), Color.White, Color.Rgb(200, 220, 90), Color.Rgb(0, 0, 255).WithAlpha(0.5f)];
        using var ui = Harness.Open(new TestOptions { TextSystem = text }, () => new TestCanvas(300, 40, c =>
        {
            for (int i = 0; i < colors.Length; i++)
                c.DrawGlyphs(Glyph, new Point(10 + 40 * i, 30), 20, colors[i]);
        }));

        CollectionAssert.AreEqual(new[] { 0, 1 }, text.Rasterized, "a mask per tone, not per colour");
        MonoSprite[] sprites = ui.Scene.MonoSprites.ToArray().OrderBy(s => s.Bounds.X).ToArray();
        Assert.AreEqual(sprites[0].Source, sprites[1].Source);
        Assert.AreEqual(sprites[0].Source, sprites[4].Source);
        Assert.AreEqual(sprites[2].Source, sprites[3].Source);
        Assert.AreNotEqual(sprites[0].Source, sprites[2].Source);
    }

    [TestMethod]
    public void AnEvictedMaskOfAToneIsRasterisedAgain()
    {
        // Pages of nine masks and a budget of four, and fifty sizes: a size comes round again after its mask is gone.
        var text = new ToneTextSystem { GlyphSize = (20, 20) };
        int frame = 0;
        var canvas = new TestCanvas(64, 64, c => c.DrawGlyphs(Glyph, new Point(0, 20), 10 + frame % 50, Color.White));
        using var ui = Harness.Open(new TestOptions { TextSystem = text, MaxTextureSize = 64 }, () => canvas);
        GlyphAtlas atlas = ui.Host.Atlas!;
        atlas.BudgetBytes = 4 * 64 * 64;
        for (frame = 1; frame <= 120; frame++)
        {
            canvas.Repaint();
            ui.Settle();
            MonoSprite sprite = ui.Scene.MonoSprites[0];
            Assert.IsTrue(atlas.Holds(sprite.Texture, sprite.Source), "frame " + frame);
        }

        Assert.IsGreaterThan(0, atlas.EvictedCount);
    }
}
