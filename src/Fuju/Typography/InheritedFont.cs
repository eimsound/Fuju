using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>
/// The font a node's text inherits, resolved: what a text node at its place would be drawn in, from the node's own
/// modifiers, its ancestors' (<c>.FontFamily(...)</c>, <c>.FontSize(...)</c>, <c>.TextStyle(...)</c>,
/// <c>.FontFeatures(...)</c> and the others) and the theme's default text style. A node that lays out text of its own
/// (an editor written on <see cref="TextLayout"/>) takes it from <see cref="Node.ResolveInheritedFont"/>.
/// </summary>
/// <remarks>
/// The sizes are in logical pixels with the system's text scale applied, as a text node's are. The value is what was
/// inherited when it was resolved: a node resolves it again after <see cref="Node.OnInheritedTextChanged"/>, which is
/// called when a modifier around it, the theme or the text scale changes.
/// </remarks>
public readonly struct InheritedFont
{
    internal InheritedFont(FontId font, float size, float lineHeight, FontFeatures? features, float letterSpacing,
        FontFamily? family, int weight, bool italic, FontVariations? variations, OpticalSizing opticalSizing, string? language,
        TextSpacingTrim spacingTrim)
    {
        SpacingTrim = spacingTrim;
        Font = font;
        Size = size;
        LineHeight = lineHeight;
        Features = features;
        LetterSpacing = letterSpacing;
        Family = family;
        Weight = weight;
        IsItalic = italic;
        Variations = variations;
        OpticalSizing = opticalSizing;
        Language = language;
    }

    /// <summary>Whether adjacent full-width punctuation marks give up the blank between them (<c>.TextSpacingTrim(...)</c>).</summary>
    public TextSpacingTrim SpacingTrim { get; }

    /// <summary>The face: the first family of <see cref="Family"/> the system has, at <see cref="Weight"/>, slant and axes.</summary>
    public FontId Font { get; }

    /// <summary>The size, in logical pixels.</summary>
    public float Size { get; }

    /// <summary>The line height, in logical pixels, or NaN for the font's own.</summary>
    public float LineHeight { get; }

    /// <summary>The OpenType features of every level, the nearest winning per feature, or <see langword="null"/> for none.</summary>
    public FontFeatures? Features { get; }

    /// <summary>The space added after each character, in logical pixels.</summary>
    public float LetterSpacing { get; }

    /// <summary>The families asked for, in order, or <see langword="null"/> for the system's interface font.</summary>
    public FontFamily? Family { get; }

    /// <summary>The weight, on the 100 to 900 scale.</summary>
    public int Weight { get; }

    /// <summary>Whether the text is italic.</summary>
    public bool IsItalic { get; }

    /// <summary>The settings of a variable face's axes, or <see langword="null"/> for none.</summary>
    public FontVariations? Variations { get; }

    /// <summary>Whether a variable face's optical size follows the font size.</summary>
    public OpticalSizing OpticalSizing { get; }

    /// <summary>The language of the text (a BCP 47 tag), or <see langword="null"/> where none is set.</summary>
    public string? Language { get; }

    /// <summary>
    /// The face of the same family at another weight or slant, with the same axes: an editor's bold and italic runs,
    /// as a span's <c>Bold()</c> is to its text node.
    /// </summary>
    /// <param name="textSystem">The text system the face is for: the one the value was resolved with.</param>
    /// <param name="weight">The weight, on the 100 to 900 scale.</param>
    /// <param name="italic">Whether the face is italic.</param>
    /// <returns>The face.</returns>
    public FontId FontWith(ITextSystem textSystem, int weight, bool italic)
    {
        ArgumentNullException.ThrowIfNull(textSystem);
        return weight == Weight && italic == IsItalic ? Font : FontFallback.Resolve(textSystem, Family, weight, italic, Variations, OpticalSizing);
    }

    /// <summary>
    /// Layout options that lay text out as a text node here would: this font, size, line height, features, letter
    /// spacing, punctuation trimming and language; the caller sets the rest (the width, wrapping, the direction).
    /// </summary>
    /// <returns>The options.</returns>
    public TextLayoutOptions ToLayoutOptions() => new(Font, Size)
    {
        Features = Features,
        LetterSpacing = LetterSpacing,
        SpacingTrim = SpacingTrim,
        Language = Language,
        LineHeight = LineHeight,
    };
}
