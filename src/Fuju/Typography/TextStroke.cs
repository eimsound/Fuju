using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Typography;

/// <summary>
/// A line drawn along the outline of text's glyphs: its colour, its width, and whether it is drawn over the glyphs'
/// fill or under it. Set on a text node (<c>.TextStroke(...)</c>) or a span (<see cref="TextSpan.Stroke"/>).
/// </summary>
/// <remarks>
/// <para>
/// The stroke is centred on the glyphs' outlines (<see cref="ITextSystem.AppendGlyphOutline"/>), as CSS's
/// <c>-webkit-text-stroke</c> and a vector editor's text stroke are: half its width falls outside the glyph and half
/// inside. Under the fill (the default), the fill covers the inner half and the outer half rings the glyph, a halo:
/// legible text over a map or a photograph. Over the fill, the whole width shows, the glyph's inside narrowing; with a
/// transparent text colour, only the outline is drawn.
/// </para>
/// <para>
/// It is paint only: setting or changing it never lays the text out again, and the layout does not make room for it,
/// so a stroke wider than the space around the text can reach outside the node's bounds, as a glyph's overhang can.
/// Glyphs without an outline (colour glyphs such as emoji) keep their fill and have no stroke. The default value
/// (no width) draws nothing.
/// </para>
/// </remarks>
public readonly struct TextStroke : IEquatable<TextStroke>
{
    private readonly ColorValue _color;

    /// <summary>A stroke in a colour.</summary>
    /// <param name="color">The colour; its alpha is the stroke's opacity.</param>
    /// <param name="width">The width, in logical pixels, centred on the outline.</param>
    /// <param name="overFill">Whether the stroke is drawn over the fill; under it (a halo) by default.</param>
    /// <param name="join">How the stroke turns at the outline's corners: round by default, so that sharp corners do not spike.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is negative or not finite.</exception>
    public TextStroke(Color color, float width, bool overFill = false, StrokeJoin join = StrokeJoin.Round)
        : this(ColorValue.Of(color), width, overFill, join)
    {
    }

    /// <summary>A stroke in a theme colour, resolved when painting, so that it follows the theme.</summary>
    /// <param name="color">The theme colour.</param>
    /// <param name="width">The width, in logical pixels, centred on the outline.</param>
    /// <param name="overFill">Whether the stroke is drawn over the fill; under it (a halo) by default.</param>
    /// <param name="join">How the stroke turns at the outline's corners.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is negative or not finite.</exception>
    public TextStroke(ColorToken color, float width, bool overFill = false, StrokeJoin join = StrokeJoin.Round)
        : this(ColorValue.Of(color), width, overFill, join)
    {
    }

    private TextStroke(ColorValue color, float width, bool overFill, StrokeJoin join)
    {
        if (!(width >= 0) || !float.IsFinite(width))
            throw new ArgumentOutOfRangeException(nameof(width), width, "A stroke's width must be zero or more, and finite.");
        _color = color;
        Width = width;
        OverFill = overFill;
        Join = join;
    }

    /// <summary>The colour, or transparent when the stroke uses a theme colour (<see cref="ColorToken"/>).</summary>
    public Color Color => _color.Token == 0 ? _color.Color : default;

    /// <summary>The theme colour, or the default token when the stroke has a colour of its own.</summary>
    public ColorToken ColorToken => new(_color.Token);

    /// <summary>The width, in logical pixels, centred on the outline.</summary>
    public float Width { get; }

    /// <summary>Whether the stroke is drawn over the fill rather than under it.</summary>
    public bool OverFill { get; }

    /// <summary>How the stroke turns at the outline's corners.</summary>
    public StrokeJoin Join { get; }

    /// <summary>Whether the stroke draws anything: it has a width (its colour may still be transparent).</summary>
    public bool IsVisible => Width > 0;

    /// <summary>The stroke with its colour resolved against a theme.</summary>
    internal TextStroke ResolvedIn(Theme theme) => _color.Token == 0 ? this : new TextStroke(ColorValue.Of(_color.Resolve(theme)), Width, OverFill, Join);

    /// <inheritdoc/>
    public bool Equals(TextStroke other) =>
        _color.Equals(other._color) && Width.Equals(other.Width) && OverFill == other.OverFill && Join == other.Join;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextStroke other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_color, Width, OverFill, (int)Join);

    /// <summary>Whether two strokes are the same.</summary>
    public static bool operator ==(TextStroke left, TextStroke right) => left.Equals(right);

    /// <summary>Whether two strokes differ.</summary>
    public static bool operator !=(TextStroke left, TextStroke right) => !left.Equals(right);
}
