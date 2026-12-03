using System.Text;
using Fuju.Platform;

namespace Fuju.Linux.InputMethods;

/// <summary>Where <see cref="SurroundingText"/> reads the element's text: the window (<see cref="IWindowEvents.ReadText"/>).</summary>
internal interface ITextSource
{
    /// <summary>The characters of a range of the focused element's text, clamped to it.</summary>
    string ReadText(int start, int length);
}

/// <summary>
/// The text around the caret that the Linux input methods are told of (Wayland's <c>set_surrounding_text</c>, IBus's
/// <c>SetSurroundingText</c>), and the ranges their deletions around the caret cover.
/// </summary>
/// <remarks>
/// <para>
/// The text is a window of the focused element's text (<see cref="TextInputState.Content"/>, read through
/// <see cref="IWindowEvents.ReadText"/>) that holds the selection and as much text before and after it as fits in
/// <see cref="MaxBytes"/> bytes of UTF-8, half before and the rest after, never splitting a surrogate pair. A selection
/// longer than that is cut at the end away from the caret. A composition is left out, as both protocols ask: the caret
/// and the anchor are then where it starts, as in a text view that keeps its preedit apart from its text.
/// </para>
/// <para>
/// A deletion arrives relative to the caret the input method was told of (in UTF-8 bytes from Wayland, in characters
/// from IBus) and is turned into a range of the element's text, clamped to the window, so that the platform replaces it
/// through <see cref="IWindowEvents.OnTextReplace"/> once its composition has gone.
/// </para>
/// </remarks>
internal sealed class SurroundingText
{
    /// <summary>The most text sent, in bytes of UTF-8: Wayland's limit for <c>set_surrounding_text</c>, used for IBus as well.</summary>
    internal const int MaxBytes = 4000;

    private TextInputContent _content;

    /// <summary>Whether the element shows its text, and the window has been read.</summary>
    public bool IsAvailable { get; private set; }

    /// <summary>The window of text, in UTF-16.</summary>
    public string Text { get; private set; } = "";

    /// <summary>Where <see cref="Text"/> starts in the element's text without its composition.</summary>
    public int Start { get; private set; }

    /// <summary>The caret in <see cref="Text"/>, in UTF-16 code units.</summary>
    public int Cursor { get; private set; }

    /// <summary>The selection's other end in <see cref="Text"/>.</summary>
    public int Anchor { get; private set; }

    /// <summary>The caret in bytes of the UTF-8 text.</summary>
    public int CursorBytes => Encoding.UTF8.GetByteCount(Text.AsSpan(0, Cursor));

    /// <summary>The anchor in bytes of the UTF-8 text.</summary>
    public int AnchorBytes => Encoding.UTF8.GetByteCount(Text.AsSpan(0, Anchor));

    /// <summary>The caret in characters (Unicode scalar values, a lone surrogate counting as one).</summary>
    public int CursorCharacters => Characters(Text.AsSpan(0, Cursor));

    /// <summary>The anchor in characters.</summary>
    public int AnchorCharacters => Characters(Text.AsSpan(0, Anchor));

    /// <summary>Forgets the window, so that the next <see cref="Update"/> reports a change if there is text.</summary>
    public void Clear()
    {
        IsAvailable = false;
        _content = default;
        Text = "";
        Start = Cursor = Anchor = 0;
    }

    /// <summary>
    /// Reads the window for the element's content, if the content changed since the last read. Returns whether what an
    /// input method is told (the text, the caret, the anchor, whether there is any) changed.
    /// </summary>
    public bool Update(ITextSource source, in TextInputContent content)
    {
        if (!content.IsAvailable)
        {
            bool had = IsAvailable;
            Clear();
            return had;
        }
        if (IsAvailable && content == _content)
            return false;
        _content = content;

        // The element's text without the composition, in which the caret and anchor sit where the composition starts.
        int compositionStart = content.CompositionStart, compositionLength = content.CompositionLength;
        int length = Math.Max(0, content.Length - compositionLength);
        int caret = Math.Clamp(compositionLength > 0 ? compositionStart : content.Caret, 0, length);
        int anchor = Math.Clamp(compositionLength > 0 ? compositionStart : content.Anchor, 0, length);
        int lo = Math.Min(caret, anchor), hi = Math.Max(caret, anchor);
        // A UTF-16 code unit is at least one byte: no more than MaxBytes units of the selection and around it can fit.
        if (hi - lo > MaxBytes)
        {
            if (caret == hi)
                lo = hi - MaxBytes;
            else
                hi = lo + MaxBytes;
        }
        int margin = MaxBytes - (hi - lo);
        int readStart = Math.Max(0, lo - margin);
        int readEnd = Math.Min(length, hi + margin);
        string read = Read(source, readStart, readEnd, compositionLength > 0 ? compositionStart : -1, compositionLength);

        // A surrogate pair cut by either end of the read is left out.
        int min = 0, max = read.Length;
        if (readStart > 0 && max > 0 && char.IsLowSurrogate(read[0]))
            min = 1;
        if (readStart + max < length && max > min && char.IsHighSurrogate(read[max - 1]))
            max--;
        int cursor = Math.Clamp(caret - readStart, min, max);
        int other = Math.Clamp(anchor - readStart, min, max);
        Fit(read, min, max, ref cursor, ref other, MaxBytes, out int start, out int end);

        string text = read.Substring(start, end - start);
        bool changed = !IsAvailable || text != Text || cursor - start != Cursor || other - start != Anchor;
        IsAvailable = true;
        Text = text;
        Start = readStart + start;
        Cursor = cursor - start;
        Anchor = other - start;
        return changed;
    }

    /// <summary>
    /// The range of the element's text (with its composition gone) that a deletion of <paramref name="before"/> bytes of
    /// UTF-8 before the caret and <paramref name="after"/> bytes after it covers, clamped to the window. A count that ends
    /// inside a character takes the whole character.
    /// </summary>
    public (int Start, int Length) BytesAroundCursor(uint before, uint after)
    {
        ReadOnlySpan<char> text = Text;
        int from = Cursor;
        for (long bytes = 0; from > 0 && bytes < before;)
        {
            int units = ScalarBefore(text, 0, from, out int size);
            from -= units;
            bytes += size;
        }
        int to = Cursor;
        for (long bytes = 0; to < text.Length && bytes < after;)
        {
            int units = ScalarAfter(text, to, text.Length, out int size);
            to += units;
            bytes += size;
        }
        return (Start + from, to - from);
    }

    /// <summary>
    /// The range of the element's text (with its composition gone) that a deletion of <paramref name="count"/>
    /// characters starting <paramref name="offset"/> characters from the caret (negative before it) covers, clamped to
    /// the window.
    /// </summary>
    public (int Start, int Length) CharactersAroundCursor(int offset, uint count)
    {
        ReadOnlySpan<char> text = Text;
        int from = Cursor;
        for (long n = offset; n < 0 && from > 0; n++)
            from -= ScalarBefore(text, 0, from, out _);
        for (long n = offset; n > 0 && from < text.Length; n--)
            from += ScalarAfter(text, from, text.Length, out _);
        int to = from;
        for (long n = count; n > 0 && to < text.Length; n--)
            to += ScalarAfter(text, to, text.Length, out _);
        return (Start + from, to - from);
    }

    /// <summary>
    /// Narrows <paramref name="text"/> (within <paramref name="min"/> to <paramref name="max"/>) to at most
    /// <paramref name="maxBytes"/> bytes of UTF-8 around the selection between <paramref name="cursor"/> and
    /// <paramref name="anchor"/>: the selection first, cut at the anchor's end if it is too long, then half of what is
    /// left before it, the rest after it, and what that leaves before it again. The cursor and anchor are moved into the
    /// window; the window is <paramref name="start"/> to <paramref name="end"/>.
    /// </summary>
    internal static void Fit(ReadOnlySpan<char> text, int min, int max, ref int cursor, ref int anchor, int maxBytes, out int start, out int end)
    {
        int lo = Math.Min(cursor, anchor), hi = Math.Max(cursor, anchor);
        int budget = maxBytes;
        if (Encoding.UTF8.GetByteCount(text[lo..hi]) > maxBytes)
        {
            // Keep the text next to the caret.
            if (cursor == hi)
            {
                lo = hi;
                Before(text, min, ref lo, ref budget, budget);
            }
            else
            {
                hi = lo;
                After(text, max, ref hi, ref budget);
            }
            anchor = cursor == hi ? lo : hi;
        }
        else
        {
            budget -= Encoding.UTF8.GetByteCount(text[lo..hi]);
        }
        start = lo;
        end = hi;
        Before(text, min, ref start, ref budget, budget / 2);
        After(text, max, ref end, ref budget);
        Before(text, min, ref start, ref budget, budget);
    }

    private static void Before(ReadOnlySpan<char> text, int min, ref int index, ref int budget, int limit)
    {
        int used = 0;
        while (index > min)
        {
            int units = ScalarBefore(text, min, index, out int size);
            if (used + size > limit)
                break;
            index -= units;
            used += size;
        }
        budget -= used;
    }

    private static void After(ReadOnlySpan<char> text, int max, ref int index, ref int budget)
    {
        while (index < max)
        {
            int units = ScalarAfter(text, index, max, out int size);
            if (size > budget)
                break;
            index += units;
            budget -= size;
        }
    }

    /// <summary>The UTF-16 length and UTF-8 size of the character that ends at <paramref name="index"/>; a lone surrogate is U+FFFD's three bytes, as the encoder writes it.</summary>
    private static int ScalarBefore(ReadOnlySpan<char> text, int min, int index, out int bytes)
    {
        char c = text[index - 1];
        if (char.IsLowSurrogate(c) && index - 2 >= min && char.IsHighSurrogate(text[index - 2]))
        {
            bytes = 4;
            return 2;
        }
        bytes = c < 0x80 ? 1 : c < 0x800 ? 2 : 3;
        return 1;
    }

    /// <summary>The UTF-16 length and UTF-8 size of the character that starts at <paramref name="index"/>.</summary>
    private static int ScalarAfter(ReadOnlySpan<char> text, int index, int max, out int bytes)
    {
        char c = text[index];
        if (char.IsHighSurrogate(c) && index + 1 < max && char.IsLowSurrogate(text[index + 1]))
        {
            bytes = 4;
            return 2;
        }
        bytes = c < 0x80 ? 1 : c < 0x800 ? 2 : 3;
        return 1;
    }

    private static int Characters(ReadOnlySpan<char> text)
    {
        int n = 0;
        for (int i = 0; i < text.Length; i += ScalarAfter(text, i, text.Length, out _))
            n++;
        return n;
    }

    /// <summary>Reads a range of the text without the composition: the parts of the element's text before and after it.</summary>
    private static string Read(ITextSource source, int start, int end, int compositionStart, int compositionLength)
    {
        if (compositionStart < 0 || end <= compositionStart)
            return source.ReadText(start, end - start);
        if (start >= compositionStart)
            return source.ReadText(start + compositionLength, end - start);
        return source.ReadText(start, compositionStart - start) + source.ReadText(compositionStart + compositionLength, end - compositionStart);
    }
}
