using System.Buffers;
using System.Globalization;
using System.Text;
using Fuju.Typography;

namespace Fuju.Editing;

/// <summary>
/// Word and grapheme boundaries over a <see cref="TextSource"/>, in whole-text indices: what caret movement,
/// deletion and double-click selection step by. Paragraph separators are boundaries of every kind.
/// </summary>
/// <remarks>
/// Words are runs of grapheme clusters of one class, a cluster taking the class of the code point it starts with:
/// letters, digits, marks and connector punctuation; Han ideographs; kana; Hangul; white space; and any other cluster
/// on its own, in both directions (punctuation and symbols; an emoji with its modifiers, a flag or a ZWJ sequence
/// whole). Every index the word functions return is a grapheme cluster boundary (UAX #29: a word boundary never falls
/// inside a cluster), so no word movement, deletion or selection splits a cluster or a surrogate pair. This follows
/// the word boundaries the desktop systems' text fields use closely for alphabetic text and for CJK without a
/// dictionary (a run of ideographs is one word); Thai, Lao, Khmer and Myanmar runs are one word, as there is no
/// dictionary.
/// </remarks>
internal static class TextBoundaries
{
    private enum WordClass : byte
    {
        Space,
        Letter,
        Ideograph,
        Kana,
        Hangul,
        Other,
        Separator,
    }

    /// <summary>The next grapheme boundary after an index (a separator is one step).</summary>
    public static int NextGrapheme(TextSource source, TextBreaker breaker, int index)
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
        return start + breaker.NextGrapheme(text, local);
    }

    /// <summary>The previous grapheme boundary before an index.</summary>
    public static int PreviousGrapheme(TextSource source, TextBreaker breaker, int index)
    {
        if (index <= 0)
            return 0;
        int p = ParagraphOf(source, index);
        int start = source.ParagraphStart(p);
        int local = index - start;
        if (local == 0)
            return Math.Max(0, start - source.SeparatorLength(p - 1));
        return start + breaker.PreviousGrapheme(source.ParagraphText(p), local);
    }

    /// <summary>Snaps an index to the grapheme boundary at or before it.</summary>
    public static int SnapToGrapheme(TextSource source, TextBreaker breaker, int index)
    {
        int p = ParagraphOf(source, index);
        int start = source.ParagraphStart(p);
        ReadOnlySpan<char> text = source.ParagraphText(p);
        int local = Math.Clamp(index - start, 0, text.Length);
        return breaker.IsGraphemeBoundary(text, local) ? start + local : start + breaker.PreviousGrapheme(text, local);
    }

    /// <summary>The start of the next word after an index, past white space (Windows' <c>Control</c>+<c>Right</c>).</summary>
    public static int NextWordStart(TextSource source, TextBreaker breaker, int index)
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
    public static int NextWordEnd(TextSource source, TextBreaker breaker, int index)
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
    public static int PreviousWordStart(TextSource source, TextBreaker breaker, int index)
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
    /// <see cref="NextWordStart"/> from before it stops there. It looks only at the cluster and the one before it.
    /// </summary>
    public static bool IsWordStart(TextSource source, TextBreaker breaker, int index)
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

    /// <summary>The word around an index, for double-click selection: a run of one class (white space included).</summary>
    public static (int Start, int End) WordAt(TextSource source, TextBreaker breaker, int index)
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

        return (RunStart(source, breaker, at, c), SkipClass(source, breaker, at, c));
    }

    /// <summary>The paragraph around an index, for triple-click selection: its text and its separator.</summary>
    public static (int Start, int End) ParagraphAt(TextSource source, int index)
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

    public static int ParagraphOf(TextSource source, int index) => source.ParagraphOf(index);

    /// <summary>The value <see cref="WordClassAt"/> gives a letter or a digit of a script written with spaces.</summary>
    public const byte LetterClass = (byte)WordClass.Letter;

    /// <summary>The value <see cref="WordClassAt"/> gives white space.</summary>
    public const byte SpaceClass = (byte)WordClass.Space;

    /// <summary>The value <see cref="WordClassAt"/> gives a character that is a word on its own (punctuation, a symbol, an emoji).</summary>
    public const byte OtherClass = (byte)WordClass.Other;

    /// <summary>
    /// The word class of the character at <paramref name="local"/> in a paragraph's text, as a byte: characters of one
    /// class next to each other are one word (<see cref="WordAt"/>), except <see cref="OtherClass"/>, which is one word each.
    /// </summary>
    public static byte WordClassAt(ReadOnlySpan<char> text, int local) => (byte)ClassOf(text, local);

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
            return WordClass.Other;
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
            default:
                return WordClass.Other;
        }
    }
}
