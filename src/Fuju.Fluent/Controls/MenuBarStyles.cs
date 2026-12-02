using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of menu bars, from WinUI's <c>MenuBar_themeresources.xaml</c> and <c>MenuBarItem_themeresources.xaml</c>.</summary>
public static class MenuBarStyles
{
    private static Style? s_item, s_openItem;

    /// <summary>The menu bar's minimum height (<c>MenuBarHeight</c>).</summary>
    public const float MinHeight = 40;

    /// <summary>Padding inside each top-level menu item.</summary>
    public static Insets ItemPadding => new(12, 6, 12, 7);

    /// <summary>Top-level item background: transparent, the subtle fills under the pointer and pressed/open; Highlight in high contrast.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Top-level item text: primary, disabled; ButtonText, HighlightText, HighlightText, GrayText in high contrast.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>A closed top-level menu bar item: radius 4, padding 12, 6, 12, 7, subtle fills, 83 ms background transition, and keyboard focus visual.</summary>
    public static Style Item => s_item ??= BuildItem(open: false);

    /// <summary>A top-level menu bar item while its menu popup is open: the pressed/selected subtle fill.</summary>
    public static Style OpenItem => s_openItem ??= BuildItem(open: true);

    private static Style BuildItem(bool open)
    {
        ColorToken restBackground = open ? ItemBackground.Pressed : ItemBackground.Rest;
        ColorToken restForeground = open ? ItemForeground.Pressed : ItemForeground.Rest;
        Style style = new Style()
            .Background(restBackground)
            .Foreground(restForeground)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Padding(ItemPadding)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover))
            .Pressed(static s => s.Background(ItemBackground.Pressed).Foreground(ItemForeground.Pressed))
            .Disabled(static s => s.Background(ItemBackground.Disabled).Foreground(ItemForeground.Disabled))
            .FocusVisible(static s => s.FocusVisual());
        style.Freeze();
        return style;
    }
}
