using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>The properties a <see cref="Style"/> can set, as flags: for transitions and for state styles.</summary>
[Flags]
public enum StyleProperties : uint
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>The background colour.</summary>
    Background = 1 << 0,

    /// <summary>The border colour or brush.</summary>
    BorderColor = 1 << 1,

    /// <summary>The border widths.</summary>
    BorderWidths = 1 << 2,

    /// <summary>The corner radii.</summary>
    CornerRadii = 1 << 3,

    /// <summary>The foreground (text) colour, inherited by descendants.</summary>
    Foreground = 1 << 4,

    /// <summary>The opacity of the node and its subtree.</summary>
    Opacity = 1 << 5,

    /// <summary>The translation of the node and its subtree, applied when painting and hit testing.</summary>
    Translation = 1 << 6,

    /// <summary>
    /// The scale of the node and its subtree on each axis about its transform origin, applied when painting and hit
    /// testing.
    /// </summary>
    Scale = 1 << 7,

    /// <summary>The ring drawn around the node, such as the focus visual.</summary>
    Ring = 1 << 8,

    /// <summary>The shadow.</summary>
    Shadow = 1 << 9,

    /// <summary>Whether the background is drawn inside the border rather than under it.</summary>
    BackgroundSizing = 1 << 10,

    /// <summary>The turn of the node and its subtree about its transform origin, applied when painting and hit testing.</summary>
    Rotation = 1 << 11,

    /// <summary>
    /// An affine map of the node and its subtree, after its scale and turn, about its transform origin; applied when
    /// painting and hit testing.
    /// </summary>
    Matrix = 1 << 12,

    /// <summary>The point the node scales and turns about, as a fraction of its box.</summary>
    TransformOrigin = 1 << 13,

    /// <summary>Whether the border is whole, dashed or dotted.</summary>
    BorderStyle = 1 << 14,

    /// <summary>The font family, inherited. Changes layout.</summary>
    FontFamily = 1 << 16,

    /// <summary>The font size, inherited. Changes layout.</summary>
    FontSize = 1 << 17,

    /// <summary>The font weight, inherited. Changes layout.</summary>
    FontWeight = 1 << 18,

    /// <summary>Italic or not, inherited. Changes layout.</summary>
    Italic = 1 << 19,

    /// <summary>The line height, inherited. Changes layout.</summary>
    LineHeight = 1 << 20,

    /// <summary>A text style token (family, size, line height and weight at once), inherited. Changes layout.</summary>
    TextStyle = 1 << 21,

    /// <summary>The language of the text (a BCP 47 tag), inherited. Changes layout: it steers font fallback and shaping.</summary>
    Language = 1 << 22,

    /// <summary>OpenType feature settings, inherited and combined per feature. Changes layout.</summary>
    FontFeatures = 1 << 23,

    /// <summary>Variable font axis settings, inherited and combined per axis. Changes layout.</summary>
    FontVariations = 1 << 24,

    /// <summary>The letter spacing, inherited. Changes layout.</summary>
    LetterSpacing = 1 << 25,

    /// <summary>Whether a variable font's optical size follows the font size, inherited. Changes layout.</summary>
    OpticalSizing = 1 << 26,

    /// <summary>Whether adjacent full-width punctuation marks give up the blank between them, inherited. Changes layout.</summary>
    TextSpacingTrim = 1 << 27,

    /// <summary>Where a text's box starts above its first line and ends below its last, inherited. Changes layout.</summary>
    TextEdges = 1 << 28,

    /// <summary>The colours: background, border and foreground.</summary>
    Colors = Background | BorderColor | Foreground,

    /// <summary>Everything that transforms the node: translation, scale, turn, matrix and transform origin.</summary>
    Transform = Translation | Scale | Rotation | Matrix | TransformOrigin,

    /// <summary>Every property that only changes how a node is painted; these are the ones state styles may set.</summary>
    Paint = 0xFFFF,

    /// <summary>The inherited text properties that change layout.</summary>
    Text = FontFamily | FontSize | FontWeight | Italic | LineHeight | TextStyle | Language | FontFeatures | FontVariations | LetterSpacing | OpticalSizing | TextSpacingTrim | TextEdges,
}

/// <summary>A colour given as a value or as a theme token.</summary>
internal struct ColorValue : IEquatable<ColorValue>
{
    public Color Color;
    public int Token;

    public static ColorValue Of(Color color) => new() { Color = color };

    public static ColorValue Of(ColorToken token) => new() { Token = token.Id };

    public readonly Color Resolve(Theme theme) => Token != 0 ? theme.Get(new ColorToken(Token)) : Color;

    public readonly bool Equals(ColorValue other) => Token == other.Token && Color == other.Color;

    public override readonly bool Equals(object? obj) => obj is ColorValue other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(Color, Token);
}

/// <summary>A border brush: a colour, a colour token or a stroke token.</summary>
internal struct StrokeValue
{
    public ColorValue Color;
    public int StrokeToken;

    public readonly Stroke Resolve(Theme theme) =>
        StrokeToken != 0 ? theme.Get(new StrokeToken(StrokeToken)) : new Stroke(Color.Resolve(theme));
}

/// <summary>A border style given as a value or as a theme token.</summary>
internal struct BorderStyleValue
{
    public BorderStyle? Style;
    public ThemeToken<BorderStyle>? Token;

    /// <summary>The style in a theme, or <see langword="null"/> for a whole border.</summary>
    public readonly BorderStyle? Resolve(Theme theme) => (Token is { } token ? theme.Get(token) : Style) is { IsSolid: false } style ? style : null;
}

/// <summary>
/// Corner radii given as physical values, as start/end values (<see cref="Relative"/>: then <see cref="Radii"/> holds
/// them as they resolve in left-to-right layout) or as one metric token for every corner.
/// </summary>
internal struct RadiiValue
{
    public CornerRadii Radii;
    public int Token;
    public bool Relative;

    public readonly CornerRadii Resolve(Theme theme) => Token != 0 ? new CornerRadii(theme.Get(new MetricToken(Token))) : Radii;

    /// <summary>Physical radii mirrored left for right: start/end radii resolved for right-to-left layout.</summary>
    public static CornerRadii Mirror(CornerRadii r) => new(r.TopRight, r.TopLeft, r.BottomLeft, r.BottomRight);
}

/// <summary>A ring around a node: an outer band and an optional inner one, starting some way outside the bounds.</summary>
internal struct RingValue
{
    public ColorValue Outer;
    public ColorValue Inner;
    public float OuterWidth;
    public float InnerWidth;
    public float Margin;

    /// <summary>When set, the widths and margin are the theme's focus visual metrics (<see cref="Theming.ThemeMetrics"/>).</summary>
    public bool ThemeMetrics;

    /// <summary>
    /// With <see cref="ThemeMetrics"/>: a control's own <c>FocusVisualMargin</c> (negated: how far outside the bounds),
    /// horizontally and vertically, instead of the theme's uniform one; used when <see cref="HasOwnMargin"/>.
    /// </summary>
    public float MarginX;

    /// <inheritdoc cref="MarginX"/>
    public float MarginY;

    /// <summary>Whether <see cref="MarginX"/> and <see cref="MarginY"/> apply.</summary>
    public bool HasOwnMargin;

    public readonly ResolvedRing Resolve(Theme theme)
    {
        if (ThemeMetrics)
        {
            float margin = theme.Get(Theming.ThemeMetrics.FocusMargin);
            return new ResolvedRing(
                Outer.Resolve(theme), theme.Get(Theming.ThemeMetrics.FocusOuterThickness),
                Inner.Resolve(theme), theme.Get(Theming.ThemeMetrics.FocusInnerThickness),
                HasOwnMargin ? MarginY : margin, HasOwnMargin ? MarginX : margin);
        }

        return new ResolvedRing(Outer.Resolve(theme), OuterWidth, Inner.Resolve(theme), InnerWidth, Margin, Margin);
    }
}

/// <summary>A ring with its colours resolved.</summary>
internal readonly struct ResolvedRing(Color outer, float outerWidth, Color inner, float innerWidth, float margin, float marginX)
{
    public readonly Color Outer = outer;
    public readonly float OuterWidth = outerWidth;
    public readonly Color Inner = inner;
    public readonly float InnerWidth = innerWidth;

    /// <summary>How far outside the bounds the ring starts, above and below.</summary>
    public readonly float Margin = margin;

    /// <summary>How far outside the bounds the ring starts, at the sides.</summary>
    public readonly float MarginX = marginX;

    public bool IsVisible => (Outer.A > 0 && OuterWidth > 0) || (Inner.A > 0 && InnerWidth > 0);
}

/// <summary>A shadow given as an elevation token or as a value.</summary>
internal struct ShadowValue
{
    public Elevation Elevation;
    public int Token;

    public readonly Elevation Resolve(Theme theme) => Token != 0 ? theme.Get(new ElevationToken(Token)) : Elevation;
}

/// <summary>Which properties animate, and how: one entry of <c>.Transition(...)</c>.</summary>
internal struct TransitionSpec
{
    public StyleProperties Properties;
    public Motion Motion;
    public int MotionToken;
    public bool IsSpring;
    public Spring Spring;
    public ThemeToken<Spring>? SpringToken;

    public readonly Motion Resolve(Theme theme) => MotionToken != 0 ? theme.Get(new MotionToken(MotionToken)) : Motion;

    public readonly Spring ResolveSpring(Theme theme) => SpringToken is { } token ? theme.Get(token) : Spring;
}
