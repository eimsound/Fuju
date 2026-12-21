using Fuju.Editing;
using Fuju.Platform;
using Fuju.Tests.Fakes;
using Fuju.Typography;

namespace Fuju.Tests.Editing;

/// <summary>
/// A document with objects and the editors on it: what each occurrence keeps through edits, undo and input-method
/// composition, and that an edit is reported once, when everything is up to date.
/// </summary>
[TestClass]
public sealed class InlineDocumentTests
{
    private const string Object = "\uFFFC";

    private static InlineToken Token(object value, string name = "@Ada") => new(value, name);

    private static InlineFragment Fragment(params object[] parts) => new(Array.ConvertAll(parts, part =>
        part is InlineToken token ? InlineSegment.FromToken(token) : InlineSegment.FromText((string)part)));

    private static InlineDocument Document(params object[] parts)
    {
        var document = new InlineDocument();
        Assert.IsTrue(document.TryReset(Fragment(parts)));
        return document;
    }

    private static TextEditor Editor(InlineDocument document)
    {
        var editor = new TextEditor(document: document.Store) { IsMultiline = !document.IsSingleLine };
        editor.LayOut(new TestTextSystem(), new TextLayoutOptions(new FontId(1), 14));
        return editor;
    }

    private static string Content(InlineDocument document) => document.GetText(0, document.Length);

    [TestMethod]
    public void AFragmentRoundTripsThroughADocumentAndABarePlaceholderStaysText()
    {
        InlineToken token = Token(1);
        InlineDocument document = Document("a\r", "\nb" + Object, token, token, "c");
        Assert.AreEqual("a\nb" + Object + Object + Object + "c", Content(document));
        Assert.IsFalse(document.IsTokenAt(3), "a pasted U+FFFC is a character");
        Assert.IsTrue(document.IsTokenAt(4) && document.IsTokenAt(5));
        Assert.AreNotSame(document.Occurrences[0], document.Occurrences[1]);

        InlineFragment range = document.GetFragment(2, 5);
        Assert.AreEqual(3, range.Length);
        Assert.AreEqual("b" + Object, range.Segments[0].Text);
        Assert.AreSame(token, range.Segments[1].Token);
        Assert.AreEqual("a\nb" + Object + "@Ada@Adac", document.ToPlainText());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => document.GetFragment(2, 8));
    }

    [TestMethod]
    public void ReplacingAQueryIsOneStepReportedOnceWithEverythingUpToDate()
    {
        InlineDocument document = Document("hi @ali!");
        TextEditor editor = Editor(document), other = Editor(document);
        editor.Select(7, 3); // Backwards: undoing restores the direction.
        other.Select(8, 8);
        int version = document.Version;
        var seen = new List<(string, int, int, bool, int)>();
        editor.EditCompleted = Report;
        other.EditCompleted = Report;

        Assert.IsTrue(editor.TryReplace(3, 7, Fragment(Token(1), " ")));
        var after = ("hi " + Object + " !", 5, 6, true, version + 1);
        CollectionAssert.AreEqual(new[] { after, after }, seen, "each editor hears once, of the same state");

        Assert.IsTrue(editor.Undo());
        Assert.AreEqual("hi @ali!", Content(document));
        Assert.AreEqual((7, 3), (editor.Anchor, editor.Caret));
        Assert.IsTrue(editor.Redo());
        Assert.AreEqual((1, 5), (document.Occurrences.Count, editor.Caret));

        void Report() => seen.Add((Content(document), editor.Caret, other.Caret, editor.CanUndo, document.Version));
    }

    [TestMethod]
    public void AnOccurrenceKeepsItsIdentityWhereverItMovesAndWhenItComesBack()
    {
        InlineToken token = Token(1);
        InlineDocument document = Document(token, token);
        TextEditor editor = Editor(document);
        InlineOccurrence first = document.Occurrences[0], second = document.Occurrences[1];
        Assert.IsTrue(document.TryReplace(0, 0, Fragment("ab")));
        editor.Select(1, 1);
        Assert.IsTrue(editor.TryRemove(second));
        Assert.AreEqual((1, -1, 1), (editor.Caret, second.Index, document.Occurrences.Count));
        Assert.IsFalse(editor.TryRemove(second), "it is gone");
        Assert.IsTrue(document.Undo());
        Assert.AreSame(second, document.Occurrences[1]);
        Assert.AreEqual((2, 3), (first.Index, second.Index));

        editor.Select(2, 2);
        editor.Execute(TextCommand.Transpose, extend: false);
        Assert.AreEqual("a" + Object + "b" + Object, Content(document));
        Assert.AreSame(first, document.Occurrences[0], "a transposed object is the same one");
        editor.SelectAll();
        editor.Execute(TextCommand.UppercaseWord, extend: false);
        Assert.AreEqual("A" + Object + "B" + Object, Content(document));
        Assert.AreSame(first, document.Occurrences[0]);
        Assert.AreSame(second, document.Occurrences[1]);
    }

    [TestMethod]
    public void ReplacingAnObjectWithItsDoubleIsAChangeAndDeletingOneIsAStepOfItsOwn()
    {
        InlineDocument document = Document("a", Token(1), "bc");
        TextEditor editor = Editor(document);
        int version = document.Version;
        Assert.IsTrue(editor.TryReplace(1, 2, Fragment(Token(2))));
        Assert.AreNotEqual(version, document.Version);
        Assert.AreEqual(2, document.Occurrences[0].Token.Value);
        Assert.IsTrue(editor.Undo());
        Assert.AreEqual(1, document.Occurrences[0].Token.Value);

        editor.Select(3, 3);
        editor.Execute(TextCommand.DeleteBackward, extend: false);
        editor.Execute(TextCommand.DeleteBackward, extend: false);
        editor.Execute(TextCommand.DeleteBackward, extend: false);
        Assert.AreEqual("c", Content(document));
        editor.Undo();
        Assert.AreEqual("ac", Content(document));
        editor.Undo();
        Assert.AreEqual("a" + Object + "c", Content(document));
        editor.Undo();
        Assert.AreEqual("a" + Object + "bc", Content(document));
    }

    [TestMethod]
    public void ACompositionOverObjectsGivesThemBackOrIsOneStep()
    {
        InlineDocument document = Document("a", Token(1), "b", Token(2), "c");
        TextEditor editor = Editor(document);
        InlineOccurrence[] before = [.. document.Occurrences];
        editor.Select(4, 1);

        editor.UpdateComposition("ni", 2, 0);
        Assert.AreEqual("anic", Content(document));
        Assert.IsTrue(document.IsComposing);
        Assert.IsFalse(document.CanUndo || document.TryReset() || editor.TryReplace(0, 0, Fragment("x")));
        editor.EndComposition();
        Assert.AreEqual((4, 1), (editor.Anchor, editor.Caret));
        CollectionAssert.AreEqual(before, document.Occurrences.ToArray());
        Assert.IsFalse(document.CanUndo, "a cancelled composition is no step");

        editor.UpdateComposition("ni", 2, 0);
        editor.Insert("\u4F60");
        Assert.AreEqual("a\u4F60c", Content(document));
        Assert.IsTrue(editor.Undo());
        Assert.AreEqual((4, 1), (editor.Anchor, editor.Caret));
        CollectionAssert.AreEqual(before, document.Occurrences.ToArray());
        Assert.IsFalse(document.CanUndo);
    }

    [TestMethod]
    [DataRow("xyz")]
    [DataRow("")]
    public void EditsOnBothSidesOfAnotherEditorsCompositionUndoOnceItEnds(string composed)
    {
        InlineDocument document = Document("ab", Token(1), Token(2), "cd");
        TextEditor composing = Editor(document), other = Editor(document);
        InlineOccurrence[] before = [.. document.Occurrences];
        composing.Select(4, 2);
        composing.UpdateComposition(composed, composed.Length, 0);
        int start = composing.CompositionStart, end = start + composing.CompositionLength;

        int version = document.Version;
        Assert.IsFalse(document.TryReplace(start, start, Fragment("!")));
        Assert.IsFalse(document.TryReplace(start - 1, end + 1, Fragment("!")));
        other.StartComposition();
        Assert.IsFalse(other.IsComposing, "one composition at a time");
        Assert.AreEqual(version, document.Version, "a refused edit changes nothing");

        Assert.IsTrue(other.TryReplace(end + 1, end + 2, Fragment("END")));
        Assert.IsTrue(other.TryReplace(0, 1, Fragment(Token(3), "--")));
        composing.EndComposition();
        Assert.AreEqual(Object + "--b" + Object + Object + "cEND", Content(document));
        Assert.AreEqual((6, 4), (composing.Anchor, composing.Caret), "the selection to restore moved with the text");

        Assert.IsTrue(document.Undo());
        Assert.AreEqual("ab" + Object + Object + "cEND", Content(document));
        Assert.IsTrue(document.Undo());
        Assert.AreEqual("ab" + Object + Object + "cd", Content(document));
        CollectionAssert.AreEqual(before, document.Occurrences.ToArray());
        document.Redo();
        document.Redo();
        Assert.AreEqual(Object + "--b" + Object + Object + "cEND", Content(document));
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(false, false, true)]
    [DataRow(false, true, false)]
    [DataRow(false, true, true)]
    [DataRow(true, false, false)]
    [DataRow(true, false, true)]
    [DataRow(true, true, false)]
    [DataRow(true, true, true)]
    public void AnEditThatMeetsAnEmptyCompositionUndoesOnItsOwnSide(bool after, bool fromCode, bool commit)
    {
        InlineDocument document = Document("abXYZcd");
        TextEditor composing = Editor(document), other = Editor(document);
        composing.Select(2, 5);
        composing.StartComposition();
        Assert.AreEqual("abcd", Content(document));
        (int start, int end) = after ? (2, 4) : (0, 2);
        other.Select(end, start);
        Assert.IsTrue(fromCode ? document.TryReplace(start, end, InlineFragment.Empty) : other.TryReplace(start, end, InlineFragment.Empty));

        string middle = commit ? "Q" : "XYZ";
        if (commit)
            composing.Insert(middle);
        else
            composing.EndComposition();
        string edited = after ? "ab" + middle : middle + "cd";
        Assert.AreEqual(edited, Content(document));

        if (commit)
            Assert.IsTrue(composing.Undo());
        Assert.IsTrue(other.Undo());
        Assert.AreEqual("abXYZcd", Content(document));
        if (!fromCode)
            Assert.AreEqual(after ? (7, 5) : (2, 0), (other.Anchor, other.Caret), "the selection the edit was made with");
        Assert.IsFalse(document.CanUndo);

        Assert.IsTrue(other.Redo());
        Assert.AreEqual(after ? "abXYZ" : "XYZcd", Content(document));
        Assert.AreEqual(after ? 5 : 0, other.Caret);
        if (commit)
            Assert.IsTrue(composing.Redo());
        Assert.AreEqual(edited, Content(document));
    }

    [TestMethod]
    public void AcceptingTheVeryTextComposedOverKeepsItsObjects()
    {
        InlineDocument document = Document("a", Token(1), Object, Token(2), "b");
        TextEditor editor = Editor(document);
        InlineOccurrence[] before = [.. document.Occurrences];
        string region = document.GetText(1, 4);

        // As Android's setComposingRegion and finishComposingText do.
        Compose(region);
        editor.Insert(region);
        AssertKept(4);
        Compose(region);
        editor.SelectFromInputMethod(0, 0); // Commits what is composed as it stands.
        AssertKept(0);

        // Focus or the text box goes in the middle.
        Compose(region);
        editor.EndComposition();
        AssertKept(4);
        Compose(region);
        editor.Detach();
        AssertKept(4);
        editor.Reattach(document.Version);

        Compose(region);
        editor.Insert(region + "!");
        Assert.AreEqual("a" + region + "!b", Content(document));
        Assert.AreEqual(0, document.Occurrences.Count, "other text does not say which objects it holds");
        Assert.IsTrue(editor.Undo());
        AssertKept(4);

        void Compose(string text)
        {
            editor.SelectFromInputMethod(1, 4);
            editor.StartComposition();
            editor.UpdateComposition(text, text.Length, 0);
        }

        void AssertKept(int caret)
        {
            CollectionAssert.AreEqual(before, document.Occurrences.ToArray());
            Assert.AreEqual((caret, false, false), (editor.Caret, document.IsComposing, document.CanUndo));
        }
    }

    [TestMethod]
    public void ThePlainTextIsBuiltOnceAfterEachChange()
    {
        InlineDocument document = Document("a", Token(1, "@Ada"));
        TextEditor editor = Editor(document);
        string text = document.ToPlainText();
        editor.Select(1, 1);
        Assert.AreSame(text, document.ToPlainText(), "moving the caret builds nothing");
        document.TryReplace(1, 2, Fragment(Token(2, "@Bob")));
        Assert.AreEqual("a@Bob", document.ToPlainText(), "the same characters, another object");
        document.TryReplace(1, 2, InlineFragment.Empty);
        Assert.AreEqual("a", document.ToPlainText());
        document.Undo();
        Assert.AreEqual("a@Bob", document.ToPlainText());
    }

    [TestMethod]
    public void ASingleLineTakesNoLineBreakFromAnyEntry()
    {
        var document = new InlineDocument(singleLine: true);
        InlineFragment lines = Fragment("a\n", Token(1), "b\r\nc\n");
        document.TryReset(lines);
        Assert.AreEqual("a" + Object + "bc", Content(document));
        document.TryReplace(0, document.Length, lines);
        Assert.AreEqual("a" + Object + "bc", Content(document));
        TextEditor editor = Editor(document);
        Assert.IsTrue(editor.TryReplace(0, document.Length, lines, paste: true));
        Assert.AreEqual("a " + Object + "b c", Content(document));
        Assert.IsTrue(document.IsTokenAt(2));
        editor.UpdateComposition("x\ny", 3, 0);
        editor.Insert("x\ny");
        Assert.AreEqual("a " + Object + "b cx y", Content(document));
    }

    [TestMethod]
    public void AFragmentThatDoesNotFitOrAReadOnlyEditorChangesNothing()
    {
        InlineDocument document = Document("ab");
        TextEditor editor = Editor(document);
        editor.MaxLength = 3;
        editor.Select(1, 0);
        Assert.IsFalse(editor.TryReplace(2, 2, Fragment(Token(1), " ")));
        editor.IsReadOnly = true;
        Assert.IsFalse(editor.TryReplace(2, 2, Fragment(Token(1))));
        Assert.AreEqual(("ab", 1, 0, false), (Content(document), editor.Anchor, editor.Caret, document.CanUndo));
        editor.IsReadOnly = false;
        Assert.IsTrue(editor.TryReplace(2, 2, Fragment(Token(1))), "an object counts one, whatever its name's length");
    }

    [TestMethod]
    public void AKilledObjectIsYankedAsItsAlternativeText()
    {
        InlineDocument document = Document("a", Token(1), "b");
        TextEditor editor = Editor(document);
        editor.Select(0, 0);
        editor.Execute(TextCommand.DeleteToParagraphEnd, extend: false);
        editor.Execute(TextCommand.Yank, extend: false);
        Assert.AreEqual("a@Adab", Content(document));
    }
}
