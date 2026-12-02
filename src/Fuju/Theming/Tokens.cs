namespace Fuju.Theming;

// Tokens are compile-time-typed keys: a small struct holding an index into the arrays of a Theme. Reading one
// is an array access, never a lookup by name. Every token, the core's and a design system's, gets the next free index
// when it is defined and carries its values with it, so a theme created before it still resolves it.

/// <summary>A colour that each theme defines, such as <see cref="ThemeColors.Foreground"/>.</summary>
/// <remarks>
/// <para>
/// Built-in tokens are listed on <c>FluentColors</c>; each built-in control adds its own (for example
/// <c>CheckBoxTokens</c>). An application defines more, once each, in a static field:
/// </para>
/// <list type="bullet">
/// <item><see cref="Define(Color, Color, Color?)"/>: fixed colours for light and dark (and, optionally, high contrast).</item>
/// <item><see cref="Define(Color, Color, HighContrastRole)"/>: fixed colours for light and dark, and one of the user's
/// system colours in high contrast.</item>
/// <item><see cref="DefineAlias(ColorToken, HighContrastRole)"/> and its overloads: in light and dark the value of
/// another token, in high contrast one of the user's system colours. This is how a control family's tokens are
/// written: they follow the accent, every theme change made to the token they alias and the user's contrast theme,
/// exactly as the built-in controls' tokens do.</item>
/// </list>
/// <para>
/// <b>Building a control family.</b> The built-in controls are made of public parts, and an application's own controls
/// are made the same way (<c>src/Fuju/Controls</c> holds the examples, such as <c>CheckBoxStyles</c>,
/// <c>ButtonStyles</c> and the data controls' <see cref="Styling.TableViewStyles"/> and <see cref="Styling.TreeViewStyles"/>):
/// </para>
/// <list type="number">
/// <item><b>Tokens.</b> A static class of the family's colour tokens, one per part and state, each an alias of the
/// global token the design takes it from, with the system colour it takes in high contrast (WinUI's
/// <c>*_themeresources.xaml</c> files give both for every control). The four interaction states of one part go in a
/// <see cref="Styling.StateTokens"/>. A theme restyles the whole family by setting these tokens
/// (<c>theme.With(b =&gt; b.Set(ChipTokens.Fill.Rest, color))</c>); setting the global token an alias follows restyles
/// every family that follows it.</item>
/// <item><b>A shared style.</b> A static class whose properties build a <see cref="Styling.Style"/> on first use and keep
/// it: background, foreground, border, corner radius and padding from the tokens and metrics, then the state layers
/// (<see cref="Styling.Style.Hover(Action{Styling.Style})"/>, <c>Pressed</c>, <c>Disabled</c>,
/// <c>FocusVisible(s =&gt; s.FocusVisual())</c>), which may set only paint properties, and the transitions
/// (<c>Transition(StyleProperties.Background, FluentMotion.ControlFaster)</c>: Fluent's 83 ms colour fade). Every node of
/// the control shares the one style, which is frozen when a node first uses it. A control whose look changes with its
/// value (checked or not) has one style per value and picks one with <c>.Style(() =&gt; ...)</c>.</item>
/// <item><b>The control.</b> A function that builds the nodes once, applies the style with <c>.Style(...)</c>, adds the
/// behaviour (<c>.Clickable(...)</c>, <c>.Checkable(...)</c>) and, for a part that shows the state of the whole control
/// (a checkbox's box while the pointer is on its label), <c>.InteractionStateFrom(row)</c>. Use the start and end forms
/// (<see cref="Insets"/>, <see cref="RelativeCornerRadii"/>) for everything that should mirror in right-to-left layout.</item>
/// </list>
/// <para>
/// <b>What it costs.</b> A token is an index into a theme's colour table: reading one is an array access, and it is
/// resolved when the node paints, so a change of theme, accent or contrast repaints the control without building or
/// laying out anything. Tokens are defined when their static class is first read: a class the application never
/// references is never initialised, and Native AOT leaves it out of the binary, so a token nothing references costs
/// nothing. A defined token adds one entry to each theme created afterwards.
/// </para>
/// <example>
/// <code>
/// public static class ChipTokens
/// {
///     public static readonly StateTokens Fill = new(
///         ColorToken.DefineAlias(FluentColors.ControlFillColorDefault, HighContrastRole.ButtonFace),
///         ColorToken.DefineAlias(FluentColors.ControlFillColorSecondary, HighContrastRole.HighlightText),
///         ColorToken.DefineAlias(FluentColors.ControlFillColorTertiary, HighContrastRole.Highlight),
///         ColorToken.DefineAlias(FluentColors.ControlFillColorDisabled, HighContrastRole.Window));
///     public static readonly ColorToken Text = ColorToken.DefineAlias(ThemeColors.Foreground, HighContrastRole.ButtonText);
///     public static readonly ColorToken TextDisabled = ColorToken.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText);
///     public static readonly ColorToken Stroke = ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.ButtonText);
///
///     // A colour of the application's own that still takes a system colour in high contrast.
///     public static readonly ColorToken Badge = ColorToken.Define(Color.Hex(0x8764B8), Color.Hex(0xB4A0FF), HighContrastRole.Highlight);
/// }
///
/// public static class ChipStyles
/// {
///     private static Style? s_default;
///
///     public static Style Default => s_default ??= new Style()
///         .Background(ChipTokens.Fill.Rest).Foreground(ChipTokens.Text).Border(1, ChipTokens.Stroke)
///         .CornerRadius(RelativeCornerRadii.Start(12)) // Rounded on the start side, which mirrors.
///         .Padding(new Insets(12, 4))
///         .Transition(StyleProperties.Background, FluentMotion.ControlFaster)
///         .Hover(static s =&gt; s.Background(ChipTokens.Fill.Hover))
///         .Pressed(static s =&gt; s.Background(ChipTokens.Fill.Pressed))
///         .Disabled(static s =&gt; s.Background(ChipTokens.Fill.Disabled).Foreground(ChipTokens.TextDisabled))
///         .FocusVisible(static s =&gt; s.FocusVisual());
/// }
///
/// static StackLayout Chip(string label, Action onClick) =&gt; Stack(Text(label)).Style(ChipStyles.Default).Clickable(onClick);
/// </code>
/// </example>
/// </remarks>
public readonly struct ColorToken : IEquatable<ColorToken>
{
    internal ColorToken(int id) => Id = id;

    /// <summary>The token's index in a theme's colour table; zero is no token.</summary>
    internal int Id { get; }

    /// <summary>Whether this is a token at all; <c>default(ColorToken)</c> is not.</summary>
    public bool IsDefined => Id != 0;

    /// <summary>Defines an application colour token with a value for each variant.</summary>
    /// <param name="light">The value in light themes.</param>
    /// <param name="dark">The value in dark themes.</param>
    /// <param name="highContrast">
    /// The value in high-contrast themes; the dark value if omitted. A fixed colour ignores the user's contrast theme:
    /// prefer <see cref="Define(Color, Color, HighContrastRole)"/> for anything drawn in high contrast.
    /// </param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token.</remarks>
    public static ColorToken Define(Color light, Color dark, Color? highContrast = null) =>
        new(CustomTokens.DefineColor(light, dark, highContrast ?? dark));

    /// <summary>
    /// Defines an application colour token with fixed values in light and dark themes and one of the user's system
    /// colours in high contrast: <c>ColorToken.Define(brandLight, brandDark, HighContrastRole.Highlight)</c>.
    /// </summary>
    /// <param name="light">The value in light themes.</param>
    /// <param name="dark">The value in dark themes.</param>
    /// <param name="highContrast">The system colour it takes in high-contrast themes.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token. See <see cref="ColorToken"/>.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highContrast"/> is not one of the roles.</exception>
    public static ColorToken Define(Color light, Color dark, HighContrastRole highContrast) =>
        CustomTokens.DefineAlias(light, dark, RequireRole(highContrast));

    /// <summary>
    /// Defines a token that takes the value of <paramref name="token"/> in every variant, high contrast included: a
    /// name of the family's own for a global token, which a theme can then set apart from it.
    /// </summary>
    /// <param name="token">The token it follows; a token defined before it.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token. See <see cref="ColorToken"/>.</remarks>
    /// <exception cref="ArgumentException"><paramref name="token"/> is not defined.</exception>
    public static ColorToken DefineAlias(ColorToken token)
    {
        RequireToken(token, nameof(token));
        return CustomTokens.DefineAlias(token, token, -token.Id);
    }

    /// <summary>
    /// Defines a control-family token: in light and dark themes the value of <paramref name="token"/> (so it follows
    /// the accent and every theme change made to that token), in high contrast the user's system colour
    /// <paramref name="highContrast"/>, which is often not the one <paramref name="token"/> itself takes there.
    /// </summary>
    /// <param name="token">The token it follows in light and dark; a token defined before it.</param>
    /// <param name="highContrast">The system colour it takes in high-contrast themes.</param>
    /// <remarks>
    /// Call it once per token, in a static field of the family's own static class, and keep the result: every call
    /// defines a new token. <see cref="ColorToken"/> describes how a control family is built.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="token"/> is not defined.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highContrast"/> is not one of the roles.</exception>
    public static ColorToken DefineAlias(ColorToken token, HighContrastRole highContrast) => DefineAlias(token, token, highContrast);

    /// <summary>
    /// Defines a control-family token that follows one token in light themes and another in dark themes (WinUI's keys
    /// sometimes reference different global brushes in its <c>Light</c> and <c>Default</c> dictionaries), and takes the
    /// user's system colour <paramref name="highContrast"/> in high contrast.
    /// </summary>
    /// <param name="light">The token it follows in light themes.</param>
    /// <param name="dark">The token it follows in dark themes.</param>
    /// <param name="highContrast">The system colour it takes in high-contrast themes.</param>
    /// <remarks><inheritdoc cref="DefineAlias(ColorToken, HighContrastRole)" path="/remarks"/></remarks>
    /// <exception cref="ArgumentException"><paramref name="light"/> or <paramref name="dark"/> is not defined.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="highContrast"/> is not one of the roles.</exception>
    public static ColorToken DefineAlias(ColorToken light, ColorToken dark, HighContrastRole highContrast)
    {
        RequireToken(light, nameof(light));
        RequireToken(dark, nameof(dark));
        return CustomTokens.DefineAlias(light, dark, (int)RequireRole(highContrast));
    }

    /// <summary>
    /// Defines a token that takes one of the accent palette's shades (<see cref="Theme.AccentPalette"/>) in light and
    /// dark themes, so that it follows the system's or the application's accent colour, and the user's system colour
    /// <paramref name="highContrast"/> in high contrast: what a design system's accent fills and accent text are.
    /// </summary>
    /// <param name="light">The shade it takes in light themes.</param>
    /// <param name="dark">The shade it takes in dark themes.</param>
    /// <param name="highContrast">The system colour it takes in high-contrast themes.</param>
    /// <param name="opacity">The opacity it gives the shade, from 0 to 1.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token. See <see cref="ColorToken"/>.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">A shade or <paramref name="highContrast"/> is not one of the values, or <paramref name="opacity"/> is outside 0 to 1.</exception>
    public static ColorToken DefineAccent(AccentShade light, AccentShade dark, HighContrastRole highContrast, float opacity = 1)
    {
        if (light > AccentShade.Light3)
            throw new ArgumentOutOfRangeException(nameof(light));
        if (dark > AccentShade.Light3)
            throw new ArgumentOutOfRangeException(nameof(dark));
        if (!(opacity is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(opacity));
        return CustomTokens.DefineAccent(light, dark, opacity, RequireRole(highContrast));
    }

    private static void RequireToken(ColorToken token, string name)
    {
        if (token.Id == 0)
            throw new ArgumentException(CustomTokens.UndefinedTarget, name);
    }

    private static HighContrastRole RequireRole(HighContrastRole role) =>
        role is >= HighContrastRole.Window and <= HighContrastRole.Transparent ? role : throw new ArgumentOutOfRangeException(nameof(role));

    /// <inheritdoc/>
    public bool Equals(ColorToken other) => Id == other.Id;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ColorToken other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id;

    /// <summary>Whether two tokens are the same token.</summary>
    public static bool operator ==(ColorToken left, ColorToken right) => left.Id == right.Id;

    /// <summary>Whether two tokens differ.</summary>
    public static bool operator !=(ColorToken left, ColorToken right) => left.Id != right.Id;
}

/// <summary>
/// A border brush that each theme defines: a main colour with one edge drawn in another, which is how the
/// Fluent elevation borders are drawn (see <c>FluentStrokes</c>).
/// </summary>
public readonly struct StrokeToken : IEquatable<StrokeToken>
{
    internal StrokeToken(int id) => Id = id;

    internal int Id { get; }

    /// <summary>Whether this is a token at all.</summary>
    public bool IsDefined => Id != 0;

    /// <summary>
    /// Defines a border brush token from colour tokens, one definition per variant, so that it follows the theme's colours:
    /// <c>StrokeToken.Define(new(stroke, strokeSecondary, StrokeEdge.Bottom), new(stroke, strokeSecondary, StrokeEdge.Top), new(windowText))</c>.
    /// </summary>
    /// <param name="light">The colours and edge in light themes.</param>
    /// <param name="dark">The colours and edge in dark themes.</param>
    /// <param name="highContrast">The colours and edge in high-contrast themes.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token.</remarks>
    /// <exception cref="ArgumentException">A definition has no main colour token.</exception>
    public static StrokeToken Define(StrokeDefinition light, StrokeDefinition dark, StrokeDefinition highContrast)
    {
        if (!light.Main.IsDefined || !dark.Main.IsDefined || !highContrast.Main.IsDefined)
            throw new ArgumentException("Every variant needs a main colour token.");
        return new(CustomTokens.DefineStroke(light, dark, highContrast));
    }

    /// <inheritdoc/>
    public bool Equals(StrokeToken other) => Id == other.Id;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is StrokeToken other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id;

    /// <summary>Whether two tokens are the same token.</summary>
    public static bool operator ==(StrokeToken left, StrokeToken right) => left.Id == right.Id;

    /// <summary>Whether two tokens differ.</summary>
    public static bool operator !=(StrokeToken left, StrokeToken right) => left.Id != right.Id;
}

/// <summary>A length in logical pixels that each theme defines, such as <see cref="ThemeMetrics.CornerRadius"/>.</summary>
public readonly struct MetricToken : IEquatable<MetricToken>
{
    internal MetricToken(int id) => Id = id;

    internal int Id { get; }

    /// <summary>Whether this is a token at all.</summary>
    public bool IsDefined => Id != 0;

    /// <summary>Defines an application metric token with one value in every variant. Call it once per token and keep the result.</summary>
    public static MetricToken Define(float value) => new(CustomTokens.DefineMetric(value, value, value));

    /// <summary>
    /// Defines an application metric token with a value for each variant: a border that is thicker in high contrast,
    /// as WinUI's are. A theme switch between variants whose values differ lays the window out again.
    /// </summary>
    /// <param name="light">The value in light themes.</param>
    /// <param name="dark">The value in dark themes.</param>
    /// <param name="highContrast">The value in high-contrast themes.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token.</remarks>
    public static MetricToken Define(float light, float dark, float highContrast) => new(CustomTokens.DefineMetric(light, dark, highContrast));

    /// <inheritdoc/>
    public bool Equals(MetricToken other) => Id == other.Id;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MetricToken other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id;

    /// <summary>Whether two tokens are the same token.</summary>
    public static bool operator ==(MetricToken left, MetricToken right) => left.Id == right.Id;

    /// <summary>Whether two tokens differ.</summary>
    public static bool operator !=(MetricToken left, MetricToken right) => left.Id != right.Id;
}

/// <summary>An entry of the type ramp that each theme defines, such as <c>FluentTextStyles.Body</c>.</summary>
public readonly struct TextStyleToken : IEquatable<TextStyleToken>
{
    internal TextStyleToken(int id) => Id = id;

    internal int Id { get; }

    /// <summary>Whether this is a token at all.</summary>
    public bool IsDefined => Id != 0;

    /// <summary>Defines an application text style token with one value in every variant. Call it once per token and keep the result.</summary>
    public static TextStyleToken Define(TextStyle value) => new(CustomTokens.DefineTextStyle(value, value, value));

    /// <summary>
    /// Defines an application text style token with a value for each variant. A theme switch between variants whose
    /// values differ lays the window out again.
    /// </summary>
    /// <param name="light">The value in light themes.</param>
    /// <param name="dark">The value in dark themes.</param>
    /// <param name="highContrast">The value in high-contrast themes.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token.</remarks>
    public static TextStyleToken Define(TextStyle light, TextStyle dark, TextStyle highContrast) => new(CustomTokens.DefineTextStyle(light, dark, highContrast));

    /// <inheritdoc/>
    public bool Equals(TextStyleToken other) => Id == other.Id;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TextStyleToken other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id;

    /// <summary>Whether two tokens are the same token.</summary>
    public static bool operator ==(TextStyleToken left, TextStyleToken right) => left.Id == right.Id;

    /// <summary>Whether two tokens differ.</summary>
    public static bool operator !=(TextStyleToken left, TextStyleToken right) => left.Id != right.Id;
}

/// <summary>A duration and easing curve that each theme defines, such as <c>FluentMotion.ControlFast</c>.</summary>
public readonly struct MotionToken : IEquatable<MotionToken>
{
    internal MotionToken(int id) => Id = id;

    internal int Id { get; }

    /// <summary>Whether this is a token at all.</summary>
    public bool IsDefined => Id != 0;

    /// <summary>Defines an application motion token with one value in every variant. Call it once per token and keep the result.</summary>
    public static MotionToken Define(Animation.Motion value) => new(CustomTokens.DefineMotion(value, value, value));

    /// <summary>Defines an application motion token with a value for each variant.</summary>
    /// <param name="light">The value in light themes.</param>
    /// <param name="dark">The value in dark themes.</param>
    /// <param name="highContrast">The value in high-contrast themes.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token.</remarks>
    public static MotionToken Define(Animation.Motion light, Animation.Motion dark, Animation.Motion highContrast) =>
        new(CustomTokens.DefineMotion(light, dark, highContrast));

    /// <inheritdoc/>
    public bool Equals(MotionToken other) => Id == other.Id;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MotionToken other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id;

    /// <summary>Whether two tokens are the same token.</summary>
    public static bool operator ==(MotionToken left, MotionToken right) => left.Id == right.Id;

    /// <summary>Whether two tokens differ.</summary>
    public static bool operator !=(MotionToken left, MotionToken right) => left.Id != right.Id;
}

/// <summary>A depth whose shadow each theme defines, such as <see cref="ThemeElevation.Popup"/>.</summary>
public readonly struct ElevationToken : IEquatable<ElevationToken>
{
    internal ElevationToken(int id) => Id = id;

    internal int Id { get; }

    /// <summary>Whether this is a token at all.</summary>
    public bool IsDefined => Id != 0;

    /// <summary>
    /// Defines an elevation token with the shadows it casts in each variant, such as
    /// <c>ElevationToken.Define(Elevation.ForDepth(32, false), Elevation.ForDepth(32, true), default)</c>.
    /// </summary>
    /// <param name="light">The shadows in light themes.</param>
    /// <param name="dark">The shadows in dark themes.</param>
    /// <param name="highContrast">The shadows in high-contrast themes; usually none.</param>
    /// <remarks>Call it once per token and keep the result: every call defines a new token.</remarks>
    public static ElevationToken Define(Elevation light, Elevation dark, Elevation highContrast) =>
        new(CustomTokens.DefineElevation(light, dark, highContrast));

    /// <inheritdoc/>
    public bool Equals(ElevationToken other) => Id == other.Id;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ElevationToken other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id;

    /// <summary>Whether two tokens are the same token.</summary>
    public static bool operator ==(ElevationToken left, ElevationToken right) => left.Id == right.Id;

    /// <summary>Whether two tokens differ.</summary>
    public static bool operator !=(ElevationToken left, ElevationToken right) => left.Id != right.Id;
}

/// <summary>
/// An application token of any type, resolved by <see cref="Theme.Get{T}(ThemeToken{T})"/>: for values the
/// other token kinds do not cover. Define each one once, in a static field.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class ThemeToken<T>
{
    private readonly T _light;
    private readonly T _dark;
    private readonly T _highContrast;

    /// <summary>Defines a token with a value for each variant.</summary>
    /// <param name="light">The value in light themes.</param>
    /// <param name="dark">The value in dark themes.</param>
    /// <param name="highContrast">The value in high-contrast themes.</param>
    public ThemeToken(T light, T dark, T highContrast)
    {
        _light = light;
        _dark = dark;
        _highContrast = highContrast;
        Id = CustomTokens.NextGeneric();
    }

    /// <summary>Defines a token with the same value in every variant.</summary>
    public ThemeToken(T value)
        : this(value, value, value)
    {
    }

    internal int Id { get; }

    internal T DefaultFor(ThemeVariant variant) => variant switch
    {
        ThemeVariant.Light => _light,
        ThemeVariant.Dark => _dark,
        _ => _highContrast,
    };
}

/// <summary>What a border brush token is in one variant: <see cref="StrokeToken.Define"/>.</summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
public readonly struct StrokeDefinition : IEquatable<StrokeDefinition>
{
    /// <summary>Creates a definition.</summary>
    /// <param name="Main">The colour of every side but the edge.</param>
    /// <param name="EdgeColor">The colour of the edge; the main colour if not given.</param>
    /// <param name="Edge">Which side is the edge; <see cref="StrokeEdge.None"/> for a one-colour stroke.</param>
    public StrokeDefinition(ColorToken Main, ColorToken EdgeColor = default, StrokeEdge Edge = StrokeEdge.None)
    {
        this.Main = Main;
        this.EdgeColor = EdgeColor.IsDefined ? EdgeColor : Main;
        this.Edge = Edge;
    }

    /// <summary>The colour of every side but the edge.</summary>
    public ColorToken Main { get; }

    /// <summary>The colour of the edge.</summary>
    public ColorToken EdgeColor { get; }

    /// <summary>Which side is the edge.</summary>
    public StrokeEdge Edge { get; }

    /// <inheritdoc/>
    public bool Equals(StrokeDefinition other) => Main == other.Main && EdgeColor == other.EdgeColor && Edge == other.Edge;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is StrokeDefinition other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Main, EdgeColor, (int)Edge);

    /// <summary>Whether two definitions are equal.</summary>
    public static bool operator ==(StrokeDefinition left, StrokeDefinition right) => left.Equals(right);

    /// <summary>Whether two definitions differ.</summary>
    public static bool operator !=(StrokeDefinition left, StrokeDefinition right) => !left.Equals(right);
}

/// <summary>
/// One of the seven shades of a theme's accent palette (<see cref="AccentPalette"/>), which an accent token takes:
/// <see cref="ColorToken.DefineAccent"/>.
/// </summary>
public enum AccentShade : byte
{
    /// <summary>The accent colour itself.</summary>
    Accent = 0,

    /// <summary><see cref="AccentPalette.Dark1"/>.</summary>
    Dark1 = 1,

    /// <summary><see cref="AccentPalette.Dark2"/>.</summary>
    Dark2 = 2,

    /// <summary><see cref="AccentPalette.Dark3"/>.</summary>
    Dark3 = 3,

    /// <summary><see cref="AccentPalette.Light1"/>.</summary>
    Light1 = 4,

    /// <summary><see cref="AccentPalette.Light2"/>.</summary>
    Light2 = 5,

    /// <summary><see cref="AccentPalette.Light3"/>.</summary>
    Light3 = 6,
}

/// <summary>
/// One of the user's high-contrast system colours (<see cref="HighContrastColors"/>), which WinUI's high-contrast
/// resources reference directly: what a control-family token takes in a high-contrast theme
/// (<see cref="ColorToken.DefineAlias(ColorToken, HighContrastRole)"/>).
/// </summary>
/// <remarks>
/// As WinUI pairs them: <see cref="Window"/> and <see cref="WindowText"/> for surfaces and their text,
/// <see cref="ButtonFace"/> and <see cref="ButtonText"/> for controls at rest, <see cref="Highlight"/> and
/// <see cref="HighlightText"/> for selected, hovered and pressed states, <see cref="GrayText"/> for disabled content and
/// <see cref="Hotlight"/> for links. There is no member for zero.
/// </remarks>
public enum HighContrastRole : byte
{
    /// <summary><see cref="HighContrastColors.Window"/>: the background of windows.</summary>
    Window = 1,

    /// <summary><see cref="HighContrastColors.WindowText"/>: text on <see cref="Window"/>.</summary>
    WindowText = 2,

    /// <summary><see cref="HighContrastColors.ButtonFace"/>: the background of controls.</summary>
    ButtonFace = 3,

    /// <summary><see cref="HighContrastColors.ButtonText"/>: text and strokes on <see cref="ButtonFace"/>.</summary>
    ButtonText = 4,

    /// <summary><see cref="HighContrastColors.Highlight"/>: the background of selected and hovered items.</summary>
    Highlight = 5,

    /// <summary><see cref="HighContrastColors.HighlightText"/>: text on <see cref="Highlight"/>.</summary>
    HighlightText = 6,

    /// <summary><see cref="HighContrastColors.GrayText"/>: disabled text.</summary>
    GrayText = 7,

    /// <summary><see cref="HighContrastColors.Hotlight"/>: links.</summary>
    Hotlight = 8,

    /// <summary>No colour: the part is not drawn in high contrast.</summary>
    Transparent = 9,
}

/// <summary>
/// Every defined token's values, by kind. A token's id is its position, from 1 (zero is no token); every token is defined
/// through the public <c>Define</c> methods, those of the framework included, so themes hold no built-in tables.
/// </summary>
internal static class CustomTokens
{
    // Colours: three entries per token, light, dark and high contrast. s_colors holds the fixed colour (for an accent
    // token, the opacity in its alpha); s_sources says where else the value comes from:
    //   light and dark: 0 the fixed colour, > 0 the id of a token it follows, < 0 an accent shade, -(shade + 1);
    //   high contrast: 0 the fixed colour, 1 to 9 a HighContrastRole, < 0 the negated id of a token it follows.
    private static Color[] s_colors = [];
    private static int[] s_sources = [];
    private static int s_colorCount;
    private static StrokeDefinition[] s_strokes = [];
    private static int s_strokeCount;
    private static float[] s_metrics = [];
    private static int s_metricCount;
    private static TextStyle[] s_textStyles = [];
    private static int s_textStyleCount;
    private static Animation.Motion[] s_motions = [];
    private static int s_motionCount;
    private static Elevation[] s_elevations = [];
    private static int s_elevationCount;
    private static int s_generic;

    public static int ColorCount => s_colorCount;

    public static int StrokeCount => s_strokeCount;

    public static int MetricCount => s_metricCount;

    public static int TextStyleCount => s_textStyleCount;

    public static int MotionCount => s_motionCount;

    public static int ElevationCount => s_elevationCount;

    public static int GenericCount => s_generic;

    /// <summary>A token with fixed colours in every variant.</summary>
    public static int DefineColor(Color light, Color dark, Color highContrast) =>
        AddColor(light, dark, highContrast, 0, 0, 0);

    /// <summary>
    /// A token that follows other tokens in light and dark (so it follows the accent and the theme's overrides of them)
    /// and, in high contrast, takes <paramref name="highContrast"/> as stored: a role, or the negated id of a token.
    /// </summary>
    public static ColorToken DefineAlias(ColorToken light, ColorToken dark, int highContrast)
    {
        // Themes resolve aliases in one pass in id order, so a target must exist already (it then has a smaller id).
        if (light.Id == 0 || dark.Id == 0 || highContrast == 0)
            throw new ArgumentException(UndefinedTarget);
        return new ColorToken(AddColor(default, default, default, light.Id, dark.Id, highContrast));
    }

    /// <summary>The same token in every variant but high contrast.</summary>
    public static ColorToken DefineAlias(ColorToken token, HighContrastRole highContrast) => DefineAlias(token, token, (int)highContrast);

    /// <summary>A token with fixed colours in light and dark and a system colour in high contrast.</summary>
    public static ColorToken DefineAlias(Color light, Color dark, HighContrastRole highContrast) =>
        new(AddColor(light, dark, default, 0, 0, (int)highContrast));

    /// <summary>A token that takes an accent shade in light and dark, at an opacity, and a system colour in high contrast.</summary>
    public static ColorToken DefineAccent(AccentShade light, AccentShade dark, float opacity, HighContrastRole highContrast)
    {
        var alpha = new Color(0, 0, 0, opacity);
        return new ColorToken(AddColor(alpha, alpha, default, -((int)light + 1), -((int)dark + 1), (int)highContrast));
    }

    private static int AddColor(Color light, Color dark, Color highContrast, int lightSource, int darkSource, int highContrastSource)
    {
        Grow(ref s_colors, (s_colorCount + 1) * 3);
        Grow(ref s_sources, (s_colorCount + 1) * 3);
        int at = s_colorCount * 3;
        s_colors[at] = light;
        s_colors[at + 1] = dark;
        s_colors[at + 2] = highContrast;
        s_sources[at] = lightSource;
        s_sources[at + 1] = darkSource;
        s_sources[at + 2] = highContrastSource;
        return ++s_colorCount;
    }

    /// <summary>Where a colour token's value comes from in a variant; see the encoding above. Zero for a fixed colour.</summary>
    public static int Source(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_colorCount ? s_sources[(id - 1) * 3 + (int)variant] : 0;

    public static Color Color(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_colorCount ? s_colors[(id - 1) * 3 + (int)variant] : default;

    public static int DefineStroke(StrokeDefinition light, StrokeDefinition dark, StrokeDefinition highContrast)
    {
        Grow(ref s_strokes, (s_strokeCount + 1) * 3);
        s_strokes[s_strokeCount * 3] = light;
        s_strokes[s_strokeCount * 3 + 1] = dark;
        s_strokes[s_strokeCount * 3 + 2] = highContrast;
        return ++s_strokeCount;
    }

    public static StrokeDefinition Stroke(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_strokeCount ? s_strokes[(id - 1) * 3 + (int)variant] : default;

    // Metric, text style, motion and elevation tokens: three values each, light, dark and high contrast.

    public static int DefineMetric(float light, float dark, float highContrast)
    {
        Grow(ref s_metrics, (s_metricCount + 1) * 3);
        s_metrics[s_metricCount * 3] = light;
        s_metrics[s_metricCount * 3 + 1] = dark;
        s_metrics[s_metricCount * 3 + 2] = highContrast;
        return ++s_metricCount;
    }

    public static float Metric(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_metricCount ? s_metrics[(id - 1) * 3 + (int)variant] : 0;

    public static int DefineTextStyle(TextStyle light, TextStyle dark, TextStyle highContrast)
    {
        Grow(ref s_textStyles, (s_textStyleCount + 1) * 3);
        s_textStyles[s_textStyleCount * 3] = light;
        s_textStyles[s_textStyleCount * 3 + 1] = dark;
        s_textStyles[s_textStyleCount * 3 + 2] = highContrast;
        return ++s_textStyleCount;
    }

    /// <summary>A text style token's value; for no token, the style of text that sets none.</summary>
    public static TextStyle TextStyle(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_textStyleCount ? s_textStyles[(id - 1) * 3 + (int)variant] : DefaultText.Value;

    public static int DefineMotion(Animation.Motion light, Animation.Motion dark, Animation.Motion highContrast)
    {
        Grow(ref s_motions, (s_motionCount + 1) * 3);
        s_motions[s_motionCount * 3] = light;
        s_motions[s_motionCount * 3 + 1] = dark;
        s_motions[s_motionCount * 3 + 2] = highContrast;
        return ++s_motionCount;
    }

    public static Animation.Motion Motion(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_motionCount ? s_motions[(id - 1) * 3 + (int)variant] : default;

    public static int DefineElevation(Elevation light, Elevation dark, Elevation highContrast)
    {
        Grow(ref s_elevations, (s_elevationCount + 1) * 3);
        s_elevations[s_elevationCount * 3] = light;
        s_elevations[s_elevationCount * 3 + 1] = dark;
        s_elevations[s_elevationCount * 3 + 2] = highContrast;
        return ++s_elevationCount;
    }

    public static Elevation Elevation(int id, ThemeVariant variant) =>
        (uint)(id - 1) < (uint)s_elevationCount ? s_elevations[(id - 1) * 3 + (int)variant] : default;

    /// <summary>
    /// Whether a metric or text style token from id <paramref name="metrics"/> or <paramref name="textStyles"/> on (the
    /// ones a theme built before they were defined resolves from here) differs between two variants.
    /// </summary>
    public static bool LayoutDiffers(int metrics, int textStyles, ThemeVariant a, ThemeVariant b)
    {
        for (int i = Math.Max(0, metrics - 1); i < s_metricCount; i++)
        {
            if (!s_metrics[i * 3 + (int)a].Equals(s_metrics[i * 3 + (int)b]))
                return true;
        }

        for (int i = Math.Max(0, textStyles - 1); i < s_textStyleCount; i++)
        {
            if (s_textStyles[i * 3 + (int)a] != s_textStyles[i * 3 + (int)b])
                return true;
        }

        return false;
    }

    /// <summary>The message for an alias of a token that is not defined yet.</summary>
    public const string UndefinedTarget =
        "The token it follows is not defined yet. A token can follow only a token defined before it: if both are " +
        "static fields of one class, declare the token it follows first (static fields are initialised in the order they are written).";

    public static int NextGeneric() => ++s_generic;

    private static void Grow<T>(ref T[] array, int size)
    {
        if (array.Length < size)
            Array.Resize(ref array, Math.Max(size, array.Length * 2 + 4));
    }
}
