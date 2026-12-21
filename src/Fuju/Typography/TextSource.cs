namespace Fuju.Typography;

/// <summary>
/// A text as paragraphs: where the core's layout, text boundaries and caret movement read text from. A document kept in
/// another form (a rope, a list of lines, a rich text model) implements it to be laid out and stepped through without
/// becoming one string.
/// </summary>
/// <remarks>
/// <para>
/// A paragraph is the text between two separators (<see cref="IsSeparator"/>: CR, LF, CR LF, VT, FF, NEL, LS, PS); an empty
/// text is one empty paragraph. Indices are UTF-16 code units from the start of the whole text, separators included, so
/// paragraph <c>p</c> starts at <see cref="ParagraphStart"/> and its separator follows its
/// <see cref="ParagraphText"/>.
/// </para>
/// <para>
/// A paragraph's text holds no separator, except U+2028 LINE SEPARATOR where the source keeps it as a line break
/// inside the paragraph: a rich text editor's Shift+Enter, which starts a new line but not a new paragraph with its own
/// formatting. The layout ends the line after it (<see cref="LayoutLine.EndsWithLineBreak"/>), whatever the wrapping;
/// it has no advance, and the caret stops before it and after it as at a paragraph's end and the next one's start.
/// The core's own sources split paragraphs at it instead, as at the other separators.
/// </para>
/// <para>
/// The members are read often (a caret step reads the paragraph it is in) and must answer without allocating:
/// <see cref="ParagraphText"/> returns a span over storage the source keeps, valid until the text changes or the source
/// is asked for another paragraph's text: a rope may copy each paragraph into one buffer it reuses. The core reads one
/// paragraph's span at a time. Not thread-safe: the UI thread's.
/// </para>
/// </remarks>
public abstract class TextSource
{
    /// <summary>Creates a source.</summary>
    protected TextSource()
    {
    }

    /// <summary>The number of paragraphs; at least one (an empty text is one empty paragraph).</summary>
    public abstract int ParagraphCount { get; }

    /// <summary>The index of a paragraph's first character in the whole text.</summary>
    /// <param name="paragraph">The paragraph, from 0 to <see cref="ParagraphCount"/> - 1.</param>
    public abstract int ParagraphStart(int paragraph);

    /// <summary>
    /// A paragraph's text, without its separator. The span may be over a buffer the source reuses: it is read before the
    /// source is asked for another paragraph.
    /// </summary>
    /// <param name="paragraph">The paragraph, from 0 to <see cref="ParagraphCount"/> - 1.</param>
    public abstract ReadOnlySpan<char> ParagraphText(int paragraph);

    /// <summary>The length of the separator after a paragraph: 0 for the last, 2 for CR LF, else 1.</summary>
    /// <param name="paragraph">The paragraph, from 0 to <see cref="ParagraphCount"/> - 1.</param>
    public abstract int SeparatorLength(int paragraph);

    /// <summary>
    /// The paragraph holding a whole-text index; an index at a separator belongs to the paragraph it ends. The default
    /// searches <see cref="ParagraphStart"/> by halves; a source with an index of its own answers faster.
    /// </summary>
    /// <param name="index">The index, from 0 to <see cref="TotalLength"/>.</param>
    public virtual int ParagraphOf(int index)
    {
        int lo = 0;
        int hi = ParagraphCount - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (ParagraphStart(mid) <= index)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    /// <summary>
    /// A paragraph's style spans (fonts, sizes, features and the caller's style indices), relative to the paragraph,
    /// sorted and not overlapping; empty (the default) for the layout's own font throughout. Like
    /// <see cref="ParagraphText"/>, the span may be over a buffer the source reuses, and is read before the source is
    /// asked for another paragraph. A change of a paragraph's styles is a change of the paragraph
    /// (<see cref="TextLayout.InvalidateParagraph"/>); a change of colour alone need not be a style at all.
    /// </summary>
    /// <param name="paragraph">The paragraph, from 0 to <see cref="ParagraphCount"/> - 1.</param>
    public virtual ReadOnlySpan<StyleSpan> ParagraphStyles(int paragraph) => default;

    /// <summary>
    /// A paragraph's own formatting: alignment, indents, the space above and below it, line height and direction, over
    /// the layout's; the default (<c>default</c>) leaves everything to the layout. Read when the paragraph is laid out;
    /// a change is a change of the paragraph (<see cref="TextLayout.InvalidateParagraph"/>).
    /// </summary>
    /// <param name="paragraph">The paragraph, from 0 to <see cref="ParagraphCount"/> - 1.</param>
    public virtual ParagraphOptions ParagraphOptions(int paragraph) => default;

    /// <summary>
    /// Whether an inline object occupies this position in the whole text. Its edges are grapheme and word
    /// boundaries. The default uses the paragraph styles. Editors with a token index can answer before layout.
    /// </summary>
    /// <param name="index">The UTF-16 index in the whole text, from 0 to <see cref="TotalLength"/>.</param>
    /// <returns>True for a U+FFFC that represents an object. A literal U+FFFC returns false.</returns>
    protected internal virtual bool IsInlineObject(int index)
    {
        int paragraph = ParagraphOf(index);
        int local = index - ParagraphStart(paragraph);
        ReadOnlySpan<char> text = ParagraphText(paragraph);
        if ((uint)local >= (uint)text.Length || text[local] != InlineObjectSpan.ObjectText[0])
            return false;
        foreach (ref readonly StyleSpan style in ParagraphStyles(paragraph))
        {
            if (style.Start > local)
                break;
            if (style.IsObject && local < style.End)
                return true;
        }

        return false;
    }

    /// <summary>The length of the whole text.</summary>
    public int TotalLength
    {
        get
        {
            int last = ParagraphCount - 1;
            return ParagraphStart(last) + ParagraphText(last).Length;
        }
    }

    /// <summary>
    /// Whether a character separates paragraphs in plain text, as the core's own sources split it: CR, LF, VT, FF, NEL,
    /// LS or PS. A source may keep LS inside a paragraph instead, as a line break.
    /// </summary>
    public static bool IsSeparator(char c) => c is '\n' or '\r' or '\u000B' or '\u000C' or '\u0085' or '\u2028' or '\u2029';
}
