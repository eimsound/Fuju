using Fuju.Typography;

namespace Fuju.Editing;

/// <summary>The paragraphs from <paramref name="first"/>, as many as <paramref name="removed"/>, became <paramref name="inserted"/>.</summary>
internal readonly struct ParagraphChange(int first, int removed, int inserted)
{
    public int First { get; } = first;

    public int Removed { get; } = removed;

    public int Inserted { get; } = inserted;
}

/// <summary>
/// The text one editor shows and edits: the document's, with what the editor's input method composes in the place of
/// the range it was started over. The composition is the editor's own: nothing else that reads the document sees it.
/// </summary>
/// <remarks>
/// <para>
/// Only the paragraphs the composition is in are held here (the first one's text up to it, the composition, the last
/// one's text after it), from its start to its end. Every other paragraph is read from the document, its number and its
/// offset moved by what the composition adds, so a composition costs its own paragraph however long the document is.
/// </para>
/// <para>
/// In a document with objects the composition is in the document itself, whose tokens are indexed by position, and
/// this is the document's text throughout.
/// </para>
/// </remarks>
/// <param name="document">The document's text.</param>
/// <param name="keepsBuffer">
/// Whether the buffer of a composition is kept for the next one. Not for a password, whose text would stay in it.
/// </param>
internal sealed class EditorText(ParagraphBuffer document, bool keepsBuffer) : TextSource
{
    // The longest composed text whose buffer is kept: the paragraph it is in, with what is composed.
    private const int KeptLength = 4096;

    private ParagraphBuffer? _composed; // The composed paragraphs, while composing.
    private ParagraphBuffer? _kept; // The buffer for them, used again by the next composition unless this one outgrew it.
    private string? _text;
    private int _start; // The composition's, the same in the document and here.
    private int _length;
    private int _replaced; // The length of the document's text it stands for.
    private int _first; // The first composed paragraph, the same in the document and here.
    private int _firstStart;
    private int _covered; // How many of the document's paragraphs the composed ones stand for.

    /// <summary>Whether a composition stands in for a range of the document.</summary>
    public bool IsComposing => _composed is not null;

    /// <summary>Where the composition starts.</summary>
    public int CompositionStart => _start;

    /// <summary>The composition's length.</summary>
    public int CompositionLength => _length;

    /// <summary>The length of the document's text, from <see cref="CompositionStart"/>, that the composition stands for.</summary>
    public int ReplacedLength => _replaced;

    /// <summary>A number that increases when the composition changes the text.</summary>
    public int Version { get; private set; }

    /// <summary>The objects in the text, if it is an <see cref="InlineDocument"/>'s.</summary>
    public InlineDocument? Inlines => document.Inlines;

    /// <summary>The length of the text.</summary>
    public int Length => document.Length + Added;

    private int Added => _length - _replaced;

    private int AddedParagraphs => _composed is null ? 0 : _composed.ParagraphCount - _covered;

    /// <inheritdoc/>
    public override int ParagraphCount => document.ParagraphCount + AddedParagraphs;

    /// <summary>Whether a paragraph is a composed one, and its number there or in the document.</summary>
    private bool IsComposed(int paragraph, out int number)
    {
        number = paragraph;
        if (_composed is null || paragraph < _first)
            return false;
        bool composed = paragraph - _first < _composed.ParagraphCount;
        number -= composed ? _first : AddedParagraphs;
        return composed;
    }

    /// <inheritdoc/>
    public override int ParagraphStart(int paragraph) => IsComposed(paragraph, out int number)
        ? _firstStart + _composed!.ParagraphStart(number)
        : document.ParagraphStart(number) + (paragraph > _first ? Added : 0);

    /// <inheritdoc/>
    public override int ParagraphOf(int index)
    {
        if (_composed is null || index < _firstStart)
            return document.ParagraphOf(index);
        return index <= _firstStart + _composed.Length
            ? _first + _composed.ParagraphOf(index - _firstStart)
            : document.ParagraphOf(index - Added) + AddedParagraphs;
    }

    /// <inheritdoc/>
    public override ReadOnlySpan<char> ParagraphText(int paragraph) =>
        IsComposed(paragraph, out int number) ? _composed!.ParagraphText(number) : document.ParagraphText(number);

    /// <inheritdoc/>
    public override int SeparatorLength(int paragraph) => paragraph < ParagraphCount - 1 ? 1 : 0;

    /// <inheritdoc/>
    protected internal override bool IsInlineObject(int index) => document.IsInlineObject(index);

    /// <summary>The whole text. Built on first use after a change; the document's own string while nothing is composed.</summary>
    public override string ToString() => _composed is null
        ? document.ToString()
        : _text ??= string.Create(Length, this, static (destination, text) => text.CopyTo(0, destination));

    /// <summary>The text of a range.</summary>
    public string GetText(int start, int end)
    {
        if (_composed is null)
            return document.GetText(start, end);
        start = Math.Clamp(start, 0, Length);
        end = Math.Clamp(end, start, Length);
        if (start == 0 && end == Length)
            return ToString();
        return start == end ? "" : string.Create(end - start, new TextRange(this, start), static (destination, range) => range.Text.CopyTo(range.Start, destination));
    }

    // Not a tuple: see ParagraphBuffer.GetText.
    private readonly struct TextRange(EditorText text, int start)
    {
        public readonly EditorText Text = text;
        public readonly int Start = start;
    }

    /// <summary>Copies the text from <paramref name="start"/> into a span, as many characters as it holds.</summary>
    public void CopyTo(int start, Span<char> destination)
    {
        if (_composed is not null)
        {
            int before = Math.Clamp(_firstStart - start, 0, destination.Length);
            if (before > 0)
                document.CopyTo(start, destination[..before]);
            start += before;
            destination = destination[before..];
            int composed = Math.Clamp(_firstStart + _composed.Length - start, 0, destination.Length);
            if (composed > 0)
                _composed.CopyTo(start - _firstStart, destination[..composed]);
            start += composed - Added;
            destination = destination[composed..];
        }

        if (!destination.IsEmpty)
            document.CopyTo(start, destination);
    }

    // ---- Composition ----

    /// <summary>Starts a composition, empty yet, over a range of the document.</summary>
    public ParagraphChange StartComposition(int start, int end)
    {
        int last = document.ParagraphOf(end);
        _first = document.ParagraphOf(start);
        _firstStart = document.ParagraphStart(_first);
        _covered = last - _first + 1;
        _start = start;
        _replaced = end - start;
        _length = 0;
        _composed = _kept ??= new ParagraphBuffer();
        _composed.SetText(document.ParagraphText(_first)[..(start - _firstStart)]);
        _composed.Replace(_composed.Length, _composed.Length, document.ParagraphText(last)[(end - document.ParagraphStart(last))..], out _, out _, out _);
        OnChanged();
        return new ParagraphChange(_first, _covered, 1);
    }

    /// <summary>Changes what is composed.</summary>
    public ParagraphChange Compose(ReadOnlySpan<char> text)
    {
        int start = _start - _firstStart;
        _length = _composed!.Replace(start, start + _length, text, out int first, out int removed, out int inserted);
        OnChanged();
        return new ParagraphChange(_first + first, removed, inserted);
    }

    /// <summary>Ends the composition: the text is the document's again.</summary>
    public ParagraphChange EndComposition()
    {
        var change = new ParagraphChange(_first, _composed!.ParagraphCount, _covered);
        _composed = null;
        _start = _length = _replaced = 0;
        OnChanged();
        return change;
    }

    private void OnChanged()
    {
        if (_composed is { } composed && (!keepsBuffer || composed.ParagraphCount > 1 || composed.Length > KeptLength))
            _kept = null; // Let go when the composition ends.
        _text = null;
        Version++;
    }

    /// <summary>
    /// The document changed. A composition keeps its place in the text around it: text inserted where it is goes after
    /// it, or before it if it stands for some of the document's text. A change that took any of that text ends it.
    /// </summary>
    /// <returns>The paragraphs of this text that changed.</returns>
    public ParagraphChange OnReplaced(in TextChange change)
    {
        int first = change.FirstLine, last = first + change.RemovedLines, moved = change.InsertedLines - change.RemovedLines;
        if (_composed is null)
            return new ParagraphChange(first, change.RemovedLines, change.InsertedLines);
        _text = null;
        int added = AddedParagraphs;
        if (first >= _first + _covered)
            return new ParagraphChange(first + added, change.RemovedLines, change.InsertedLines);
        int end = change.Start + change.RemovedLength, delta = change.InsertedLength - change.RemovedLength;
        if (last <= _first)
        {
            _first += moved;
            _firstStart += delta;
            _start += delta;
            return new ParagraphChange(first, change.RemovedLines, change.InsertedLines);
        }

        // In the paragraphs the composition is in: they are taken from the document again.
        first = Math.Min(first, _first);
        last = Math.Max(last, _first + _covered);
        if (_replaced > 0 && change.Start < _start + _replaced && end > _start)
        {
            EndComposition();
        }
        else
        {
            string text = _composed.GetText(_start - _firstStart, _start - _firstStart + _length);
            int start = _replaced > 0 && end <= _start ? _start + delta : change.Map(_start);
            StartComposition(start, start + _replaced);
            Compose(text);
        }

        return new ParagraphChange(first, last - first + added, last - first + moved + AddedParagraphs);
    }
}
