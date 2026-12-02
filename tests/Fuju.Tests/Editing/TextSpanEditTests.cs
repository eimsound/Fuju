using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Tests.Controls;
using Fuju.Tests.Fakes;
using Fuju.Tests.Typography;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// A text node's spans changed after it was made: the layout equals that of a node made fresh from the same spans, links
/// keep their nodes and state, a selection follows the text, and frames draw what a full repaint draws.
/// </summary>
[TestClass]
public sealed class TextSpanEditTests
{
    private const float Advance = 7;
    private const string Words = "ab cd efg hi jklm n opq rs tuvw xyz אב גדה 12 \t. ,\n";

    public TestContext TestContext { get; set; } = null!;

    /// <summary>A new span with the same text and properties.</summary>
    private static TextSpan Copy(TextSpan span)
    {
        TextSpan copy = span switch
        {
            HyperlinkSpan link => new HyperlinkSpan(span.Text, link.OnClick),
            InlineObjectSpan inline => Box(inline.AlternativeText).Alignment(inline.VerticalAlignment).BaselineOffset(inline.BaselineShift),
            _ => new TextSpan(span.Text),
        };
        copy.Padding(span.HorizontalPadding);
        if (span.Weight > 0)
            copy.FontWeight(span.Weight);
        if (!float.IsNaN(span.TextSize))
            copy.FontSize(span.TextSize);
        if (span.IsItalic is { } italic)
            copy.Italic(italic);
        copy.Underline((span.Decorations & TextDecorations.Underline) != 0);
        copy.Strikethrough((span.Decorations & TextDecorations.Strikethrough) != 0);
        return copy;
    }

    private static TextSpan RandomSpan(Random random)
    {
        if (random.Next(7) == 0)
        {
            return Box($"{random.Next(1, 4)}x{random.Next(1, 4)}")
                .Alignment((InlineAlignment)random.Next(4)).BaselineOffset(random.Next(3)).Padding(random.Next(2) * 2);
        }

        string text = RandomText(random, random.Next(0, 9));
        TextSpan span = random.Next(6) == 0 ? Hyperlink(text, () => { }) : Span(text);
        if (random.Next(4) == 0)
            span.Padding(random.Next(1, 3) * 2);
        if (random.Next(4) == 0)
            span.FontSize(random.Next(2) == 0 ? 20 : 10);
        if (random.Next(5) == 0)
            span.Bold();
        if (random.Next(5) == 0)
            span.Underline();
        return span;
    }

    /// <summary>An inline box whose alternative text, "<c>w</c>x<c>h</c>", gives its size in advances and in nine-pixel steps.</summary>
    private static InlineObjectSpan Box(string size) =>
        InlineObject(Column().Width((size[0] - '0') * Advance).Height((size[2] - '0') * 9), size);

    private static string RandomText(Random random, int length)
    {
        var chars = new char[length];
        for (int i = 0; i < length; i++)
            chars[i] = Words[random.Next(Words.Length)];
        return new string(chars);
    }

    /// <summary>Asserts that a node's layout, links and text are those of a node made fresh from copies of its spans.</summary>
    private static void AssertSameAsFresh(TextNode edited, TextNode fresh, string what)
    {
        Assert.AreEqual(string.Concat(edited.Spans.ToArray().Select(s => s.Text)), edited.Content, what + ": the content");
        Assert.AreEqual(fresh.Content, edited.Content, what + ": the fresh node's content");
        TextLayoutEditTests.AssertSameLayout(fresh.Layout!, edited.Layout!, what,
            style => style == 0 ? 0 : edited.SpanOfStyle(style)!.Index + 1);
        Assert.AreEqual(fresh.Size, edited.Size, what + ": the size");

        // The links' nodes are the node's children in reading order, each over its own span's text.
        HyperlinkNode[] links = edited.Children.ToArray().OfType<HyperlinkNode>().ToArray();
        HyperlinkSpan[] spans = edited.Spans.ToArray().OfType<HyperlinkSpan>().ToArray();
        Assert.HasCount(spans.Length, links, what + ": a node per link");
        HyperlinkNode[] freshLinks = fresh.Children.ToArray().OfType<HyperlinkNode>().ToArray();
        for (int i = 0; i < links.Length; i++)
        {
            Assert.AreSame(spans[i], links[i].HyperlinkSpan, what + ": link " + i);
            Assert.AreSame(edited.SpanOfStyle(links[i].StyleIndex), spans[i], what + ": link " + i + "'s style index");
            Assert.AreEqual(freshLinks[i].Position, links[i].Position, what + ": link " + i + "'s position");
            CollectionAssert.AreEqual(freshLinks[i].Rects.ToArray(), links[i].Rects.ToArray(), what + ": link " + i + "'s rectangles");
        }

        // So are the inline objects' holders, each placed where the fresh node places its copy.
        InlineObjectNode[] boxes = edited.Children.ToArray().OfType<InlineObjectNode>().ToArray();
        InlineObjectSpan[] boxSpans = edited.Spans.ToArray().OfType<InlineObjectSpan>().ToArray();
        Assert.HasCount(boxSpans.Length, boxes, what + ": a holder per inline object");
        InlineObjectNode[] freshBoxes = fresh.Children.ToArray().OfType<InlineObjectNode>().ToArray();
        for (int i = 0; i < boxes.Length; i++)
        {
            Assert.AreSame(boxSpans[i], boxes[i].Span, what + ": object " + i);
            Assert.AreEqual(freshBoxes[i].IsCut, boxes[i].IsCut, what + ": object " + i + " cut");
            if (!boxes[i].IsCut)
                Assert.AreEqual(freshBoxes[i].Position, boxes[i].Position, what + ": object " + i + "'s place");
        }
    }

    /// <summary>One random change of the spans: a span's text, the list, a font, or the node's plain text and back.</summary>
    private static string Change(Random random, TextNode node)
    {
        ReadOnlySpan<TextSpan> spans = node.Spans;
        int count = spans.Length;
        switch (random.Next(10))
        {
            case 0:
            case 1:
            case 2:
                if (count == 0)
                    goto case 3;
                TextSpan last = spans[random.Next(Math.Max(0, count - 2), count)];
                if (last is InlineObjectSpan)
                    goto case 3;
                string piece = RandomText(random, random.Next(1, 6));
                last.Append(piece);
                return $"appended \"{piece}\" to a span";
            case 3:
                node.AppendSpan(RandomSpan(random));
                return "appended a span";
            case 4:
            {
                int index = random.Next(count + 1);
                node.InsertSpans(index, RandomSpan(random), RandomSpan(random));
                return "inserted two spans at " + index;
            }

            case 5:
            {
                if (count == 0)
                    goto case 3;
                int index = random.Next(count);
                int n = random.Next(1, Math.Min(3, count - index) + 1);
                node.RemoveSpans(index, n);
                return $"removed {n} spans at {index}";
            }

            case 6:
            {
                int index = random.Next(count + 1);
                int n = random.Next(0, Math.Min(2, count - index) + 1);
                TextSpan[] by = [.. Enumerable.Range(0, random.Next(3)).Select(_ => RandomSpan(random))];
                node.ReplaceSpans(index, n, by);
                return $"replaced {n} spans at {index} with {by.Length}";
            }

            case 7:
            {
                if (count == 0)
                    goto case 3;
                TextSpan span = spans[random.Next(count)];
                if (span is InlineObjectSpan inline)
                {
                    inline.Padding(random.Next(3) * 2);
                    return "a box's padding";
                }

                string text = span.Text;
                int at = random.Next(text.Length + 1);
                int removed = random.Next(text.Length - at + 1);
                string inserted = RandomText(random, random.Next(4));
                span.Text = text[..at] + inserted + text[(at + removed)..];
                return $"set a span's text, {removed} at {at} for \"{inserted}\"";
            }

            case 8:
            {
                // The list again, some kept, some new, some left out.
                var list = new List<TextSpan>();
                foreach (TextSpan span in spans)
                {
                    if (random.Next(5) > 0)
                        list.Add(span);
                    if (random.Next(6) == 0)
                        list.Add(RandomSpan(random));
                }

                node.SetSpans(list.ToArray());
                return "set the spans, " + list.Count;
            }

            default:
            {
                if (count == 0)
                    goto case 3;
                TextSpan span = spans[random.Next(count)];
                span.FontSize(random.Next(2) == 0 ? 20 : 12);
                return "a span's size";
            }
        }
    }

    [TestMethod]
    [DataRow(false, 0, false, false, DisplayName = "unwrapped")]
    [DataRow(true, 0, false, false, DisplayName = "wrapped")]
    [DataRow(true, 3, false, false, DisplayName = "wrapped, at most three lines")]
    [DataRow(true, 0, true, false, DisplayName = "justified")]
    [DataRow(true, 0, false, true, DisplayName = "wrapped, right to left")]
    [DataRow(false, 2, false, true, DisplayName = "unwrapped, at most two lines, right to left")]
    public void RandomSpanEditsLayOutAsAFreshNode(bool wrap, int maxLines, bool justify, bool rightToLeft)
    {
        for (int seed = 0; seed < 4; seed++)
        {
            var random = new Random(seed);
            var version = new Signal<int>(0);
            TextNode edited = null!;
            TextNode fresh = null!;
            TextNode Configure(TextNode node)
            {
                if (wrap)
                    node.Wrap();
                if (justify)
                    node.TextAlign(TextAlignment.Justify);
                return node.MaxLines(maxLines).Selectable().Width(30 * Advance);
            }

            using Harness ui = Harness.Open(() => Column(
                Configure(edited = Text(Span("start "), Hyperlink("a link", () => { }), Span(" end"))),
                Dynamic(() =>
                {
                    _ = version.Value;
                    return Configure(fresh = Text([.. edited.Spans.ToArray().Select(Copy)]));
                })).AlignItems(Align.Start), 400, 600);
            if (rightToLeft)
                ui.Host.Direction = LayoutDirection.RightToLeft;
            ui.Settle();
            for (int step = 0; step < 60; step++)
            {
                string what = Change(random, edited);
                version.Value++;
                ui.Settle();
                AssertSameAsFresh(edited, fresh, $"seed {seed}, step {step}: {what}");
            }
        }
    }

    [TestMethod]
    public void SetSpansOnAPlainNodeAndWithNoSpans()
    {
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text("plain words").Selectable()).AlignItems(Align.Start));
        var selection = (SelectableText)text.Behavior!;
        selection.Select(0, 5);
        ui.Settle();
        text.SetSpans(Span("plain "), Hyperlink("link", () => { }));
        ui.Settle();
        Assert.AreEqual("plain link", text.Content);
        Assert.AreEqual((0, 5), (selection.Anchor, selection.Caret), "the selection in the common start stays");
        Assert.AreEqual(10 * Advance, text.Size.Width);
        Assert.AreEqual(6 * Advance, ui.One<HyperlinkNode>().Position.X);

        text.SetSpans();
        ui.Settle();
        Assert.AreEqual("", text.Content);
        Assert.AreEqual(0, text.Spans.Length);
        Assert.IsNull(ControlTestSupport.TryFind<HyperlinkNode>(ui.Root), "the link's node left with its span");
        Assert.AreEqual((0, 0), (selection.Anchor, selection.Caret));

        text.Content = "plain again";
        ui.Settle();
        Assert.AreEqual(11 * Advance, text.Size.Width);
    }

    [TestMethod]
    public void AKeptLinkKeepsItsNodeFocusAndHoverAcrossSpanEdits()
    {
        TextNode text = null!;
        HyperlinkSpan link = Hyperlink("here", () => { });
        TextSpan before = Span("Go ");
        using Harness ui = Harness.Open(() => Column(text = Text(before, link)).AlignItems(Align.Start));
        HyperlinkNode node = ui.One<HyperlinkNode>();
        ui.Window.Tab();
        Assert.IsTrue(node.IsFocused);

        // Spans added before, after and around it, its neighbour removed: the same node, still focused, moved with its text.
        text.InsertSpans(0, Span(">> "));
        text.AppendSpan(Span(" now"));
        text.RemoveSpans(1, 1);
        ui.Settle();
        Assert.AreSame(node, ui.One<HyperlinkNode>());
        Assert.IsTrue(node.IsFocused);
        Assert.AreEqual(3 * Advance, node.Position.X);
        Assert.AreSame(link, text.SpanOfStyle(node.StyleIndex));

        Point center = UITest.CenterOf(node);
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        Assert.IsTrue(node.IsHovered);
        text.SetSpans(Span(">> "), link, Span(" now and later"));
        ui.Settle();
        Assert.AreSame(node, ui.One<HyperlinkNode>());
        Assert.IsTrue(node.IsHovered, "still under the pointer");
        Assert.IsTrue(node.IsFocused);
        ControlTestSupport.AssertSameAsFullRepaint(ui, "the kept link, hovered and focused");

        // Removing the link removes its node; the span may then join another node.
        text.SetSpans(Span(">> "), Span(" now and later"));
        ui.Settle();
        Assert.IsNull(node.Parent);
        Assert.IsNull(ControlTestSupport.TryFind<HyperlinkNode>(ui.Root));
        Assert.AreEqual(">>  now and later", text.Content);
    }

    [TestMethod]
    public void SpansThatAreNotTheNodesOwnAreRefused()
    {
        TextSpan shared = Span("x");
        TextNode a = Text(shared);
        TextNode b = Text(Span("y"));
        Assert.ThrowsExactly<ArgumentException>(() => b.AppendSpan(shared));
        TextSpan twice = Span("z");
        Assert.ThrowsExactly<ArgumentException>(() => b.InsertSpans(0, twice, twice));
        Assert.ThrowsExactly<ArgumentException>(() => a.ReplaceSpans(1, 0, shared), "a span of the node outside those replaced");
        Assert.AreEqual("y", b.Content, "a refused edit changes nothing");
        b.AppendSpan(twice);
        Assert.AreEqual("yz", b.Content);
    }

    [TestMethod]
    public void ASelectionStaysAcrossAppendsAndMovesWithEditsBeforeIt()
    {
        TextNode text = null!;
        TextSpan first = Span("hello there, a first line\n");
        TextSpan answer = Span("and an answer that wraps onto more lines");

        // A fixed size: a layer laid out at another size repaints, as every node does.
        using Harness ui = Harness.Open(() => Column(text = Text(first, answer).Wrap().Width(20 * Advance).Height(200).Selectable()).AlignItems(Align.Start));
        var selection = (SelectableText)text.Behavior!;
        selection.Select(1, 4);
        ui.Settle();
        int painted = selection.SelectionLayer.PaintCount;

        // Appends lines below it, by a span's text and by new spans: the selection and its layer stay as they are.
        answer.Append(" world");
        text.AppendSpan(Span(" and more text that wraps onto the next lines"));
        answer.Text = "and an answer that wraps onto more lines, world!";
        ui.Settle();
        Assert.AreEqual((1, 4), (selection.Anchor, selection.Caret));
        Assert.AreEqual("ell", selection.SelectedText);
        Assert.AreEqual(painted, selection.SelectionLayer.PaintCount, "the selection's layer did not repaint");
        ControlTestSupport.AssertSameAsFullRepaint(ui, "appended after the selection");

        // Edits before it move it with its text; one that replaces what it covers collapses it.
        text.InsertSpans(0, Span(">> "));
        ui.Settle();
        Assert.AreEqual("ell", selection.SelectedText);
        Assert.AreEqual((4, 7), (selection.Anchor, selection.Caret));
        ControlTestSupport.AssertSameAsFullRepaint(ui, "moved by an edit before it");
        first.Text = "hey there, a first line\n";
        ui.Settle();
        Assert.AreEqual("e", selection.SelectedText, "the selected characters replaced shrink it to what is left");
    }

    [TestMethod]
    public void AGrowingPlainTextKeepsItsSelection()
    {
        var answer = new Signal<string>("Once upon a time, in a land far away, there lived");
        TextNode text = null!;
        using Harness ui = Harness.Open(() => Column(text = Text(() => answer.Value).Wrap().Width(20 * Advance).Height(200).Selectable()).AlignItems(Align.Start));
        var selection = (SelectableText)text.Behavior!;
        selection.Select(0, 4);
        ui.Settle();
        int painted = selection.SelectionLayer.PaintCount;
        answer.Value = "Once upon a time, in a land far away, there lived a story that wrapped onto more lines";
        ui.Settle();
        Assert.AreEqual("Once", selection.SelectedText);
        Assert.AreEqual(painted, selection.SelectionLayer.PaintCount);
        answer.Value = "Twice upon a time";
        ui.Settle();
        Assert.AreEqual((0, 0), (selection.Anchor, selection.Caret), "the selected text was replaced");
    }

    [TestMethod]
    public void AppendingToASpanWithinItsCapacityAllocatesNothing()
    {
        TextNode text = null!;
        TextSpan answer = Span("");
        using Harness ui = Harness.Open(() => Column(text = Text(Span("Answer: "), Hyperlink("source", () => { }), answer).Wrap().Width(40 * Advance).Selectable())
            .AlignItems(Align.Start), 400, 2000);
        ((SelectableText)text.Behavior!).Select(0, 3);

        // A streamed answer, again and again: once the first ones have grown every buffer, appends allocate nothing.
        long bytes = ControlTestSupport.Allocations(() =>
        {
            answer.Text = "start";
            ui.Settle();
            for (int i = 0; i < 50; i++)
            {
                answer.Append("ab ");
                ui.Settle();
            }
        });
        TestContext.WriteLine($"50 appends, each laid out and painted: {bytes} bytes");
        Assert.AreEqual(0, bytes);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "left to right")]
    [DataRow(true, DisplayName = "mirrored")]
    public void AppendedSpansWithASelectionAndALinkDrawAsAFullRepaint(bool mirrored)
    {
        TextNode text = null!;
        TextSpan answer = Span("The answer ");
        using Harness ui = Harness.Open(() => Column(text = Text(answer).Wrap().Width(24 * Advance).Selectable()).AlignItems(Align.Start), 300, 400);
        if (mirrored)
            ui.Host.Direction = LayoutDirection.RightToLeft;
        ui.Settle();
        ((SelectableText)text.Behavior!).Select(2, 9);
        ui.Settle();
        ControlTestSupport.AssertSameAsFullRepaint(ui, "the selection");

        string[] pieces = ["grows ", "word ", "by word, ", "שלום ", "with ", "a link ", "and more"];
        for (int i = 0; i < pieces.Length; i++)
        {
            answer.Append(pieces[i]);
            if (i == 4)
                text.AppendSpan(Hyperlink("the source", () => { }));
            if (i == 5)
                text.AppendSpan(Span(" after it").Underline());
            ui.Window.Frame();
            ControlTestSupport.AssertSameAsFullRepaint(ui, "after piece " + i);
        }

        Point center = UITest.CenterOf(ui.One<HyperlinkNode>());
        ui.Window.Move(center.X, center.Y);
        ui.Settle();
        text.AppendSpan(Span(" the end"));
        ui.Window.Frame();
        ControlTestSupport.AssertSameAsFullRepaint(ui, "appended under a hovered link");
    }
}
