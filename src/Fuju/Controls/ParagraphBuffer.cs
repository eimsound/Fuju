using Fuju.Typography;

namespace Fuju.Editing;

/// <summary>
/// The characters of an edited text: an array of paragraphs, each a slice of the string the text was loaded from until
/// it is first edited and then a growable buffer of its own, with paragraph offsets in a <see cref="PrefixIndex{T}"/>.
/// Line breaks are stored as one <c>\n</c> between paragraphs: CR LF, CR and the other separators are turned into it
/// when text comes in.
/// </summary>
/// <remarks>
/// <para>
/// Loading a text costs one pass over it and one small record per paragraph; no character is copied. An edit inside
/// one paragraph moves only that paragraph's characters and updates the offsets in O(log n); an edit that adds or
/// removes paragraphs moves the paragraph array and rebuilds the offsets in one linear pass. The whole text as a
/// string is built on demand and kept until the next edit (the string loaded, if it needed no normalising).
/// </para>
/// <para>Indices are UTF-16 code units in the whole text, the separators counting one each.</para>
/// </remarks>
internal sealed class ParagraphBuffer : TextSource
{
    private Paragraph[] _paragraphs = new Paragraph[1];
    private int _count = 1;
    private readonly PrefixIndex<int> _starts = new();
    private int _length;
    private string? _text = "";
    private char[] _scratch = [];

    public ParagraphBuffer()
    {
        _starts.BeginRebuild(1)[0] = 1;
        _starts.EndRebuild();
    }

    /// <summary>The objects in the text, if it is an <see cref="InlineDocument"/>'s.</summary>
    internal InlineDocument? Inlines { get; init; }

    protected internal override bool IsInlineObject(int index) => Inlines?.IsTokenAt(index) == true;

    /// <summary>The length of the text.</summary>
    public int Length => _length;

    public override int ParagraphCount => _count;

    /// <summary>The whole text, with <c>\n</c> between paragraphs. Built on first use after a change.</summary>
    public override string ToString() => _text ??= Build();

    public override int ParagraphStart(int paragraph) => _starts.Prefix(paragraph);

    public override int ParagraphOf(int index) => _starts.Find(index);

    public override ReadOnlySpan<char> ParagraphText(int paragraph) => _paragraphs[paragraph].Text;

    public override int SeparatorLength(int paragraph) => paragraph < _count - 1 ? 1 : 0;

    /// <summary>The length of a paragraph, without its separator.</summary>
    public int ParagraphLength(int paragraph) => _paragraphs[paragraph].Length;

    /// <summary>The character at an index; <c>\n</c> for a separator.</summary>
    public char this[int index]
    {
        get
        {
            int p = ParagraphOf(index);
            int local = index - ParagraphStart(p);
            ReadOnlySpan<char> text = _paragraphs[p].Text;
            return local < text.Length ? text[local] : '\n';
        }
    }

    /// <summary>The text of a range.</summary>
    public string GetText(int start, int end)
    {
        start = Math.Clamp(start, 0, _length);
        end = Math.Clamp(end, start, _length);
        if (start == 0 && end == _length)
            return ToString();
        if (start == end)
            return "";
        // The state is a named struct, not a (ParagraphBuffer, int) tuple: a delegate over a ValueTuple holding a
        // reference type makes ILC keep the run-time type loader (FUJU0203; about 280 KB for the first text field).
        return string.Create(end - start, new TextRange(this, start), static (destination, range) => range.Buffer.CopyTo(range.Start, destination));
    }

    private readonly struct TextRange(ParagraphBuffer buffer, int start)
    {
        public readonly ParagraphBuffer Buffer = buffer;
        public readonly int Start = start;
    }

    /// <summary>Copies the text from <paramref name="start"/> into a span, as many characters as it holds.</summary>
    public void CopyTo(int start, Span<char> destination)
    {
        int p = ParagraphOf(start);
        int local = start - ParagraphStart(p);
        int written = 0;
        while (written < destination.Length && p < _count)
        {
            ReadOnlySpan<char> text = _paragraphs[p].Text;
            int n = Math.Min(text.Length - local, destination.Length - written);
            if (n > 0)
            {
                text.Slice(local, n).CopyTo(destination[written..]);
                written += n;
            }

            if (written < destination.Length && p < _count - 1)
                destination[written++] = '\n';
            p++;
            local = 0;
        }
    }

    /// <summary>
    /// Replaces the whole text with a string, without copying its characters: each paragraph is a slice of it until it
    /// is edited.
    /// </summary>
    public void Load(string text)
    {
        int pieces = CountPieces(text);
        if (_paragraphs.Length < pieces || _paragraphs.Length > 2 * pieces + 16)
            _paragraphs = new Paragraph[pieces];
        else
            Array.Clear(_paragraphs, 0, _count);
        bool normalised = true;
        int piece = 0;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (!IsSeparator(c))
                continue;
            _paragraphs[piece++] = new Paragraph(text, start, i - start);
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;
            normalised &= c == '\n';
            start = i + 1;
        }

        _paragraphs[piece] = new Paragraph(text, start, text.Length - start);
        _count = pieces;
        _length = NormalizedLength(text);
        _text = normalised ? text : null;
        RebuildStarts();
    }

    /// <summary>
    /// Replaces a range with text, normalising its line breaks, and reports which paragraphs changed: the
    /// paragraphs from <paramref name="first"/> that stood for <paramref name="removed"/> paragraphs now are
    /// <paramref name="inserted"/> paragraphs.
    /// </summary>
    /// <returns>The length of the text inserted, after normalisation.</returns>
    public int Replace(int start, int end, ReadOnlySpan<char> text, out int first, out int removed, out int inserted)
    {
        start = Math.Clamp(start, 0, _length);
        end = Math.Clamp(end, start, _length);
        int p0 = ParagraphOf(start);
        int p1 = end == start ? p0 : ParagraphOf(end);
        int o0 = start - ParagraphStart(p0);
        int o1 = end - (p1 == p0 ? ParagraphStart(p0) : ParagraphStart(p1));
        int pieces = CountPieces(text);
        first = p0;
        removed = p1 - p0 + 1;
        inserted = pieces;
        _text = null;

        if (p0 == p1 && pieces == 1)
        {
            // Inside one paragraph: splice in place.
            ref Paragraph paragraph = ref _paragraphs[p0];
            paragraph.Splice(o0, o1 - o0, text);
            _starts.Set(p0, paragraph.Length + 1);
            _length += text.Length - (end - start);
            return text.Length;
        }

        // The suffix of the last paragraph touched survives after the inserted text.
        ReadOnlySpan<char> tailSource = _paragraphs[p1].Text[o1..];
        if (_scratch.Length < tailSource.Length)
            _scratch = new char[Math.Max(tailSource.Length, 64)];
        tailSource.CopyTo(_scratch);
        int tailLength = tailSource.Length;

        int delta = pieces - removed;
        if (delta != 0)
        {
            if (_paragraphs.Length < _count + delta)
                Array.Resize(ref _paragraphs, Math.Max(_count + delta, _paragraphs.Length * 2));
            Array.Copy(_paragraphs, p1 + 1, _paragraphs, p1 + 1 + delta, _count - p1 - 1);
            if (delta < 0)
                Array.Clear(_paragraphs, _count + delta, -delta);
            for (int i = p0 + 1; i < p0 + pieces; i++)
                _paragraphs[i] = default;
            _count += delta;
        }

        // Fill the pieces: the first keeps its prefix, the last gets the tail.
        int length = 0;
        int piece = 0;
        int pieceStart = 0;
        _paragraphs[p0].Truncate(o0);
        for (int i = 0; i <= text.Length; i++)
        {
            bool atEnd = i == text.Length;
            if (!atEnd && !IsSeparator(text[i]))
                continue;
            ReadOnlySpan<char> segment = text[pieceStart..i];
            ref Paragraph target = ref _paragraphs[p0 + piece];
            if (piece > 0)
                target.Truncate(0);
            target.Splice(target.Length, 0, segment);
            length += segment.Length;
            if (atEnd)
                break;
            length++;
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;
            pieceStart = i + 1;
            piece++;
        }

        if (tailLength > 0)
        {
            ref Paragraph last = ref _paragraphs[p0 + pieces - 1];
            last.Splice(last.Length, 0, _scratch.AsSpan(0, tailLength));
        }

        _length += length - (end - start);
        if (delta != 0)
        {
            RebuildStarts();
        }
        else
        {
            for (int i = p0; i < p0 + pieces; i++)
                _starts.Set(i, _paragraphs[i].Length + 1);
        }

        return length;
    }

    /// <summary>Replaces the whole text.</summary>
    public void SetText(ReadOnlySpan<char> text) => Replace(0, _length, text, out _, out _, out _);

    private void RebuildStarts()
    {
        Span<int> values = _starts.BeginRebuild(_count);
        for (int i = 0; i < _count; i++)
            values[i] = _paragraphs[i].Length + 1;
        _starts.EndRebuild();
    }

    /// <summary>The number of paragraphs text would make: one more than its line breaks.</summary>
    private static int CountPieces(ReadOnlySpan<char> text)
    {
        int pieces = 1;
        for (int i = 0; i < text.Length; i++)
        {
            if (!IsSeparator(text[i]))
                continue;
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;
            pieces++;
        }

        return pieces;
    }

    /// <summary>The length text would have once inserted: CR LF counts one.</summary>
    public static int NormalizedLength(ReadOnlySpan<char> text)
    {
        int length = text.Length;
        for (int i = 0; i + 1 < text.Length; i++)
        {
            if (text[i] == '\r' && text[i + 1] == '\n')
                length--;
        }

        return length;
    }

    private string Build()
    {
        return string.Create(_length, this, static (destination, document) => document.CopyTo(0, destination));
    }

    /// <summary>One paragraph's characters: a slice of a loaded string until edited, then a buffer of its own.</summary>
    private struct Paragraph(string? source, int start, int length)
    {
        private string? _source = source;
        private char[]? _chars;
        private int _start = start;

        public int Length { get; private set; } = length;

        public readonly ReadOnlySpan<char> Text => _chars is not null ? new ReadOnlySpan<char>(_chars, 0, Length) : _source.AsSpan(_start, Length);

        public void Truncate(int length) => Length = Math.Min(Length, length);

        /// <summary>Replaces <paramref name="count"/> characters at <paramref name="at"/> with text.</summary>
        public void Splice(int at, int count, ReadOnlySpan<char> text)
        {
            int length = Length - count + text.Length;
            if (_chars is null || _chars.Length < length)
            {
                char[] chars = new char[Math.Max(length, Math.Max(16, (_chars?.Length ?? Length) * 2))];
                Text.CopyTo(chars);
                _chars = chars;
                _source = null;
                _start = 0;
            }

            int tail = Length - at - count;
            if (tail > 0 && text.Length != count)
                Array.Copy(_chars, at + count, _chars, at + text.Length, tail);
            text.CopyTo(_chars.AsSpan(at));
            Length = length;
        }
    }
}
