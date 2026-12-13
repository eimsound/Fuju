using System.Numerics;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Testing;
using Fuju.TestSupport;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Text under a transform: rasterised at the scale it is drawn at under a scale and translation, and filled from its
/// glyphs' outlines, exact at any angle, under a turn, a skew or an uneven scale.
/// </summary>
[TestClass]
public sealed class TextUnderTransformTests
{
    private const int Extent = 80;
    private static readonly FontId Font = new(1);
    private static readonly ShapedGlyph[] Glyphs = [new() { Font = new FontId(1), Glyph = 'A', X = 0 }, new() { Font = new FontId(1), Glyph = 'B', X = 12 }];

    private sealed class Canvas(Action<PaintContext> paint) : Fuju.Layout
    {
        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(Extent, Extent);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static readonly AffineTransform Turn = AffineTransform.CreateRotationDegrees(30, new Point(40, 40));

    private static byte[] Render(Harness ui)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[Extent * Extent * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(Extent, Extent), Color.Transparent, pixels);
        return pixels;
    }

    [TestMethod]
    public void UnderAUniformScaleGlyphsAreRasterisedAtTheScaleTheyAreDrawnAt()
    {
        using var ui = Harness.Open(() => new Canvas(c =>
        {
            PaintContext.TransformState saved = c.PushTransform(0, 0, 3, 0, 0);
            c.DrawGlyphs(Glyphs, new Point(2, 10), 20, Color.White);
            c.PopTransform(saved);
        }), Extent, Extent);

        Assert.AreEqual(0, ui.Scene.PathFills.Length, "a scale and a translation draws from the atlas");
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length);
        MonoSprite sprite = ui.Scene.MonoSprites[0];
        Assert.AreEqual(30, sprite.Bounds.Width, "10 logical pixels wide, three device pixels each");
        Assert.AreEqual(48, sprite.Bounds.Height);
        Assert.AreEqual(sprite.Bounds.Size, sprite.Source.Size, "copied texel for texel, not upscaled");
    }

    [TestMethod]
    public void UnderATurnGlyphsAreFilledFromTheirOutlinesAsThePathsFillWouldBeUnderTheSameTurn()
    {
        var origin = new Point(10, 40);
        using var glyphs = Harness.Open(() => new Canvas(c =>
        {
            PaintContext.TransformState saved = c.PushTransform(Turn);
            c.DrawGlyphs(Glyphs, origin, 20, Color.White);
            c.PopTransform(saved);
        }), Extent, Extent);
        Assert.AreEqual(0, glyphs.Scene.MonoSprites.Length, "no atlas sprites under a turn");
        Assert.AreEqual(2, glyphs.Scene.PathFills.Length);

        using var path = Harness.Open(() => new Canvas(c =>
        {
            var outline = new PathBuilder();
            foreach (ShapedGlyph glyph in Glyphs)
                glyphs.Text.AppendGlyphOutline(glyph.Font, glyph.Glyph, 20, outline, Matrix3x2.CreateTranslation(origin.X + glyph.X, origin.Y));
            PaintContext.TransformState saved = c.PushTransform(Turn);
            c.FillPath(outline, default, 1, Color.White);
            c.PopTransform(saved);
        }), Extent, Extent);

        byte[] expected = Render(path), actual = Render(glyphs);
        int covered = 0;
        for (int i = 0; i < actual.Length; i++)
        {
            Assert.AreEqual(expected[i], actual[i], 1, $"byte {i}");
            if (i % 4 == 3 && actual[i] > 0)
                covered++;
        }

        Assert.IsTrue(covered > 100, "something is drawn");
    }

    [TestMethod]
    public void ASkewAndAnUnevenScaleAlsoFillFromOutlinesButAUniformScaleWithAMirrorToo()
    {
        foreach (AffineTransform map in new[] { new AffineTransform(1, 0, 0.5f, 1, 0, 0), new AffineTransform(2, 0, 0, 1, 0, 0), new AffineTransform(-1, 0, 0, 1, 70, 0) })
        {
            using var ui = Harness.Open(() => new Canvas(c =>
            {
                PaintContext.TransformState saved = c.PushTransform(map);
                c.DrawGlyphs(Glyphs, new Point(10, 40), 20, Color.White);
                c.PopTransform(saved);
            }), Extent, Extent);
            Assert.AreEqual(2, ui.Scene.PathFills.Length, $"map {map.M11}, {map.M21}");
            Assert.AreEqual(0, ui.Scene.MonoSprites.Length);
        }
    }

    [TestMethod]
    public void ColourGlyphsStaySpritesUnderATurn()
    {
        ShapedGlyph[] mixed = [new() { Font = Font, Glyph = 'A', X = 0 }, new() { Font = TestTextSystem.ColorFont, Glyph = 2, X = 12 }];
        using var ui = Harness.Open(() => new Canvas(c =>
        {
            PaintContext.TransformState saved = c.PushTransform(Turn);
            c.DrawGlyphs(mixed, new Point(10, 40), 20, Color.White);
            c.PopTransform(saved);
        }), Extent, Extent, 1, 8192, p => ((TestTextSystem)p.TextSystem).ColorGlyphs = true);
        Assert.AreEqual(1, ui.Scene.PathFills.Length, "the mono glyph is an outline");
        Assert.AreEqual(1, ui.Scene.PolySprites.Length, "the colour glyph is a sprite");
    }

    [TestMethod]
    public void WithoutOutlinesTheGlyphsFallBackToTheAtlasUnderATurn()
    {
        using var ui = Harness.Open(() => new Canvas(c =>
        {
            PaintContext.TransformState saved = c.PushTransform(Turn);
            c.DrawGlyphs(Glyphs, new Point(10, 40), 20, Color.White);
            c.PopTransform(saved);
        }), Extent, Extent, 1, 8192, p => ((TestTextSystem)p.TextSystem).Outlines = false);
        Assert.AreEqual(0, ui.Scene.PathFills.Length);
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length);
    }

    [TestMethod]
    public void ASteadyFrameOfTurnedTextAllocatesNothing()
    {
        int phase = 0;
        Canvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new Canvas(c =>
        {
            PaintContext.TransformState saved = c.PushTransform(Turn);
            c.DrawGlyphs(Glyphs, new Point(10, 40), 20, phase % 2 == 0 ? Color.White : Color.Black);
            c.PopTransform(saved);
        }), Extent, Extent);
        Allocations.AssertNone(16, i =>
        {
            phase = i;
            canvas.Repaint();
            ui.Window.Frame();
        });
    }
}
