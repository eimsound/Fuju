using Fuju.Styling;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Where a text's box starts and ends (<c>.TextEdges(...)</c>), on the test text system: at 20 px an ascent of 16, a
/// descent of 4 and capital letters 14 high.
/// </summary>
[TestClass]
public sealed class TextEdgesTests
{
    [TestMethod]
    public void TheBoxHoldsWholeLinesUntilItsEdgesAreMovedAndTheLinesKeepTheirDistance()
    {
        TextNode text = null!;
        using var ui = Harness.Open(() => Stack(text = Text("Ab\nCd").FontSize(20).LineHeight(30).Selectable()));
        Assert.AreEqual(60, text.Size.Height);
        Assert.AreEqual(21, text.FirstLine.Baseline, "5 of half-leading and the ascent");
        float between = Baseline(text, 1) - Baseline(text, 0);

        text.TextEdges(TextTopEdge.Text, TextBottomEdge.Text);
        ui.Settle();
        Assert.AreEqual(50, text.Size.Height, "without the line height's share above the first line and below the last");
        Assert.AreEqual(16, text.FirstLine.Baseline);

        text.TextEdges(TextTopEdge.CapHeight, TextBottomEdge.Baseline);
        ui.Settle();
        Assert.AreEqual(14 + 30, text.Size.Height);
        Assert.AreEqual(14, text.FirstLine.Baseline);
        Assert.AreEqual(between, Baseline(text, 1) - Baseline(text, 0));
        Rect caret = text.Layout!.CaretRect(0, upstream: false);
        Assert.AreEqual((-7f, 30f), (caret.Y, caret.Height), "a caret or a highlight is as tall as the line");
        Assert.AreEqual(3, text.Layout.HitTest(new Point(0, 30), out _));

        // Text below changes: the first line stays where it is, and the last edge follows the last line.
        text.Content = "Ab\nCd\nEf";
        ui.Settle();
        Assert.AreEqual(14 + 60, text.Size.Height);
        text.Content = "Ab";
        ui.Settle();
        Assert.AreEqual(14, text.Size.Height);
        text.TextEdges(TextTopEdge.Line, TextBottomEdge.Line);
        ui.Settle();
        Assert.AreEqual(30, text.Size.Height);
    }

    [TestMethod]
    public void EdgesAreInheritedAndCentreCapitalLettersExactly()
    {
        TextNode inner = null!, own = null!, plain = null!;
        StackLayout tagged = null!;
        using var ui = Harness.Open(() => Column(
            Stack(inner = Text("A").FontSize(20)).Height(40).AlignItems(Align.Center).TextEdges(TextTopEdge.CapHeight, TextBottomEdge.Baseline),
            Stack(own = Text("A").FontSize(20).TextEdges(TextTopEdge.Line, TextBottomEdge.Line)).TextEdges(TextTopEdge.XHeight, TextBottomEdge.Baseline),
            tagged = Stack(plain = Text("A").FontSize(20)).Style(new Style().TextEdges(TextTopEdge.CapHeight, TextBottomEdge.Line))));
        float baseline = inner.Position.Y + inner.FirstLine.Baseline;
        Assert.AreEqual(20, baseline - 7, "the middle of the capital letters is the middle of the box");
        Assert.AreEqual(20, own.Size.Height, "the nearest setting wins");
        Assert.AreEqual(18, plain.Size.Height);
        tagged.TextEdges(TextTopEdge.Line, TextBottomEdge.Baseline);
        ui.Settle();
        Assert.AreEqual(16, plain.Size.Height, "a change lays the text inside out again");
    }

    [TestMethod]
    public void EdgesOfAPublicLayoutStartItsCoordinatesAtTheLetters()
    {
        var system = new TestTextSystem();
        var source = new StringTextSource();
        source.SetText("Ab");
        var layout = new TextLayout(source);
        var options = new TextLayoutOptions(system.ResolveFont(new FontDescriptor("Test")), 20);
        Assert.IsTrue(layout.Layout(system, options));
        float whole = layout.Height;
        Assert.IsTrue(layout.Layout(system, options with { TopEdge = TextTopEdge.CapHeight }));
        Assert.AreEqual(whole - 2, layout.Height, 0.001f);
        Assert.AreEqual(-2, layout.ParagraphTop(0), 0.001);
        Assert.IsLessThanOrEqualTo(-2, layout.ChangedTop);
        Assert.AreNotEqual(options, options with { BottomEdge = TextBottomEdge.Baseline });
    }

    private static float Baseline(TextNode text, int line) => (float)text.Layout!.ParagraphTop(line) + text.Layout.Paragraph(line).LineAt(0).Baseline;
}
