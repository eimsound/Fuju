using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Accessibility;
using Fuju.Tests.Controls;
using Fuju.Tests.Fakes;
using Fuju.Theming;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Typography;

/// <summary>
/// Inline objects (<see cref="UI.InlineObject"/>): nodes laid out in a text as one character each. Their size in line
/// breaking and line height, each alignment, right-to-left placement, re-wrapping and resizing, the shaper never seeing
/// their character, selection, copying and semantics, a line limit hiding them, and frames drawn and allocated.
/// </summary>
[TestClass]
public sealed class InlineObjectTests
{
    private const float Advance = 7;
    private static readonly Color Red = new(1, 0, 0, 1);

    public TestContext TestContext { get; set; } = null!;

    /// <summary>A node's place in a text, in the text's coordinates.</summary>
    private static Rect In(TextNode text, Node node)
    {
        Rect t = text.BoundsInWindow;
        Rect n = node.BoundsInWindow;
        return new Rect(n.X - t.X, n.Y - t.Y, n.Width, n.Height);
    }

    private static Node Box(float width, float height) => Column().Width(width).Height(height);

    [TestMethod]
    public void EachAlignmentPlacesTheNodeAgainstTheLine()
    {
        // A tall object on the baseline sets the line: 30 above the baseline, the text's descent (2.8) below. The
        // text's own box is 11.2 above and 2.8 below; its middle is 4.2 above the baseline.
        Node tall = null!, baseline = null!, raised = null!, center = null!, top = null!, bottom = null!;
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("ab"), InlineObject(tall = Box(20, 30)),
            InlineObject(baseline = Box(10, 10)), InlineObject(raised = Box(10, 10)).BaselineOffset(3),
            InlineObject(center = Box(10, 10)).Alignment(InlineAlignment.Center), InlineObject(top = Box(10, 10)).Alignment(InlineAlignment.Top),
            InlineObject(bottom = Box(10, 10)).Alignment(InlineAlignment.Bottom), Span("cd"))).AlignItems(Align.Start));
        Assert.AreEqual(new Size(14 + 20 + 50 + 14, 32.8f), text.Size, "the line grows to the tall object");
        Assert.AreEqual(30, text.FirstBaseline, 1e-4f);
        Assert.AreEqual(new Rect(14, 0, 20, 30), In(text, tall));
        Assert.AreEqual(new Rect(34, 20, 10, 10), In(text, baseline), "its bottom on the baseline");
        Assert.AreEqual(new Rect(44, 17, 10, 10), In(text, raised), "raised by its offset");
        Assert.AreEqual(54, In(text, center).X);
        Assert.AreEqual(30 - 4.2f - 5, In(text, center).Y, 1e-4f, "its middle on the middle of the text's box");
        Assert.AreEqual(new Rect(64, 0, 10, 10), In(text, top), "at the line's top");
        Assert.AreEqual(74, In(text, bottom).X);
        Assert.AreEqual(32.8f - 10, In(text, bottom).Y, 1e-4f, "at the line's bottom");
    }

    [TestMethod]
    public void ATopOrBottomObjectMakesTheLineAsTallAsItself()
    {
        TextNode top = null!, bottom = null!;
        using Harness ui = Harness.Open(() => Column(
            top = Text(Span("a"), InlineObject(Box(10, 30)).Alignment(InlineAlignment.Top)),
            bottom = Text(Span("a"), InlineObject(Box(10, 30)).Alignment(InlineAlignment.Bottom))).AlignItems(Align.Start));
        Assert.AreEqual(30, top.Size.Height);
        Assert.AreEqual(11.2f, top.FirstBaseline, 1e-4f, "the text stays at the top, the room is made below it");
        Assert.AreEqual(30, bottom.Size.Height);
        Assert.AreEqual(27.2f, bottom.FirstBaseline, 1e-4f, "the text at the bottom, the room made above it");
    }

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
        Assert.AreEqual(14 + 22.8f, text.Size.Height, 1e-4f);

        box.Width(10);
        ui.Settle();
        Assert.AreEqual(new Rect(42, 0, 10, 20), In(text, box), "smaller, it fits on the first line again");
        Assert.AreEqual("cc", text.Content[text.Layout!.Paragraph(0).LineAt(1).Start..].Trim(), "and the text after it wraps instead");
        ControlTestSupport.AssertSameAsFullRepaint(ui, "an object resized");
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
        Assert.AreEqual(11.2f - 10, at.Y, 1e-4f, "its bottom on the baseline");
        Assert.AreEqual(61, text.Layout!.CaretRect(0, false).X, "the text starts at the right");
        Assert.AreEqual(47, text.Layout!.CaretRect(2, false).X);
        Assert.AreEqual(21, text.Layout!.CaretRect(3, false).X, "the object and its padding are one character");
    }

    [TestMethod]
    public void TheShaperNeverSeesTheObjectsCharacter()
    {
        var runs = new List<ShapingRun>();
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("ab "), InlineObject(Box(10, 10)), Span("cd"), InlineObject(Box(10, 10)))),
            configure: p => ((TestTextSystem)p.TextSystem).Runs = runs);
        Assert.IsNotEmpty(runs);
        foreach (ShapingRun run in runs)
            Assert.IsFalse(text.Content.AsSpan(run.Start, run.Length).Contains('\uFFFC'), $"shaped {run.Start}+{run.Length}");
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
        ControlTestSupport.AssertSameAsFullRepaint(ui, "a selection over text and an object");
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
        Assert.AreEqual(14 + 1.2f, at.Y, 1e-4f);
        ui.Window.Click(new Point(box.BoundsInWindow.X + 5, box.BoundsInWindow.Y + 5));
        Assert.AreEqual(1, clicks, "a node in the text takes its own presses");
    }

    [TestMethod]
    public void TheTextsSemanticValueHasTheAlternativeText()
    {
        using Harness ui = Harness.Open(() => Column(Text(Span("Press "), InlineObject(Box(16, 16), "Save"), Span(" to keep it."))));
        SemanticTree tree = SemanticTreeTests.Activate(ui);
        StringAssert.Contains(SemanticTreeTests.Dump(tree), "Press Save to keep it.");
    }

    [TestMethod]
    public void AMovingSelectionOverObjectsAllocatesNothing()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(Span("ab "), InlineObject(Box(20, 10)), Span(" cd "), InlineObject(Box(10, 20)), Span(" ef"))
            .Selectable()).AlignItems(Align.Start));
        var part = (SelectableText)text.Behavior!;
        long bytes = ControlTestSupport.Allocations(() =>
        {
            for (int i = 1; i < text.TextLength; i++)
            {
                part.Select(0, i);
                ui.Settle();
            }
        });
        TestContext.WriteLine($"a selection moved over two objects: {bytes} bytes");
        Assert.AreEqual(0, bytes);
        ControlTestSupport.AssertSameAsFullRepaint(ui, "after the selection moved");
    }
}
