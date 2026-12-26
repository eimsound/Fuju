using System.Numerics;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Testing;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

/// <summary>Glyphs with a transform each, as for a street name laid along a bend.</summary>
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

    private static (ShapedGlyph[] Glyphs, AffineTransform[] Transforms) Bend()
    {
        var layout = new TextLayout(new OneLine(Name));
        layout.Layout(new TestTextSystem(), new TextLayoutOptions(new FontId(1), 14));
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

        return (glyphs, transforms);
    }

    [TestMethod]
    public void EachGlyphOnABendFollowsItsOwnTransform()
    {
        var (glyphs, transforms) = Bend();
        using var ui = Harness.Open(() => new TestCanvas(Extent, Extent, c => c.DrawGlyphs(glyphs, transforms, 14, Color.White)), Extent, Extent);
        Assert.AreEqual(0, ui.Scene.MonoSprites.Length);
        int fill = 0;
        for (int i = 0; i < glyphs.Length; i++)
        {
            ShapedGlyph glyph = glyphs[i];
            if (glyph.Glyph != ' ')
                GraphicsAssert.Glyph(ui.Scene, fill++, glyph.Font, 14, new Point(0, glyph.Y), transforms[i]);
        }

        Assert.AreEqual(fill, ui.Scene.PathFills.Length);
    }

    [TestMethod]
    public void GlyphsUnderAScaleAndTranslationAreSpritesAtTheirOwnScale()
    {
        var glyphs = new ShapedGlyph[] { new() { Font = new FontId(1), Glyph = 'A' }, new() { Font = new FontId(1), Glyph = 'B' } };
        var transforms = new[] { new AffineTransform(2, 0, 0, 2, 10, 30), new AffineTransform(1, 0, 0, 1, 40, 30) };
        using var ui = Harness.Open(() => new TestCanvas(Extent, Extent, c => c.DrawGlyphs(glyphs, transforms, 14, Color.White)), Extent, Extent);
        Assert.AreEqual(0, ui.Scene.PathFills.Length);
        Assert.AreEqual(2, ui.Scene.MonoSprites.Length);
        Assert.AreEqual(2 * ui.Scene.MonoSprites[1].Bounds.Width, ui.Scene.MonoSprites[0].Bounds.Width, 1.01, "the first is drawn twice as big");
    }

    [TestMethod]
    public void TooFewTransformsThrow()
    {
        var glyphs = new ShapedGlyph[2];
        using var ui = Harness.Open(() => new TestCanvas(Extent, Extent, c =>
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
        var (glyphs, transforms) = Bend();
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(Extent, Extent, c => c.DrawGlyphs(glyphs, transforms, 14, Color.White)));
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
        var (glyphs, transforms) = Bend();
        int phase = 0;
        TestCanvas canvas = null!;
        using var ui = Harness.Open(() => canvas = new TestCanvas(Extent, Extent, c =>
            c.DrawGlyphs(glyphs, transforms, 14, phase % 2 == 0 ? Color.White : Color.Black)), Extent, Extent);
        Allocations.AssertNone(16, i =>
        {
            phase = i;
            canvas.Repaint();
            ui.Window.Frame();
        });
    }
}
