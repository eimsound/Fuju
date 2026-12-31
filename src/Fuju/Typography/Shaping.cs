namespace Fuju.Typography;

/// <summary>The vertical metrics of a face at a size, in logical pixels.</summary>
public readonly struct FontMetrics : IEquatable<FontMetrics>
{
    /// <summary>Creates font metrics.</summary>
    /// <param name="Ascent">The distance from the baseline to the top of the line box, positive.</param>
    /// <param name="Descent">The distance from the baseline to the bottom of the line box, positive.</param>
    /// <param name="LineGap">The extra space the font asks for between lines (its leading); zero or more.</param>
    /// <param name="UnderlineOffset">The distance from the baseline down to the centre of an underline.</param>
    /// <param name="UnderlineThickness">The thickness of an underline.</param>
    /// <param name="StrikethroughOffset">The distance from the baseline up to the centre of a strikethrough line.</param>
    /// <param name="StrikethroughThickness">The thickness of a strikethrough line.</param>
    public FontMetrics(float Ascent, float Descent, float LineGap, float UnderlineOffset, float UnderlineThickness,
        float StrikethroughOffset, float StrikethroughThickness)
    {
        this.Ascent = Ascent;
        this.Descent = Descent;
        this.LineGap = LineGap;
        this.UnderlineOffset = UnderlineOffset;
        this.UnderlineThickness = UnderlineThickness;
        this.StrikethroughOffset = StrikethroughOffset;
        this.StrikethroughThickness = StrikethroughThickness;
    }

    /// <summary>The distance from the baseline to the top of the line box, positive.</summary>
    public float Ascent { get; init; }

    /// <summary>The distance from the baseline to the bottom of the line box, positive.</summary>
    public float Descent { get; init; }

    /// <summary>The extra space the font asks for between lines (its leading); zero or more.</summary>
    public float LineGap { get; init; }

    /// <summary>The distance from the baseline down to the centre of an underline.</summary>
    public float UnderlineOffset { get; init; }

    /// <summary>The thickness of an underline.</summary>
    public float UnderlineThickness { get; init; }

    /// <summary>The distance from the baseline up to the centre of a strikethrough line.</summary>
    public float StrikethroughOffset { get; init; }

    /// <summary>The thickness of a strikethrough line.</summary>
    public float StrikethroughThickness { get; init; }

    /// <summary>The height of the capital letters above the baseline; zero when the font gives none.</summary>
    public float CapHeight { get; init; }

    /// <summary>The height of the lowercase letters without ascenders above the baseline; zero when the font gives none.</summary>
    public float XHeight { get; init; }

    /// <summary>
    /// The middle of the letters above the baseline: halfway between half the capital height and half the x-height, where
    /// a line of mixed-case text looks centred. Estimated from the size when the font gives neither height.
    /// </summary>
    /// <param name="size">The font size the metrics are for.</param>
    internal float LetterMiddle(float size) => (LetterHeight(size, capitals: true) + LetterHeight(size, capitals: false)) / 4;

    /// <summary>The height of the capital letters, or of the lowercase ones without ascenders, estimated from the size when the font gives none.</summary>
    internal float LetterHeight(float size, bool capitals) =>
        capitals ? (CapHeight > 0 ? CapHeight : size * 0.7f) : (XHeight > 0 ? XHeight : size * 0.5f);

    /// <inheritdoc/>
    public bool Equals(FontMetrics other) =>
        Ascent.Equals(other.Ascent) && Descent.Equals(other.Descent) && LineGap.Equals(other.LineGap) && UnderlineOffset.Equals(other.UnderlineOffset) &&
        UnderlineThickness.Equals(other.UnderlineThickness) && StrikethroughOffset.Equals(other.StrikethroughOffset) &&
        StrikethroughThickness.Equals(other.StrikethroughThickness) && CapHeight.Equals(other.CapHeight) && XHeight.Equals(other.XHeight);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontMetrics other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(Ascent, Descent, LineGap, UnderlineOffset, UnderlineThickness, StrikethroughOffset, StrikethroughThickness, HashCode.Combine(CapHeight, XHeight));

    /// <summary>Whether two sets of metrics are equal.</summary>
    public static bool operator ==(FontMetrics left, FontMetrics right) => left.Equals(right);

    /// <summary>Whether two sets of metrics differ.</summary>
    public static bool operator !=(FontMetrics left, FontMetrics right) => !left.Equals(right);
}

/// <summary>One run for <see cref="ITextSystem.ShapeRun"/>: a range of a paragraph in one font, size and direction.</summary>
public readonly struct ShapingRun : IEquatable<ShapingRun>
{
    /// <summary>Creates a run.</summary>
    /// <param name="Start">The run's first character, as an index into the paragraph.</param>
    /// <param name="Length">The number of UTF-16 code units in the run; at least one.</param>
    /// <param name="Font">The requested face. Characters it cannot display come from fallback faces.</param>
    /// <param name="Size">The font size, in logical pixels.</param>
    /// <param name="BidiLevel">
    /// The run's resolved bidirectional embedding level (UAX #9). Odd is right to left. It is final: the text system
    /// shapes in this direction and does not run the bidirectional algorithm.
    /// </param>
    /// <param name="Language">
    /// The language of the text as a BCP 47 tag (<c>"ja"</c>, <c>"zh-Hant"</c>), or <see langword="null"/> for the user's
    /// own language as the system reports it.
    /// </param>
    /// <param name="Features">
    /// OpenType feature settings applied over the shaper's defaults, or <see langword="null"/> for none.
    /// </param>
    public ShapingRun(int Start, int Length, FontId Font, float Size, byte BidiLevel, string? Language = null, FontFeatures? Features = null)
    {
        this.Start = Start;
        this.Length = Length;
        this.Font = Font;
        this.Size = Size;
        this.BidiLevel = BidiLevel;
        this.Language = Language;
        this.Features = Features is { IsEmpty: false } ? Features : null;
    }

    /// <summary>The run's first character, as an index into the paragraph.</summary>
    public int Start { get; init; }

    /// <summary>The number of UTF-16 code units in the run.</summary>
    public int Length { get; init; }

    /// <summary>The requested face.</summary>
    public FontId Font { get; init; }

    /// <summary>The font size, in logical pixels.</summary>
    public float Size { get; init; }

    /// <summary>The resolved bidirectional level; odd is right to left.</summary>
    public byte BidiLevel { get; init; }

    /// <summary>
    /// The language of the text, a BCP 47 tag with hyphens (<c>"ja"</c>, <c>"zh-Hans"</c>, <c>"en-GB"</c>), or
    /// <see langword="null"/> when nothing states one.
    /// </summary>
    /// <remarks>
    /// A text system uses it where the language decides how a character is drawn: which face Han ideographs fall back to
    /// (Japanese, Simplified or Traditional Chinese, Korean), and the shaper's language for language-specific forms
    /// (OpenType <c>locl</c>). <see langword="null"/> means the user's language as the system reports it (the preferred
    /// languages on Apple systems, the user's locale on Windows, <c>LC_ALL</c>, <c>LC_CTYPE</c> or <c>LANG</c> on
    /// Linux, the browser's language on the web). Every text system must tell Japanese (<c>ja</c>), Korean (<c>ko</c>),
    /// Simplified Chinese (<c>zh-Hans</c>, <c>zh-CN</c>, <c>zh-SG</c>, <c>zh</c>), Traditional Chinese (<c>zh-Hant</c>,
    /// <c>zh-TW</c>) and Hong Kong Chinese (<c>zh-HK</c>) apart; what it does with other tags is its own (the system's
    /// locale rules apply), and none may fail on one. The core passes tags in BCP 47's canonical case (<c>zh-Hant-TW</c>),
    /// so they compare ordinally.
    /// </remarks>
    public string? Language { get; init; }

    /// <summary>
    /// OpenType feature settings for the run, or <see langword="null"/> for none: each turns a feature on or off, or picks
    /// an alternate, over what the shaper applies by default (<c>kern</c>, <c>liga</c>, <c>calt</c>, <c>clig</c> and the
    /// script's required features stay on unless a setting turns them off).
    /// </summary>
    /// <remarks>
    /// Features choose glyphs; they never change a face's outlines, so the glyphs they give are rasterised as any other
    /// glyph of the face (<see cref="ITextSystem.RasterizeGlyph"/> is not told them). A text system applies them in every
    /// face the run uses, fallback faces included, as a browser applies <c>font-feature-settings</c>.
    /// </remarks>
    public FontFeatures? Features { get; init; }

    /// <summary>Whether the run reads right to left: its level is odd.</summary>
    public bool IsRightToLeft => (BidiLevel & 1) != 0;

    /// <inheritdoc/>
    public bool Equals(ShapingRun other) =>
        Start == other.Start && Length == other.Length && Font == other.Font && Size.Equals(other.Size) && BidiLevel == other.BidiLevel &&
        FontFeatures.Same(Features, other.Features) &&
        string.Equals(Language, other.Language, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ShapingRun other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Start, Length, Font, Size, BidiLevel);

    /// <summary>Whether two runs are equal.</summary>
    public static bool operator ==(ShapingRun left, ShapingRun right) => left.Equals(right);

    /// <summary>Whether two runs differ.</summary>
    public static bool operator !=(ShapingRun left, ShapingRun right) => !left.Equals(right);
}

/// <summary>
/// A growable list of shaped glyphs that <see cref="ITextSystem.ShapeRun"/> appends to. The core owns it and reuses
/// it, so shaping into it allocates nothing once it has grown to the size of the text.
/// </summary>
public sealed class GlyphBuffer
{
    private ShapedGlyph[] _glyphs;
    private float[] _runWidths = new float[8];
    private int _count;
    private int _runCount;

    /// <summary>Creates an empty buffer.</summary>
    public GlyphBuffer()
        : this(64)
    {
    }

    /// <summary>Creates an empty buffer with room for a number of glyphs.</summary>
    /// <param name="capacity">The number of glyphs it holds before it grows.</param>
    public GlyphBuffer(int capacity) => _glyphs = new ShapedGlyph[Math.Max(capacity, 4)];

    /// <summary>The number of glyphs held.</summary>
    public int Count => _count;

    /// <summary>The number of runs ended with <see cref="EndRun"/>.</summary>
    public int RunCount => _runCount;

    /// <summary>The glyphs held, in the order they were added.</summary>
    public ReadOnlySpan<ShapedGlyph> Glyphs => new(_glyphs, 0, _count);

    /// <summary>The glyphs held, for writing in place.</summary>
    internal Span<ShapedGlyph> GlyphsForWriting => new(_glyphs, 0, _count);

    /// <summary>The advance width each run reported, in order.</summary>
    public ReadOnlySpan<float> RunWidths => new(_runWidths, 0, _runCount);

    /// <summary>Forgets every glyph and run, keeping the storage.</summary>
    public void Clear()
    {
        _count = 0;
        _runCount = 0;
    }

    /// <summary>Makes room for a number of further glyphs, so that adding them does not grow the buffer one step at a time.</summary>
    /// <param name="additional">How many glyphs are about to be added.</param>
    public void Reserve(int additional)
    {
        int needed = _count + additional;
        if (needed > _glyphs.Length)
            Array.Resize(ref _glyphs, Math.Max(needed, _glyphs.Length * 2));
    }

    /// <summary>Appends a glyph.</summary>
    /// <param name="glyph">The glyph, positioned as <see cref="ITextSystem.ShapeRun"/> describes.</param>
    public void Add(in ShapedGlyph glyph)
    {
        if (_count == _glyphs.Length)
            Array.Resize(ref _glyphs, _glyphs.Length * 2);
        _glyphs[_count++] = glyph;
    }

    /// <summary>Ends the run whose glyphs were just added, recording its advance width.</summary>
    /// <param name="width">The run's advance width, in logical pixels.</param>
    public void EndRun(float width)
    {
        if (_runCount == _runWidths.Length)
            Array.Resize(ref _runWidths, _runWidths.Length * 2);
        _runWidths[_runCount++] = width;
    }
}
