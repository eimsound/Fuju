using System.Text;
using Fuju.Linux.InputMethods;
using Fuju.Platform;

namespace Fuju.Linux.Tests.Windowing;

/// <summary>
/// The text around the caret that Wayland's and IBus's input methods are told of (<see cref="SurroundingText"/>): the
/// window around the selection within the byte limit, its offsets in bytes and characters, and the element's ranges
/// their deletions cover.
/// </summary>
[TestClass]
public sealed class SurroundingTextTests
{
    // a: 1 byte, ñ: 2, 漢: 3, 😀: 4 (two UTF-16 code units, 3 and 4), b: 1.
    private const string Mixed = "añ漢😀b";

    private sealed class Source(string text) : ITextSource
    {
        public int Reads { get; private set; }

        public string ReadText(int start, int length)
        {
            Reads++;
            start = Math.Clamp(start, 0, text.Length);
            return text.Substring(start, Math.Clamp(length, 0, text.Length - start));
        }
    }

    private static TextInputContent Content(string text, int anchor, int caret, int compositionStart = -1, int compositionLength = 0) =>
        new(text.Length, anchor, caret, compositionStart, compositionLength, 1);

    [TestMethod]
    public void AShortTextIsToldWholeWithItsCaretAndAnchorInBytesAndCharacters()
    {
        SurroundingText surrounding = new();
        Source source = new(Mixed);
        Assert.IsTrue(surrounding.Update(source, Content(Mixed, 1, 5)));
        Assert.AreEqual(Mixed, surrounding.Text);
        Assert.AreEqual(10, surrounding.CursorBytes);
        Assert.AreEqual(1, surrounding.AnchorBytes);
        Assert.AreEqual(4, surrounding.CursorCharacters);
        Assert.AreEqual(1, surrounding.AnchorCharacters);

        Assert.IsFalse(surrounding.Update(source, Content(Mixed, 1, 5)), "the same content: nothing to tell");
        Assert.AreEqual(1, source.Reads, "and nothing read again");
        Assert.IsTrue(surrounding.Update(source, Content(Mixed, 5, 5)), "the selection moved");
        Assert.IsTrue(surrounding.Update(source, default), "the element stopped showing its text");
        Assert.IsFalse(surrounding.IsAvailable);
        Assert.IsFalse(surrounding.Update(source, default));
    }

    [TestMethod]
    public void TheCompositionIsLeftOutAndTheCaretIsWhereItStarts()
    {
        const string text = "abcにほdef";
        SurroundingText surrounding = new();
        surrounding.Update(new Source(text), Content(text, 5, 5, 3, 2));
        Assert.AreEqual("abcdef", surrounding.Text);
        Assert.AreEqual(3, surrounding.Cursor);
        Assert.AreEqual(3, surrounding.Anchor);
    }

    [TestMethod]
    public void ALongTextIsAWindowWithinTheByteLimitAroundTheSelection()
    {
        // 3000 characters of three bytes, then 3000 emoji of four.
        string text = new string('漢', 3000) + string.Concat(Enumerable.Repeat("😀", 3000));
        Source source = new(text);
        SurroundingText surrounding = new();

        // Half the room before the caret (666 characters, 1998 bytes), the rest after it (500 emoji).
        surrounding.Update(source, Content(text, 3000, 3000));
        Assert.AreEqual(3998, Encoding.UTF8.GetByteCount(surrounding.Text));
        Assert.AreEqual(1998, surrounding.CursorBytes);
        Assert.AreEqual(3000 - 666, surrounding.Start);

        // Near the end, what is not used after the caret goes before it; no surrogate pair is split.
        surrounding.Update(source, Content(text, text.Length - 2, text.Length - 2));
        Assert.AreEqual(SurroundingText.MaxBytes, Encoding.UTF8.GetByteCount(surrounding.Text));
        Assert.AreEqual(3996, surrounding.CursorBytes);
        Assert.IsTrue(char.IsHighSurrogate(surrounding.Text[0]) && char.IsLowSurrogate(surrounding.Text[^1]));

        // A selection longer than the limit keeps the text at the caret, whichever end it is.
        surrounding.Update(source, Content(text, 0, 3000));
        Assert.AreEqual(new string('漢', 1333), surrounding.Text);
        Assert.AreEqual((1333, 0), (surrounding.Cursor, surrounding.Anchor));
        surrounding.Update(source, Content(text, 3000, 0));
        Assert.AreEqual(new string('漢', 1333), surrounding.Text);
        Assert.AreEqual((0, 1333), (surrounding.Cursor, surrounding.Anchor));
        surrounding.Update(source, Content(text, text.Length, 0));
        Assert.AreEqual(new string('漢', 1333), surrounding.Text, "a selection of more code units than the limit");
    }

    [TestMethod]
    public void DeletionsAroundTheCaretBecomeRangesOfTheElementsText()
    {
        SurroundingText surrounding = new();
        surrounding.Update(new Source(Mixed), Content(Mixed, 5, 5));

        // Wayland counts UTF-8 bytes before and after the caret.
        Assert.AreEqual((2, 4), surrounding.BytesAroundCursor(7, 1), "漢😀 before, b after");
        Assert.AreEqual((3, 2), surrounding.BytesAroundCursor(1, 0), "a count inside a character takes all of it");
        Assert.AreEqual((0, 6), surrounding.BytesAroundCursor(100, 100), "clamped to the text told");

        // IBus counts characters from the caret.
        Assert.AreEqual((2, 3), surrounding.CharactersAroundCursor(-2, 2), "漢😀");
        Assert.AreEqual((5, 1), surrounding.CharactersAroundCursor(0, 1), "b");
        Assert.AreEqual((6, 0), surrounding.CharactersAroundCursor(1, 5), "past the end");

        // Offsets are the element's, where the window starts further in.
        string text = new string('a', 5000) + "bc";
        surrounding.Update(new Source(text), Content(text, 5001, 5001));
        Assert.IsTrue(surrounding.Start > 0);
        Assert.AreEqual((5000, 2), surrounding.BytesAroundCursor(1, 1));
        Assert.AreEqual((4999, 2), surrounding.CharactersAroundCursor(-2, 2));
    }
}
