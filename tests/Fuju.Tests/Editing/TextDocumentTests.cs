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
    public void AChangeFromCodeMovesTheCaretAndIsOneStepOfTheSharedHistory()
    {
        var document = new TextDocument("hello world");
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(area = TextArea(document).Height(200)));
        ui.Window.Click(area);
        Frames(ui);
        area.Select(6, 6);
        document.Insert(0, ">> ");
        Assert.AreEqual((9, 9), area.Selection, "the caret moved with the text");
        ui.Window.Type("big ");
        Assert.AreEqual(">> hello big world", document.Text);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual(">> hello world", document.Text);
        ui.Window.KeyDown('z', KeyModifiers.Control);
        Assert.AreEqual("hello world", document.Text, "the edit from code is in the same history");
        Assert.IsFalse(document.CanUndo);
        Assert.IsTrue(document.Redo());
        Assert.AreEqual(">> hello world", document.Text);
        document.Text = "reset";
        Assert.IsFalse(document.CanUndo, "setting the text clears the history");
        Assert.AreEqual((5, 5), area.Selection);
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
    public void ATextAreaOutOfTheTreeCatchesUpWhenItComesBack()
    {
        var document = new TextDocument(Lines(10));
        var shown = new Signal<bool>(true);
        TextEditorNode area = null!;
        using Harness ui = Harness.Open(() => Column(Show(() => shown.Value, () => area = TextArea(document).Height(100))));
        Frames(ui);
        TextEditorNode before = area;
        shown.Value = false;
        Frames(ui);
        Assert.AreEqual(0, document.AttachedCount, "the document does not hold the removed area");
        document.Replace(0, document.Length, "new\ntext");
        shown.Value = true;
        Frames(ui);
        Assert.AreEqual("new\ntext", area.Text);
        Assert.AreEqual(1, document.AttachedCount);
        Assert.AreNotSame(before, area);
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
        for (int i = 0; i < 20; i++)
        {
            ui.Window.Type("x");
            Frames(ui, 1);
        }

        long best = long.MaxValue;
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++)
            {
                ui.Window.Type("x");
                Frames(ui, 1);
            }

            best = Math.Min(best, (GC.GetAllocatedBytesForCurrentThread() - before) / 20);
        }

        Assert.IsLessThan(2048, best, $"bytes a keystroke ({best}), against the whole document as a string for the string binding");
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
