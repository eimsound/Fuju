using Fuju.Styling;
using Fuju.Controls;
using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.ToggleSwitch(ContentSlot, Func{bool}, Action{bool}, ContentSlot, ContentSlot)"/>, from WinUI's
/// <c>ToggleSwitch_themeresources.xaml</c>: the track off and on and the knob off and on, each with its pointer-over,
/// pressed and disabled layers. The off track's colours fade over 83 ms, as WinUI's colour animations do; the on
/// track and the knobs switch at once.
/// </summary>
public static class ToggleSwitchStyles
{
    /// <summary>The track's width.</summary>
    public const float TrackWidth = 40;

    /// <summary>The track's height.</summary>
    public const float TrackHeight = 20;

    /// <summary>The switch's minimum width: <c>ToggleSwitchThemeMinWidth</c>.</summary>
    public const float MinWidth = 154;

    private static readonly Motion Faster = Motion.Milliseconds(83); // Source: ToggleSwitch_themeresources.xaml, the off track colours (ControlFasterAnimationDuration, linear).

    private static Style? s_area, s_header, s_trackOff, s_trackOn, s_knobOff, s_knobOn;

    /// <summary>The area that is clicked and dragged: the label's colour (<c>ToggleSwitchContentForeground</c>), the focus visual.</summary>
    public static Style Area => s_area ??= Freeze(new Style()
        .Foreground(ToggleSwitchTokens.Content)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Disabled(static s => s.Foreground(ToggleSwitchTokens.ContentDisabled))
        .FocusVisible(static s => s.FocusVisual(7, 3))); // FocusVisualMargin -7,-3,-7,-3 (ToggleSwitch_themeresources.xaml 200)

    /// <summary>The header: <c>ToggleSwitchHeaderForeground</c>.</summary>
    public static Style Header => s_header ??= Freeze(new Style()
        .Foreground(ToggleSwitchTokens.Content)
        .Disabled(static s => s.Foreground(ToggleSwitchTokens.ContentDisabled)));

    /// <summary>The track while off: <c>ToggleSwitchFillOff</c>, <c>ToggleSwitchStrokeOff</c>.</summary>
    public static Style TrackOff => s_trackOff ??= States(ToggleSwitchTokens.FillOff, ToggleSwitchTokens.StrokeOff, fades: true);

    /// <summary>The track while on: <c>ToggleSwitchFillOn</c>, <c>ToggleSwitchStrokeOn</c>.</summary>
    public static Style TrackOn => s_trackOn ??= States(ToggleSwitchTokens.FillOn, ToggleSwitchTokens.StrokeOn, fades: false, insideBorder: true);

    /// <summary>The knob while off: <c>ToggleSwitchKnobFillOff</c>.</summary>
    public static Style KnobOff => s_knobOff ??= States(ToggleSwitchTokens.KnobOff, null, fades: false);

    /// <summary>The knob while on: <c>ToggleSwitchKnobFillOn</c>.</summary>
    public static Style KnobOn => s_knobOn ??= States(ToggleSwitchTokens.KnobOn, null, fades: false);

    private static Style States(StateTokens fill, StateTokens? stroke, bool fades, bool insideBorder = false)
    {
        var style = new Style().Background(fill.Rest);
        if (stroke is not null)
            style.BorderColor(stroke.Rest);
        if (insideBorder)
            style.BackgroundInsideBorder(true);
        if (fades)
            style.Transition(StyleProperties.Background | StyleProperties.BorderColor, Faster);
        style.Hover(s => { s.Background(fill.Hover); if (stroke is not null) s.BorderColor(stroke.Hover); })
            .Pressed(s => { s.Background(fill.Pressed); if (stroke is not null) s.BorderColor(stroke.Pressed); })
            .Disabled(s => { s.Background(fill.Disabled); if (stroke is not null) s.BorderColor(stroke.Disabled); });
        return Freeze(style);
    }

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The toggle switch's colour tokens.</summary>
public static class ToggleSwitchTokens
{
    /// <summary><c>ToggleSwitchContentForeground</c> and <c>ToggleSwitchHeaderForeground</c>.</summary>
    public static readonly ColorToken Content = A(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary><c>ToggleSwitchContentForegroundDisabled</c>.</summary>
    public static readonly ColorToken ContentDisabled = A(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>ToggleSwitchFillOff*</c>.</summary>
    public static readonly StateTokens FillOff = S(
        FluentColors.ControlAltFillColorSecondary, HighContrastRole.ButtonFace, FluentColors.ControlAltFillColorTertiary, HighContrastRole.HighlightText,
        FluentColors.ControlAltFillColorQuarternary, HighContrastRole.HighlightText, FluentColors.ControlAltFillColorDisabled, HighContrastRole.Window);

    /// <summary><c>ToggleSwitchStrokeOff*</c>.</summary>
    public static readonly StateTokens StrokeOff = S(
        FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.ButtonText, FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.Highlight,
        FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.Highlight, FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>ToggleSwitchFillOn*</c>.</summary>
    public static readonly StateTokens FillOn = S(
        FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.ButtonFace,
        FluentColors.AccentFillColorTertiary, HighContrastRole.ButtonFace, FluentColors.AccentFillColorDisabled, HighContrastRole.Window);

    /// <summary><c>ToggleSwitchStrokeOn*</c> (drawn 1 px; WinUI draws it 0 px except in high contrast, over a fill of the same colour).</summary>
    public static readonly StateTokens StrokeOn = S(
        FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.ButtonText,
        FluentColors.AccentFillColorTertiary, HighContrastRole.ButtonText, FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>ToggleSwitchKnobFillOff*</c>.</summary>
    public static readonly StateTokens KnobOff = S(
        FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText, FluentColors.TextFillColorSecondary, HighContrastRole.Highlight,
        FluentColors.TextFillColorSecondary, HighContrastRole.Highlight, FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>ToggleSwitchKnobFillOn*</c>.</summary>
    public static readonly StateTokens KnobOn = S(
        FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText, FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.ButtonText,
        FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.ButtonText, FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.GrayText);

    private static ColorToken A(ColorToken token, HighContrastRole role) => ColorToken.DefineAlias(token, role);

    private static StateTokens S(
        ColorToken rest, HighContrastRole restHc, ColorToken hover, HighContrastRole hoverHc,
        ColorToken pressed, HighContrastRole pressedHc, ColorToken disabled, HighContrastRole disabledHc) =>
        new(A(rest, restHc), A(hover, hoverHc), A(pressed, pressedHc), A(disabled, disabledHc));
}
