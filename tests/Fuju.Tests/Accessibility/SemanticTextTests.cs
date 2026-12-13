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

        public Lines Lines { set => source = value; }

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
    public void ALineLongerThanARunCanBeIsRunsChainedAlongItCutAtWordStarts()
    {
        // A minified line of 300 words "ab;" (900 characters), a word of 600, and a short line.
        string minified = string.Concat(Enumerable.Repeat("ab; ", 300)).TrimEnd();
        var text = new Signal<string[]>([minified, new string('x', 600), "short"]);
        var view = new EditorView(new Lines(text.Peek()), new Signal<int>(0));
        using var h = Harness.Open(() => Row().Width(300).Height(100).Focusable().SemanticText(view)
            .Semantics(new Selection(new Signal<(int, int)>((0, 0)))), 400, 200);
        SemanticTree tree = Activate(h);

        SemanticRecord[] runs = Runs(tree);
        SemanticRecord[] first = [.. runs.Where(r => r.Run!.Paragraph == 0)];
        Assert.IsGreaterThan(3, first.Length);
        Assert.AreEqual(minified + "\n", string.Concat(first.Select(r => r.Run!.Text)), "the runs hold the line, in order");
        for (int i = 0; i < first.Length; i++)
        {
            TextRunData run = first[i].Run!;
            Assert.IsLessThanOrEqualTo(SemanticTextRuns.MaxCharacters, run.CharacterCount);
            Assert.AreEqual(i, run.Segment);
            Assert.AreEqual(0, run.WordStarts[0], "each run starts at a word: no word is split");
            Assert.AreEqual(0f, run.Positions[0], "positions from the run's own left edge");
            Assert.AreEqual(4 + (run.Start * 7), first[i].Transform.OffsetX, 0.01, "placed where its characters are");
            Assert.AreEqual(i == 0 ? null : first[i - 1], first[i].PreviousOnLine);
            Assert.AreEqual(i == first.Length - 1 ? null : first[i + 1], first[i].NextOnLine);
        }

        // A word too long for a run is cut where the run is full, and the line break ends the last run.
        SemanticRecord[] word = [.. runs.Where(r => r.Run!.Paragraph == 1)];
        Assert.AreEqual(new string('x', 600) + "\n", string.Concat(word.Select(r => r.Run!.Text)));
        Assert.AreEqual(SemanticTextRuns.MaxCharacters - 1, word[0].Run!.CharacterCount);
        Assert.IsNull(runs.Single(r => r.Run!.Paragraph == 2).NextOnLine);
        CheckConsistent(tree);

        // The long line gets short: its first run is all of it, and ends the line.
        ulong id = first[0].Id;
        text.Value = ["ab; ab;", new string('x', 600), "short"];
        view.Lines = new Lines(text.Peek());
        view.Invalidate();
        Settle(h);
        SemanticRecord only = Runs(tree).Single(r => r.Run!.Paragraph == 0);
        Assert.AreEqual(id, only.Id);
        Assert.AreEqual("ab; ab;\n", only.Run!.Text);
        Assert.IsNull(only.NextOnLine);
        CheckConsistent(tree);

        // And long again: the first run stays, and the runs after it are linked to it.
        text.Value = [minified, new string('x', 600), "short"];
        view.Lines = new Lines(text.Peek());
        view.Invalidate();
        Settle(h);
        SemanticRecord[] again = [.. Runs(tree).Where(r => r.Run!.Paragraph == 0)];
        Assert.AreEqual(first.Length, again.Length);
        Assert.AreEqual(id, again[0].Id);
        Assert.AreSame(again[1], again[0].NextOnLine);
        CheckConsistent(tree);
    }

    [TestMethod]
    public void SelectableTextCutShortByALineLimitExposesTheLinesItShows()
    {
        using var h = Harness.Open(() => Column(Text("first paragraph\nsecond paragraph").MaxLines(1).Selectable()), 400, 200);
        SemanticTree tree = Activate(h);
        SemanticRecord[] runs = [.. AllRecords(tree.Root!).Where(r => r.Kind == SemanticRecordKind.TextRun)];
        Assert.IsNotEmpty(runs, "the line shown is exposed");
        StringAssert.StartsWith(runs[0].Run!.Text, "first");

        static IEnumerable<SemanticRecord> AllRecords(SemanticRecord record) =>
            record.ChildSpan.ToArray().SelectMany(AllRecords).Prepend(record);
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
