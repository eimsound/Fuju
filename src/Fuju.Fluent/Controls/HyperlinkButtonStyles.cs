using Fuju.Styling;
using Fuju.Controls;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The look of <see cref="FluentUI.HyperlinkButton(ContentSlot, Action)"/>, from <c>HyperlinkButton_themeresources.xaml</c>.</summary>
public static class HyperlinkButtonStyles
{
    private static Style? s_standard;

    /// <summary><c>HyperlinkButtonForeground</c>: <c>AccentTextFillColorPrimary</c>; Hotlight in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.AccentTextFillColorPrimary, HighContrastRole.Hotlight);

    /// <summary><c>HyperlinkButtonForegroundPointerOver</c>: <c>AccentTextFillColorSecondary</c>; WindowText in high contrast.</summary>
    public static readonly ColorToken ForegroundPointerOver = ColorToken.DefineAlias(FluentColors.AccentTextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary><c>HyperlinkButtonForegroundPressed</c>: <c>AccentTextFillColorTertiary</c>; Highlight in high contrast.</summary>
    public static readonly ColorToken ForegroundPressed = ColorToken.DefineAlias(FluentColors.AccentTextFillColorTertiary, HighContrastRole.Highlight);

    /// <summary><c>HyperlinkButtonForegroundDisabled</c>: <c>AccentTextFillColorDisabled</c>; GrayText in high contrast.</summary>
    public static readonly ColorToken ForegroundDisabled = ColorToken.DefineAlias(FluentColors.AccentTextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>HyperlinkButtonBackgroundPointerOver</c>: <c>SubtleFillColorSecondary</c>; transparent in high contrast.</summary>
    public static readonly ColorToken BackgroundPointerOver = ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Transparent);

    /// <summary><c>HyperlinkButtonBackgroundPressed</c>: <c>SubtleFillColorTertiary</c>; transparent in high contrast.</summary>
    public static readonly ColorToken BackgroundPressed = ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Transparent);

    /// <summary>
    /// The style: button padding (<c>ButtonPadding</c> plus the transparent 1 px border), radius 4, the pointing hand,
    /// the 83 ms background fade, the focus visual.
    /// </summary>
    public static Style Standard => s_standard ??= Build();

    private static Style Build()
    {
        Style style = new Style()
            .Background(FluentColors.SubtleFillColorTransparent)
            .Foreground(Foreground)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Padding(ButtonStyles.Padding)
            .Cursor(CursorShape.PointingHand)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(static s => s.Background(BackgroundPointerOver).Foreground(ForegroundPointerOver))
            .Pressed(static s => s.Background(BackgroundPressed).Foreground(ForegroundPressed))
            .Disabled(static s => s.Foreground(ForegroundDisabled))
            .FocusVisible(static s => s.FocusVisual());
        style.Freeze();
        return style;
    }
}
