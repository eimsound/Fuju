using System.Buffers;

namespace Fuju.Typography;

/// <summary>What an edit did to a source's paragraphs: see <see cref="StringTextSource.EndReplace"/>.</summary>
internal readonly struct ParagraphEdit
{
    public ParagraphEdit(int first, int removed, int inserted, int localStart)
    {
        First = first;
        Removed = removed;
        Inserted = inserted;
        LocalStart = localStart;
    }

    /// <summary>The first paragraph replaced.</summary>
    public int First { get; }

    /// <summary>How many paragraphs, from <see cref="First"/>, the edit replaced.</summary>
    public int Removed { get; }

    /// <summary>How many paragraphs stand in their place.</summary>
    public int Inserted { get; }

    /// <summary>
    /// Where the change begins in paragraph <see cref="First"/>, which starts where it did: its text before this index
    /// is unchanged.
    /// </summary>
    public int LocalStart { get; }
}

/// <summary>
/// A <see cref="TextSource"/> over one text with style spans in whole-text indices. The text is a string given whole
/// (<see cref="SetText(string)"/>), or a buffer edited in place (<see cref="BeginReplace"/>): an edit moves only the
/// text after it and splits only the paragraphs it touches again, so appending touches the last paragraph alone.
/// </summary>
internal sealed class StringTextSource : TextSource
{
    private static readonly SearchValues<char> s_separators = SearchValues.Create([(char)0x0A, (char)0x0D, (char)0x0B, (char)0x0C, (char)0x85, (char)0x2028, (char)0x2029]);
    private static int[] s_newStarts = new int[8];
    private static int[] s_newLengths = new int[8];

    private string? _string = "";
    private char[] _buffer = [];
    private int _length;
    private int[] _starts = new int[2];
    private int[] _lengths = new int[2];
    private int _count = 1;
    private StyleSpan[] _spans = [];
    private int _spanCount;
    private StyleSpan[] _scratch = new StyleSpan[4];
    private int _pendingStart;
    private int _pendingRemoved;
    private int _pendingInserted;

    public override int ParagraphCount => _count;

    /// <summary>The whole text.</summary>
    public ReadOnlySpan<char> Chars => _string is { } s ? s.AsSpan() : _buffer.AsSpan(0, _length);

    /// <summary>Replaces the text and splits it into paragraphs.</summary>
    public void SetText(string text)
    {
        _string = text;
        _length = text.Length;
        Split();
    }

    /// <summary>
    /// Starts replacing the whole text with <paramref name="length"/> characters: returns where the caller writes them
    /// (in the source's buffer); <see cref="EndSetText"/> then splits it into paragraphs.
    /// </summary>
    public Span<char> BeginSetText(int length)
    {
        EnsureBuffer(length);
        _string = null;
        _length = length;
        return _buffer.AsSpan(0, length);
    }

    /// <summary>Finishes <see cref="BeginSetText"/>, once the characters are written.</summary>
    public void EndSetText() => Split();

    private void Split()
    {
        ReadOnlySpan<char> text = Chars;
        _count = 0;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!IsSeparator(c))
                continue;
            Add(start, i - start);
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;
            start = i + 1;
        }

        Add(start, text.Length - start);
    }

    /// <summary>
    /// Replaces the text with one that differs from it only where <paramref name="removed"/> characters at
    /// <paramref name="start"/> gave way to <paramref name="inserted"/> new ones, and splits only the paragraphs that
    /// touches.
    /// </summary>
    public ParagraphEdit SetText(string text, int start, int removed, int inserted)
    {
        _string = text;
        _length = text.Length;
        return Resplit(start, removed, inserted);
    }

    /// <summary>
    /// Starts replacing <paramref name="removed"/> characters at <paramref name="start"/> with
    /// <paramref name="inserted"/> others: returns where the caller writes them; <see cref="EndReplace"/> then splits
    /// the paragraphs the edit touched. The text moves to a buffer of its own, which grows by doubling.
    /// </summary>
    public Span<char> BeginReplace(int start, int removed, int inserted)
    {
        int length = _length - removed + inserted;
        if (_string is { } s)
        {
            EnsureBuffer(Math.Max(length, s.Length));
            s.CopyTo(_buffer);
            _string = null;
        }
        else
        {
            EnsureBuffer(length);
        }

        Array.Copy(_buffer, start + removed, _buffer, start + inserted, _length - start - removed);
        _length = length;
        _pendingStart = start;
        _pendingRemoved = removed;
        _pendingInserted = inserted;
        return _buffer.AsSpan(start, inserted);
    }

    /// <summary>Finishes <see cref="BeginReplace"/>, once the new characters are written.</summary>
    public ParagraphEdit EndReplace() => Resplit(_pendingStart, _pendingRemoved, _pendingInserted);

    private void EnsureBuffer(int length)
    {
        if (_buffer.Length < length)
            Array.Resize(ref _buffer, Math.Max(length, Math.Max(16, _buffer.Length * 2)));
    }

    /// <summary>
    /// Splits again, after an edit, the paragraphs it touched: from the one holding its start to the first paragraph
    /// break after it, beyond which the old paragraphs only move.
    /// </summary>
    private ParagraphEdit Resplit(int start, int removed, int inserted)
    {
        ReadOnlySpan<char> text = Chars;
        int delta = inserted - removed;
        int first = OldParagraphOf(start);

        // A lone CR ending the paragraph before may join an LF the edit puts after it.
        if (first > 0 && start == _starts[first] && text[start - 1] == '\r')
            first--;

        // The first paragraph keeps its start, and its text has no break before the edit.
        int paragraphStart = _starts[first];
        int at = Math.Min(start, paragraphStart + _lengths[first]);
        int newEnd = start + inserted;
        int count = 0;
        int next = _count;
        while (true)
        {
            int found = text[at..].IndexOfAny(s_separators);
            if (found < 0)
            {
                AddNew(ref count, paragraphStart, text.Length - paragraphStart);
                break;
            }

            int separator = at + found;
            int after = separator + 1;
            if (text[separator] == '\r' && after < text.Length && text[after] == '\n')
                after++;
            AddNew(ref count, paragraphStart, separator - paragraphStart);
            paragraphStart = after;
            at = after;

            // A break whose deciding characters (the one before it and the one at it) are past the edit was there
            // before the edit: the old paragraphs from there on only move.
            if (after > newEnd)
            {
                next = OldParagraphOf(after - delta);
                System.Diagnostics.Debug.Assert(_starts[next] == after - delta, "A break past the edit was a break before it.");
                break;
            }
        }

        // Splice the new paragraphs in place of the old ones from first to next.
        int keep = _count - next;
        int total = first + count + keep;
        EnsureParagraphCapacity(total);
        Array.Copy(_starts, next, _starts, first + count, keep);
        Array.Copy(_lengths, next, _lengths, first + count, keep);
        for (int i = first + count; i < total; i++)
            _starts[i] += delta;
        Array.Copy(s_newStarts, 0, _starts, first, count);
        Array.Copy(s_newLengths, 0, _lengths, first, count);
        int removedParagraphs = next - first;
        _count = total;
        return new ParagraphEdit(first, removedParagraphs, count, Math.Min(start - _starts[first], _lengths[first]));
    }

    /// <summary>The paragraph holding an index in the paragraph table as it is (before an edit is spliced in).</summary>
    private int OldParagraphOf(int index)
    {
        int lo = 0;
        int hi = _count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_starts[mid] <= index)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    private static void AddNew(ref int count, int start, int length)
    {
        if (count == s_newStarts.Length)
        {
            Array.Resize(ref s_newStarts, count * 2);
            Array.Resize(ref s_newLengths, count * 2);
        }

        s_newStarts[count] = start;
        s_newLengths[count] = length;
        count++;
    }

    /// <summary>Replaces the style spans; they must be in order and not overlap.</summary>
    public void SetStyles(ReadOnlySpan<StyleSpan> spans) => SetStyles(spans, 0);

    /// <summary>
    /// Replaces the style spans from <paramref name="from"/> on with <paramref name="spans"/>' entries from there;
    /// those before it are kept. They must be in order and not overlap; empty ones are allowed.
    /// </summary>
    public void SetStyles(ReadOnlySpan<StyleSpan> spans, int from)
    {
        if (_spans.Length < spans.Length)
            Array.Resize(ref _spans, Math.Max(spans.Length, Math.Max(4, _spans.Length * 2)));
        from = Math.Min(from, Math.Min(_spanCount, spans.Length));
        spans[from..].CopyTo(_spans.AsSpan(from));
        _spanCount = spans.Length;
    }

    private void Add(int start, int length)
    {
        EnsureParagraphCapacity(_count + 1);
        _starts[_count] = start;
        _lengths[_count] = length;
        _count++;
    }

    private void EnsureParagraphCapacity(int count)
    {
        if (_starts.Length < count)
        {
            int capacity = Math.Max(count, _starts.Length * 2);
            Array.Resize(ref _starts, capacity);
            Array.Resize(ref _lengths, capacity);
        }
    }

    public override int ParagraphStart(int paragraph) => _starts[paragraph];

    public override ReadOnlySpan<char> ParagraphText(int paragraph) => Chars.Slice(_starts[paragraph], _lengths[paragraph]);

    public override int SeparatorLength(int paragraph) =>
        paragraph == _count - 1 ? 0 : _starts[paragraph + 1] - _starts[paragraph] - _lengths[paragraph];

    public override int ParagraphOf(int index) => OldParagraphOf(index);

    /// <summary>The style spans that overlap a paragraph, found by binary search, relative to it.</summary>
    internal override ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph)
    {
        if (_spanCount == 0)
            return default;
        int start = _starts[paragraph];
        int end = start + _lengths[paragraph];

        // The first span that ends after the paragraph's start; spans are in order, so their ends are too.
        int lo = 0;
        int hi = _spanCount;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_spans[mid].Start + _spans[mid].Length <= start)
                lo = mid + 1;
            else
                hi = mid;
        }

        int n = 0;
        for (int i = lo; i < _spanCount; i++)
        {
            ref StyleSpan span = ref _spans[i];
            if (span.Start >= end)
                break;
            int s = Math.Max(span.Start, start);
            int e = Math.Min(span.Start + span.Length, end);
            if (e <= s)
                continue;
            if (n == _scratch.Length)
                Array.Resize(ref _scratch, n * 2);
            // A span cut by the paragraph keeps its padding only at the ends it really has here.
            StyleSpan piece = span;
            piece.Start = s - start;
            piece.Length = e - s;
            piece.PaddingStart = s == span.Start ? span.PaddingStart : 0;
            piece.PaddingEnd = e == span.Start + span.Length ? span.PaddingEnd : 0;
            _scratch[n++] = piece;
        }

        return new ReadOnlySpan<StyleSpan>(_scratch, 0, n);
    }
}
