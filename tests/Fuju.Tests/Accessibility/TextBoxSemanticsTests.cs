using Fuju.Typography;
using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>What the text work adds to the tree: header and help text, selectable text's copy, and a large document.</summary>
[TestClass]
public sealed class TextBoxSemanticsTests
{
    [TestMethod]
    public void ALargeDocumentExposesTheLinesInViewWithoutShapingTheRest()
    {
        var document = new TextDocument(string.Join('\n', Enumerable.Range(0, 100_000).Select(i => "line " + i)));
        TextEditorNode area = null!;
        using var h = Harness.Open(() => Column(area = TextArea(document).Height(200)), 300, 300);
        SemanticTree tree = Activate(h);
        SemanticRecord record = FindElement(tree, SemanticRole.MultilineTextInput);
        int runs = record.ChildSpan.ToArray().Count(r => r.Kind == SemanticRecordKind.TextRun);
        Assert.IsTrue(runs is > 0 and <= 2 * TextEditorNode.ChunkSize, $"{runs} runs: the chunks in view");
        Assert.IsLessThan(400, Enumerable.Range(0, area.Editor.Layout.ParagraphCount).Count(area.Editor.Layout.IsShapedUnchecked));

        h.Window.Scroll(50, 50, 0, 500_000);
        Settle(h);
        string[] exposed = record.ChildSpan.ToArray().Where(r => r.Kind == SemanticRecordKind.TextRun).Select(r => r.Run!.Text).ToArray();
        Assert.AreEqual("line 0\n", exposed[0], "the caret's line stays exposed, so the caret is in a line the system knows");
        Assert.IsTrue(exposed.Skip(1).All(t => t.StartsWith("line ", StringComparison.Ordinal) && t != "line 1\n"), "the other exposed lines moved with the view");
        Assert.IsTrue(exposed.Length is > 1 and <= (2 * TextEditorNode.ChunkSize) + 1, $"{exposed.Length} runs");
    }

    [TestMethod]
    public void ALongDocumentScrolledAwayAndBackKeepsItsSelectionItsHitsAndItsLinesThroughReleasedParagraphs()
    {
        // Paragraphs out of view keep no shaping at all, so every scroll releases what it leaves and shapes it again on the way back.
        var document = new TextDocument(string.Join('\n', Enumerable.Range(0, 20_000).Select(i => i % 7 == 0 ? $"line {i} that is long enough to wrap in a narrow text area" : "line " + i)));
        TextEditorNode area = null!;
        using var h = Harness.Open(() => Column(area = TextArea(document).Height(200)), 220, 300);
        SemanticTree tree = Activate(h);
        TextLayout layout = area.Editor.Layout;
        layout.ShapedParagraphsKept = 0;
        SemanticRecord record = FindElement(tree, SemanticRole.MultilineTextInput);

        int anchor = document.GetLineStart(3) + 2, caret = document.GetLineStart(8) + 4;
        area.Editor.Select(anchor, caret);
        Settle(h);
        Span<Rect> rects = stackalloc Rect[32];
        Rect[] selected = rects[..layout.GetRangeRects(anchor, caret, rects)].ToArray();
        string[] atTop = Lines();

        // To the end in steps, then back: paragraphs in between were shaped and released on the way.
        for (int step = 0; step < 6; step++)
        {
            h.Window.Scroll(50, 50, 0, 2_000_000 / 6);
            Settle(h);
        }

        Assert.IsGreaterThan(1000, area.ScrollOffset.Y);
        Assert.IsFalse(layout.IsShapedUnchecked(40), "a paragraph scrolled past is released");
        string[] atEnd = Lines();
        Assert.IsTrue(atEnd.Any(l => l.StartsWith("line 19999 ", StringComparison.Ordinal)), "the last line, wrapped, is exposed at the end");
        ClickALineInViewAndExpectTheCaretAtItsStart();

        area.Editor.Select(anchor, caret);
        for (int step = 0; step < 6; step++)
        {
            h.Window.Scroll(50, 50, 0, -2_000_000 / 6);
            Settle(h);
        }

        Assert.AreEqual(0, area.ScrollOffset.Y);
        Assert.AreEqual((anchor, caret), area.Selection);
        CollectionAssert.AreEqual(selected, rects[..layout.GetRangeRects(anchor, caret, rects)].ToArray(), "the selection is where it was");
        CollectionAssert.AreEqual(atTop, Lines(), "and the lines exposed are those exposed before");
        ClickALineInViewAndExpectTheCaretAtItsStart();

        string[] Lines() => record.ChildSpan.ToArray().Where(r => r.Kind == SemanticRecordKind.TextRun).Select(r => r.Run!.Text.TrimEnd('\n')).ToArray();

        // A line assistive technologies are told is in view is where a press finds it: its bounds and the hit test agree.
        void ClickALineInViewAndExpectTheCaretAtItsStart()
        {
            Rect box = area.BoundsInWindow;
            SemanticRecord line = record.ChildSpan.ToArray().First(r => r.Kind == SemanticRecordKind.TextRun && r.Run!.Segment == 0 &&
                r.Transform.OffsetY > 40 && r.Transform.OffsetY + r.Height < box.Height - 40);
            h.Window.Down(box.X + line.Transform.OffsetX + 1, box.Y + line.Transform.OffsetY + (line.Height / 2));
            h.Window.Up(box.X + line.Transform.OffsetX + 1, box.Y + line.Transform.OffsetY + (line.Height / 2));
            Settle(h);
            Assert.AreEqual((line.Run!.Start, line.Run.Start), area.Selection, $"a press on the line \"{line.Run.Text.TrimEnd()}\"");
        }
    }

    [TestMethod]
    public void ARelationsTextIsTheNameAndDescriptionAssistiveTechnologiesGet()
    {
        // AccessKit's adapters resolve labelled_by into the name (a label's value, else the target's name), so what a
        // test reads resolves it the same way; they do not read described_by, so the description is sent resolved.
        var hint = new Signal<string>("We never share it.");
        TextNode label = null!;
        Node button = null!;
        using var h = Harness.Open(() =>
        {
            label = Text("Email address");
            TextNode help = Text(() => hint.Value);
            button = Button("Send", () => { });
            return Column(label, TextField("").LabelledBy(label).DescribedBy(help).TestId("field"), help, button,
                Row().Focusable().LabelledBy(button).Role(SemanticRole.Slider).TestId("slider"));
        }, 300, 200);
        SemanticTree tree = Activate(h);
        AccessibleElement root = h.Host.ReadAccessibility()!;
        AccessibleElement field = root.DescendantsAndSelf().Single(e => e.TestId == "field");
        Assert.AreEqual("Email address", field.Name, "a label's text (its value)");
        Assert.AreEqual("We never share it.", field.Description);
        Assert.AreEqual("Send", root.DescendantsAndSelf().Single(e => e.TestId == "slider").Name, "a target's own name");
        SemanticRecord record = FindElement(tree, SemanticRole.TextInput);
        Assert.IsNull(record.Properties.Name, "the name stays a relation, which the adapters resolve as the label changes");

        // The description is copied, so a change of the describing text sends the described element again.
        bool sent = false;
        h.Window.Accessibility!.Delivery = _ => sent |= tree.TakeUpdate(false, []).Contains(record);
        hint.Value = "Only for receipts.";
        Settle(h);
        Assert.IsTrue(sent, "the field is sent again with its new description");
        Assert.AreEqual("Only for receipts.", h.Host.ReadAccessibility()!.DescendantsAndSelf().Single(e => e.TestId == "field").Description);
    }
}
