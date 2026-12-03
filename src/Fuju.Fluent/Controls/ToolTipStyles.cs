using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of tooltips, from WinUI's <c>ToolTip_themeresources.xaml</c>.</summary>
public static class ToolTipStyles
{
    private static Style? s_presenter;

    /// <summary>The room around a tooltip for its shadow (depth 16: blur 9 and offset 4 by WinUI's recipe), with some to spare.</summary>
    public const float SurfaceMargin = 16;

    /// <summary>
    /// What shows behind a tooltip, each system's material for tooltips. Windows: acrylic (Source:
    /// <c>ToolTip_themeresources.xaml</c>, <c>ToolTipBackgroundBrush</c> = <c>AcrylicInAppFillColorDefaultBrush</c>).
    /// macOS: <c>NSVisualEffectMaterialToolTip</c>, "the material used as the background of tool tips" (Source:
    /// <c>NSVisualEffectView.h</c>, macOS 27.2 SDK), blended behind the window and always active. iOS: regular Liquid
    /// Glass (ours: UIKit names no material for tooltips; a tooltip floats over the content as its menus and popovers do,
    /// which adopt Liquid Glass). Linux: the compositor's blur.
    /// </summary>
    public static readonly Backdrop Backdrop = new()
    {
        Windows = WindowsBackdrop.Acrylic,
        MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.ToolTip, MacBlendingMode.BehindWindow, MacVisualEffectState.Active),
        Linux = LinuxBackdrop.Blur,
        IOS = IOSBackdrop.Glass(IOSGlassStyle.Regular),
    };

    /// <summary><c>ToolTipBorderBrush</c>: <c>SurfaceStrokeColorFlyout</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Border = ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorFlyout, HighContrastRole.WindowText);

    /// <summary><c>ToolTipForegroundBrush</c>: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>
    /// <c>DefaultToolTipStyle</c>: the in-app acrylic's fallback fill (<see cref="FlyoutStyles.Background"/>) inside a
    /// 1 px border, radius 4, padding 9, 6, 9, 8, 12 px text, at most 320 px wide, wrapping; depth 16.
    /// </summary>
    public static Style Presenter => s_presenter ??= FlyoutStyles.Freeze(new Style()
        .Background(FlyoutStyles.Background)
        .Border(1, Border)
        .Foreground(Foreground)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .FontSize(12)
        .Elevation(FluentElevation.Tooltip));
}
