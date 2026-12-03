using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Inline objects (<see cref="UI.InlineObject"/>): nodes laid out in a text as one character each.
/// </summary>
[TestClass]
public sealed class InlineObjectTests
{
    private static readonly Color Red = new(1, 0, 0, 1);

    /// <summary>A node's place in a text, in the text's coordinates.</summary>
    private static Rect In(TextNode text, Node node)
    {
        Rect t = text.BoundsInWindow;
        Rect n = node.BoundsInWindow;
        return new Rect(n.X - t.X, n.Y - t.Y, n.Width, n.Height);
    }

    private static Node Box(float width, float height) => Column().Width(width).Height(height);

    [TestMethod]
    public void TheObjectBreaksAsOneAndMovesWithReWrappingAndItsOwnSize()
    {
        Node box = null!;
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("aa bb "), InlineObject(box = Box(30, 20)), Span(" cc")).Wrap().Width(100))
            .AlignItems(Align.Start));
        Assert.AreEqual(1, text.LineCount);
        Assert.AreEqual(new Rect(42, 0, 30, 20), In(text, box));

        text.Width(60);
        ui.Settle();
        Assert.AreEqual(2, text.LineCount, "the object does not fit after \"aa bb \": it goes to the next line whole");
        Assert.AreEqual(new Rect(0, 14, 30, 20), In(text, box), "the second line is as tall as the object");
        Assert.AreEqual(14 + 23, text.Size.Height, 1e-4f, "the object's 20 above the baseline and the descent's 2.8, a whole 3, below");

        box.Width(10);
        ui.Settle();
        Assert.AreEqual(new Rect(42, 0, 10, 20), In(text, box), "smaller, it fits on the first line again");
        Assert.AreEqual("cc", text.Content[text.Layout!.Paragraph(0).LineAt(1).Start..].Trim(), "and the text after it wraps instead");
    }

    [TestMethod]
    public void InRightToLeftTextTheObjectIsPlacedMirrored()
    {
        Node box = null!;
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("אב"), InlineObject(box = Box(20, 10)).Padding(3), Span("גדה"))).AlignItems(Align.Start));

        // Right to left: "אב" at the right, the object and its padding left of it, "גדה" at the left.
        Assert.AreEqual(14 + 26 + 21, text.Size.Width);
        Rect at = In(text, box);
        Assert.AreEqual(21 + 3, at.X, "inside its padding, which is on its logical start's side: the right");
        Assert.AreEqual(11 - 10, at.Y, 1e-4f, "its bottom on the baseline, a whole pixel down: the ascent of 11.2 is 11");
        Assert.AreEqual(61, text.Layout!.CaretRect(0, false).X, "the text starts at the right");
        Assert.AreEqual(47, text.Layout!.CaretRect(2, false).X);
        Assert.AreEqual(21, text.Layout!.CaretRect(3, false).X, "the object and its padding are one character");
    }

    [TestMethod]
    public void TheSelectionTakesTheObjectAsOneCharacterAndCopiesItsAlternativeText()
    {
        Node box = null!;
        TextNode first = null!;
        using Harness ui = Harness.Open(() => Column(
            first = Text(Span("ab "), InlineObject(box = Box(20, 10).Background(Red), "[chart]"), Span(" cd")),
            Text("next")).SelectionArea().AlignItems(Align.Start));
        SelectionArea area = SelectionArea.Of(first)!;
        area.SelectAll();
        ui.Settle();
        Assert.AreEqual("ab [chart] cd\nnext", area.GetText());

        Assert.AreEqual((3, 4), SelectableText.WordAt(first, 3), "a word of its own");
        Rect at = box.BoundsInWindow;
        ui.Window.Move(new Point(at.X + 5, at.Y + 5));
        ui.Window.Down(new Point(at.X + 5, at.Y + 5), clickCount: 2);
        ui.Window.Up(new Point(at.X + 5, at.Y + 5), clickCount: 2);
        ui.Settle();
        Assert.AreEqual("[chart]", area.GetText(), "a double click on it selects it");

        // Shift and an arrow step over it as one character.
        ((SelectableText)first.Behavior!).Select(2, 2);
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        ui.Window.KeyDown(NamedKey.ArrowRight, KeyModifiers.Shift);
        Assert.AreEqual(" [chart]", area.GetText());
        ui.Settle();

        // Its highlight is a tint over its box, the node still seen under it; the text's is drawn as usual.
        Color selection = ui.Host.Theme.Get(ThemeColors.SelectionBackground);
        Quad[] quads = ui.Scene.Quads.ToArray();
        int node = Array.FindIndex(quads, q => q.Background == Red);
        int tint = Array.FindIndex(quads, q =>
            q.Background.R == selection.R && q.Background.G == selection.G && q.Background.B == selection.B &&
            q.Background.A > 0f && q.Background.A < selection.A);
        Assert.IsGreaterThanOrEqualTo(0, node);
        Assert.IsGreaterThan(node, tint, "the tint is drawn over the node");
        Assert.AreEqual(new Rect(at.X, first.BoundsInWindow.Y, 20, first.Size.Height), quads[tint].Bounds);
    }

    [TestMethod]
    public void AnObjectSitsOnTheBaselineByItsOwnTextAndACentredOneOnTheLettersMiddle()
    {
        Node labelled = null!, icon = null!;
        TextNode text = null!, label = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(
            Span("a"),
            InlineObject(labelled = Stack(label = Text("b")).Padding(top: 4)),
            Span("c"),
            InlineObject(icon = Box(10, 10)).Alignment(InlineAlignment.Center))).AlignItems(Align.Start));

        // The labelled object's first baseline is 4 + 11 down (the ascent of 11.2, a whole pixel); it sets the line's baseline.
        float baseline = text.Layout!.Paragraph(0).LineAt(0).Baseline;
        Assert.AreEqual(15, baseline, 1e-4f);
        Assert.AreEqual(baseline, In(text, label).Y + 11, 1e-4f, "any node with text sits on its text's baseline, not on its bottom edge");
        Assert.AreEqual(MathF.Round(baseline - (14 * 0.31f) - 5), In(text, icon).Y, 1e-4f,
            "centred on the middle of the letters, (cap + x) / 4 above the baseline, at the nearest pixel");
    }

    [TestMethod]
    public void ALineLimitHidesAnObjectLeftOut()
    {
        Node box = null!;
        TextNode text = null!;
        int clicks = 0;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("aaaa aaaa "), InlineObject(box = Box(20, 10).Background(Red).OnPointerPressed(_ => clicks++)), Span(" b"))
            .Wrap().MaxLines(1).Width(85)).AlignItems(Align.Start));
        Assert.IsTrue(text.Layout!.IsTruncated);
        Assert.IsFalse(ui.Scene.Quads.ToArray().Any(q => q.Background == Red), "not drawn");
        ui.Window.Click(new Point(box.BoundsInWindow.X + 5, box.BoundsInWindow.Y + 5));
        Assert.AreEqual(0, clicks, "not hit");

        text.MaxLines(0);
        ui.Settle();
        Assert.IsTrue(ui.Scene.Quads.ToArray().Any(q => q.Background == Red), "shown again when its line is");
        Rect at = In(text, box);
        Assert.AreEqual((0f, 20f), (at.X, at.Width), "at the start of the second line");
        Assert.AreEqual(14 + 1, at.Y, 1e-4f, "on the second line's baseline, 11 down it");
        ui.Window.Click(new Point(box.BoundsInWindow.X + 5, box.BoundsInWindow.Y + 5));
        Assert.AreEqual(1, clicks, "a node in the text takes its own presses");
    }
}
