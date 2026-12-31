using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Span backgrounds and padding (<see cref="TextSpan.Background(Color)"/>, <see cref="TextSpan.Padding"/>): what the
/// padding does to layout and the boxes drawn per line and per direction.
/// </summary>
[TestClass]
public sealed class SpanBackgroundTests
{
    // The font's ascent and descent at the default size, to the 1/256 of a pixel a place is held to.
    private const float LineBox = 3533 / 256f;

    private const float Advance = 7;
    private static readonly Color Red = new(1, 0, 0, 1);

    /// <summary>The quads of a colour within a text, top to bottom and left to right, in the text's coordinates.</summary>
    private static Rect[] Boxes(Harness ui, TextNode text, Color color)
    {
        Rect bounds = text.BoundsInWindow;
        return ui.Scene.Quads.ToArray().Where(q => q.Background == color && bounds.Contains(new Point(q.Bounds.X + (q.Bounds.Width / 2), q.Bounds.Y + (q.Bounds.Height / 2)))).Select(q => q.Bounds.Offset(-bounds.X, -bounds.Y))
            .OrderBy(r => r.Y).ThenBy(r => r.X).ToArray();
    }

    private static string Describe(Rect[] rects) => string.Join("; ", rects.Select(r => $"{r.X},{r.Y} {r.Width}x{r.Height}"));

    [TestMethod]
    [DataRow(false, DisplayName = "left to right")]
    [DataRow(true, DisplayName = "right to left")]
    public void PaddingWidensTheLineAndMovesCaretsHitsAndSelection(bool rightToLeft)
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = rightToLeft
            ? Text(Span("אב"), Span("גד").Padding(4).Background(Red), Span("הו")).Selectable()
            : Text(Span("ab"), Span("cd").Padding(4).Background(Red), Span("ef")).Selectable()).AlignItems(Align.Start));
        Assert.AreEqual(50, text.Size.Width, "six characters and the padding on both sides of the middle span");

        TextLayout layout = text.Layout!;
        float Caret(int index) => layout.CaretRect(index, upstream: false).X;
        float Mirror(float x) => rightToLeft ? 50 - x : x;
        Assert.AreEqual(Mirror(14), Caret(2), "the padding lies inside the span: its start is where the text before ends");
        Assert.AreEqual(Mirror(25), Caret(3), "after the first character and the padding before it");
        Assert.AreEqual(Mirror(36), Caret(4), "after the padding at the span's end");
        Assert.AreEqual(Mirror(43), Caret(5));
        Assert.AreEqual(2, layout.HitTest(new Point(Mirror(16), 5), out _), "the padding hits its span's first character");
        Assert.AreEqual(3, layout.HitTest(new Point(Mirror(21), 5), out _));

        Span<Rect> rects = stackalloc Rect[4];
        Assert.AreEqual(1, layout.GetRangeRects(2, 4, rects));
        Assert.AreEqual((14f, 22f), (rects[0].X, rects[0].Width), "the selection of the span covers its padding");

        CollectionAssert.AreEqual(new[] { new Rect(14, 0, 22, LineBox) }, Boxes(ui, text, Red), "one box over the span and its padding");
        MonoSprite[] glyphs = ui.Scene.MonoSprites.ToArray().OrderBy(s => s.Bounds.X).ToArray();
        Assert.HasCount(6, glyphs);
        CollectionAssert.AreEqual(new[] { 7f, 11f, 7f, 11f, 7f }, Enumerable.Range(1, 5).Select(i => glyphs[i].Bounds.X - glyphs[i - 1].Bounds.X).ToArray(),
            "the glyphs of the span sit inside their padding");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "left to right")]
    [DataRow(true, DisplayName = "right to left")]
    public void AWrappedSpanDrawsABoxPerLineWithItsPaddingAtItsEndsOnly(bool rightToLeft)
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = (rightToLeft
            ? Text(Span("אא "), Span("בב גג דד").Padding(4).Background(Red).CornerRadius(3))
            : Text(Span("aa "), Span("bb cc dd").Padding(4).Background(Red).CornerRadius(3))).Wrap().Width(56)).AlignItems(Align.Start));
        if (rightToLeft)
        {
            ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
        }

        Assert.AreEqual(2, text.Layout!.LineCount);

        // The first line: "aa bb " (the space after "bb" hangs); the second: "cc dd" and the end padding.
        float Mirror(float x, float width) => rightToLeft ? 56 - x - width : x;
        Rect[] boxes = Boxes(ui, text, Red);
        CollectionAssert.AreEqual(new[] { new Rect(Mirror(21, 18), 0, 18, LineBox), new Rect(Mirror(0, 39), 14, 39, LineBox) }, boxes, Describe(boxes));
        Assert.IsTrue(ui.Scene.Quads.ToArray().Where(q => q.Background == Red).All(q => q.CornerRadii == new CornerRadii(3)), "every piece is rounded");
    }

    [TestMethod]
    public void JustifiedTabbedAndCutLinesKeepTheirBoxesOnTheirText()
    {
        // Justified: the box stretches with the gaps it spans.
        TextNode justified = null!, tabbed = null!, plainTab = null!, cut = null!;
        using Harness ui = Harness.Open(() => Column(
                justified = Text(Span("a "), Span("bb cc").Padding(2).Background(Red), Span(" dd ee ff gg")).Wrap().TextAlign(TextAlignment.Justify).Width(100),
                tabbed = Text(Span("a"), Span("\tb").Padding(4).Background(Red)),
                plainTab = Text(Span("a"), Span("\tb")),
                cut = Text(Span("aaaa "), Span("bbbbbbbbbb").Padding(4).Background(Red)).MaxLines(1).Width(105))
            .AlignItems(Align.Start), 400, 300);
        Rect line = Boxes(ui, justified, Red).Single();
        Assert.IsGreaterThan(5 * Advance + 4, line.Width, "wider than the span's own characters and padding: the gap between them grew");
        Assert.AreEqual(justified.Layout!.CaretRect(2, false).X, line.X, 0.5f, "from the span's start (the quad on whole pixels)");
        Assert.AreEqual(justified.Layout!.CaretRect(7, false).X, line.Right, 0.5f, "to its end");

        // A tab takes no padding: the text after it stops where it stops without.
        Assert.AreEqual(plainTab.Layout!.CaretRect(2, false).X, tabbed.Layout!.CaretRect(2, false).X, "the tab ends at the same stop");
        Assert.AreEqual(plainTab.Layout!.CaretRect(3, false).X + 4, tabbed.Layout!.CaretRect(3, false).X, "the end padding follows the last character");

        // Cut at an ellipsis: the box ends where the kept text does, before the ellipsis.
        Assert.IsTrue(cut.Layout!.IsTruncated);
        Rect kept = Boxes(ui, cut, Red).Single();
        Assert.AreEqual(5 * Advance, kept.X);
        ParagraphLayout paragraph = cut.Layout!.Paragraph(0);
        VisualRun ellipsis = paragraph.RunsOf(paragraph.LineAt(0)).ToArray().Single(r => r.IsEllipsis);
        Assert.IsLessThanOrEqualTo(ellipsis.X, kept.Right, "not under the ellipsis");
    }
}
