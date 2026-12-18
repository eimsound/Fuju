using Fuju.Editing;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using Fuju.Typography.Unicode;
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
            Convention = mac ? TextEditingConvention.Mac : TextEditingConvention.Windows,
        };
        editor.LayOut(new TestTextSystem(), new TextLayoutOptions(new FontId(1), 14)
        {
            MaxWidth = width,
            Wrapping = float.IsFinite(width) ? TextWrapping.Wrap : TextWrapping.NoWrap,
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

    // ---- Typing, deleting, undo ----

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
    public void WordBoundariesFallBetweenGraphemeClusters()
    {
        const string family = "\U0001F468\u200D\U0001F469\u200D\U0001F467";
        string[] texts =
        [
            "\U0001F44D b", family + " b", "\U0001F1EF\U0001F1F5\U0001F1EB\U0001F1F7 b", "\U0001F44D\U0001F3FD b",
            "\u2764\uFE0F b", "#\uFE0F\u20E3 b", "\U0001D400\U0001D401 c", "\U00020000\U00020001 a", "e\u0301x y",
            "!\u0301 a", "a!!! b", "(\u201Ca\u201D)\U0001F44D!", " \u0301a", "a" + family + "b", "\u8FBB\U000E0100 a",
        ];
        foreach (string text in texts)
        {
            TextEditor editor = Editor(text);
            ParagraphBuffer source = editor.Document;
            for (int i = 0; i <= text.Length; i++)
            {
                AssertBoundary(text, TextBoundaries.NextWordStart(source, editor.Breaker, i), "next word start", i);
                AssertBoundary(text, TextBoundaries.NextWordEnd(source, editor.Breaker, i), "next word end", i);
                AssertBoundary(text, TextBoundaries.PreviousWordStart(source, editor.Breaker, i), "previous word start", i);
                (int start, int end) = editor.WordAt(i);
                AssertBoundary(text, start, "word start", i);
                AssertBoundary(text, end, "word end", i);
            }

            for (int i = 0; i <= text.Length; i = i < text.Length ? GraphemeClusters.Next(text, i) : i + 1)
            {
                foreach (TextCommand command in new[] { TextCommand.DeleteWordForward, TextCommand.DeleteWordBackward })
                {
                    TextEditor deleting = Editor(text);
                    deleting.Select(i, i);
                    Run(deleting, command);
                    Assert.IsTrue(IsWellFormed(deleting.Text), $"{command} at {i} of \"{text}\" leaves no lone surrogate");
                }

                // What a screen reader is told starts a word is where the caret's word movement stops.
                if (i > 0 && i < text.Length)
                    Assert.AreEqual(TextBoundaries.NextWordStart(source, editor.Breaker, GraphemeClusters.Previous(text, i)) == i,
                        TextBoundaries.IsWordStart(source, editor.Breaker, i), $"a word start at {i} of \"{text}\"");
            }
        }

        // Punctuation next to itself is one step and one deletion, and a double click still takes one mark.
        TextEditor marks = Editor("hello!!! foo");
        marks.Select(0, 0);
        Run(marks, TextCommand.MoveWordRight);
        Assert.AreEqual(5, marks.Caret);
        Run(marks, TextCommand.MoveWordRight);
        Assert.AreEqual(9, marks.Caret);
        Assert.AreEqual((6, 7), marks.WordAt(6));
        marks.Select(8, 8);
        Run(marks, TextCommand.DeleteWordBackward);
        Assert.AreEqual("hello foo", marks.Text);

        // A symbol or an emoji is a word of its own; the word after it starts past the space.
        TextEditor thumbs = Editor("\U0001F44D b");
        thumbs.Select(0, 0);
        Run(thumbs, TextCommand.MoveWordRight);
        Assert.AreEqual(3, thumbs.Caret);
        Assert.AreEqual((0, 2), thumbs.WordAt(0));
        Run(thumbs, TextCommand.MoveWordLeft);
        Assert.AreEqual(0, thumbs.Caret);
        Run(thumbs, TextCommand.DeleteWordForward);
        Assert.AreEqual("b", thumbs.Text);

        TextEditor flags = Editor("\U0001F1EF\U0001F1F5\U0001F1EB\U0001F1F7");
        flags.Select(8, 8);
        Run(flags, TextCommand.DeleteWordBackward);
        Assert.AreEqual("\U0001F1EF\U0001F1F5", flags.Text, "a flag is one word, and only one");

        Assert.AreEqual((0, 4), Editor("\U0001D400\U0001D401 c").WordAt(1), "letters outside the BMP are one word");

        // A selectable text keeps CR LF: a word step over it takes both.
        var crlf = new StringTextSource();
        crlf.SetText("a\r\nb");
        Assert.AreEqual(3, TextBoundaries.NextWordStart(crlf, UnicodeTextBreaker.Instance, 1));
        Assert.AreEqual(1, TextBoundaries.PreviousWordStart(crlf, UnicodeTextBreaker.Instance, 3));

        static void AssertBoundary(string text, int index, string what, int from) =>
            Assert.IsTrue(index >= 0 && index <= text.Length && GraphemeClusters.IsBoundary(text, index),
                $"the {what} from {from} of \"{text}\" is {index}, inside a grapheme cluster");

        static bool IsWellFormed(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    i++;
                else if (char.IsSurrogate(text[i]))
                    return false;
            }

            return true;
        }
    }

    [TestMethod]
    public void DeletingToTheEndOfAWrappedLineTakesTheNextLinesWholeFirstCharacter()
    {
        TextEditor editor = Editor("ab \U0001F44D\U0001F44D", width: 3 * Advance);
        editor.Select(0, 0);
        Run(editor, TextCommand.MoveLineEnd);
        Run(editor, TextCommand.DeleteToLineEnd);
        Assert.AreEqual("ab \U0001F44D", editor.Text);
    }

    [TestMethod]
    public void CapitalizingCasesByCodePointAndKeepsAnAccentInItsWord()
    {
        TextEditor editor = Editor("\U00010428\U00010429 e\u0301a");
        editor.SelectAll();
        Run(editor, TextCommand.CapitalizeWord);
        Assert.AreEqual("\U00010400\U00010429 E\u0301a", editor.Text);
    }

    [TestMethod]
    public void AnInputMethodsRangeThatCutsASurrogatePairTakesTheWholePair()
    {
        TextEditor editor = Editor("a\U0001F44Db\U0001F44Dc");
        editor.ReplaceFromInputMethod(0, 2, default);
        Assert.AreEqual("b\U0001F44Dc", editor.Text);
        editor.ReplaceFromInputMethod(2, 4, default);
        Assert.AreEqual("b", editor.Text);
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
}
