using Fuju.Styling;
using Fuju.Controls;
using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.Slider"/>, from WinUI's <c>Slider_themeresources.xaml</c>. The track, the value fill and
/// the thumb's dot take their colours from the slider's state (WinUI swaps them at once, without transitions); the
/// dot's size follows the thumb's own state, as WinUI's <c>Thumb</c> does: 0.86, 1.167 under the pointer and 0.71
/// while pressed, of 12 px.
/// </summary>
public static class SliderStyles
{
    // ControlNormalAnimationDuration and ControlFastAnimationDuration with ControlFastOutSlowInKeySpline
    // (Slider_themeresources.xaml 206-250): 250 ms into PointerOver and Pressed, 167 ms into Normal and Disabled.
    private static readonly Motion Normal = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: Slider_themeresources.xaml 206-250.
    private static readonly Motion Fast = Motion.Milliseconds(167, Easing.FastOutSlowIn); // Source: Slider_themeresources.xaml 206-250.

    private static Style? s_root, s_track, s_fill, s_thumb, s_dot, s_scale;

    /// <summary>The slider: the focus visual.</summary>
    public static Style Root => s_root ??= Freeze(new Style()
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .FocusVisible(static s => s.FocusVisual(7, 0))); // FocusVisualMargin -7,0,-7,0 (Slider_themeresources.xaml 184)

    /// <summary>The track: <c>SliderTrackFill*</c>, radius 2.</summary>
    public static Style Track => s_track ??= States(SliderTokens.TrackFill, 2);

    /// <summary>The value's part of the track: <c>SliderTrackValueFill*</c>, radius 2.</summary>
    public static Style ValueFill => s_fill ??= States(SliderTokens.ValueFill, 2);

    /// <summary>The thumb's outer circle: <c>SliderOuterThumbBackground</c> with the control elevation border, 22 px, radius 11.</summary>
    public static Style Thumb => s_thumb ??= Freeze(new Style()
        .Background(SliderTokens.OuterThumb)
        .Border(1, FluentStrokes.ControlElevationBorder)
        .CornerRadius(11));

    /// <summary>The thumb's dot: <c>SliderThumbBackground*</c>.</summary>
    public static Style Dot => s_dot ??= States(SliderTokens.ThumbFill, 6);

    /// <summary>The dot's size, from the thumb's own state.</summary>
    public static Style DotScale => s_scale ??= Freeze(new Style()
        .Scale(0.86f)
        .Transition(StyleProperties.Scale, Fast)
        .Hover(static s => s.Scale(1.167f).Transition(StyleProperties.Scale, Normal))
        .Pressed(static s => s.Scale(0.71f).Transition(StyleProperties.Scale, Normal))
        .Disabled(static s => s.Scale(1.167f).Transition(StyleProperties.Scale, Fast)));

    private static Style States(StateTokens fill, float radius) => Freeze(new Style()
        .Background(fill.Rest)
        .CornerRadius(radius)
        .Hover(s => s.Background(fill.Hover))
        .Pressed(s => s.Background(fill.Pressed))
        .Disabled(s => s.Background(fill.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// The slider's colour tokens. In high contrast each takes the system colour of the <c>SystemControl*Brush</c> that
/// WinUI's high-contrast dictionary names, resolved through <c>generic.xaml</c> (for example
/// <c>SystemControlForegroundAccentBrush</c>, the thumb at rest, is ButtonText).
/// </summary>
public static class SliderTokens
{
    /// <summary><c>SliderTrackFill*</c>: <c>ControlStrongFillColorDefault</c> (disabled: <c>ControlStrongFillColorDisabled</c>).</summary>
    public static readonly StateTokens TrackFill = S(
        FluentColors.ControlStrongFillColorDefault, HighContrastRole.ButtonText, FluentColors.ControlStrongFillColorDefault, HighContrastRole.ButtonText,
        FluentColors.ControlStrongFillColorDefault, HighContrastRole.ButtonText, FluentColors.ControlStrongFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>SliderTrackValueFill*</c>: the accent fills.</summary>
    public static readonly StateTokens ValueFill = S(
        FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight,
        FluentColors.AccentFillColorTertiary, HighContrastRole.Highlight, FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>SliderThumbBackground*</c>: the dot.</summary>
    public static readonly StateTokens ThumbFill = S(
        FluentColors.AccentFillColorDefault, HighContrastRole.ButtonText, FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight,
        FluentColors.AccentFillColorTertiary, HighContrastRole.Hotlight, FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>SliderOuterThumbBackground</c>: <c>ControlSolidFillColorDefault</c>.</summary>
    public static readonly ColorToken OuterThumb = ColorToken.DefineAlias(FluentColors.ControlSolidFillColorDefault, HighContrastRole.ButtonText);

    /// <summary><c>SliderTickBarFill</c>.</summary>
    public static readonly ColorToken Tick = ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDefault, HighContrastRole.ButtonText);

    /// <summary><c>SliderTickBarFillDisabled</c>.</summary>
    public static readonly ColorToken TickDisabled = ColorToken.DefineAlias(FluentColors.ControlStrongFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>SliderInlineTickBarFill</c>: <c>ControlFillColorInputActive</c>.</summary>
    public static readonly ColorToken InlineTick = ColorToken.DefineAlias(FluentColors.ControlFillColorInputActive, HighContrastRole.ButtonFace);

    private static ColorToken A(ColorToken token, HighContrastRole role) => ColorToken.DefineAlias(token, role);

    private static StateTokens S(
        ColorToken rest, HighContrastRole restHc, ColorToken hover, HighContrastRole hoverHc,
        ColorToken pressed, HighContrastRole pressedHc, ColorToken disabled, HighContrastRole disabledHc) =>
        new(A(rest, restHc), A(hover, hoverHc), A(pressed, pressedHc), A(disabled, disabledHc));
}
