namespace Fuju.Typography;

/// <summary>
/// A stretch of a paragraph in one font, size and set of font features: what a <see cref="TextSource"/> gives
/// <see cref="TextLayout"/> for each paragraph (<see cref="TextSource.ParagraphStyles"/>), in paragraph-local indices.
/// </summary>
/// <remarks>
/// <para>
/// Spans are sorted, do not overlap, and need not cover the paragraph: text no span covers is laid out with the
/// layout's own font (<see cref="TextLayoutOptions.Font"/>). A span's <see cref="Style"/> is the caller's: the layout
/// carries it through to each <see cref="VisualRun"/>, for the caller to choose colours and decorations by.
/// </para>
/// <para>
/// Spans that change only colour need not be spans at all: colour is applied when the text is painted
/// (<see cref="TextLayout.Paint(Graphics.PaintContext, Point, Color, int, int, double)"/> over a range), so a code
/// editor that colours tokens anew does not lay its lines out again.
/// </para>
/// </remarks>
public readonly struct StyleSpan
{
    /// <summary>Creates a span.</summary>
    /// <param name="start">Its first character, in the paragraph's text.</param>
    /// <param name="length">Its length in UTF-16 code units.</param>
    /// <param name="font">The font (see <see cref="ITextSystem.ResolveFont"/>).</param>
    /// <param name="size">The size, in logical pixels.</param>
    /// <param name="style">The caller's index for colour and decorations; the layout only carries it through.</param>
    public StyleSpan(int start, int length, FontId font, float size, int style = 0)
    {
        Start = start;
        Length = length;
        Font = font;
        Size = size;
        Style = style;
    }

    /// <summary>The first character, in the paragraph's text.</summary>
    public int Start { get; init; }

    /// <summary>The length, in UTF-16 code units.</summary>
    public int Length { get; init; }

    /// <summary>The font.</summary>
    public FontId Font { get; init; }

    /// <summary>The size, in logical pixels.</summary>
    public float Size { get; init; }

    /// <summary>The caller's index for colour and decorations; the layout only carries it through.</summary>
    public int Style { get; init; }

    /// <summary>The OpenType feature settings the span is shaped with, or null for none.</summary>
    public FontFeatures? Features { get; init; }

    /// <summary>Space added after each character (each grapheme or shaped cluster), in logical pixels; zero for none.</summary>
    public float LetterSpacing { get; init; }

    /// <summary>
    /// Space before the span's first character, in logical pixels, laid out as part of that character's advance; zero
    /// on a stretch cut from a span that starts earlier (a span across a paragraph break).
    /// </summary>
    internal float PaddingStart { get; init; }

    /// <summary>Space after the span's last character, as <see cref="PaddingStart"/>; zero where the span goes on.</summary>
    internal float PaddingEnd { get; init; }

    /// <summary>
    /// For an inline object (a stretch of one U+FFFC laid out as a box, not shaped): its alignment plus one
    /// (<see cref="InlineAlignment"/>); zero for text.
    /// </summary>
    internal byte Object { get; init; }

    /// <summary>An inline object's width.</summary>
    internal float ObjectWidth { get; init; }

    /// <summary>An inline object's height.</summary>
    internal float ObjectHeight { get; init; }

    /// <summary>For <see cref="InlineAlignment.Baseline"/>: how far below the object's top the text's baseline goes.</summary>
    internal float ObjectBaseline { get; init; }

    /// <summary>The index after the span's last character.</summary>
    public int End => Start + Length;
}
