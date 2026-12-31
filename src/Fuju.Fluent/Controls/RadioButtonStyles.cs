using Fuju.Styling;
using Fuju.Controls;
using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.RadioButton(ContentSlot?, Func{bool}, Action)"/>, from WinUI's
/// <c>RadioButton_themeresources.xaml</c>: the row, the circle unselected and selected, and the dot. The dot's sizes
/// (12 px at rest, 14 under the pointer, 10 pressed; the pressed dot of an unselected button from 4 to 10) are drawn
/// as paint-time scales of a 12 px dot, so they animate without layout.
/// </summary>
public static class RadioButtonStyles
{
    /// <summary>The circle's diameter.</summary>
    public const float CircleSize = 20;

    /// <summary>The dot's diameter at rest: <c>RadioButtonCheckGlyphSize</c>.</summary>
    public const float DotSize = 12;

    /// <summary>The row's minimum height: the 32 px cell of the circle.</summary>
    public const float MinHeight = 32;

    /// <summary>A labelled radio button's minimum width.</summary>
    public const float MinWidth = 120;

    /// <summary>The space between the buttons of a group: <c>RadioButtonsRowSpacing</c>.</summary>
    public const float RowSpacing = 8;

    /// <summary>The space between the columns of a group: <c>RadioButtonsColumnSpacing</c>.</summary>
    public const float ColumnSpacing = 7;

    private static readonly Motion Normal = Motion.Milliseconds(250, Easing.FastOutSlowIn); // Source: RadioButton_themeresources.xaml, ControlNormalAnimationDuration and ControlFastOutSlowInKeySpline.
    private static readonly Motion Fast = Motion.Milliseconds(167, Easing.FastOutSlowIn); // Source: RadioButton_themeresources.xaml, ControlFastAnimationDuration (the unselected pressed dot).

    private static Style? s_root, s_unchecked, s_checked, s_uncheckedDot, s_checkedDot;

    /// <summary>The row: the label's colour and the focus visual.</summary>
    public static Style Root => s_root ??= Freeze(new Style()
        .Foreground(RadioButtonTokens.Foreground)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Disabled(static s => s.Foreground(RadioButtonTokens.ForegroundDisabled))
        .FocusVisible(static s => s.FocusVisual(7, 3))); // FocusVisualMargin -7,-3,-7,-3 (RadioButton_themeresources.xaml 196)

    /// <summary>The circle of an unselected button: <c>RadioButtonOuterEllipse*</c>.</summary>
    public static Style UncheckedCircle => s_unchecked ??= Circle(RadioButtonTokens.Fill, RadioButtonTokens.Stroke, insideBorder: false);

    /// <summary>The circle of a selected button: <c>RadioButtonOuterEllipseChecked*</c>.</summary>
    public static Style CheckedCircle => s_checked ??= Circle(RadioButtonTokens.CheckedFill, RadioButtonTokens.CheckedStroke, insideBorder: true);

    /// <summary>The dot of an unselected button: hidden, except while pressed (<c>PressedCheckGlyph</c>, 4 to 10 px over 167 ms).</summary>
    public static Style UncheckedDot => s_uncheckedDot ??= Freeze(new Style()
        .Background(RadioButtonTokens.Glyph.Rest)
        .Opacity(0)
        .Scale(4 / DotSize)
        .Transition(StyleProperties.Scale, Fast)
        .Pressed(static s => s.Opacity(1).Scale(10 / DotSize)));

    /// <summary>The dot of a selected button: <c>CheckGlyph</c>, 12 px, 14 under the pointer and when disabled, 10 pressed.</summary>
    public static Style CheckedDot => s_checkedDot ??= Freeze(new Style()
        .Background(RadioButtonTokens.Glyph.Rest)
        // Ours: WinUI draws the inner RadioButton check ellipse inside the accent fill without the bottom-heavy rectangular elevation stroke.
        .BorderColor(FluentColors.ControlStrokeColorDefault)
        .Transition(StyleProperties.Scale, Normal)
        .Hover(static s => s.Background(RadioButtonTokens.Glyph.Hover).Scale(14 / DotSize))
        .Pressed(static s => s.Background(RadioButtonTokens.Glyph.Pressed).Scale(10 / DotSize))
        .Disabled(static s => s.Background(RadioButtonTokens.Glyph.Disabled).BorderColor(FluentColors.ControlStrokeColorDefault).Scale(14 / DotSize)));

    private static Style Circle(StateTokens fill, StateTokens stroke, bool insideBorder) => Freeze(new Style()
        .Background(fill.Rest).BorderColor(stroke.Rest)
        .BackgroundInsideBorder(insideBorder)
        .Hover(s => s.Background(fill.Hover).BorderColor(stroke.Hover))
        .Pressed(s => s.Background(fill.Pressed).BorderColor(stroke.Pressed))
        .Disabled(s => s.Background(fill.Disabled).BorderColor(stroke.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The radio button's colour tokens (<c>RadioButtonOuterEllipse*</c>, <c>RadioButtonCheckGlyphFill*</c>, <c>RadioButtonForeground*</c>).</summary>
public static class RadioButtonTokens
{
    /// <summary><c>RadioButtonForeground</c>: the label.</summary>
    public static readonly ColorToken Foreground = A(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText);

    /// <summary><c>RadioButtonForegroundDisabled</c>.</summary>
    public static readonly ColorToken ForegroundDisabled = A(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>RadioButtonOuterEllipseFill*</c>.</summary>
    public static readonly StateTokens Fill = S(
        FluentColors.ControlAltFillColorSecondary, HighContrastRole.ButtonFace, FluentColors.ControlAltFillColorTertiary, HighContrastRole.HighlightText,
        FluentColors.ControlAltFillColorQuarternary, HighContrastRole.HighlightText, FluentColors.ControlAltFillColorDisabled, HighContrastRole.Window);

    /// <summary><c>RadioButtonOuterEllipseStroke*</c>.</summary>
    public static readonly StateTokens Stroke = S(
        FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.ButtonText, FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.Highlight,
        FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.HighlightText, FluentColors.ControlStrongStrokeColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>RadioButtonOuterEllipseCheckedFill*</c>.</summary>
    public static readonly StateTokens CheckedFill = S(
        FluentColors.AccentFillColorDefault, HighContrastRole.HighlightText, FluentColors.AccentFillColorSecondary, HighContrastRole.ButtonFace,
        FluentColors.AccentFillColorTertiary, HighContrastRole.ButtonFace, FluentColors.AccentFillColorDisabled, HighContrastRole.Window);

    /// <summary><c>RadioButtonOuterEllipseCheckedStroke*</c>.</summary>
    public static readonly StateTokens CheckedStroke = S(
        FluentColors.AccentFillColorDefault, HighContrastRole.Highlight, FluentColors.AccentFillColorSecondary, HighContrastRole.ButtonText,
        FluentColors.AccentFillColorTertiary, HighContrastRole.ButtonFace, FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>RadioButtonCheckGlyphFill*</c>: the dot.</summary>
    public static readonly StateTokens Glyph = S(
        FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.Highlight, FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.ButtonText,
        FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.ButtonText, FluentColors.TextOnAccentFillColorPrimary, HighContrastRole.GrayText);

    private static ColorToken A(ColorToken token, HighContrastRole role) => ColorToken.DefineAlias(token, role);

    private static StateTokens S(
        ColorToken rest, HighContrastRole restHc, ColorToken hover, HighContrastRole hoverHc,
        ColorToken pressed, HighContrastRole pressedHc, ColorToken disabled, HighContrastRole disabledHc) =>
        new(A(rest, restHc), A(hover, hoverHc), A(pressed, pressedHc), A(disabled, disabledHc));
}
