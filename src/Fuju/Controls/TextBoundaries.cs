using System.Buffers;
using System.Globalization;
using System.Text;
using Fuju.Typography;

namespace Fuju.Editing;

/// <summary>
/// Grapheme and word boundaries, as the core's text boxes step by them: where caret movement, deletion and double-click
/// selection stop. Over a whole text (<see cref="TextSource"/>, whole-text indices, every paragraph separator a boundary of
/// every kind) or over one paragraph's text (a span, indices within it).
/// </summary>
/// <remarks>
/// <para>
/// <b>Graphemes</b> are UAX #29's extended grapheme clusters (Unicode 18): an accented letter, an emoji with its
/// modifiers, a flag, a ZWJ sequence or a CR LF is one step, and no step ends inside a surrogate pair. In a
/// <see cref="TextSource"/>, an inline object (<see cref="StyleSpan.InlineObject"/>) forms a separate word
/// and grapheme even beside a combining mark, variation selector or joiner. A literal U+FFFC follows normal rules.
/// </para>
/// <para>
/// <b>Words</b> are runs of grapheme clusters of one class, a cluster taking the class of the code point it starts with:
/// letters, digits, marks and connector punctuation (so <c>snake_case</c> is one word); Han ideographs; kana; Hangul;
/// white space; punctuation marks, with currency and mathematical signs; and any other cluster on its own (a pictograph,
/// an emoji with its modifiers, a flag or a ZWJ sequence whole). A double click selects one punctuation mark of a run
/// (<see cref="WordAt(TextSource, int)"/>), as the Mac's does. Every index the word functions return is a grapheme boundary, so no word
/// movement, deletion or selection splits a cluster. This follows the word boundaries the desktop systems' text fields
/// use closely for alphabetic text and for CJK without a dictionary (a run of ideographs is one word); Thai, Lao, Khmer
/// and Myanmar runs are one word, as there is no dictionary.
/// </para>
/// <para>
/// The movements of each convention: Windows' <c>Control</c>+<c>Right</c> goes to <see cref="NextWordStart(TextSource, int)"/>,
/// the Mac's <c>Option</c>+<c>Right</c> to <see cref="NextWordEnd(TextSource, int)"/>, and both conventions' word step to
/// the left to <see cref="PreviousWordStart(TextSource, int)"/>.
/// </para>
/// <para>
/// The grapheme tables are in an application only once it calls these (or uses wrapping, selection or a text box).
/// Nothing allocates, except that the first word function over a span on a thread takes a buffer it reuses.
/// </para>
/// </remarks>
public static class TextBoundaries
{
    private const char ObjectChar = '\uFFFC';

    private enum WordClass : byte
    {
        Space,
        Letter,
        Ideograph,
        Kana,
        Hangul,
        Punctuation, // One word for movement and deletion; each mark its own for a double click.
        Other,
        Separator,
    }

    // ---- Over a whole text ----

    /// <summary>The next grapheme boundary after an index; a paragraph separator (CR LF included) is one step.</summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static int NextGrapheme(TextSource source, int index) =>
        NextGrapheme(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    /// <summary>The previous grapheme boundary before an index; a paragraph separator is one step.</summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static int PreviousGrapheme(TextSource source, int index) =>
        PreviousGrapheme(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    /// <summary>The grapheme boundary at or before an index: where a hit test or an index from elsewhere may put a caret.</summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static int SnapToGrapheme(TextSource source, int index) =>
        SnapToGrapheme(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    /// <summary>The start of the next word after an index, past white space: Windows' word step to the right.</summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static int NextWordStart(TextSource source, int index) =>
        NextWordStart(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    /// <summary>The end of the word at or after an index, past white space before it: the Mac's word step to the right.</summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static int NextWordEnd(TextSource source, int index) =>
        NextWordEnd(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    /// <summary>The start of the word at or before an index, past white space: the word step to the left, and word deletion backwards.</summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static int PreviousWordStart(TextSource source, int index) =>
        PreviousWordStart(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    /// <summary>
    /// The word around an index, for a double click: the run of one class it is in (a run of white space included; a
    /// punctuation mark by itself), or the run before it at a paragraph's end; an empty range in an empty paragraph.
    /// </summary>
    /// <param name="source">The text.</param>
    /// <param name="index">A whole-text index.</param>
    public static (int Start, int End) WordAt(TextSource source, int index) =>
        WordAt(source, UnicodeTextBreaker.Instance, Clamp(source, index));

    // ---- Over one paragraph ----

    /// <summary>The next grapheme boundary after an index in a paragraph's text, or its length.</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static int NextGrapheme(ReadOnlySpan<char> text, int index) => UnicodeTextBreaker.Instance.NextGrapheme(text, Math.Clamp(index, 0, text.Length));

    /// <summary>The previous grapheme boundary before an index in a paragraph's text, or 0.</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static int PreviousGrapheme(ReadOnlySpan<char> text, int index) => UnicodeTextBreaker.Instance.PreviousGrapheme(text, Math.Clamp(index, 0, text.Length));

    /// <summary>Whether a grapheme boundary falls at an index of a paragraph's text (its start and end are boundaries).</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static bool IsGraphemeBoundary(ReadOnlySpan<char> text, int index) =>
        (uint)index <= (uint)text.Length && UnicodeTextBreaker.Instance.IsGraphemeBoundary(text, index);

    /// <summary>The start of the next word after an index in a paragraph's text, past white space, or its length.</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static int NextWordStart(ReadOnlySpan<char> text, int index) => 
        NextWordStart(SingleParagraph.Of(text), UnicodeTextBreaker.Instance, Math.Clamp(index, 0, text.Length));

    /// <summary>The end of the word at or after an index in a paragraph's text, or its length.</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static int NextWordEnd(ReadOnlySpan<char> text, int index) => 
        NextWordEnd(SingleParagraph.Of(text), UnicodeTextBreaker.Instance, Math.Clamp(index, 0, text.Length));

    /// <summary>The start of the word at or before an index in a paragraph's text, past white space, or 0.</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static int PreviousWordStart(ReadOnlySpan<char> text, int index) => 
        PreviousWordStart(SingleParagraph.Of(text), UnicodeTextBreaker.Instance, Math.Clamp(index, 0, text.Length));

    /// <summary>The word around an index in a paragraph's text, as <see cref="WordAt(TextSource, int)"/>.</summary>
    /// <param name="text">The text of one paragraph.</param>
    /// <param name="index">An index in it.</param>
    public static (int Start, int End) WordAt(ReadOnlySpan<char> text, int index) => 
        WordAt(SingleParagraph.Of(text), UnicodeTextBreaker.Instance, Math.Clamp(index, 0, text.Length));

    private static int Clamp(TextSource source, int index)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Math.Clamp(index, 0, source.TotalLength);
    }

    /// <summary>A copy of one paragraph's text, reused per thread, so that the word functions read a span as a source.</summary>
    private sealed class SingleParagraph : TextSource
    {
        [ThreadStatic]
        private static SingleParagraph? t_instance;

        private char[] _text = new char[64];
        private int _length;

        public static SingleParagraph Of(ReadOnlySpan<char> text)
        {
            SingleParagraph source = t_instance ??= new SingleParagraph();
            if (source._text.Length < text.Length)
                source._text = new char[Math.Max(text.Length, source._text.Length * 2)];
            text.CopyTo(source._text);
            source._length = text.Length;
            return source;
        }

        public override int ParagraphCount => 1;

        public override int ParagraphStart(int paragraph) => 0;

        public override ReadOnlySpan<char> ParagraphText(int paragraph) => new(_text, 0, _length);

        public override int SeparatorLength(int paragraph) => 0;

        public override int ParagraphOf(int index) => 0;
    }

    // ---- With a breaker, for the core's own callers ----

    /// <summary>The next grapheme boundary after an index (a separator is one step).</summary>
    internal static int NextGrapheme(TextSource source, TextBreaker breaker, int index)
    {
        int total = source.TotalLength;
        if (index >= total)
            return total;
        int p = ParagraphOf(source, index);
        int start = source.ParagraphStart(p);
        ReadOnlySpan<char> text = source.ParagraphText(p);
        int local = index - start;
        if (local >= text.Length)
            return Math.Min(total, start + text.Length + source.SeparatorLength(p));
        int next = breaker.NextGrapheme(text, local);
        int found = text[local..next].IndexOf(ObjectChar); // A cluster holds one at most.
        if (found >= 0 && source.IsInlineObject(start + local + found))
            next = local + Math.Max(1, found);
        return start + next;
    }

    /// <summary>The previous grapheme boundary before an index.</summary>
    internal static int PreviousGrapheme(TextSource source, TextBreaker breaker, int index)
    {
        if (index <= 0)
            return 0;
        int p = ParagraphOf(source, index);
        int start = source.ParagraphStart(p);
        int local = index - start;
        if (local == 0)
            return Math.Max(0, start - source.SeparatorLength(p - 1));
        ReadOnlySpan<char> text = source.ParagraphText(p);
        int previous = breaker.PreviousGrapheme(text, local);
        int found = text[previous..local].IndexOf(ObjectChar);
        if (found >= 0 && source.IsInlineObject(start + previous + found))
        {
            int after = previous + found + 1;
            previous = after < local ? after : after - 1;
        }

        return start + previous;
    }

    /// <summary>Snaps an index to the grapheme boundary at or before it.</summary>
    internal static int SnapToGrapheme(TextSource source, TextBreaker breaker, int index)
    {
        int p = ParagraphOf(source, index);
        int start = source.ParagraphStart(p);
        ReadOnlySpan<char> text = source.ParagraphText(p);
        int local = Math.Clamp(index - start, 0, text.Length);
        if (breaker.IsGraphemeBoundary(text, local) || IsObject(text, local) || IsObject(text, local - 1))
            return start + local;
        return PreviousGrapheme(source, breaker, start + local);

        bool IsObject(ReadOnlySpan<char> text, int at) =>
            (uint)at < (uint)text.Length && text[at] == ObjectChar && source.IsInlineObject(start + at);
    }

    /// <summary>The start of the next word after an index, past white space (Windows' <c>Control</c>+<c>Right</c>).</summary>
    internal static int NextWordStart(TextSource source, TextBreaker breaker, int index)
    {
        int total = source.TotalLength;
        if (index >= total)
            return total;
        int i = SnapToGrapheme(source, breaker, index);
        WordClass c = ClassAt(source, i);
        if (c == WordClass.Separator)
            return NextGrapheme(source, breaker, i);
        if (c != WordClass.Space)
            i = SkipClass(source, breaker, i, c);
        while (i < total && ClassAt(source, i) == WordClass.Space)
            i = NextGrapheme(source, breaker, i);
        return i;
    }

    /// <summary>The end of the word at or after an index (macOS' <c>Option</c>+<c>Right</c>).</summary>
    internal static int NextWordEnd(TextSource source, TextBreaker breaker, int index)
    {
        int total = source.TotalLength;
        if (index >= total)
            return total;
        int from = SnapToGrapheme(source, breaker, index);
        int i = from;
        while (i < total && ClassAt(source, i) == WordClass.Space)
            i = NextGrapheme(source, breaker, i);
        if (i >= total)
            return total;
        WordClass c = ClassAt(source, i);
        if (c == WordClass.Separator)
            return i == from ? NextGrapheme(source, breaker, i) : i;
        return SkipClass(source, breaker, i, c);
    }

    /// <summary>The start of the word at or before an index, past white space (<c>Control</c>+<c>Left</c>, <c>Option</c>+<c>Left</c>).</summary>
    internal static int PreviousWordStart(TextSource source, TextBreaker breaker, int index)
    {
        if (index <= 0)
            return 0;
        // Inside a cluster, the cluster counts as before the index.
        int from = SnapToGrapheme(source, breaker, index);
        if (from < index)
            from = NextGrapheme(source, breaker, from);
        int i = from;
        int before = PreviousGrapheme(source, breaker, i);
        while (i > 0 && ClassAt(source, before) == WordClass.Space)
        {
            i = before;
            before = PreviousGrapheme(source, breaker, i);
        }

        if (i <= 0)
            return 0;
        WordClass c = ClassAt(source, before);
        if (c == WordClass.Separator)
            return i == from ? before : i;
        return RunStart(source, breaker, before, c);
    }

    /// <summary>
    /// Whether the cluster at <paramref name="index"/> (a grapheme boundary) starts a word: whether
    /// <see cref="NextWordStart(TextSource, int)"/> from before it stops there. It looks only at the cluster and the one before it.
    /// </summary>
    internal static bool IsWordStart(TextSource source, TextBreaker breaker, int index)
    {
        if (index >= source.TotalLength)
            return false;
        WordClass c = ClassAt(source, index);
        if (index == 0)
            return c != WordClass.Space;
        WordClass before = ClassAt(source, PreviousGrapheme(source, breaker, index));
        if (before == WordClass.Separator)
            return true;
        return c != WordClass.Space && (c != before || c == WordClass.Other);
    }

    /// <summary>The word around an index, for double-click selection: a run of one class (white space included), or one punctuation mark.</summary>
    internal static (int Start, int End) WordAt(TextSource source, TextBreaker breaker, int index)
    {
        int total = source.TotalLength;
        if (total == 0)
            return (0, 0);
        int at = SnapToGrapheme(source, breaker, Math.Min(index, total - 1));
        WordClass c = ClassAt(source, at);
        if (c == WordClass.Separator && at > 0)
        {
            at = PreviousGrapheme(source, breaker, at);
            c = ClassAt(source, at);
            if (c == WordClass.Separator)
            {
                int here = SnapToGrapheme(source, breaker, index);
                return (here, here);
            }
        }

        if (c == WordClass.Punctuation)
            c = WordClass.Other;
        return (RunStart(source, breaker, at, c), SkipClass(source, breaker, at, c));
    }

    /// <summary>The paragraph around an index, for triple-click selection: its text and its separator.</summary>
    internal static (int Start, int End) ParagraphAt(TextSource source, int index)
    {
        int p = ParagraphOf(source, index);
        int start = source.ParagraphStart(p);
        return (start, start + source.ParagraphText(p).Length + source.SeparatorLength(p));
    }

    /// <summary>The end of the word of class <paramref name="c"/> whose cluster starts at <paramref name="i"/>.</summary>
    private static int SkipClass(TextSource source, TextBreaker breaker, int i, WordClass c)
    {
        if (c is WordClass.Separator or WordClass.Other)
            return NextGrapheme(source, breaker, i);
        int total = source.TotalLength;
        while (i < total && ClassAt(source, i) == c)
            i = NextGrapheme(source, breaker, i);
        return i;
    }

    /// <summary>The start of the word of class <paramref name="c"/> whose cluster starts at <paramref name="i"/>.</summary>
    private static int RunStart(TextSource source, TextBreaker breaker, int i, WordClass c)
    {
        if (c is WordClass.Separator or WordClass.Other)
            return i;
        while (i > 0)
        {
            int before = PreviousGrapheme(source, breaker, i);
            if (ClassAt(source, before) != c)
                break;
            i = before;
        }

        return i;
    }

    internal static int ParagraphOf(TextSource source, int index) => source.ParagraphOf(index);

    /// <summary>The value <see cref="WordClassAt"/> gives a letter or a digit of a script written with spaces.</summary>
    internal const byte LetterClass = (byte)WordClass.Letter;

    /// <summary>The value <see cref="WordClassAt"/> gives white space.</summary>
    internal const byte SpaceClass = (byte)WordClass.Space;

    /// <summary>The value <see cref="WordClassAt"/> gives a character that is a word on its own (punctuation, a symbol, an emoji).</summary>
    internal const byte OtherClass = (byte)WordClass.Other;

    /// <summary>
    /// The word class of the character at <paramref name="local"/> in a paragraph's text, as a byte: characters of one
    /// class next to each other are one word (<see cref="WordAt(TextSource, int)"/>), except <see cref="OtherClass"/>, which is one word each.
    /// </summary>
    internal static byte WordClassAt(ReadOnlySpan<char> text, int local) =>
        ClassOf(text, local) is var c && c == WordClass.Punctuation ? OtherClass : (byte)c;

    private static WordClass ClassAt(TextSource source, int index)
    {
        int p = ParagraphOf(source, index);
        ReadOnlySpan<char> text = source.ParagraphText(p);
        int local = index - source.ParagraphStart(p);
        if (local >= text.Length)
            return WordClass.Separator;
        char ch = text[local];
        if (char.IsLowSurrogate(ch) && local > 0)
            return ClassOf(text, local - 1);
        return ClassOf(text, local);
    }

    private static WordClass ClassOf(ReadOnlySpan<char> text, int local)
    {
        if (Rune.DecodeFromUtf16(text[local..], out Rune rune, out _) != OperationStatus.Done)
            return WordClass.Other;
        int cp = rune.Value;
        if (cp < 0x80)
        {
            if (cp is ' ' or '\t')
                return WordClass.Space;
            if ((uint)((cp | 0x20) - 'a') <= 'z' - 'a' || (uint)(cp - '0') <= 9 || cp == '_')
                return WordClass.Letter;
            return WordClass.Punctuation;
        }

        if (cp is >= 0x3040 and <= 0x30FF or >= 0x31F0 and <= 0x31FF or >= 0xFF66 and <= 0xFF9F)
            return WordClass.Kana;
        if (cp is >= 0x4E00 and <= 0x9FFF or >= 0x3400 and <= 0x4DBF or >= 0x20000 and <= 0x3FFFF or >= 0xF900 and <= 0xFAFF or 0x3005)
            return WordClass.Ideograph;
        if (cp is >= 0xAC00 and <= 0xD7AF or >= 0x1100 and <= 0x11FF or >= 0x3130 and <= 0x318F)
            return WordClass.Hangul;
        switch (Rune.GetUnicodeCategory(rune))
        {
            case UnicodeCategory.SpaceSeparator:
                return WordClass.Space;
            case UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter or
                UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.NonSpacingMark or
                UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark or UnicodeCategory.DecimalDigitNumber or
                UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.Format:
                return WordClass.Letter;
            case UnicodeCategory.DashPunctuation or UnicodeCategory.OpenPunctuation or UnicodeCategory.ClosePunctuation or
                UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation or
                UnicodeCategory.CurrencySymbol or UnicodeCategory.MathSymbol:
                return WordClass.Punctuation;
            default:
                return WordClass.Other;
        }
    }
}
