using Fuju.Editing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Editing;

/// <summary>
/// The document binding: a text area editing a <see cref="TextDocument"/> in place, its change reports and tracking, the
/// shared undo history, two areas on one document, and lazy shaping of a large one.
/// </summary>
[TestClass]
public sealed class TextDocumentTests
{
    private static void Frames(Harness ui, int count = 3)
    {
        for (int i = 0; i < count && ui.Window.Frame(); i++)
        {
        }
    }

    private static string Lines(int count) => string.Join('\n', Enumerable.Range(0, count).Select(i => "line " + i));

    [TestMethod]
    public void ATextAreaEditsTheDocumentInPlaceAndTheDocumentReportsWhatChanged()
    {
        var document = new TextDocument("one\ntwo\nthree");
        var changes = new List<TextChange>();
        document.TextChanged += changes.Add;
        TextEditorNode area = null!;
        TextNode count = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200), count = Text(() => $"{document.LineCount} lines")));
        Assert.AreEqual("3 lines", count.Content);
        ui.Window.Click(area);
        Frames(ui);
        area.Select(4, 4);
        ui.Window.Type("2");
        Assert.AreEqual("one\n2two\nthree", document.Text);
        Assert.AreEqual(1, changes.Count);
        Assert.AreEqual((4, 0, 1, 1, 1, 1, false), (changes[0].Start, changes[0].RemovedLength, changes[0].InsertedLength,
            changes[0].FirstLine, changes[0].RemovedLines, changes[0].InsertedLines, changes[0].IsComposition));
        ui.Window.KeyDown(Key.Enter);
        Frames(ui);
        Assert.AreEqual("4 lines", count.Content, "a computation reading the document ran again");
        Assert.AreEqual((1, 2), (changes[1].RemovedLines, changes[1].InsertedLines));
        Assert.AreSame(document, area.Document);
    }

    [TestMethod]
    public void TwoTextAreasShowOneDocument()
    {
        var document = new TextDocument("abc\ndef");
        TextEditorNode first = null!, second = null!;
        using Harness ui = Harness.Open(() => Column(first = TextArea(document).Height(100), second = TextArea(document).Height(100)));
        Frames(ui);
        second.Select(5, 6); // "e"
        ui.Window.Click(first);
        Frames(ui);
        first.Select(0, 0);
        ui.Window.Type("X");
        Frames(ui);
        Assert.AreEqual("Xabc\ndef", second.Text, "the other area shows the edit");
        Assert.AreEqual((6, 7), second.Selection, "and its selection moved with the text");
        ui.Window.Click(second);
        Frames(ui);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual("abc\ndef", document.Text, "undo in either area undoes the last edit wherever it was made");
        Assert.AreEqual("abc\ndef", first.Text);
    }

    [TestMethod]
    public void ACompositionShowsInItsTextAreaOnlyAndReachesTheDocumentAsOneEdit()
    {
        var document = new TextDocument("abc\ndef");
        var changes = new List<TextChange>();
        document.TextChanged += changes.Add;
        TextEditorNode first = null!, second = null!;
        TextNode length = null!;
        using Harness ui = Harness.Open(() => Column(
            first = TextArea(document).Height(100), second = TextArea(document).Height(100), length = Text(() => $"{document.Length}")));
        ui.Window.Click(first);
        Frames(ui);
        first.Select(1, 2); // "b"
        second.Select(6, 6);
        int version = document.Version;
        ui.Window.Events.OnCompositionStart();
        ui.Window.Events.OnCompositionUpdate("x\ny", 3, 0);
        Frames(ui);
        Assert.AreEqual("ax\nyc\ndef", first.Text);
        Assert.AreEqual(("abc\ndef", "abc\ndef", "7"), (document.Text, second.Text, length.Content));
        Assert.AreEqual((version, 0, (6, 6)), (document.Version, changes.Count, second.Selection));

        ui.Window.Type("X");
        ui.Window.Events.OnCompositionEnd();
        Frames(ui);
        Assert.AreEqual(("aXc\ndef", "aXc\ndef", "aXc\ndef"), (document.Text, first.Text, second.Text));
        Assert.AreEqual(1, changes.Count, "the accepted text is one change");
        Assert.AreEqual((1, 1, 1), (changes[0].Start, changes[0].RemovedLength, changes[0].InsertedLength));
        Assert.IsTrue(document.Undo());
        Assert.AreEqual(("abc\ndef", false), (document.Text, document.CanUndo), "and one undo step");
    }

    // A composition "k\nl" over a range of "01\n345\n789", and an edit made elsewhere meanwhile. Shown: what the composing
    // editor then shows, or null where the edit took text the composition replaces, which ends it.
    [TestMethod]
    [DataRow(4, 4, 0, 1, "A\nB", "A\nB1\n3k\nl45\n789", DisplayName = "before it, in another line")]
    [DataRow(4, 4, 3, 4, "", "01\nk\nl45\n789", DisplayName = "right before it")]
    [DataRow(4, 4, 4, 4, "A", "01\n3k\nlA45\n789", DisplayName = "where it is")]
    [DataRow(4, 4, 1, 8, "A", "0Ak\nl89", DisplayName = "across it")]
    [DataRow(4, 4, 8, 9, "", "01\n3k\nl45\n79", DisplayName = "after it, in another line")]
    [DataRow(4, 7, 4, 4, "A", "01\n3Ak\nl789", DisplayName = "where the text it replaces starts")]
    [DataRow(4, 7, 7, 7, "A", "01\n3k\nlA789", DisplayName = "where the text it replaces ends")]
    [DataRow(4, 7, 5, 5, "A", null, DisplayName = "in the text it replaces")]
    [DataRow(4, 7, 1, 5, "A", null, DisplayName = "over some of the text it replaces")]
    [DataRow(4, 7, 0, 10, "", null, DisplayName = "over all of the text")]
    public void AnEditElsewhereDuringACompositionLeavesNoneOfItInTheDocument(int start, int end, int from, int to, string inserted, string? shown)
    {
        const string original = "01\n345\n789";
        string edited = original.Remove(from, to - from).Insert(from, inserted);
        foreach (string? accepted in new[] { "Z", null })
        {
            var document = new TextDocument(original);
            var editor = new TextEditor(document: document) { IsMultiline = true };
            var other = new TextEditor(document: document) { IsMultiline = true };
            editor.Select(start, end);
            editor.StartComposition();
            editor.UpdateComposition("k\nl", 3, 0);
            document.Replace(from, to, inserted);
            Assert.AreEqual((edited, edited, shown ?? edited), (document.Text, other.Text, editor.Text));
            Assert.AreEqual(shown is not null, editor.IsComposing);

            // The history stays open to the other editor, whose steps move the composition too.
            Assert.IsTrue(other.Undo());
            Assert.AreEqual(original, document.Text);
            Assert.IsTrue(other.Redo());
            Assert.AreEqual((edited, shown ?? edited), (document.Text, editor.Text));

            if (accepted is null || shown is null)
            {
                editor.EndComposition();
                Assert.AreEqual((edited, edited), (document.Text, editor.Text));
            }
            else
            {
                editor.Insert(accepted);
                Assert.AreEqual(shown.Replace("k\nl", accepted, StringComparison.Ordinal), document.Text);
                Assert.IsTrue(document.Undo());
                Assert.AreEqual(edited, document.Text, "the accepted text is one step");
            }

            Assert.IsTrue(document.Undo());
            Assert.AreEqual((original, false), (document.Text, document.CanUndo));
        }
    }

    [TestMethod]
    public void TheSameTextAreaRemountedCatchesUpWithTheDocument()
    {
        var document = new TextDocument(Lines(200));
        var shown = new Signal<bool>(true);
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(Show(() => shown.Value, () => area ??= TextArea(document).Height(100))));
        Frames(ui);
        TextEditorNode first = area;
        area.Select(document.Length, document.Length);
        shown.Value = false;
        Frames(ui);
        Assert.AreEqual(0, document.AttachedCount);
        document.Text = "short\ntext";
        shown.Value = true;
        Frames(ui);
        Assert.AreSame(first, area, "the same node came back");
        Assert.AreEqual(1, document.AttachedCount);
        Assert.AreEqual("short\ntext", area.Text);
        Assert.IsLessThanOrEqualTo(document.Length, area.Selection.Caret, "the caret is inside the new text");
        Assert.AreEqual(2, area.Editor.Layout.ParagraphCount, "laid out afresh");
        ui.Window.Click(area);
        Frames(ui);
        ui.Window.Type("!");
        Assert.AreEqual(11, document.Length);
    }

    [TestMethod]
    public void ABoundedTextAreaShapesOnlyWhatItShows()
    {
        var document = new TextDocument(Lines(100_000));
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200)));
        Frames(ui);
        TextLayout layout = area.Editor.Layout;
        Assert.IsTrue(layout.IsLazy);
        Assert.IsLessThan(200, ShapedCount(layout), "a screenful and its chunk, not the document");
        double height = layout.TotalHeight;
        Assert.IsGreaterThan(100_000 * 10.0, height, "the lines not shaped count at an estimate");

        ui.Window.Click(area);
        Frames(ui);
        ui.Window.KeyDown(NamedKey.End, KeyModifiers.Control);
        Frames(ui);
        Assert.AreEqual(document.Length, area.Selection.Caret);
        Assert.IsGreaterThan(height - 400, (double)area.ScrollOffset.Y, "the end is in view");
        Assert.IsLessThan(400, ShapedCount(layout), "the end's screenful shaped too, nothing between");
        ui.Window.Type("!");
        Frames(ui);
        Assert.IsTrue(document.GetLine(99_999).EndsWith('!'));
        ui.Window.KeyDown(NamedKey.ArrowUp);
        Assert.AreEqual(99_998, document.GetLineOf(area.Selection.Caret), "moving up a line at the end of a tall document lands on the line above");
    }

    [TestMethod]
    public void TheCaretRevealedInAWrappedLazyDocumentIsInView()
    {
        // Lines of varied length that wrap: their heights differ from the estimate once shaped.
        string text = string.Join('\n', Enumerable.Range(0, 3000).Select(i => "line " + i + " " + string.Join(' ', Enumerable.Repeat("word", i % 40))));
        var document = new TextDocument(text);
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200)), 300, 300);
        ui.Window.Click(area);
        Frames(ui);
        void AssertCaretInView(string what)
        {
            float y = area.CaretLayer.Position.Y;
            Assert.IsTrue(y >= -0.5f && y + area.CaretLayer.Size.Height <= area.Viewport.Size.Height + 0.5f, $"{what}: caret at {y} in a view of {area.Viewport.Size.Height}");
        }

        ui.Window.KeyDown(NamedKey.End, KeyModifiers.Control);
        Frames(ui);
        AssertCaretInView("the end");
        int middle = document.GetLineStart(1777) + 20;
        area.Select(middle, middle);
        Frames(ui);
        AssertCaretInView("a far selection");
        area.Select(document.GetLineStart(12), document.GetLineStart(12));
        Frames(ui);
        AssertCaretInView("back near the start");
    }

    [TestMethod]
    public void TypingIntoALargeDocumentAllocatesLittle()
    {
        var document = new TextDocument(Lines(100_000));
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200)));
        ui.Window.Click(area);
        Frames(ui);
        area.Select(document.GetLineStart(5) + 2, document.GetLineStart(5) + 2);
        Frames(ui);
        AllocationMeasurement typing = Allocations.Measure(20, _ =>
        {
            ui.Window.Type("x");
            Frames(ui, 1);
        });

        Assert.IsLessThan(2048, typing.Bytes / typing.Steps, $"bytes a keystroke ({typing}), against the whole document as a string for the string binding");

        ui.Window.Events.OnCompositionStart();
        AllocationMeasurement composing = Allocations.Measure(20, step =>
        {
            ui.Window.Events.OnCompositionUpdate(step % 2 == 0 ? "ni" : "nih", 2, 0);
            Frames(ui, 1);
        });

        Assert.IsLessThan(2048, composing.Bytes / composing.Steps, $"bytes a change of the composition ({composing})");
    }

    private static int ShapedCount(TextLayout layout)
    {
        int shaped = 0;
        for (int p = 0; p < layout.ParagraphCount; p++)
        {
            if (layout.IsShapedUnchecked(p))
                shaped++;
        }

        return shaped;
    }
}
