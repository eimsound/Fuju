using Fuju.Editing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using Fuju.Platform;

namespace Fuju.Tests.Editing;

/// <summary>
/// The editing core on its own, with the fake text system (7 px per character, 14 px lines): the document, caret and
/// selection movement, deletion, undo, limits, passwords and input-method composition.
/// </summary>
[TestClass]
public sealed class TextEditorTests
{
    private const float Advance = 7;
    private const string Hebrew = "\u05D0\u05D1\u05D2";

    private static TextEditor Editor(string text = "", bool multiline = false, bool mac = false, float width = float.PositiveInfinity, bool password = false)
    {
        var editor = new TextEditor(password)
        {
            IsMultiline = multiline,
            KeyBindings = mac ? EditingKeyBindings.Mac : EditingKeyBindings.Windows,
        };
        editor.LayOut(new TestTextSystem(), new TextLayoutParams
        {
            DefaultFont = new FontId(1),
            DefaultSize = 14,
            Lines = new LineOptions
            {
                MaxWidth = width,
                Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Breaker = UnicodeTextBreaker.Instance,
                LineHeight = float.NaN,
                TabWidth = float.NaN,
            },
        });
        editor.SetText(text);
        editor.EnsureLayout();
        return editor;
    }

    private static void Run(TextEditor editor, TextCommand command, bool extend = false) => editor.Execute(command, extend, 100);

    // ---- Document ----

    [TestMethod]
    public void TheDocumentNormalisesLineBreaksAndTracksParagraphs()
    {
        var document = new ParagraphBuffer();
        document.SetText("one\r\ntwo\rthree\nfour");
        Assert.AreEqual("one\ntwo\nthree\nfour", document.ToString());
        Assert.AreEqual(4, document.ParagraphCount);
        Assert.AreEqual(8, document.ParagraphStart(2));
        Assert.AreEqual(2, document.ParagraphOf(10));

        document.Replace(2, 9, "X\nY", out int first, out int removed, out int inserted);
        Assert.AreEqual("onX\nYhree\nfour", document.ToString());
        Assert.AreEqual((0, 3, 2), (first, removed, inserted));
        Assert.AreEqual(3, document.ParagraphCount);
        Assert.AreEqual(10, document.ParagraphStart(2));
        Assert.AreEqual("Yhree", document.GetText(4, 9));
    }

    [TestMethod]
    public void TypingInOneParagraphOfManyTouchesOnlyIt()
    {
        var document = new ParagraphBuffer();
        document.SetText(string.Join('\n', Enumerable.Range(0, 10_000).Select(i => "line " + i)));
        int at = document.ParagraphStart(5000) + 2;
        document.Replace(at, at, "x", out int first, out int removed, out int inserted);
        Assert.AreEqual((5000, 1, 1), (first, removed, inserted));
        Assert.AreEqual("lixne 5000", document.ParagraphText(5000).ToString());
        Assert.AreEqual(document.ParagraphStart(5001), document.ParagraphStart(5000) + 11);
    }

    // ---- Typing, deleting, undo ----

    [TestMethod]
    public void TypingReplacesTheSelectionAndMovesTheCaret()
    {
        TextEditor editor = Editor("hello world");
        editor.Select(0, 5);
        editor.Insert("goodbye");
        Assert.AreEqual("goodbye world", editor.Text);
        Assert.AreEqual(7, editor.Caret);
        Assert.IsFalse(editor.HasSelection);
    }

    [TestMethod]
    public void BackspaceDeletesAWholeGraphemeCluster()
    {
        string family = "\U0001F468\u200D\U0001F469\u200D\U0001F467"; // One cluster of 8 code units.
        TextEditor editor = Editor("a" + family + "e\u0301");
        Run(editor, TextCommand.DeleteBackward);
        Assert.AreEqual("a" + family, editor.Text, "e and its combining accent go together");
        Run(editor, TextCommand.DeleteBackward);
        Assert.AreEqual("a", editor.Text);
    }

    [TestMethod]
    public void TypingCoalescesIntoWordsForUndo()
    {
        TextEditor editor = Editor();
        foreach (char c in "hello world")
            editor.Insert(c.ToString());
        Assert.IsTrue(editor.Undo());
        Assert.AreEqual("hello", editor.Text, "the second word is one step");
        Assert.IsTrue(editor.Undo());
        Assert.AreEqual("", editor.Text);
        Assert.IsTrue(editor.Redo());
        Assert.IsTrue(editor.Redo());
        Assert.AreEqual("hello world", editor.Text);
        Assert.AreEqual(11, editor.Caret);
    }

    [TestMethod]
    public void MovingTheCaretEndsATypingStep()
    {
        TextEditor editor = Editor();
        editor.Insert("a");
        editor.Insert("b");
        Run(editor, TextCommand.MoveLeft);
        editor.Insert("c");
        Assert.AreEqual("acb", editor.Text);
        editor.Undo();
        Assert.AreEqual("ab", editor.Text);
        Assert.AreEqual(1, editor.Caret, "the caret returns to where the step began");
    }

    [TestMethod]
    public void BackspacesCoalesceAndUndoRestoresTheText()
    {
        TextEditor editor = Editor("abcdef");
        for (int i = 0; i < 3; i++)
            Run(editor, TextCommand.DeleteBackward);
        Assert.AreEqual("abc", editor.Text);
        editor.Undo();
        Assert.AreEqual("abcdef", editor.Text);
        Assert.AreEqual(6, editor.Caret);
    }

    [TestMethod]
    public void SettingTheTextClearsTheHistory()
    {
        TextEditor editor = Editor();
        editor.Insert("x");
        editor.SetText("from outside");
        Assert.IsFalse(editor.CanUndo);
        Assert.AreEqual(12, editor.Caret);
    }

    [TestMethod]
    public void TheMaximumLengthStopsTypingAndCutsPastesAtWholeCharacters()
    {
        TextEditor editor = Editor();
        editor.MaxLength = 4;
        editor.Insert("ab");
        editor.Insert("c\U0001F600"); // c fits, the emoji (two code units) does not.
        Assert.AreEqual("abc", editor.Text);
        Assert.IsFalse(editor.Insert("d\u0301"));
        editor.Insert("d");
        Assert.AreEqual("abcd", editor.Text);
        Assert.IsFalse(editor.Insert("e"));
    }

    [TestMethod]
    public void ReadOnlyTextCanBeSelectedButNotChanged()
    {
        TextEditor editor = Editor("fixed");
        editor.IsReadOnly = true;
        Assert.IsFalse(editor.Insert("x"));
        Run(editor, TextCommand.DeleteBackward);
        Run(editor, TextCommand.SelectAll);
        Assert.AreEqual("fixed", editor.Text);
        Assert.AreEqual("fixed", editor.SelectedText);
    }

    [TestMethod]
    public void ASingleLineEditorTurnsPastedLineBreaksIntoSpaces()
    {
        TextEditor editor = Editor();
        editor.Insert("first\nsecond\r\nthird\tcolumn\r\n\n", EditKind.Other);
        Assert.AreEqual("first second third\tcolumn", editor.Text, "trailing breaks dropped, CR LF one space, tabs kept");
        editor.Insert("\r", EditKind.Typing);
        Assert.AreEqual("first second third\tcolumn", editor.Text, "a typed Enter that arrives as text inserts nothing");
        editor.SetText("set\nfrom code");
        Assert.AreEqual("setfrom code", editor.Text, "text set from code drops its line breaks, as Chromium's SanitizeValue does");
        Assert.IsFalse(editor.Execute(TextCommand.InsertLineBreak, false));
        TextEditor multi = Editor(multiline: true);
        multi.Insert("first\r\nsecond", EditKind.Other);
        Assert.AreEqual("first\nsecond", multi.Text);
    }

    [TestMethod]
    public void APasswordNeverReachesTheKillBuffer()
    {
        TextEditor password = Editor("secret", password: true);
        password.Select(6, 6);
        Run(password, TextCommand.DeleteToParagraphStart);
        Assert.AreEqual("", password.Text);
        Assert.AreNotEqual("secret", TextEditor.KillBuffer);
        TextEditor field = Editor("ab");
        field.Select(1, 1);
        Run(field, TextCommand.DeleteToLineEnd);
        Assert.AreEqual("b", TextEditor.KillBuffer, "an ordinary field's kill does reach it");
        field.Select(0, 0);
        Run(field, TextCommand.Yank);
        Assert.AreEqual("ba", field.Text);
    }

    // ---- Movement ----

    [TestMethod]
    public void WordMovementFollowsEachPlatform()
    {
        TextEditor windows = Editor("one two  three");
        windows.Select(0, 0);
        Run(windows, TextCommand.MoveWordRight);
        Assert.AreEqual(4, windows.Caret, "Windows: the start of the next word");
        Run(windows, TextCommand.MoveWordRight);
        Assert.AreEqual(9, windows.Caret);
        Run(windows, TextCommand.MoveWordLeft);
        Assert.AreEqual(4, windows.Caret);

        TextEditor mac = Editor("one two  three", mac: true);
        mac.Select(0, 0);
        Run(mac, TextCommand.MoveWordEndRight);
        Assert.AreEqual(3, mac.Caret, "macOS: the end of the word");
        Run(mac, TextCommand.MoveWordEndRight);
        Assert.AreEqual(7, mac.Caret);
        Run(mac, TextCommand.MoveWordStartLeft);
        Assert.AreEqual(4, mac.Caret);
    }

    [TestMethod]
    public void WordsOfIdeographsKanaAndPunctuationAreSeparate()
    {
        // Kanji, then hiragana, then a full stop.
        TextEditor editor = Editor("\u65E5\u672C\u306E\u3002");
        editor.Select(0, 0);
        Run(editor, TextCommand.MoveWordRight);
        Assert.AreEqual(2, editor.Caret);
        Run(editor, TextCommand.MoveWordRight);
        Assert.AreEqual(3, editor.Caret);
    }

    [TestMethod]
    public void ShiftExtendsAndAnArrowCollapsesTheSelection()
    {
        TextEditor editor = Editor("abcdef");
        editor.Select(2, 2);
        Run(editor, TextCommand.MoveRight, extend: true);
        Run(editor, TextCommand.MoveRight, extend: true);
        Assert.AreEqual((2, 4), (editor.SelectionStart, editor.SelectionEnd));
        Run(editor, TextCommand.MoveLeft);
        Assert.AreEqual(2, editor.Caret, "Left collapses to the selection's left end");
        Assert.IsFalse(editor.HasSelection);
    }

    [TestMethod]
    public void ArrowsMoveVisuallyInRightToLeftText()
    {
        TextEditor editor = Editor(Hebrew);
        editor.Select(0, 0);
        Run(editor, TextCommand.MoveLeft);
        Assert.AreEqual(1, editor.Caret, "Left moves forward in a right-to-left paragraph");
        Run(editor, TextCommand.MoveRight);
        Assert.AreEqual(0, editor.Caret);
    }

    [TestMethod]
    public void ArrowsCrossADirectionBoundaryByPosition()
    {
        // ab, then Hebrew drawn reversed: the caret moving right from after "b" enters the Hebrew run at its visual left,
        // which is its logical end.
        TextEditor editor = Editor("ab" + Hebrew + "cd");
        editor.Select(2, 2);
        float before = editor.Layout.CaretRect(editor.Caret, false).X;
        Run(editor, TextCommand.MoveRight);
        float after = editor.Layout.CaretRect(editor.Caret, editor.IsUpstream).X;
        Assert.IsGreaterThan(before, after, "the caret moved right on screen");
    }

    [TestMethod]
    public void HomeAndEndGoToTheVisualLineInWrappedText()
    {
        TextEditor editor = Editor("aaa bbb ccc", multiline: true, width: 8 * Advance);
        Assert.AreEqual(2, editor.Layout.LineCount);
        editor.Select(1, 1);
        Run(editor, TextCommand.MoveLineEnd);
        Assert.AreEqual(8, editor.Caret);
        Assert.IsTrue(editor.IsUpstream, "the caret shows at the end of the first line");
        Run(editor, TextCommand.MoveLineStart);
        Assert.AreEqual(0, editor.Caret);
    }

    [TestMethod]
    public void UpAndDownKeepTheirColumn()
    {
        TextEditor editor = Editor("abcdef\nab\nabcdef", multiline: true);
        editor.Select(5, 5);
        Run(editor, TextCommand.MoveDown);
        Assert.AreEqual(9, editor.Caret, "the short line's end");
        Run(editor, TextCommand.MoveDown);
        Assert.AreEqual(15, editor.Caret, "back to the fifth column");
        Run(editor, TextCommand.MoveUp);
        Run(editor, TextCommand.MoveUp);
        Assert.AreEqual(5, editor.Caret);
    }

    [TestMethod]
    public void UpOnTheFirstLineDiffersByPlatform()
    {
        TextEditor windows = Editor("abc");
        windows.Select(2, 2);
        Run(windows, TextCommand.MoveUp);
        Assert.AreEqual(2, windows.Caret, "Windows stays");
        TextEditor mac = Editor("abc", mac: true);
        mac.Select(2, 2);
        Run(mac, TextCommand.MoveUp);
        Assert.AreEqual(0, mac.Caret, "macOS goes to the start");
    }

    [TestMethod]
    public void WordDeletionAndMacKillToTheParagraphEnd()
    {
        TextEditor editor = Editor("one two three");
        Run(editor, TextCommand.DeleteWordBackward);
        Assert.AreEqual("one two ", editor.Text);
        editor.Select(0, 0);
        Run(editor, TextCommand.DeleteWordForward);
        Assert.AreEqual("two ", editor.Text);
        TextEditor mac = Editor("abc\ndef", multiline: true, mac: true);
        mac.Select(1, 1);
        Run(mac, TextCommand.DeleteToParagraphEnd);
        Assert.AreEqual("a\ndef", mac.Text);
        Run(mac, TextCommand.DeleteToParagraphEnd);
        Assert.AreEqual("adef", mac.Text, "at the end it removes the line break");
    }

    [TestMethod]
    public void HitTestingSnapsToGraphemeBoundaries()
    {
        // e and its accent are one grapheme, 14 px wide here: the caret goes to its nearer edge, never between them.
        TextEditor editor = Editor("ae\u0301b");
        Assert.AreEqual(1, editor.HitTest(new Point(Advance * 1.9f, 5), out _), "the left half: before e");
        Assert.AreEqual(3, editor.HitTest(new Point(Advance * 2.1f, 5), out _), "the right half: after the accent");
    }

    [TestMethod]
    public void PasswordsMoveAsOneWordAndShowBullets()
    {
        TextEditor editor = Editor("secret pass", password: true);
        Assert.AreEqual("\u25CF\u25CF\u25CF", editor.Display.ParagraphText(0)[..3].ToString());
        Run(editor, TextCommand.MoveWordLeft);
        Assert.AreEqual(0, editor.Caret);
        (int start, int end) = editor.WordAt(3);
        Assert.AreEqual((0, 11), (start, end));
    }

    [TestMethod]
    public void TheKeyTablesMapEachPlatformsKeys()
    {
        static TextCommand Match(EditingKeyBindings keys, Fuju.Key key, Fuju.KeyModifiers modifiers) =>
            keys.TryMatch(new Fuju.Platform.KeyEvent(Fuju.Platform.KeyEventKind.Down, default, key, modifiers), out EditBinding b) ? b.Command : TextCommand.None;

        var ctrl = Fuju.KeyModifiers.Control;
        var cmd = Fuju.KeyModifiers.Meta;
        var alt = Fuju.KeyModifiers.Alt;
        Assert.AreEqual(TextCommand.MoveWordRight, Match(EditingKeyBindings.Windows, Fuju.NamedKey.ArrowRight, ctrl));
        Assert.AreEqual(TextCommand.Redo, Match(EditingKeyBindings.Windows, 'y', ctrl));
        Assert.AreEqual(TextCommand.MoveLineEnd, Match(EditingKeyBindings.Mac, Fuju.NamedKey.ArrowRight, cmd));
        Assert.AreEqual(TextCommand.MoveWordEndRight, Match(EditingKeyBindings.Mac, Fuju.NamedKey.ArrowRight, alt));
        Assert.AreEqual(TextCommand.MoveParagraphStart, Match(EditingKeyBindings.Mac, 'a', ctrl));
        Assert.AreEqual(TextCommand.Redo, Match(EditingKeyBindings.Mac, 'Z', cmd | Fuju.KeyModifiers.Shift));
        Assert.AreEqual(TextCommand.None, Match(EditingKeyBindings.Mac, 'y', ctrl));
        Assert.AreSame(EditingKeyBindings.Mac, EditingKeyBindings.For(cmd));
        Assert.AreSame(EditingKeyBindings.Windows, EditingKeyBindings.For(ctrl));
    }

    // ---- Composition ----

    [TestMethod]
    public void APinyinCompositionCommitsAsOneUndoStep()
    {
        TextEditor editor = Editor("I say ");
        editor.StartComposition();
        foreach (string reading in new[] { "n", "ni", "ni h", "ni ha", "ni hao" })
        {
            editor.UpdateComposition(reading, reading.Length, 0);
            Assert.AreEqual("I say " + reading, editor.Text);
            Assert.AreEqual(6 + reading.Length, editor.Caret);
        }

        Assert.IsFalse(editor.CanUndo, "the composition is not in the history");
        editor.Insert("\u4F60\u597D"); // Ni hao, accepted.
        editor.EndComposition();
        Assert.IsFalse(editor.IsComposing);
        Assert.AreEqual("I say \u4F60\u597D", editor.Text);
        Assert.AreEqual(8, editor.Caret);
        editor.Undo();
        Assert.AreEqual("I say ", editor.Text);
    }

    [TestMethod]
    public void AJapaneseConversionMarksItsTargetClause()
    {
        TextEditor editor = Editor();
        editor.StartComposition();
        editor.UpdateComposition("\u304B", 1, 0);                 // ka
        editor.UpdateComposition("\u304B\u306A", 2, 0);           // kana
        editor.UpdateComposition("\u304B\u306A\u3092", 3, 0);     // kana wo
        editor.UpdateComposition("\u4EEE\u540D\u3092", 0, 2);     // converted: the first clause is the target
        Assert.AreEqual(0, editor.CompositionTargetStart);
        Assert.AreEqual(2, editor.CompositionTargetLength);
        Assert.AreEqual(3, editor.CompositionLength);
        editor.UpdateComposition("\u4EEE\u540D\u3092", 2, 1);     // the target moves to the second clause
        Assert.AreEqual(2, editor.CompositionTargetStart);
        editor.Insert("\u4EEE\u540D\u3092");
        editor.EndComposition();
        Assert.AreEqual("\u4EEE\u540D\u3092", editor.Text);
    }

    [TestMethod]
    public void ACancelledCompositionRestoresTheSelectionItReplaced()
    {
        TextEditor editor = Editor("keep this");
        editor.Select(5, 9);
        editor.StartComposition();
        editor.UpdateComposition("\u3042", 1, 0);
        Assert.AreEqual("keep \u3042", editor.Text);
        editor.EndComposition();
        Assert.AreEqual("keep this", editor.Text);
        Assert.AreEqual((5, 9), (editor.SelectionStart, editor.SelectionEnd));
    }

    [TestMethod]
    public void ACommittedCompositionUndoesBackToTheReplacedSelection()
    {
        TextEditor editor = Editor("old word");
        editor.Select(4, 8);
        editor.StartComposition();
        editor.UpdateComposition("\u65B0", 1, 0);
        editor.Insert("\u65B0");
        editor.EndComposition();
        Assert.AreEqual("old \u65B0", editor.Text);
        editor.Undo();
        Assert.AreEqual("old word", editor.Text);
    }

    [TestMethod]
    public void TheMaximumLengthAppliesToTheAcceptedText()
    {
        TextEditor editor = Editor("ab");
        editor.MaxLength = 3;
        editor.StartComposition();
        editor.UpdateComposition("\u4F60\u597D", 2, 0);
        editor.Insert("\u4F60\u597D");
        editor.EndComposition();
        Assert.AreEqual("ab\u4F60", editor.Text);
    }

    [TestMethod]
    public void CommandsWaitWhileComposing()
    {
        TextEditor editor = Editor("abc");
        editor.StartComposition();
        editor.UpdateComposition("x", 1, 0);
        Assert.IsFalse(editor.Execute(TextCommand.DeleteBackward, false));
        Assert.IsFalse(editor.CanUndo);
    }
}
