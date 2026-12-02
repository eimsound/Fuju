namespace Fuju.Typography;

/// <summary>A <see cref="TextSource"/> over one string with style spans in whole-text indices.</summary>
internal sealed class StringTextSource : TextSource
{
    private string _text = "";
    private int[] _starts = new int[2];
    private int[] _lengths = new int[2];
    private int _count = 1;
    private StyleSpan[] _spans = [];
    private int _spanCount;
    private StyleSpan[] _scratch = new StyleSpan[4];

    public string Text => _text;

    public override int ParagraphCount => _count;

    /// <summary>Replaces the text and splits it into paragraphs.</summary>
    public void SetText(string text)
    {
        _text = text;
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

    /// <summary>Replaces the style spans; they must be in order and not overlap.</summary>
    public void SetStyles(ReadOnlySpan<StyleSpan> spans)
    {
        if (_spans.Length < spans.Length)
            _spans = new StyleSpan[Math.Max(spans.Length, 4)];
        spans.CopyTo(_spans);
        _spanCount = spans.Length;
    }

    private void Add(int start, int length)
    {
        if (_count == _starts.Length)
        {
            Array.Resize(ref _starts, _count * 2);
            Array.Resize(ref _lengths, _count * 2);
        }

        _starts[_count] = start;
        _lengths[_count] = length;
        _count++;
    }

    public override int ParagraphStart(int paragraph) => _starts[paragraph];

    public override ReadOnlySpan<char> ParagraphText(int paragraph) => _text.AsSpan(_starts[paragraph], _lengths[paragraph]);

    public override int SeparatorLength(int paragraph) =>
        paragraph == _count - 1 ? 0 : _starts[paragraph + 1] - _starts[paragraph] - _lengths[paragraph];

    public override ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph)
    {
        if (_spanCount == 0)
            return default;
        int start = _starts[paragraph];
        int end = start + _lengths[paragraph];
        int n = 0;
        for (int i = 0; i < _spanCount; i++)
        {
            ref StyleSpan span = ref _spans[i];
            int s = Math.Max(span.Start, start);
            int e = Math.Min(span.Start + span.Length, end);
            if (e <= s)
                continue;
            if (n == _scratch.Length)
                Array.Resize(ref _scratch, n * 2);
            _scratch[n++] = new StyleSpan(s - start, e - s, span.Font, span.Size, span.Style);
        }

        return new ReadOnlySpan<StyleSpan>(_scratch, 0, n);
    }
}
