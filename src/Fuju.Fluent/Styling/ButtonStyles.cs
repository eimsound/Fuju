using Fuju.Styling;
using Fuju.Controls;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The Fluent button styles, as WinUI defines them in <c>Button_themeresources.xaml</c>: standard, accent and
/// subtle, each with its rest, pointer-over, pressed and disabled looks, the 83 ms background transition and the
/// keyboard focus visual. Apply one with <c>.Style(ButtonStyles.Accent)</c> to any node; <c>FluentUI.Button</c>,
/// <c>FluentUI.AccentButton</c> and <c>FluentUI.SubtleButton</c> do.
/// </summary>
/// <remarks>
/// Each style is built on first use and shared by every node that uses it; an application that uses only the
/// standard button builds only that one. The colours are the control-family tokens of <see cref="FluentColors"/>
/// and <see cref="FluentStrokes"/>, so a theme can restyle every button by changing those tokens.
/// </remarks>
public static class ButtonStyles
{
    private static Style? s_standard;
    private static Style? s_accent;
    private static Style? s_subtle;

    /// <summary>
    /// WinUI's <c>ButtonPadding</c> (11, 5, 11, 6) plus the 1 px border, which takes layout space in WinUI and
    /// none here, around content at the font's own line height.
    /// </summary>
    public static Insets Padding => new(12, 6, 12, 7);

    /// <summary>
    /// The padding of a button with only an icon (<c>FluentUI.IconButton</c>): 8 around a 16 px icon, a 32 px square
    /// with the border, Fluent 2's medium icon-only button, about as tall as a button with a label beside it.
    /// </summary>
    // Ours: WinUI gives an icon in a button the label's padding (ButtonPadding), which is not square; see FluentTokens.md.
    public static Insets IconPadding => new(8);

    /// <summary>The standard button: <c>DefaultButtonStyle</c>.</summary>
    public static Style Standard => s_standard ??= Build(
        FluentColors.ButtonBackground, FluentColors.ButtonBackgroundPointerOver, FluentColors.ButtonBackgroundPressed, FluentColors.ButtonBackgroundDisabled,
        FluentColors.ButtonForeground, FluentColors.ButtonForegroundPointerOver, FluentColors.ButtonForegroundPressed, FluentColors.ButtonForegroundDisabled,
        FluentStrokes.ButtonBorder, FluentStrokes.ButtonBorderPointerOver, FluentStrokes.ButtonBorderPressed, FluentStrokes.ButtonBorderDisabled,
        insideBorder: true);

    /// <summary>The accent button: <c>AccentButtonStyle</c>, filled with the accent colour.</summary>
    public static Style Accent => s_accent ??= Build(
        FluentColors.AccentButtonBackground, FluentColors.AccentButtonBackgroundPointerOver, FluentColors.AccentButtonBackgroundPressed, FluentColors.AccentButtonBackgroundDisabled,
        FluentColors.AccentButtonForeground, FluentColors.AccentButtonForegroundPointerOver, FluentColors.AccentButtonForegroundPressed, FluentColors.AccentButtonForegroundDisabled,
        FluentStrokes.AccentButtonBorder, FluentStrokes.AccentButtonBorderPointerOver, FluentStrokes.AccentButtonBorderPressed, FluentStrokes.AccentButtonBorderDisabled,
        insideBorder: false);

    /// <summary>The subtle button: <c>SubtleButtonStyle</c>, transparent until the pointer is over it.</summary>
    public static Style Subtle => s_subtle ??= Build(
        FluentColors.SubtleButtonBackground, FluentColors.SubtleButtonBackgroundPointerOver, FluentColors.SubtleButtonBackgroundPressed, FluentColors.SubtleButtonBackgroundDisabled,
        FluentColors.ButtonForeground, FluentColors.ButtonForegroundPointerOver, FluentColors.ButtonForegroundPressed, FluentColors.ButtonForegroundDisabled,
        FluentStrokes.SubtleButtonBorder, FluentStrokes.SubtleButtonBorderPointerOver, FluentStrokes.SubtleButtonBorderPressed, FluentStrokes.SubtleButtonBorderDisabled,
        insideBorder: true);

    private static Style Build(
        ColorToken background, ColorToken backgroundOver, ColorToken backgroundPressed, ColorToken backgroundDisabled,
        ColorToken foreground, ColorToken foregroundOver, ColorToken foregroundPressed, ColorToken foregroundDisabled,
        StrokeToken border, StrokeToken borderOver, StrokeToken borderPressed, StrokeToken borderDisabled,
        bool insideBorder)
    {
        Style style = new Style()
            .Background(background)
            .Foreground(foreground)
            .Border(1, border)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .BackgroundInsideBorder(insideBorder)
            .Padding(Padding)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(backgroundOver).Foreground(foregroundOver).BorderColor(borderOver))
            .Pressed(s => s.Background(backgroundPressed).Foreground(foregroundPressed).BorderColor(borderPressed))
            .Disabled(s => s.Background(backgroundDisabled).Foreground(foregroundDisabled).BorderColor(borderDisabled))
            .FocusVisible(static s => s.FocusVisual());
        style.Freeze();
        return style;
    }
}
