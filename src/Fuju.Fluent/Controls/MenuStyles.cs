using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of menus, from WinUI's <c>MenuFlyout_themeresources.xaml</c>.</summary>
public static class MenuStyles
{
    private static Style? s_presenter, s_item, s_separator, s_secondaryPart;

    /// <summary>Item background: transparent, the subtle fills under the pointer and pressed; Highlight in high contrast.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Item text: primary, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Accelerator text and the chevron: secondary text (WindowText, HighlightText, HighlightText, GrayText in high contrast).</summary>
    public static readonly StateTokens Secondary = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>The separator: <c>DividerStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken SeparatorFill = ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>The presenter: as a flyout's (<see cref="FlyoutStyles.Presenter"/>).</summary>
    public static Style Presenter => s_presenter ??= FlyoutStyles.Presenter;

    /// <summary>
    /// An item: radius 4, padding 11, 4, 11, 5 (WinUI's narrow padding for mouse, pen and keyboard), its fill and text
    /// per state; keyboard focus shows the pointer-over fill and the focus visual.
    /// </summary>
    public static Style Item => s_item ??= FlyoutStyles.Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Foreground(ItemForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Hover(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover))
        .Pressed(static s => s.Background(ItemBackground.Pressed).Foreground(ItemForeground.Pressed))
        .Disabled(static s => s.Background(ItemBackground.Disabled).Foreground(ItemForeground.Disabled))
        .FocusVisible(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover).FocusVisual()));

    /// <summary>A separator: 1 px high.</summary>
    public static Style Separator => s_separator ??= FlyoutStyles.Freeze(new Style().Background(SeparatorFill));

    internal static Style SecondaryPart => s_secondaryPart ??= FlyoutStyles.Freeze(new Style()
        .Foreground(Secondary.Rest)
        .Hover(static s => s.Foreground(Secondary.Hover))
        .Pressed(static s => s.Foreground(Secondary.Pressed))
        .Disabled(static s => s.Foreground(Secondary.Disabled))
        .FocusVisible(static s => s.Foreground(Secondary.Hover)));
}
