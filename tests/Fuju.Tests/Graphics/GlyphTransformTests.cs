using System.Numerics;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Testing;
using Fuju.TestSupport;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>Glyphs with a transform each (a street name laid along a bend), against the same outlines filled as one path.</summary>
[TestClass]
public sealed class GlyphTransformTests
{
    private const int Extent = 100;
    private const string Name = "Rue de Rivoli";

    private sealed class OneLine(string text) : TextSource
    {
        public override int ParagraphCount => 1;

        public override int ParagraphStart(int paragraph) => 0;

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => text;

        public override int SeparatorLength(int paragraph) => 0;
    }

    private sealed class Canvas(Action<PaintContext> paint) : Fuju.Layout
    {
        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(Extent, Extent);

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    private static (TextLayout Layout, PathMeasure Measure, ShapedGlyph[] Glyphs, AffineTransform[] Transforms) Bend(TestTextSystem text)
    {
        var layout = new TextLayout(new OneLine(Name));
        layout.Layout(text, new TextLayoutOptions(new FontId(1), 14));
        var bend = new PathBuilder();
        bend.MoveTo(4, 10).LineTo(48, 54).LineTo(92, 10); // A right angle: every glyph is turned 45 degrees, one way or the other.
        var measure = new PathMeasure();
        measure.Reset(bend);

        // The transforms AppendOutlineAlongPath turns each glyph by: the glyph's middle on the path, its baseline along it.
        ParagraphLayout paragraph = layout.Paragraph(0);
        ReadOnlySpan<VisualRun> runs = paragraph.RunsOf(paragraph.LineAt(0));
        ShapedGlyph[] glyphs = paragraph.GlyphsOf(runs[0]).ToArray();
        var transforms = new AffineTransform[glyphs.Length];
        for (int g = 0; g < glyphs.Length; g++)
        {
            float advance = (g + 1 < glyphs.Length ? glyphs[g + 1].X : runs[0].Width) - glyphs[g].X;
            Assert.IsTrue(measure.TryGetPosition(runs[0].X + glyphs[g].X + advance / 2, out Point at, out Vector2 along), $"glyph {g} is on the path");
            transforms[g] = new AffineTransform(along.X, along.Y, -along.Y, along.X,
                at.X - along.X * advance / 2, at.Y - along.Y * advance / 2);
        }

        return (layout, measure, glyphs, transforms);
    }

    private static byte[] Render(Harness ui)
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = new byte[Extent * Extent * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(Extent, Extent), Color.Transparent, pixels);
        return pixels;
    }

    [TestMethod]
    public void GlyphsAlongABendAreFilledAsTheTextsOutlineAlongThePathIs()
    {
        var text = new TestTextSystem();
        (TextLayout layout, PathMeasure measure, ShapedGlyph[] glyphs, AffineTransform[] transforms) = Bend(text);
        using var each = Harness.Open(() => new Canvas(c => c.DrawGlyphs(glyphs, transforms, 14, Color.White)), Extent, Extent);
        Assert.AreEqual(0, each.Scene.MonoSprites.Length, "turned glyphs are outlines, not sprites");
        Assert.IsTrue(each.Scene.PathFills.Length >= 8, "a fill per glyph");

        // The same outlines, a path fill per glyph, each turned by the matrix AppendOutlineAlongPath turns it by.
        using var perGlyph = Harness.Open(() => new Canvas(c =>
        {
            for (int g = 0; g < glyphs.Length; g++)
            {
                AffineTransform t = transforms[g];
                var turn = new Matrix3x2(t.M11, t.M12, t.M21, t.M22, t.OffsetX + t.M21 * glyphs[g].Y, t.OffsetY + t.M22 * glyphs[g].Y);
                var outline = new PathBuilder();
                text.AppendGlyphOutline(glyphs[g].Font, glyphs[g].Glyph, 14, outline, turn);
                c.FillPath(outline, default, 1, Color.White);
            }
        }), Extent, Extent);
        byte[] expected = Render(perGlyph), actual = Render(each);
        int covered = 0;
        for (int i = 0; i < actual.Length; i++)
        {
            Assert.AreEqual(expected[i], actual[i], 1, $"byte {i} (pixel {i / 4 % Extent}, {i / 4 / Extent})");
            if (i % 4 == 3 && actual[i] > 0)
                covered++;
        }

        Assert.IsTrue(covered > 150, "something is drawn");

        // And as one path of the whole text along the bend: the same, but for the seams where turned neighbours touch, which
        // the one path unites and separate fills blend.
        using var along = Harness.Open(() => new Canvas(c =>
        {
            var outline = new PathBuilder();
            layout.AppendOutlineAlongPath(outline, measure);
            c.FillPath(outline, default, 1, Color.White);
        }), Extent, Extent);
        byte[] whole = Render(along);
        for (int i = 0; i < actual.Length; i++)
            Assert.AreEqual(whole[i], actual[i], 64, $"byte {i} against the whole path");
    }

    [TestMethod]
    public void GlyphsUnderAScaleAndTranslationAreSpritesAtTheirOwnScale()
    {
        var glyphs = new ShapedGlyph[] { new() { Font = new FontId(1), Glyph = 'A' }, new() { Font = new FontId(1), Glyph = 'B' } };
        var transforms = new[] { new AffineTransform(2, 0, 0, 2, 10, 30), new AffineTransform(1, 0, 0, 1, 40, 30) };
        using var ui = Harness.Open(() => new Canvas(c => c.DrawGlyphs(glyphs, transforms, 14, Color.White)), Extent, Extent);
        Assert.AreEqual(0, ui.Scene.PathFills.Length);
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(2 * ui.Scene.MonoSprites[1].Bounds.Width, ui.Scene.MonoSprites[0].Bounds.Width, 1.01, "the first is drawn twice as big");
    }

    [TestMethod]
    public void TooFewTransformsThrow()
    {
        var glyphs = new ShapedGlyph[2];
        using var ui = Harness.Open(() => new Canvas(c =>
        {
            try
            {
                c.DrawGlyphs(glyphs, new AffineTransform[1], 14, Color.White);
                Assert.Fail("expected an exception");
            }
            catch (ArgumentException)
            {
            }
        }), Extent, Extent);
    }

    [TestMethod]
    public void APaintSinkIsHandedEachGlyphUnderItsTransform()
    {
        var (_, _, glyphs, transforms) = Bend(new TestTextSystem());
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(c => c.DrawGlyphs(glyphs, transforms, 14, Color.White)));
        string dump = ui.Window.RecordingSink!.Describe();
        int runs = 0, index = 0;
        while ((index = dump.IndexOf("DrawGlyphs", index, StringComparison.Ordinal)) >= 0)
        {
            runs++;
            index++;
        }

        Assert.AreEqual(glyphs.Length, runs, dump);
        StringAssert.Contains(dump, "PushTransform");
    }

    [TestMethod]
    public void ASteadyFrameOfTurnedGlyphsAllocatesAndTessellatesNothing()
    {
        var (_, _, glyphs, transforms) = Bend(new TestTextSystem());
        int phase = 0;
        Canvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new Canvas(c =>
            c.DrawGlyphs(glyphs, transforms, 14, phase % 2 == 0 ? Color.White : Color.Black)), Extent, Extent);
        Allocations.AssertNone(16, i =>
        {
            phase = i;
            canvas.Repaint();
            ui.Window.Frame();
        });
    }
}
