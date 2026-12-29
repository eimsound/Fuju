using Fuju.Styling;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.ToggleButton(ContentSlot, Func{bool}, Action{bool})"/>, after WinUI's
/// <c>ToggleButton_themeresources.xaml</c>: unchecked (and indeterminate) as the standard button, checked as the accent
/// button with its fill under the border (<c>OuterBorderEdge</c>). Only the background fades, over 83 ms. Paint
/// properties only: the padding, radius and border width are set on the node.
/// </summary>
/// <remarks>
/// The colours are the button tokens of <see cref="FluentColors"/> and <see cref="FluentStrokes"/>, which WinUI's
/// toggle-button keys alias in light and dark. In high contrast WinUI's toggle button uses a few brushes of its own
/// (<c>SystemControlHighlightAccentBrush</c> when checked); the button tokens' high-contrast colours are used instead.
/// </remarks>
public static class ToggleButtonStyles
{
    private static Style? s_unchecked, s_checked;

    /// <summary>Unchecked or indeterminate: <c>ToggleButtonBackground</c> and the rest, the standard button's tokens.</summary>
    public static Style Unchecked => s_unchecked ??= Build(
        FluentColors.ButtonBackground, FluentColors.ButtonBackgroundPointerOver, FluentColors.ButtonBackgroundPressed, FluentColors.ButtonBackgroundDisabled,
        FluentColors.ButtonForeground, FluentColors.ButtonForegroundPointerOver, FluentColors.ButtonForegroundPressed, FluentColors.ButtonForegroundDisabled,
        FluentStrokes.ButtonBorder, FluentStrokes.ButtonBorderPointerOver, FluentStrokes.ButtonBorderPressed, FluentStrokes.ButtonBorderDisabled,
        insideBorder: true);

    /// <summary>Checked: <c>ToggleButtonBackgroundChecked</c> and the rest, the accent button's tokens.</summary>
    public static Style Checked => s_checked ??= Build(
        FluentColors.AccentButtonBackground, FluentColors.AccentButtonBackgroundPointerOver, FluentColors.AccentButtonBackgroundPressed, FluentColors.AccentButtonBackgroundDisabled,
        FluentColors.AccentButtonForeground, FluentColors.AccentButtonForegroundPointerOver, FluentColors.AccentButtonForegroundPressed, FluentColors.AccentButtonForegroundDisabled,
        FluentStrokes.AccentButtonBorder, FluentStrokes.AccentButtonBorderPointerOver, FluentStrokes.AccentButtonBorderPressed, FluentStrokes.AccentButtonBorderDisabled,
        insideBorder: false);

    private static Style Build(
        ColorToken background, ColorToken backgroundOver, ColorToken backgroundPressed, ColorToken backgroundDisabled,
        ColorToken foreground, ColorToken foregroundOver, ColorToken foregroundPressed, ColorToken foregroundDisabled,
        StrokeToken border, StrokeToken borderOver, StrokeToken borderPressed, StrokeToken borderDisabled,
        bool insideBorder)
    {
        Style style = new Style()
            .Background(background)
            .Foreground(foreground)
            .BorderColor(border)
            .BackgroundInsideBorder(insideBorder)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(backgroundOver).Foreground(foregroundOver).BorderColor(borderOver))
            .Pressed(s => s.Background(backgroundPressed).Foreground(foregroundPressed).BorderColor(borderPressed))
            .Disabled(s => s.Background(backgroundDisabled).Foreground(foregroundDisabled).BorderColor(borderDisabled))
            .FocusVisible(static s => s.FocusVisual());
        style.Freeze();
        return style;
    }
}
