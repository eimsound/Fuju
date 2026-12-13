namespace Fuju.Typography;

/// <summary>
/// One setting of a variable font's axis: the axis's four-character tag (<c>"wght"</c>, <c>"wdth"</c>, <c>"opsz"</c>,
/// <c>"slnt"</c>, <c>"ital"</c>, or a font's own uppercase one) and the value, in the axis's own units.
/// </summary>
public readonly struct FontVariation : IEquatable<FontVariation>
{
    /// <summary>Creates an axis setting.</summary>
    /// <param name="tag">The axis's tag: four printable ASCII characters, such as <c>"wdth"</c>.</param>
    /// <param name="value">The value in the axis's units (weight 100 to 900, width in percent, optical size in points).</param>
    /// <exception cref="ArgumentException">The tag is not four printable ASCII characters.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite.</exception>
    public FontVariation(string tag, float value)
        : this(OpenTypeTag.Parse(tag, nameof(tag)), value)
    {
    }

    /// <summary>Creates an axis setting from a tag packed into an integer, first character in the high byte.</summary>
    /// <param name="tag">The tag, as OpenType stores it.</param>
    /// <param name="value">The value in the axis's units.</param>
    /// <exception cref="ArgumentException">The tag is not four printable ASCII characters.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The value is not finite.</exception>
    public FontVariation(uint tag, float value)
    {
        OpenTypeTag.Validate(tag, nameof(tag));
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "An axis's value is finite.");
        Tag = tag;
        Value = value;
    }

    /// <summary>The axis's tag, first character in the high byte.</summary>
    public uint Tag { get; }

    /// <summary>The value, in the axis's units.</summary>
    public float Value { get; }

    /// <summary>The tag as its four characters. Allocates.</summary>
    public string TagName => OpenTypeTag.Format(Tag);

    /// <inheritdoc/>
    public bool Equals(FontVariation other) => Tag == other.Tag && Value.Equals(other.Value);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontVariation other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Tag, Value);

    /// <summary>Whether two settings are equal.</summary>
    public static bool operator ==(FontVariation left, FontVariation right) => left.Equals(right);

    /// <summary>Whether two settings differ.</summary>
    public static bool operator !=(FontVariation left, FontVariation right) => !left.Equals(right);
}

/// <summary>
/// A set of axis settings for variable fonts, at most one per axis: what CSS's <c>font-variation-settings</c> says.
/// Immutable; compared by content.
/// </summary>
/// <remarks>
/// <para>
/// A setting applies to every face that has the axis, clamped to the face's range, and does nothing to a face without
/// it. It changes the face itself, its outlines and advances, so text with other settings is another face
/// (<see cref="FontDescriptor.Variations"/>). A setting wins over what the text's other properties put on the same axis:
/// <c>wght</c> over the weight, <c>ital</c> and <c>slnt</c> over the slant, <c>opsz</c> over automatic optical sizing.
/// </para>
/// <para>
/// Sets combine per axis, as <see cref="FontFeatures"/> do: <see cref="With"/> (or <c>+</c>) keeps the settings of both,
/// the right one's value winning; text inherits them the same way.
/// </para>
/// </remarks>
public sealed class FontVariations : IEquatable<FontVariations>
{
    private readonly FontVariation[] _settings;
    private readonly int _hash;
    private MergeResult? _lastMerge;

    private FontVariations(FontVariation[] sorted)
    {
        _settings = sorted;
        var hash = new HashCode();
        foreach (FontVariation v in sorted)
        {
            hash.Add(v.Tag);
            hash.Add(v.Value);
        }

        _hash = hash.ToHashCode();
    }

    /// <summary>No settings: each face's defaults.</summary>
    public static FontVariations Empty { get; } = new([]);

    /// <summary>The settings, sorted by tag.</summary>
    public ReadOnlySpan<FontVariation> Settings => _settings;

    /// <summary>The number of settings.</summary>
    public int Count => _settings.Length;

    /// <summary>Whether the set has no settings.</summary>
    public bool IsEmpty => _settings.Length == 0;

    /// <summary>Makes a set of settings; where two set the same axis, the later wins.</summary>
    /// <param name="settings">The settings.</param>
    public static FontVariations Of(params ReadOnlySpan<FontVariation> settings)
    {
        if (settings.IsEmpty)
            return Empty;
        var sorted = new FontVariation[settings.Length];
        int count = 0;
        foreach (FontVariation v in settings)
            Insert(sorted, ref count, v);
        if (count < sorted.Length)
            Array.Resize(ref sorted, count);
        return new FontVariations(sorted);
    }

    /// <summary>A set of one setting.</summary>
    /// <param name="tag">The axis's tag, such as <c>"wdth"</c>.</param>
    /// <param name="value">The value, in the axis's units.</param>
    public static FontVariations Of(string tag, float value) => new([new FontVariation(tag, value)]);

    /// <summary>The weight axis (<c>wght</c>), 1 to 1000: a weight between the named ones, such as 450.</summary>
    public static FontVariations Weight(float weight) => Of("wght", weight);

    /// <summary>The width axis (<c>wdth</c>), in percent of the normal width: 75 is condensed, 125 expanded.</summary>
    public static FontVariations Width(float percent) => Of("wdth", percent);

    /// <summary>The optical size axis (<c>opsz</c>), in points: the size the glyphs are drawn for, whatever size they are set at.</summary>
    public static FontVariations OpticalSize(float points) => Of("opsz", points);

    /// <summary>The slant axis (<c>slnt</c>), in degrees; negative leans to the right, as italics do.</summary>
    public static FontVariations Slant(float degrees) => Of("slnt", degrees);

    /// <summary>The value of an axis, or <see langword="null"/> when the set does not set it.</summary>
    /// <param name="tag">The tag, such as <c>"wdth"</c>.</param>
    public float? ValueOf(string tag) => ValueOf(OpenTypeTag.Parse(tag, nameof(tag)));

    /// <summary>The value of an axis whose tag is packed into an integer, or <see langword="null"/> when the set does not set it.</summary>
    public float? ValueOf(uint tag)
    {
        int i = IndexOf(_settings, _settings.Length, tag);
        return i >= 0 ? _settings[i].Value : null;
    }

    /// <summary>
    /// The settings of this set and of <paramref name="overrides"/>, the latter's value winning where both set an axis.
    /// Returns one of the two when the other adds nothing.
    /// </summary>
    /// <param name="overrides">The settings that win.</param>
    public FontVariations With(FontVariations? overrides)
    {
        if (overrides is null || overrides.IsEmpty || ReferenceEquals(overrides, this))
            return this;
        if (IsEmpty)
            return overrides;
        // Text resolves its inherited settings again whenever it lays out (a canvas on every run), merging the same sets
        // each time: the last merge is kept, so a repeat returns the same set and allocates nothing.
        if (_lastMerge is { } last && ReferenceEquals(last.Overrides, overrides))
            return last.Result;
        FontVariations result = Merge(overrides);
        _lastMerge = new MergeResult(overrides, result);
        return result;
    }

    private FontVariations Merge(FontVariations overrides)
    {
        var merged = new FontVariation[_settings.Length + overrides._settings.Length];
        _settings.CopyTo(merged, 0);
        int count = _settings.Length;
        foreach (FontVariation v in overrides._settings)
            Insert(merged, ref count, v);
        if (count == overrides._settings.Length)
            return overrides;
        Array.Resize(ref merged, count);
        var result = new FontVariations(merged);
        return result.Equals(this) ? this : result;
    }

    // One object, so that a merge is published whole to a reader on another thread.
    private sealed class MergeResult(FontVariations overrides, FontVariations result)
    {
        public FontVariations Overrides { get; } = overrides;

        public FontVariations Result { get; } = result;
    }

    /// <summary>The settings of both, the right one's value winning where both set an axis: <see cref="With"/>.</summary>
    public static FontVariations operator +(FontVariations left, FontVariations right)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.With(right);
    }

    /// <summary>Whether two sets hold the same settings; <see langword="null"/> equals an empty set.</summary>
    internal static bool Same(FontVariations? a, FontVariations? b) =>
        ReferenceEquals(a, b) || (a ?? Empty).Equals(b ?? Empty);

    /// <summary>A hash of a set that may be null, equal for equal sets.</summary>
    internal static int HashOf(FontVariations? v) => v is null || v.IsEmpty ? 0 : v._hash;

    /// <inheritdoc/>
    public bool Equals(FontVariations? other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (other is null || other._hash != _hash || other._settings.Length != _settings.Length)
            return false;
        return _settings.AsSpan().SequenceEqual(other._settings);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is FontVariations other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hash;

    private static int IndexOf(FontVariation[] sorted, int count, uint tag)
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

    private static void Insert(FontVariation[] sorted, ref int count, FontVariation setting)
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

/// <summary>Whether a variable font's optical size follows the text's size: CSS's <c>font-optical-sizing</c>.</summary>
public enum OpticalSizing : byte
{
    /// <summary>
    /// The optical size axis (<c>opsz</c>) of a face that has one is set to the font size, in points (a logical pixel
    /// counts as a point), so small text gets the sturdier forms and large text the finer ones the font draws for them.
    /// The default, as in CSS and Core Text.
    /// </summary>
    Auto,

    /// <summary>The optical size axis stays at the face's default (or what <see cref="FontVariations"/> set).</summary>
    None,
}
