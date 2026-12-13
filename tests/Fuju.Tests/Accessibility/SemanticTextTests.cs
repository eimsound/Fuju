using System.Globalization;
using Fuju.Accessibility;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.Tests.Accessibility.SemanticTreeTests;
using static Fuju.UI;

namespace Fuju.Tests.Accessibility;

/// <summary>Text a node draws itself, exposed through <see cref="SemanticText"/>: as an editor outside the core does.</summary>
[TestClass]
public sealed class SemanticTextTests
{
    /// <summary>A document of lines, each a paragraph, separated by LF.</summary>
    private sealed class Lines(string[] lines) : TextSource
    {
        private readonly int[] _starts = Starts(lines);

        private static int[] Starts(string[] lines)
        {
            var starts = new int[lines.Length];
            for (int i = 1; i < lines.Length; i++)
                starts[i] = starts[i - 1] + lines[i - 1].Length + 1;
            return starts;
        }

        public override int ParagraphCount => lines.Length;

        public override int ParagraphStart(int paragraph) => _starts[paragraph];

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => lines[paragraph];

        public override int SeparatorLength(int paragraph) => paragraph < lines.Length - 1 ? 1 : 0;
    }

    /// <summary>A monospace editor's view: ten lines of 10 px from <see cref="Top"/>, characters 7 px wide.</summary>
    private sealed class EditorView(Lines source, Signal<int> top) : SemanticText
    {
        public int Reads;

        public override TextSource Source => source;

        protected internal override (int First, int Last) ExposedParagraphs => (top.Peek(), Math.Min(source.ParagraphCount, top.Peek() + 10));

        protected internal override Rect LineBounds(int paragraph, int line)
        {
            Reads++;
            return new Rect(4, (paragraph - top.Peek()) * 10, source.ParagraphText(paragraph).Length * 7, 10);
        }

        protected internal override (float Left, float Width) CharacterBounds(int paragraph, int line, int start, int end) =>
            (4 + ((start - source.ParagraphStart(paragraph)) * 7), (end - start) * 7);
    }

    /// <summary>The editor's selection and the requests it carries out, as its describer and handler.</summary>
    private sealed class Selection(Signal<(int Anchor, int Caret)> selection) : ISemanticBehaviour
    {
        public void Describe(SemanticsBuilder semantics) =>
            semantics.Role(SemanticRole.MultilineTextInput).Name("Code").TextSelection(selection.Value.Anchor, selection.Value.Caret)
                .Actions(SemanticActions.SetTextSelection);

        public bool Perform(Node node, in SemanticActionRequest request)
        {
            if (request.Action != SemanticAction.SetTextSelection)
                return false;
            selection.Value = (request.SelectionAnchor, request.SelectionFocus);
            return true;
        }
    }

    private static Lines Document(int count) =>
        new(Enumerable.Range(0, count).Select(i => "line " + i.ToString(CultureInfo.InvariantCulture) + " of code").ToArray());

    private static SemanticRecord[] Runs(SemanticTree tree) =>
        FindElement(tree, SemanticRole.MultilineTextInput, "Code").ChildSpan.ToArray().Where(r => r.Kind == SemanticRecordKind.TextRun).ToArray();

    [TestMethod]
    public void AnEditorsLinesInViewAndTheCaretsLineAreRunsWithItsCharactersAndWords()
    {
        Lines source = Document(10_000);
        var top = new Signal<int>(0);
        var selection = new Signal<(int, int)>((0, 0));
        using var h = Harness.Open(() => Row().Width(300).Height(100).Focusable().SemanticText(new EditorView(source, top))
            .Semantics(new Selection(selection)), 400, 200);
        SemanticTree tree = Activate(h);

        SemanticRecord[] runs = Runs(tree);
        CollectionAssert.AreEqual(Enumerable.Range(0, 10).Select(i => "line " + i + " of code\n").ToArray(), runs.Select(r => r.Run!.Text).ToArray());
        TextRunData second = runs[1].Run!;
        Assert.AreEqual(source.ParagraphStart(1), second.Start);
        Assert.AreEqual(15, second.CharacterCount, "14 characters and the line break");
        Assert.AreEqual(14f, second.Positions[2], "positions along the line, from its start");
        CollectionAssert.AreEqual(new byte[] { 0, 5, 7, 10, 14 }, second.WordStarts.Take(second.WordCount).ToArray(), "line, 1, of, code and the line break, a stop as in the text boxes");

        // The view moves a thousand lines down; the caret stays on line 0, which stays exposed, first.
        top.Value = 1000;
        Find(h).Invalidate();
        Settle(h);
        runs = Runs(tree);
        Assert.AreEqual("line 0 of code\n", runs[0].Run!.Text);
        Assert.AreEqual("line 1000 of code\n", runs[1].Run!.Text);
        Assert.HasCount(11, runs);

        // A caret moved into a line out of view, with no layout and no call: that line is exposed, in its order.
        int caret = source.ParagraphStart(5000) + 3;
        selection.Value = (caret, caret);
        Settle(h);
        runs = Runs(tree);
        Assert.AreEqual("line 5000 of code\n", runs[^1].Run!.Text);
        Assert.IsFalse(runs.Any(r => r.Run!.Text == "line 0 of code\n"), "line 0 left with the caret");

        // A selection an assistive technology gives in a run's characters arrives as whole-text indices.
        SemanticRecord line1003 = runs.Single(r => r.Run!.Text == "line 1003 of code\n");
        ulong owner = FindElement(tree, SemanticRole.MultilineTextInput, "Code").Id;
        Assert.IsTrue(tree.Perform(owner, new SemanticActionRequest(SemanticAction.SetTextSelection)
        {
            AnchorRun = line1003.Id, SelectionAnchor = 5, FocusRun = line1003.Id, SelectionFocus = 9,
        }));
        Assert.AreEqual((source.ParagraphStart(1003) + 5, source.ParagraphStart(1003) + 9), selection.Peek());

        static EditorView Find(Harness h) => (EditorView)FindNode(h.Root)!.SemanticText!;
        static Node? FindNode(Node node)
        {
            if (node.SemanticText is EditorView)
                return node;
            foreach (Node child in node.Children)
            {
                if (FindNode(child) is { } found)
                    return found;
            }

            return null;
        }
    }

    [TestMethod]
    public void ALineKeepsItsElementWhileItStaysExposedAndReadingUnchangedLinesAllocatesNothing()
    {
        Lines source = Document(200);
        var top = new Signal<int>(20);
        var selection = new Signal<(int, int)>((source.ParagraphStart(22), source.ParagraphStart(22)));
        var view = new EditorView(source, top);
        using var h = Harness.Open(() => Row().Width(300).Height(100).Focusable().SemanticText(view).Semantics(new Selection(selection)), 400, 200);
        SemanticTree tree = Activate(h);
        Dictionary<string, ulong> ids = Runs(tree).ToDictionary(r => r.Run!.Text, r => r.Id);

        // One line down: the lines still in view keep their elements; one comes in, one goes.
        top.Value = 21;
        view.Invalidate();
        Settle(h);
        SemanticRecord[] runs = Runs(tree);
        Assert.AreEqual("line 21 of code\n", runs[0].Run!.Text);
        Assert.AreEqual(ids["line 25 of code\n"], runs.Single(r => r.Run!.Text == "line 25 of code\n").Id);
        Assert.IsFalse(ids.ContainsKey(runs[^1].Run!.Text), "line 30 is new");
        CheckConsistent(tree);

        // The lines read again with nothing changed, and the caret moved inside the view: nothing allocated.
        for (int i = 0; i < 3; i++)
        {
            view.Invalidate();
            Settle(h);
            selection.Value = (source.ParagraphStart(23) + i, source.ParagraphStart(23) + i);
            Settle(h);
        }

        int reads = view.Reads;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
        {
            view.Invalidate();
            Settle(h);
            int at = source.ParagraphStart(24) + (i % 5);
            selection.Value = (at, at);
            Settle(h);
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsGreaterThan(reads, view.Reads, "the lines were read again");
        Assert.AreEqual(0, bytes, "reading lines that did not change and moving the caret allocate nothing");
    }
}
