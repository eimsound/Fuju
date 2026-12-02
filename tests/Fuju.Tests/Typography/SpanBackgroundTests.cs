using Fuju.Animation;
using Fuju.Fluent;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Controls;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Span backgrounds and padding (<see cref="TextSpan.Background(Color)"/>, <see cref="TextSpan.Padding"/>): what the
/// padding does to layout, the boxes drawn per line and per direction, their order under the glyphs and the selection,
/// their colours in each theme, and what a colour change repaints and allocates.
/// </summary>
[TestClass]
public sealed class SpanBackgroundTests
{
    private const float Advance = 7;
    private static readonly Color Red = new(1, 0, 0, 1);

    public TestContext TestContext { get; set; } = null!;

    [TestCleanup]
    public void Cleanup() => AppTheme.Reset();

    /// <summary>The quads of a colour within a text, top to bottom and left to right, in the text's coordinates.</summary>
    private static Rect[] Boxes(Harness ui, TextNode text, Color color)
    {
        Rect bounds = text.BoundsInWindow;
        return ui.Scene.Quads.ToArray().Where(q => q.Background == color && bounds.Contains(new Point(q.Bounds.X + (q.Bounds.Width / 2), q.Bounds.Y + (q.Bounds.Height / 2)))).Select(q => q.Bounds.Offset(-bounds.X, -bounds.Y))
            .OrderBy(r => r.Y).ThenBy(r => r.X).ToArray();
    }

    private static string Describe(Rect[] rects) => string.Join("; ", rects.Select(r => $"{r.X},{r.Y} {r.Width}x{r.Height}"));

    private static int IndexOfQuad(Harness ui, Color color)
    {
        Quad[] quads = ui.Scene.Quads.ToArray();
        return Array.FindIndex(quads, q => q.Background == color);
    }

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

        CollectionAssert.AreEqual(new[] { new Rect(14, 0, 22, 14) }, Boxes(ui, text, Red), "one box over the span and its padding");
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
        CollectionAssert.AreEqual(new[] { new Rect(Mirror(21, 18), 0, 18, 14), new Rect(Mirror(0, 39), 14, 39, 14) }, boxes, Describe(boxes));
        Assert.IsTrue(ui.Scene.Quads.ToArray().Where(q => q.Background == Red).All(q => q.CornerRadii == new CornerRadii(3)), "every piece is rounded");
    }

    [TestMethod]
    public void ASpanAcrossDirectionsDrawsABoxPerFragment()
    {
        // "x א|ב גד y": the span's Hebrew part is drawn right to left inside the line, apart from its " y" by the "א"
        // that comes before it in reading order.
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("x א"), Span("ב גד y").Background(Red))).AlignItems(Align.Start));
        CollectionAssert.AreEqual(new[] { new Rect(14, 0, 28, 14), new Rect(49, 0, 14, 14) }, Boxes(ui, text, Red));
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

    [TestMethod]
    public void TheInlineCodeTokensFollowTheTheme()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("run "),
            Span("dotnet").Background(FluentColors.InlineCodeBackground).Color(FluentColors.InlineCodeForeground).Padding(4).CornerRadius(4))).AlignItems(Align.Start));
        Quad Box() => ui.Scene.Quads.ToArray().Single(q => q.CornerRadii == new CornerRadii(4));
        MonoSprite Code() => ui.Scene.MonoSprites.ToArray().OrderBy(s => s.Bounds.X).Last();

        Color light = Box().Background;
        Color lightFg = Code().Color;
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.InlineCodeBackground), light);
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.InlineCodeForeground), lightFg);
        Assert.AreNotEqual(lightFg, light);

        AppTheme.Mode = ThemeMode.Dark;
        ui.Settle();
        Assert.AreNotEqual(light, Box().Background, "the box follows the theme");
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.InlineCodeBackground), Box().Background);
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.InlineCodeForeground), Code().Color);

        AppTheme.Mode = ThemeMode.HighContrast;
        ui.Settle();
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.InlineCodeBackground), Box().Background);
        Assert.AreEqual(ui.Host.Theme.Get(FluentColors.InlineCodeForeground), Code().Color);
    }

    [TestMethod]
    public void TheSelectionAndALinkDrawAboveTheBoxAndFramesDrawAsAFullRepaint()
    {
        TextNode text = null!;
        int clicks = 0;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("see "), Hyperlink("docs", () => clicks++).Padding(3).Background(Red).CornerRadius(2), Span(" now"))
            .Selectable()).AlignItems(Align.Start));
        Rect link = ui.One<HyperlinkNode>().BoundsInWindow;
        Rect box = Boxes(ui, text, Red).Single();
        Assert.AreEqual((28f + 6, box.Width), (link.Width, box.Width), "the link's node covers its padding as its box does");

        ((SelectableText)text.Behavior!).Select(2, 7);
        ui.Settle();
        Color selection = ui.Host.Theme.Get(ThemeColors.SelectionBackground);
        Assert.IsLessThan(IndexOfQuad(ui, selection), IndexOfQuad(ui, Red), "the box is drawn first, the selection over it");
        ControlTestSupport.AssertSameAsFullRepaint(ui, "a selection over a span's background");

        ui.Window.Click(new Point(link.X + 1, link.Y + 5));
        ui.Settle();
        Assert.AreEqual(1, clicks, "the link's padding is the link's");
    }

    [TestMethod]
    public void AColourChangeRepaintsOnlyTheGlyphsAndAllocatesNothing()
    {
        var dark = new Signal<bool>(false);
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("a "), Span("code").Background(() => dark.Value ? Red : Color.Black).Padding(2), Span(" b"))
            .Selectable()).AlignItems(Align.Start));
        var part = (SelectableText)text.Behavior!;
        part.Select(0, 3);
        ui.Settle();
        int selectionPaints = part.SelectionLayer.PaintCount;

        dark.Value = true;
        ui.Settle();
        Assert.HasCount(1, Boxes(ui, text, Red));
        Assert.AreEqual(selectionPaints, part.SelectionLayer.PaintCount, "the selection above the glyphs replays");
        ControlTestSupport.AssertSameAsFullRepaint(ui, "a background's colour changed");

        long bytes = ControlTestSupport.Allocations(() =>
        {
            for (int i = 0; i < 20; i++)
            {
                dark.Value = !dark.Value;
                ui.Settle();
            }
        });
        TestContext.WriteLine($"20 colour changes, each painted: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    public void ABoxFadesWithTheFirstCharacterOfItsSpanOnTheLine()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("ab"), Span("cd").Background(Red))).AlignItems(Align.Start));
        text.Reveal(0, 4, TextEffects.Fade(new Motion(TimeSpan.FromMilliseconds(160))));
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(16)));
        Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.Background.R == 1 && q.Background.G == 0 && q.Background.A > 0), "transparent at the start");
        Assert.IsTrue(ui.Window.Frame(TimeSpan.FromMilliseconds(80)));
        Quad half = ui.Scene.Quads.ToArray().Single(q => q.Background.R == 1 && q.Background.G == 0);
        Assert.AreEqual(0.5f, half.Background.A, 0.01f, "halfway, as the glyph it starts with");
        ui.Settle();
        Assert.HasCount(1, Boxes(ui, text, Red), "its own colour at the end");
    }
}
