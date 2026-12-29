using Fuju.Styling;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.CheckBox(ContentSlot, Func{bool}, Action{bool})"/>, from WinUI's
/// <c>CheckBox_themeresources.xaml</c>: the row's style and one style of the box per value, each with its
/// pointer-over, pressed and disabled layers. The colours are tokens that alias Fluent's global tokens in light and
/// dark and the user's system colours in high contrast; set them in a theme to restyle every checkbox.
/// </summary>
/// <remarks>Built on first use; an application without a checkbox carries none of it.</remarks>
public static class CheckBoxStyles
{
    /// <summary>The box's side: <c>CheckBoxSize</c>.</summary>
    public const float BoxSize = 20;

    /// <summary>The row's minimum height: <c>CheckBoxHeight</c>.</summary>
    public const float MinHeight = 32;

    /// <summary>The minimum width of a checkbox with a label: <c>CheckBoxMinWidth</c>.</summary>
    public const float MinWidth = 120;

    private static Style? s_root, s_unchecked, s_checked, s_indeterminate;

    /// <summary>The row: the label's colour (<c>CheckBoxForeground*</c>), the focus visual.</summary>
    public static Style Root => s_root ??= Freeze(new Style()
        .Foreground(CheckBoxTokens.Foreground)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Disabled(static s => s.Foreground(CheckBoxTokens.ForegroundDisabled))
        .FocusVisible(static s => s.FocusVisual(7, 3))); // CheckBoxFocusVisualMargin -7,-3,-7,-3 (CheckBox_themeresources.xaml 275)

    /// <summary>The box when unchecked.</summary>
    public static Style Unchecked => s_unchecked ??= Box(CheckBoxTokens.Unchecked, insideBorder: false);

    /// <summary>The box when checked.</summary>
    public static Style Checked => s_checked ??= Box(CheckBoxTokens.Checked, insideBorder: true);

    /// <summary>The box when indeterminate.</summary>
    public static Style Indeterminate => s_indeterminate ??= Box(CheckBoxTokens.Indeterminate, insideBorder: true);

    private static Style Box(CheckBoxTokens.Look look, bool insideBorder) => Freeze(new Style()
        .Background(look.Fill.Rest).BorderColor(look.Stroke.Rest).Foreground(look.Glyph.Rest)
        .BackgroundInsideBorder(insideBorder)
        .Hover(s => s.Background(look.Fill.Hover).BorderColor(look.Stroke.Hover).Foreground(look.Glyph.Hover))
        .Pressed(s => s.Background(look.Fill.Pressed).BorderColor(look.Stroke.Pressed).Foreground(look.Glyph.Pressed))
        .Disabled(s => s.Background(look.Fill.Disabled).BorderColor(look.Stroke.Disabled).Foreground(look.Glyph.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The checkbox's colour tokens (<c>CheckBoxCheckBackgroundFill*</c>, <c>*Stroke*</c>, <c>CheckBoxCheckGlyphForeground*</c>).</summary>
public static class CheckBoxTokens
{
    /// <summary>The box's fill, stroke and glyph tokens for one value.</summary>
    public sealed class Look(StateTokens fill, StateTokens stroke, StateTokens glyph)
    {
        /// <summary>The box's fill.</summary>
        public StateTokens Fill { get; } = fill;

        /// <summary>The box's border.</summary>
        public StateTokens Stroke { get; } = stroke;

        /// <summary>The check mark or dash.</summary>
        public StateTokens Glyph { get; } = glyph;
    }

    /// <summary><c>CheckBoxForegroundUnchecked</c> (and the other values'): the label.</summary>
    public static readonly ColorToken Foreground = A(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText);

    /// <summary><c>CheckBoxForeground*Disabled</c>.</summary>
    public static readonly ColorToken ForegroundDisabled = A(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>The unchecked box.</summary>
    public static readonly Look Unchecked = new(
        S(FluentColors.ControlAltFillColorSecondary, HighContrastRole.ButtonFace, FluentColors.ControlAltFillColorTertiary, HighContrastRole.HighlightText,
          FluentColors.ControlAltFillColorQuarternary, HighContrastRole.Highlight, FluentColors.ControlAltFillColorDisabled, HighContrastRole.Window),
        S(FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.ButtonText, FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.Highlight,
          FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.Highlight, FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.GrayText),
        S(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.ButtonFace, FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.Highlight,
          FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText, FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>The checked box.</summary>
    public static readonly Look Checked = new(
        S(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.ButtonText,
          FluentColors.AccentFillColorTertiary, HighContrastRole.ButtonFace, FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText),
        S(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.ButtonText,
          FluentColors.AccentFillColorTertiary, HighContrastRole.ButtonFace, FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.GrayText),
        S(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText, FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.ButtonFace,
          FluentColors.TextOnAccentFillColorSecondary, HighContrastRole.ButtonText, FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.Window));

    /// <summary>The indeterminate box.</summary>
    public static readonly Look Indeterminate = new(
        S(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.HighlightText,
          FluentColors.AccentFillColorTertiary, HighContrastRole.Highlight, FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText),
        S(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.Highlight,
          FluentColors.AccentFillColorTertiary, HighContrastRole.Highlight, FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.GrayText),
        S(FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.HighlightText, FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.Highlight,
          FluentColors.TextOnAccentFillColorSecondary, HighContrastRole.HighlightText, FluentColors.TextOnAccentFillColorDisabled, HighContrastRole.Window));

    private static ColorToken A(ColorToken token, HighContrastRole role) => ColorToken.DefineAlias(token, role);

    private static StateTokens S(
        ColorToken rest, HighContrastRole restHc, ColorToken hover, HighContrastRole hoverHc,
        ColorToken pressed, HighContrastRole pressedHc, ColorToken disabled, HighContrastRole disabledHc) =>
        new(A(rest, restHc), A(hover, hoverHc), A(pressed, pressedHc), A(disabled, disabledHc));
}
