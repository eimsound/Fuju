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
/// <para>
/// A blurred stroke (<see cref="Blurred"/>) is drawn as a soft copy of itself and nothing sharp, as a map label's halo
/// blur is: under the fill, a glow that fades into what is behind the text.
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

    private TextStroke(ColorValue color, float width, bool overFill, StrokeJoin join, float blur = 0)
    {
        if (!(width >= 0) || !float.IsFinite(width))
            throw new ArgumentOutOfRangeException(nameof(width), width, "A stroke's width must be zero or more, and finite.");
        _color = color;
        Width = width;
        OverFill = overFill;
        Join = join;
        Blur = blur;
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

    /// <summary>The standard deviation of the stroke's Gaussian blur, in logical pixels; zero for a sharp stroke.</summary>
    public float Blur { get; }

    /// <summary>
    /// This stroke blurred by a Gaussian (<see cref="PaintBrush.Blurred"/>): a soft copy of itself at the same place, with
    /// nothing sharp over it. The blur reaches about three times <paramref name="sigma"/> beyond the stroke; the peak of a
    /// stroke thinner than the blur is lower than its colour's alpha.
    /// </summary>
    /// <param name="sigma">The standard deviation, in logical pixels; zero is a sharp stroke.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="sigma"/> is negative or not finite.</exception>
    public TextStroke Blurred(float sigma)
    {
        if (!float.IsFinite(sigma) || sigma < 0)
            throw new ArgumentOutOfRangeException(nameof(sigma), sigma, "A blur's sigma must be finite and not negative.");
        return new TextStroke(_color, Width, OverFill, Join, sigma);
    }

    /// <summary>Whether the stroke draws anything: it has a width (its colour may still be transparent).</summary>
    public bool IsVisible => Width > 0;

    /// <summary>The stroke with its colour resolved against a theme.</summary>
    internal TextStroke ResolvedIn(Theme theme) => _color.Token == 0 ? this : new TextStroke(ColorValue.Of(_color.Resolve(theme)), Width, OverFill, Join, Blur);

    /// <inheritdoc/>
    public bool Equals(TextStroke other) =>
        _color.Equals(other._color) && Width.Equals(other.Width) && OverFill == other.OverFill && Join == other.Join && Blur.Equals(other.Blur);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextStroke other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_color, Width, OverFill, (int)Join, Blur);

    /// <summary>Whether two strokes are the same.</summary>
    public static bool operator ==(TextStroke left, TextStroke right) => left.Equals(right);

    /// <summary>Whether two strokes differ.</summary>
    public static bool operator !=(TextStroke left, TextStroke right) => !left.Equals(right);
}
