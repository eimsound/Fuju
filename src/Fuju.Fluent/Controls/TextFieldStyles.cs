using Fuju.Controls;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;
using Fuju.Typography;

namespace Fuju.Fluent;

/// <summary>
/// The Fluent text box style, from WinUI's <c>TextBox_themeresources.xaml</c> and <c>Common_themeresources_any.xaml</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Background: <c>ControlFillColorDefault</c>; pointer over <c>ControlFillColorSecondary</c>; focused
/// <c>ControlFillColorInputActive</c>; disabled <c>ControlFillColorDisabled</c>.</item>
/// <item>Border: <c>TextControlElevationBorderBrush</c> (strong stroke on the bottom edge); focused
/// <c>TextControlElevationBorderFocusedBrush</c> (the accent on the bottom edge) with the bottom 2 px
/// (<c>TextControlBorderThemeThicknessFocused</c> 1,1,1,2, <c>Common_themeresources.xaml</c> lines 11 and 25). In high contrast
/// WinUI thickens it to 2 on every side (line 39); that is not reproduced, because a style's border widths do not vary by
/// theme. Disabled <c>ControlStrokeColorDefault</c>.</item>
/// <item>Text <c>TextFillColorPrimary</c>, disabled <c>TextFillColorDisabled</c>; placeholder
/// <c>TextFillColorSecondary</c>, disabled <c>TextFillColorDisabled</c>; selection
/// <c>AccentFillColorSelectedTextBackground</c> with <c>TextOnAccentFillColorSelectedText</c>.</item>
/// <item>Padding <c>TextControlThemePadding</c> (10,5,6,6) plus the 1 px border, which takes layout space in WinUI and
/// none here; corner radius <c>ControlCornerRadius</c> (4); at least 32 by 64 px.</item>
/// </list>
/// The border does not change the layout when it thickens on focus, so the text does not move.
/// </remarks>
public static class TextFieldStyles
{
    private static Style? s_default;

    /// <summary>
    /// The smallest height, in logical pixels: <c>TextControlThemeMinHeight</c>, 32 in every theme dictionary of WinUI's
    /// <c>generic.xaml</c> (lines 96, 2875, 4021).
    /// </summary>
    public const float MinHeight = 32;

    /// <summary>The smallest width, in logical pixels: <c>TextControlThemeMinWidth</c>, 64 (<c>generic.xaml</c> lines 97, 2876, 4022).</summary>
    public const float MinWidth = 64;

    /// <summary>The padding around the text.</summary>
    public static Insets Padding => new(11, 6, 7, 7);

    /// <summary>The standard text box.</summary>
    public static Style Default => s_default ??= Build();

    private static Style? s_header;
    private static Style? s_description;

    /// <summary>
    /// The header's colour, <c>TextControlHeaderForeground</c>: <c>SystemControlForegroundBaseHighBrush</c> (<c>SystemBaseHighColor</c>,
    /// <c>#FF000000</c> light, <c>#FFFFFFFF</c> dark) in WinUI's <c>generic.xaml</c>; ButtonText in high contrast (<c>SystemColorButtonTextColor</c>).
    /// </summary>
    // Source: generic.xaml, SystemBaseHighColor (#FF000000 light, #FFFFFFFF dark); see FluentTokens.md, "Text boxes".
    public static readonly ColorToken HeaderForeground = ColorToken.Define(Color.Rgb(0, 0, 0), Color.Rgb(0xFF, 0xFF, 0xFF), HighContrastRole.ButtonText);

    /// <summary>
    /// The disabled header's colour, <c>TextControlHeaderForegroundDisabled</c>: <c>SystemControlDisabledBaseMediumLowBrush</c>
    /// (<c>SystemBaseMediumLowColor</c>, <c>#66000000</c> light, <c>#66FFFFFF</c> dark); GrayText in high contrast.
    /// </summary>
    // Source: generic.xaml, SystemBaseMediumLowColor (#66000000 light, #66FFFFFF dark); see FluentTokens.md, "Text boxes".
    public static readonly ColorToken HeaderForegroundDisabled = ColorToken.Define(Color.Rgba(0, 0, 0, 0x66), Color.Rgba(0xFF, 0xFF, 0xFF, 0x66), HighContrastRole.GrayText);

    /// <summary>
    /// The description's colour, <c>SystemControlDescriptionTextForegroundBrush</c>: <c>SystemControlPageTextBaseMediumBrush</c>
    /// (<c>SystemBaseMediumColor</c>, <c>#99000000</c> light, <c>#99FFFFFF</c> dark); WindowText in high contrast.
    /// </summary>
    // Source: generic.xaml, SystemBaseMediumColor (#99000000 light, #99FFFFFF dark); see FluentTokens.md, "Text boxes".
    public static readonly ColorToken DescriptionForeground = ColorToken.Define(Color.Rgba(0, 0, 0, 0x99), Color.Rgba(0xFF, 0xFF, 0xFF, 0x99), HighContrastRole.WindowText);

    /// <summary>The header's style (<c>HeaderContentPresenter</c>: normal weight, wrapping, the colours above).</summary>
    public static Style Header => s_header ??= Freeze(new Style()
        .Foreground(HeaderForeground)
        .Disabled(static s => s.Foreground(HeaderForegroundDisabled)));

    /// <summary>The description's style (<c>DescriptionPresenter</c>; WinUI's template has no disabled colour for it).</summary>
    public static Style Description => s_description ??= Freeze(new Style().Foreground(DescriptionForeground));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }

    private static Style Build()
    {
        Style style = new Style()
            .Background(FluentColors.ControlFillColorDefault)
            .Foreground(FluentColors.TextFillColorPrimary)
            .Border(1, FluentStrokes.TextControlElevationBorder)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .BackgroundInsideBorder(true)
            .Padding(Padding)
            .Cursor(CursorShape.Text)
            .Hover(static s => s.Background(FluentColors.ControlFillColorSecondary))
            .Focused(static s => s
                .Background(FluentColors.ControlFillColorInputActive)
                .BorderColor(FluentStrokes.TextControlElevationBorderFocused)
                .BorderWidth(new Insets(1, 1, 1, 2)))
            .Disabled(static s => s
                .Background(FluentColors.ControlFillColorDisabled)
                .Foreground(FluentColors.TextFillColorDisabled)
                .BorderColor(FluentColors.ControlStrokeColorDefault));
        style.Freeze();
        return style;
    }
}
