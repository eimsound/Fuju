using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// A text stroke (<see cref="TextStroke"/>): drawn along the glyphs' outlines under or over their fill, handed to a
/// paint sink with the run, replaced by a span's own.
/// </summary>
[TestClass]
public sealed class TextStrokeTests
{
    private const int Size = 48;
    private static readonly Color Red = Color.Rgb(255, 0, 0);
    private static readonly Color Green = Color.Rgb(0, 160, 0);

    // The test text system draws "A" at 20 px as a box 10 wide and 16 tall above the baseline: x 8 to 18, y 8 to 24
    // in a column padded by 8.
    private static TextNode Letter(TextStroke stroke) => Text("A").FontSize(20).Color(Green).TextStroke(stroke);

    [TestMethod]
    public void AStrokeRunsAlongTheOutlineUnderTheFillOrOverIt()
    {
        using (var ui = Harness.Open(() => Column(Letter(new TextStroke(Red, 4))).Padding(8), Size, Size))
        {
            AssertPixel(ui, 6, 16, Red, "under: the outer half rings the glyph");
            AssertPixel(ui, 9, 16, Green, "the fill covers the inner half");
            AssertPixel(ui, 13, 16, Green, "the glyph's middle");
            AssertPixel(ui, 3, 16, Color.Black, "nothing beyond half the width");
        }

        using (var ui = Harness.Open(() => Column(Letter(new TextStroke(Red, 4, overFill: true))).Padding(8), Size, Size))
        {
            AssertPixel(ui, 6, 16, Red, "over: the outer half");
            AssertPixel(ui, 9, 16, Red, "and the inner half, over the fill");
            AssertPixel(ui, 13, 16, Green, "the glyph's middle keeps its fill");
        }
    }

    [TestMethod]
    public void ABlurredStrokeIsItsSoftSilhouetteAndNothingSharp()
    {
        // The halo of width 4 is the band x 6 to 10, blurred with a sigma of 2: about 56 % red at x 6, 10 % at x 3.
        using var ui = Harness.Open(() => Column(Letter(new TextStroke(Red, 4).Blurred(2))).Padding(8), Size, Size);
        Color edge = Pixel(ui, 6, 16), beyond = Pixel(ui, 3, 16);
        Assert.IsTrue(edge.R is > 0.4f and < 0.7f && edge.G == 0, $"the stroke's edge, softened: {edge}");
        Assert.IsTrue(beyond.R is > 0.04f and < 0.2f, $"the blur reaches beyond the stroke: {beyond}");
        AssertPixel(ui, 13, 16, Green, "the fill, sharp over it");
    }

    [TestMethod]
    public void SelectedTextKeepsItsStrokeOverTheHighlight()
    {
        // The selection paints its highlight over the text and the glyphs again in the selected-text colour.
        foreach (bool overFill in new[] { false, true })
        {
            TextNode text = null!;
            using var ui = Harness.Open(() => Column(text = Letter(new TextStroke(Red, 4, overFill))).Padding(8).SelectionArea(), Size, Size);
            SelectionArea.Of(text)!.SelectAll();
            ui.Window.Frame();
            AssertPixel(ui, 6, 16, Red, $"overFill {overFill}: the outer half over the highlight");
            AssertPixel(ui, 9, 16, overFill ? Red : Color.Rgb(255, 255, 255), $"overFill {overFill}: the inner half");
        }

        // A translucent stroke is blended once: the highlight hides the one drawn with the text, inside it and at its edge.
        TextNode half = null!;
        using var faint = Harness.Open(() => Column(half = Letter(new TextStroke(Red.WithAlpha(0.5f), 4, overFill: true))).Padding(8).SelectionArea(), Size, Size);
        SelectionArea.Of(half)!.SelectAll();
        faint.Window.Frame();
        AssertPixel(faint, 9, 16, Color.Rgb(255, 128, 128), "half red over the selected text's white");
        AssertPixel(faint, 7, 16, Color.Rgb(128, 0, 0), "half red outside the highlight");
    }

    [TestMethod]
    public void TheStrokesOfALinesRunsAreOneShapeUnderOrOverEveryRunsFill()
    {
        // Two runs, "A" at x 8 to 18 and a bold "A" at 18 to 28: the second's halo reaches 2 px into the first's glyph.
        using (var ui = Harness.Open(() => Column(Text(Span("A"), Span("A").Bold()).FontSize(20).Color(Green).TextStroke(new TextStroke(Red, 4))).Padding(8), Size, Size))
        {
            AssertPixel(ui, 17, 16, Green, "the first run's fill, over the second run's halo");
            AssertPixel(ui, 19, 16, Green, "the second run's fill, over the first run's halo");
        }

        // Over the fill and translucent: where the two runs' strokes overlap they are blended once.
        using (var ui = Harness.Open(() => Column(Text(Span("A"), Span("A").Bold()).FontSize(20).Color(Green).TextStroke(new TextStroke(Red.WithAlpha(0.5f), 4, overFill: true))).Padding(8), Size, Size))
            AssertPixel(ui, 17, 16, Color.Rgb(128, 80, 0), "half red over green, once");
    }

    [TestMethod]
    public void ASinkGetsTheStrokeWithTheRunAndASpansOwnReplacesTheNodes()
    {
        TextNode text = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => Column(
            text = Text(Span("Halo "), Span("plain").Stroke(default)).TextStroke(new TextStroke(Red, 2))));
        string description = ui.Window.RecordingSink!.Describe(text);
        StringAssert.Contains(description, "text=\"Halo \" stroke=rgba(1,0,0,1),2,under,round", "the node's stroke, resolved, with the run");
        StringAssert.DoesNotMatch(description, new System.Text.RegularExpressions.Regex("text=\"plain\" stroke"), "the span's own: none");
    }

    [TestMethod]
    public void ANodeStrokesItsOwnGlyphsWithAStrokeWhoseTokenResolvesInTheTheme()
    {
        GlyphsNode node = null!;
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => Column(node = new GlyphsNode()));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(node), "stroke=rgba(1,1,1,1),2,over,miter,blur=1", "the token's colour, the rest as given");
    }

    /// <summary>A node that draws one glyph of its own, stroked in the selected-text colour.</summary>
    private sealed class GlyphsNode : Node
    {
        private readonly ShapedGlyph[] _glyphs = [new ShapedGlyph { Font = new FontId(1), Glyph = 36 }];

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => new(20, 20);

        protected override void PaintContent(PaintContext context) =>
            context.DrawGlyphs(_glyphs, new Point(0, 16), 20, Green, new TextStroke(ThemeColors.SelectionForeground, 2, overFill: true, StrokeJoin.Miter).Blurred(1));
    }

    [TestMethod]
    public void RepaintingStrokedTextAllocatesNothing()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Column(text = Letter(new TextStroke(Red, 3))));
        Allocations.AssertNone(16, i =>
        {
            text.TextStroke = new TextStroke(i % 2 == 0 ? Red : Green, 3);
            ui.Window.Frame();
        }, "frames that repaint the stroke");
    }

    private static void AssertPixel(Harness ui, int x, int y, Color expected, string what)
    {
        Color actual = Pixel(ui, x, y);
        Assert.AreEqual(expected, actual, $"{what} at ({x}, {y}): {actual.R},{actual.G},{actual.B}");
    }

    private static Color Pixel(Harness ui, int x, int y)
    {
        // The window's own renderer, which holds the glyph atlas.
        byte[] pixels = new byte[Size * Size * 4];
        ui.Renderer.RenderToPixels(ui.Scene, new PixelSize(Size, Size), Color.Black, pixels);
        int i = (y * Size + x) * 4;
        return Color.Rgb(pixels[i], pixels[i + 1], pixels[i + 2]);
    }
}
