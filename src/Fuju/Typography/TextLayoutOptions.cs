namespace Fuju.Typography;

/// <summary>
/// What a <see cref="TextLayout"/> lays its text out with besides the text and its styles: the font of text no span
/// covers, the direction, and how lines are broken.
/// </summary>
/// <remarks>
/// Create one with <see cref="TextLayoutOptions(FontId, float)"/> and set the rest with an object initializer or
/// <c>with</c>; the constructor sets the defaults that are not zero (no width limit, the font's own line height, the
/// default tab stops).
/// </remarks>
public readonly struct TextLayoutOptions : IEquatable<TextLayoutOptions>
{
    /// <summary>Creates options for text in a font and size, unwrapped, left to right where the text does not say.</summary>
    /// <param name="font">The font of text no style span covers (see <see cref="ITextSystem.ResolveFont"/>).</param>
    /// <param name="size">Its size, in logical pixels.</param>
    public TextLayoutOptions(FontId font, float size)
    {
        Font = font;
        Size = size;
    }

    /// <summary>The font of text no style span covers.</summary>
    public FontId Font { get; init; }

    /// <summary>The size of text no style span covers, in logical pixels.</summary>
    public float Size { get; init; }

    /// <summary>The style index of text no style span covers (<see cref="VisualRun.Style"/>).</summary>
    public int Style { get; init; }

    /// <summary>The OpenType feature settings of text no style span covers, or null.</summary>
    public FontFeatures? Features { get; init; }

    /// <summary>The letter spacing of text no style span covers, in logical pixels.</summary>
    public float LetterSpacing { get; init; }

    /// <summary>
    /// Whether adjacent full-width Chinese and Japanese punctuation marks give up the blank between them
    /// (<see cref="TextSpacingTrim.Normal"/>, the default).
    /// </summary>
    public TextSpacingTrim SpacingTrim { get; init; }

    /// <summary>The language of the text, a BCP 47 tag, for the shaper's language-specific forms; null for none.</summary>
    public string? Language { get; init; }

    /// <summary>How each paragraph's base direction is chosen; <see cref="TextDirection.Auto"/> by default.</summary>
    public TextDirection Direction { get; init; }

    /// <summary>
    /// Whether the surface the text is in is laid out right to left: the direction <see cref="TextDirection.Auto"/>
    /// falls back to and <see cref="TextDirection.Inherit"/> takes, and the side <see cref="TextLayout.Alignment"/>
    /// starts from (<see cref="Node.IsRightToLeft"/>).
    /// </summary>
    public bool IsRightToLeft { get; init; }

    /// <summary>The width lines are broken to fit, or infinity (the default) for none.</summary>
    public float MaxWidth { get; init; } = float.PositiveInfinity;

    /// <summary>How lines are broken when they are wider than <see cref="MaxWidth"/>; <see cref="TextWrapping.NoWrap"/> by default.</summary>
    public TextWrapping Wrapping { get; init; }

    /// <summary>The most lines laid out, across paragraphs; zero (the default) for no limit. Ignored by lazy shaping.</summary>
    public int MaxLines { get; init; }

    /// <summary>Whether a line cut short by <see cref="MaxLines"/> or <see cref="MaxWidth"/> unwrapped ends with an ellipsis.</summary>
    public bool Ellipsis { get; init; }

    /// <summary>The height of every line, in logical pixels, or NaN (the default) for each line's own ascent and descent.</summary>
    public float LineHeight { get; init; } = float.NaN;

    /// <summary>Where the layout's height starts above the first line; its top (the default) or a line of its letters. Ignored by lazy shaping.</summary>
    /// <remarks>
    /// With another edge than the default, y zero is at that edge: the first line's top, and so the first paragraph's
    /// (<see cref="TextLayout.ParagraphTop"/>), is above it, at a negative y. The letters are those of <see cref="Font"/> at
    /// <see cref="Size"/>.
    /// </remarks>
    public TextTopEdge TopEdge { get; init; }

    /// <summary>Where the layout's height ends below the last line; its bottom by default. Ignored by lazy shaping.</summary>
    public TextBottomEdge BottomEdge { get; init; }

    /// <summary>The distance between tab stops, in logical pixels, or NaN (the default) for four times the paragraph's first font size.</summary>
    public float TabWidth { get; init; } = float.NaN;

    /// <summary>
    /// The device pixels per logical pixel (<see cref="WindowHost.Scale"/>), to whose grid each line's extent
    /// above and below its baseline is rounded so that baselines land on whole device pixels; zero (the default) for none.
    /// </summary>
    public float PixelScale { get; init; }

    /// <inheritdoc/>
    public bool Equals(TextLayoutOptions other) =>
        Font == other.Font && Size.Equals(other.Size) && Style == other.Style && FontFeatures.Same(Features, other.Features) &&
        LetterSpacing.Equals(other.LetterSpacing) && SpacingTrim == other.SpacingTrim && TextLanguage.Same(Language, other.Language) && Direction == other.Direction &&
        IsRightToLeft == other.IsRightToLeft && MaxWidth.Equals(other.MaxWidth) && Wrapping == other.Wrapping && MaxLines == other.MaxLines &&
        Ellipsis == other.Ellipsis && LineHeight.Equals(other.LineHeight) && TabWidth.Equals(other.TabWidth) && PixelScale.Equals(other.PixelScale) &&
        TopEdge == other.TopEdge && BottomEdge == other.BottomEdge;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextLayoutOptions other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Font, Size, (int)Direction, MaxWidth, (int)Wrapping, MaxLines, LineHeight);

    /// <summary>Whether two sets of options lay text out alike.</summary>
    public static bool operator ==(TextLayoutOptions left, TextLayoutOptions right) => left.Equals(right);

    /// <summary>Whether two sets of options lay text out differently.</summary>
    public static bool operator !=(TextLayoutOptions left, TextLayoutOptions right) => !left.Equals(right);

    /// <summary>The internal parameters these options stand for, with the breaker an editor steps through text by.</summary>
    internal TextLayoutParams ToParams(LineJustifier? justifier) => new()
    {
        Direction = Direction,
        RightToLeft = IsRightToLeft,
        DefaultFont = Font,
        DefaultSize = Size,
        DefaultStyle = Style,
        DefaultFeatures = Features,
        DefaultLetterSpacing = LetterSpacing,
        SpacingTrim = SpacingTrim,
        Language = Language,
        Lines = new LineOptions
        {
            MaxWidth = MaxWidth,
            Wrapping = Wrapping,
            Breaker = UnicodeTextBreaker.Instance,
            MaxLines = MaxLines,
            Ellipsis = Ellipsis,
            LineHeight = LineHeight,
            TopEdge = TopEdge,
            BottomEdge = BottomEdge,
            TabWidth = TabWidth,
            Scale = PixelScale,
            Justifier = justifier,
        },
    };
}
