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

    /// <summary>Whether the span is an inline object (<see cref="InlineObject"/>): its U+FFFC laid out as a box.</summary>
    public bool IsObject => Object != 0;

    /// <summary>Where an inline object sits on its line, vertically; <see cref="InlineAlignment.Baseline"/> for text.</summary>
    public InlineAlignment ObjectAlignment => Object == 0 ? InlineAlignment.Baseline : (InlineAlignment)(Object - 1);

    /// <summary>An inline object's width, in logical pixels; zero for text.</summary>
    public float ObjectWidth { get; internal init; }

    /// <summary>An inline object's height, in logical pixels; zero for text.</summary>
    public float ObjectHeight { get; internal init; }

    /// <summary>
    /// For an object on <see cref="InlineAlignment.Baseline"/>: how far below the object's top the text's baseline
    /// runs, in logical pixels (its height, for an object that stands on the baseline).
    /// </summary>
    public float ObjectBaseline { get; internal init; }

    /// <summary>
    /// A span that lays out one U+FFFC (OBJECT REPLACEMENT CHARACTER) as a box of a size, not as a glyph: an image, a
    /// formula or a control an editor draws in the text. The box takes part in line breaking as one unbreakable piece,
    /// which a line may break before and after, and the line it is on grows to fit it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The paragraph's text must hold U+FFFC at <paramref name="start"/>; a span over any other character lays it out
    /// as text. The font and size are those of the text around the object: the line's metrics take them in, and
    /// <see cref="InlineAlignment.Center"/> centres on their letters' middle.
    /// </para>
    /// <para>
    /// Where the box ends up is <see cref="TextLayout.TryGetObjectRect"/>; its run (<see cref="VisualRun.IsObject"/>)
    /// draws nothing, so the editor draws the object there. A change of its size is a change of the paragraph
    /// (<see cref="TextLayout.InvalidateParagraph"/>).
    /// </para>
    /// </remarks>
    /// <param name="start">The U+FFFC, in the paragraph's text.</param>
    /// <param name="font">The font of the text around the object.</param>
    /// <param name="size">Its size, in logical pixels.</param>
    /// <param name="width">The box's width, in logical pixels.</param>
    /// <param name="height">The box's height, in logical pixels.</param>
    /// <param name="alignment">Where the box sits on its line, vertically.</param>
    /// <param name="baseline">
    /// For <see cref="InlineAlignment.Baseline"/>: how far below the box's top the text's baseline runs; NaN (the
    /// default) for its height, standing the box on the baseline. Ignored by the other alignments.
    /// </param>
    /// <param name="style">The caller's index, carried through to the object's <see cref="VisualRun"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is negative or not finite, or the alignment is not one of <see cref="InlineAlignment"/>'s.</exception>
    public static StyleSpan InlineObject(int start, FontId font, float size, float width, float height,
        InlineAlignment alignment = InlineAlignment.Baseline, float baseline = float.NaN, int style = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        if (!float.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width), width, "An inline object's width is finite and not negative.");
        if (!float.IsFinite(height) || height < 0)
            throw new ArgumentOutOfRangeException(nameof(height), height, "An inline object's height is finite and not negative.");
        if (alignment > InlineAlignment.Bottom)
            throw new ArgumentOutOfRangeException(nameof(alignment));
        if (float.IsInfinity(baseline))
            throw new ArgumentOutOfRangeException(nameof(baseline), baseline, "An inline object's baseline is finite, or NaN for its height.");
        return new StyleSpan(start, 1, font, size, style)
        {
            Object = (byte)((byte)alignment + 1),
            ObjectWidth = width,
            ObjectHeight = height,
            ObjectBaseline = float.IsNaN(baseline) ? height : baseline,
        };
    }

    /// <summary>The index after the span's last character.</summary>
    public int End => Start + Length;
}
