namespace Fuju.Typography;

/// <summary>
/// One OpenType feature setting: a feature's four-character tag (<c>"tnum"</c>, <c>"liga"</c>, <c>"ss01"</c>) and the
/// value it is set to. Zero turns a feature off, one turns it on, and a larger value picks an alternate where the feature
/// offers several (<c>"salt"</c>, <c>"cv01"</c>).
/// </summary>
public readonly struct FontFeature : IEquatable<FontFeature>
{
    /// <summary>Creates a feature setting.</summary>
    /// <param name="tag">The feature's tag: four printable ASCII characters, such as <c>"tnum"</c>.</param>
    /// <param name="value">The value: 0 off, 1 on, more for an alternate.</param>
    /// <exception cref="ArgumentException">The tag is not four printable ASCII characters.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public FontFeature(string tag, int value = 1)
        : this(OpenTypeTag.Parse(tag, nameof(tag)), value)
    {
    }

    /// <summary>Creates a feature setting from a tag packed into an integer, first character in the high byte.</summary>
    /// <param name="tag">The tag, as OpenType stores it: <c>'t' &lt;&lt; 24 | 'n' &lt;&lt; 16 | 'u' &lt;&lt; 8 | 'm'</c>.</param>
    /// <param name="value">The value: 0 off, 1 on, more for an alternate.</param>
    /// <exception cref="ArgumentException">The tag is not four printable ASCII characters.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public FontFeature(uint tag, int value)
    {
        OpenTypeTag.Validate(tag, nameof(tag));
        if (value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, "A feature's value is zero or more.");
        Tag = tag;
        Value = value;
    }

    /// <summary>The feature's tag, first character in the high byte.</summary>
    public uint Tag { get; }

    /// <summary>The value: 0 off, 1 on, more for an alternate.</summary>
    public int Value { get; }

    /// <summary>The tag as its four characters. Allocates.</summary>
    public string TagName => OpenTypeTag.Format(Tag);

    /// <inheritdoc/>
    public bool Equals(FontFeature other) => Tag == other.Tag && Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontFeature other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Tag, Value);

    /// <summary>Whether two settings are equal.</summary>
    public static bool operator ==(FontFeature left, FontFeature right) => left.Equals(right);

    /// <summary>Whether two settings differ.</summary>
    public static bool operator !=(FontFeature left, FontFeature right) => !left.Equals(right);
}

/// <summary>
/// A set of OpenType feature settings, at most one per tag, applied when text is shaped: what CSS's
/// <c>font-feature-settings</c> and <c>font-variant-*</c> say. Immutable; compared by content.
/// </summary>
/// <remarks>
/// <para>
/// Features choose which of a font's glyphs stand for the text: tabular or proportional figures, small capitals,
/// ligatures, stylistic sets. A feature the font does not have does nothing. Features the shaper applies by default
/// (<c>kern</c>, <c>liga</c>, <c>calt</c>, <c>clig</c>, and the script's own) stay on unless a setting turns them off.
/// </para>
/// <para>
/// Sets combine per tag: <see cref="With"/> (or <c>+</c>) keeps every setting of both, the right one's value winning
/// where both set a tag. Text inherits features the same way: a node's settings are added to those of its ancestors, a
/// span's to its text's. The named sets set both members of a pair of opposites (<see cref="TabularFigures"/> turns
/// <c>pnum</c> off as it turns <c>tnum</c> on), so that a nearer setting replaces a farther one rather than joining it.
/// </para>
/// </remarks>
public sealed class FontFeatures : IEquatable<FontFeatures>
{
    private readonly FontFeature[] _settings;
    private readonly int _hash;
    private MergeResult? _lastMerge;
    private FontFeatures? _withoutOptionalLigatures;

    private FontFeatures(FontFeature[] sorted)
    {
        _settings = sorted;
        var hash = new HashCode();
        foreach (FontFeature f in sorted)
        {
            hash.Add(f.Tag);
            hash.Add(f.Value);
        }

        _hash = hash.ToHashCode();
    }

    /// <summary>No settings: the shaper's defaults.</summary>
    public static FontFeatures Empty { get; } = new([]);

    /// <summary>The settings, sorted by tag.</summary>
    public ReadOnlySpan<FontFeature> Settings => _settings;

    /// <summary>The number of settings.</summary>
    public int Count => _settings.Length;

    /// <summary>Whether the set has no settings.</summary>
    public bool IsEmpty => _settings.Length == 0;

    /// <summary>Makes a set of settings; where two set the same tag, the later wins.</summary>
    /// <param name="settings">The settings.</param>
    public static FontFeatures Of(params ReadOnlySpan<FontFeature> settings)
    {
        if (settings.IsEmpty)
            return Empty;
        var sorted = new FontFeature[settings.Length];
        int count = 0;
        foreach (FontFeature f in settings)
            Insert(sorted, ref count, f);
        if (count < sorted.Length)
            Array.Resize(ref sorted, count);
        return new FontFeatures(sorted);
    }

    /// <summary>A set of one setting.</summary>
    /// <param name="tag">The feature's tag, such as <c>"ss01"</c>.</param>
    /// <param name="value">The value: 0 off, 1 on, more for an alternate.</param>
    public static FontFeatures Of(string tag, int value = 1) => new([new FontFeature(tag, value)]);

    /// <summary>The value of a tag, or -1 when the set does not set it.</summary>
    /// <param name="tag">The tag, such as <c>"tnum"</c>.</param>
    public int ValueOf(string tag) => ValueOf(OpenTypeTag.Parse(tag, nameof(tag)));

    /// <summary>The value of a tag packed into an integer, or -1 when the set does not set it.</summary>
    public int ValueOf(uint tag)
    {
        int i = IndexOf(_settings, _settings.Length, tag);
        return i >= 0 ? _settings[i].Value : -1;
    }

    /// <summary>
    /// The settings of this set and of <paramref name="overrides"/>, the latter's value winning where both set a tag.
    /// Returns one of the two when the other adds nothing, so combining allocates only when it makes something new.
    /// </summary>
    /// <param name="overrides">The settings that win.</param>
    public FontFeatures With(FontFeatures? overrides)
    {
        if (overrides is null || overrides.IsEmpty || ReferenceEquals(overrides, this))
            return this;
        if (IsEmpty)
            return overrides;
        // Text resolves its inherited settings again whenever it lays out (a canvas on every run), merging the same sets
        // each time: the last merge is kept, so a repeat returns the same set and allocates nothing.
        if (_lastMerge is { } last && ReferenceEquals(last.Overrides, overrides))
            return last.Result;
        FontFeatures result = Merge(overrides);
        _lastMerge = new MergeResult(overrides, result);
        return result;
    }

    private FontFeatures Merge(FontFeatures overrides)
    {
        var merged = new FontFeature[_settings.Length + overrides._settings.Length];
        _settings.CopyTo(merged, 0);
        int count = _settings.Length;
        foreach (FontFeature f in overrides._settings)
            Insert(merged, ref count, f);
        if (count == overrides._settings.Length)
            return overrides; // Every tag of this set is overridden.
        Array.Resize(ref merged, count);
        var result = new FontFeatures(merged);
        return result.Equals(this) ? this : result;
    }

    // One object, so that a merge is published whole to a reader on another thread.
    private sealed class MergeResult(FontFeatures overrides, FontFeatures result)
    {
        public FontFeatures Overrides { get; } = overrides;

        public FontFeatures Result { get; } = result;
    }

    /// <summary>The settings of both, the right one's value winning where both set a tag: <see cref="With"/>.</summary>
    public static FontFeatures operator +(FontFeatures left, FontFeatures right)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.With(right);
    }

    /// <summary>
    /// The settings under which text with letter spacing is shaped: the optional ligatures (<c>liga</c>, <c>clig</c>,
    /// <c>dlig</c>, <c>hlig</c>) off, as CSS asks, unless these settings turn them on. Made once per set.
    /// </summary>
    internal static FontFeatures WithoutOptionalLigatures(FontFeatures? features)
    {
        FontFeatures basis = features ?? Empty;
        return basis._withoutOptionalLigatures ??= NoOptionalLigaturesSet.With(basis);
    }

    private static FontFeatures NoOptionalLigaturesSet => field ??= Of(
        new FontFeature("liga", 0), new FontFeature("clig", 0), new FontFeature("dlig", 0), new FontFeature("hlig", 0));

    /// <summary>Whether two sets hold the same settings; <see langword="null"/> equals an empty set.</summary>
    internal static bool Same(FontFeatures? a, FontFeatures? b) =>
        ReferenceEquals(a, b) || (a ?? Empty).Equals(b ?? Empty);

    /// <inheritdoc/>
    public bool Equals(FontFeatures? other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (other is null || other._hash != _hash || other._settings.Length != _settings.Length)
            return false;
        return _settings.AsSpan().SequenceEqual(other._settings);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontFeatures other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hash;

    // ---- Figures ----

    /// <summary>Figures of one width (<c>tnum</c>), so that columns of numbers line up and changing numbers keep their place.</summary>
    public static FontFeatures TabularFigures => field ??= Pair("tnum", "pnum");

    /// <summary>Figures of their own widths (<c>pnum</c>), as in running text.</summary>
    public static FontFeatures ProportionalFigures => field ??= Pair("pnum", "tnum");

    /// <summary>Figures of capital height (<c>lnum</c>).</summary>
    public static FontFeatures LiningFigures => field ??= Pair("lnum", "onum");

    /// <summary>Old-style figures (<c>onum</c>), which rise and descend as lowercase letters do.</summary>
    public static FontFeatures OldStyleFigures => field ??= Pair("onum", "lnum");

    /// <summary>A zero with a slash or dot (<c>zero</c>), told apart from the letter O.</summary>
    public static FontFeatures SlashedZero => field ??= Of("zero");

    /// <summary>Fractions with a diagonal bar (<c>frac</c>): <c>1/2</c> drawn as one fraction.</summary>
    public static FontFeatures DiagonalFractions => field ??= Pair("frac", "afrc");

    /// <summary>Fractions with a horizontal bar (<c>afrc</c>).</summary>
    public static FontFeatures StackedFractions => field ??= Pair("afrc", "frac");

    /// <summary>Ordinal forms (<c>ordn</c>): the raised letters of <c>1st</c> and <c>2ª</c>.</summary>
    public static FontFeatures Ordinals => field ??= Of("ordn");

    // ---- Position ----

    /// <summary>Superscript forms (<c>sups</c>) of the characters the font has them for.</summary>
    public static FontFeatures Superscript => field ??= Pair("sups", "subs");

    /// <summary>Subscript forms (<c>subs</c>) of the characters the font has them for.</summary>
    public static FontFeatures Subscript => field ??= Pair("subs", "sups");

    // ---- Capitals ----

    /// <summary>Small capitals for the lowercase letters (<c>smcp</c>).</summary>
    public static FontFeatures SmallCaps => field ??= Of("smcp");

    /// <summary>Small capitals for every letter (<c>smcp</c> and <c>c2sc</c>).</summary>
    public static FontFeatures AllSmallCaps => field ??= Of(new FontFeature("smcp"), new FontFeature("c2sc"));

    /// <summary>Petite capitals for the lowercase letters (<c>pcap</c>).</summary>
    public static FontFeatures PetiteCaps => field ??= Of("pcap");

    /// <summary>Petite capitals for every letter (<c>pcap</c> and <c>c2pc</c>).</summary>
    public static FontFeatures AllPetiteCaps => field ??= Of(new FontFeature("pcap"), new FontFeature("c2pc"));

    /// <summary>Unicase forms (<c>unic</c>): capitals and lowercase letters of one height.</summary>
    public static FontFeatures Unicase => field ??= Of("unic");

    /// <summary>Titling capitals (<c>titl</c>), drawn for large sizes.</summary>
    public static FontFeatures TitlingCaps => field ??= Of("titl");

    /// <summary>Forms of punctuation suited to capitals (<c>case</c>): brackets, dashes and colons raised to their height.</summary>
    public static FontFeatures CaseSensitiveForms => field ??= Of("case");

    // ---- Ligatures, alternates and kerning ----

    /// <summary>
    /// No ligatures and no contextual alternates (<c>liga</c>, <c>clig</c>, <c>dlig</c>, <c>hlig</c> and <c>calt</c>
    /// off), as CSS's <c>font-variant-ligatures: none</c>: every character keeps a glyph of its own, as code editors
    /// want. Required ligatures (<c>rlig</c>, as Arabic's lam-alef) stay.
    /// </summary>
    public static FontFeatures NoLigatures => field ??= Of(
        new FontFeature("liga", 0), new FontFeature("clig", 0), new FontFeature("dlig", 0), new FontFeature("hlig", 0), new FontFeature("calt", 0));

    /// <summary>No common ligatures (<c>liga</c> and <c>clig</c> off): <c>fi</c> stays two glyphs.</summary>
    public static FontFeatures NoCommonLigatures => field ??= Of(new FontFeature("liga", 0), new FontFeature("clig", 0));

    /// <summary>Discretionary ligatures (<c>dlig</c>), which a font keeps for display.</summary>
    public static FontFeatures DiscretionaryLigatures => field ??= Of("dlig");

    /// <summary>Historical ligatures (<c>hlig</c>).</summary>
    public static FontFeatures HistoricalLigatures => field ??= Of("hlig");

    /// <summary>No contextual alternates (<c>calt</c> off): no glyph changes with its neighbours, as programming fonts' arrows do.</summary>
    public static FontFeatures NoContextualAlternates => field ??= Of("calt", 0);

    /// <summary>No kerning (<c>kern</c> off): every pair of characters keeps its glyphs' own advances.</summary>
    public static FontFeatures NoKerning => field ??= Of("kern", 0);

    /// <summary>Stylistic alternates (<c>salt</c>); a value above one picks among several.</summary>
    /// <param name="value">Which alternate: 1 for the first.</param>
    public static FontFeatures StylisticAlternates(int value = 1) => Of("salt", value);

    /// <summary>Stylistic set <paramref name="number"/> (<c>ss01</c> to <c>ss20</c>), a font's own set of alternate glyphs.</summary>
    /// <param name="number">1 to 20.</param>
    /// <exception cref="ArgumentOutOfRangeException">The number is outside 1 to 20.</exception>
    public static FontFeatures StylisticSet(int number)
    {
        if (number is < 1 or > 20)
            throw new ArgumentOutOfRangeException(nameof(number), number, "Stylistic sets are numbered 1 to 20.");
        return new([new FontFeature(OpenTypeTag.Numbered('s', 's', number), 1)]);
    }

    /// <summary>Character variant <paramref name="number"/> (<c>cv01</c> to <c>cv99</c>): one character's alternates.</summary>
    /// <param name="number">1 to 99.</param>
    /// <param name="value">Which of the character's alternates: 1 for the first.</param>
    /// <exception cref="ArgumentOutOfRangeException">The number is outside 1 to 99.</exception>
    public static FontFeatures CharacterVariant(int number, int value = 1)
    {
        if (number is < 1 or > 99)
            throw new ArgumentOutOfRangeException(nameof(number), number, "Character variants are numbered 1 to 99.");
        return new([new FontFeature(OpenTypeTag.Numbered('c', 'v', number), value)]);
    }

    // ---- East Asian ----

    /// <summary>
    /// Half-width punctuation where two full-width marks meet (<c>chws</c>), as CSS's <c>text-spacing-trim</c> does with
    /// fonts that have the feature: <c>」「</c> and <c>。」</c> close up, while a lone mark keeps its full width.
    /// </summary>
    public static FontFeatures ContextualHalfWidthSpacing => field ??= Of("chws");

    /// <summary>Half-width forms of the full-width punctuation (<c>halt</c>), everywhere.</summary>
    public static FontFeatures HalfWidthPunctuation => field ??= Of("halt");

    /// <summary>Proportional widths for the full-width characters (<c>palt</c>), as Japanese display type sets kana.</summary>
    public static FontFeatures ProportionalAlternateWidths => field ??= Of("palt");

    private static FontFeatures Pair(string on, string off) => Of(new FontFeature(on, 1), new FontFeature(off, 0));

    private static int IndexOf(FontFeature[] sorted, int count, uint tag)
    {
        int lo = 0, hi = count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            uint t = sorted[mid].Tag;
            if (t == tag)
                return mid;
            if (t < tag)
                lo = mid + 1;
            else
                hi = mid - 1;
        }

        return ~lo;
    }

    private static void Insert(FontFeature[] sorted, ref int count, FontFeature setting)
    {
        int i = IndexOf(sorted, count, setting.Tag);
        if (i >= 0)
        {
            sorted[i] = setting;
            return;
        }

        i = ~i;
        Array.Copy(sorted, i, sorted, i + 1, count - i);
        sorted[i] = setting;
        count++;
    }
}

/// <summary>Four-character OpenType tags packed into an integer, first character in the high byte.</summary>
internal static class OpenTypeTag
{
    public static uint Parse(string tag, string parameter)
    {
        ArgumentNullException.ThrowIfNull(tag, parameter);
        if (tag.Length != 4)
            throw new ArgumentException("An OpenType tag is four characters, such as \"tnum\".", parameter);
        uint value = ((uint)tag[0] << 24) | ((uint)tag[1] << 16) | ((uint)tag[2] << 8) | tag[3];
        Validate(value, parameter);
        return value;
    }

    public static void Validate(uint tag, string parameter)
    {
        for (int shift = 24; shift >= 0; shift -= 8)
        {
            uint c = (tag >> shift) & 0xFF;
            if (c is < 0x20 or > 0x7E)
                throw new ArgumentException("An OpenType tag is four printable ASCII characters, such as \"tnum\".", parameter);
        }
    }

    public static uint Numbered(char a, char b, int number) =>
        ((uint)a << 24) | ((uint)b << 16) | ((uint)('0' + (number / 10)) << 8) | (uint)('0' + (number % 10));

    public static string Format(uint tag) =>
        string.Create(4, tag, static (chars, t) =>
        {
            chars[0] = (char)(t >> 24);
            chars[1] = (char)((t >> 16) & 0xFF);
            chars[2] = (char)((t >> 8) & 0xFF);
            chars[3] = (char)(t & 0xFF);
        });
}
