using Fuju.Controls;
using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks shared by the overlay controls (flyouts, menus, drop-downs, tooltips): WinUI's <c>FlyoutPresenter</c>
/// resources (<c>FlyoutPresenter_themeresources.xaml</c>) and the in-app acrylic brush they name
/// (<c>AcrylicBrush_themeresources.xaml</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Materials.</b> The geometry and colours are Fluent's everywhere; only the material behind a popup is the system's.
/// Each overlay asks, per system, for the material that system uses for that kind of surface
/// (<see cref="PopupOptions.Backdrop"/>: <see cref="FlyoutBackdrop"/>, <see cref="MenuBackdrop"/>,
/// <see cref="ToolTipStyles.Backdrop"/>): on Windows WinUI's acrylic (flyouts, tooltips and drop-downs use
/// <c>AcrylicInAppFillColorDefaultBrush</c>, menus the desktop acrylic of <c>MenuFlyoutPresenter.SystemBackdrop</c>), on
/// macOS what AppKit's own menus, popovers and tooltips use, on iOS the Liquid Glass of UIKit's own menus and popovers, on
/// Linux the compositor's blur. Where the platform shows
/// none (transparency effects off, a compositor without a blur) and in high contrast, the presenter paints the brush's own
/// <c>FallbackColor</c>, which is what WinUI shows then: <c>#F9F9F9</c> light, <c>#2C2C2C</c> dark, the window colour in
/// high contrast (<see cref="Background"/>).
/// </para>
/// <para>
/// <b>Elevation.</b> Flyouts, menus and drop-downs are at depth 32 (<see cref="FluentElevation.Flyout"/>), tooltips at
/// 16, drawn by the core inside the popup's margin, which is wide enough for the shadow's blur and offset.
/// </para>
/// </remarks>
public static class FlyoutStyles
{
    private static Style? s_presenter;

    /// <summary>The room around a flyout's content for its shadow (depth 32: blur 17 and offset 8 by WinUI's recipe, and the ambient shadow), with some to spare.</summary>
    public const float SurfaceMargin = 28;

    /// <summary>The gap between a flyout and its target (WinUI's <c>FlyoutMargin</c>, 4).</summary>
    public const float TargetGap = 4;

    /// <summary>
    /// Source: <c>AcrylicBrush_themeresources.xaml</c>, <c>AcrylicInAppFillColorDefaultBrush</c>'s fallback colour:
    /// <c>#F9F9F9</c> light, <c>#2C2C2C</c> dark, Window in high contrast. Painted only where the system material is not shown.
    /// </summary>
    public static readonly ColorToken Background = ColorToken.Define(Color.Rgb(0xF9, 0xF9, 0xF9), Color.Rgb(0x2C, 0x2C, 0x2C), HighContrastRole.Window);

    /// <summary>
    /// What shows behind a flyout and a drop-down's list, each system's material for that kind of surface. Windows:
    /// acrylic (Source: <c>FlyoutPresenter_themeresources.xaml</c> and <c>ComboBox_themeresources.xaml</c>,
    /// <c>AcrylicInAppFillColorDefaultBrush</c>). macOS: regular Liquid Glass (Source: Apple's Human Interface
    /// Guidelines, "Materials": "use the regular variant ... when components have a significant amount of text, such as
    /// alerts, sidebars, or popovers"; "Adopting Liquid Glass": popovers adopt it). iOS: regular Liquid Glass, as UIKit's
    /// popovers and menus have it (Source: "Adopting Liquid Glass": popovers and menus adopt it). Linux: the
    /// compositor's blur.
    /// </summary>
    public static readonly Backdrop FlyoutBackdrop = new()
    {
        Windows = WindowsBackdrop.Acrylic,
        MacOS = MacBackdrop.Glass(MacGlassStyle.Regular),
        Linux = LinuxBackdrop.Blur,
        IOS = IOSBackdrop.Glass(IOSGlassStyle.Regular),
    };

    /// <summary>
    /// What shows behind a menu, each system's material for menus. Windows: acrylic (Source:
    /// <c>MenuFlyout_themeresources.xaml</c>, <c>MenuFlyoutSystemBackdrop</c>, a <c>DesktopAcrylicBackdrop</c>, with the
    /// <c>AcrylicBackgroundFillColorDefaultBrush</c> tint). macOS: regular Liquid Glass (Source: "Adopting Liquid Glass",
    /// "Menus and toolbars": menus "adopt Liquid Glass"). iOS: regular Liquid Glass, as UIKit's context and pop-up
    /// menus have it (the same source). Linux: the compositor's blur.
    /// </summary>
    public static readonly Backdrop MenuBackdrop = new()
    {
        Windows = WindowsBackdrop.Acrylic,
        MacOS = MacBackdrop.Glass(MacGlassStyle.Regular),
        Linux = LinuxBackdrop.Blur,
        IOS = IOSBackdrop.Glass(IOSGlassStyle.Regular),
    };

    /// <summary><c>FlyoutBorderThemeBrush</c>: <c>SurfaceStrokeColorFlyout</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Border = ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorFlyout, HighContrastRole.WindowText);

    /// <summary>The flyout's text: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>
    /// The presenter: the fallback fill inside a 1 px border, radius 8 (<c>OverlayCornerRadius</c>), depth 32. WinUI's
    /// high-contrast border is 2 px; here it is 1 px in every theme, since a style cannot change a width by theme.
    /// </summary>
    public static Style Presenter => s_presenter ??= Freeze(new Style()
        .Background(Background)
        .Border(1, Border)
        .Foreground(Foreground)
        .BackgroundInsideBorder()
        .CornerRadius(FluentMetrics.OverlayCornerRadius)
        .Elevation(FluentElevation.Flyout));

    internal static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }

    /// <summary>
    /// A flyout's entrance and exit, WinUI's <c>PopupThemeTransition</c>: enters from 50 px towards its target
    /// (<c>FlyoutBase::g_entranceThemeOffset</c>) to rest, timed by Windows' <c>TAS_SHOWPOPUP</c> storyboard
    /// (<see cref="PopupMotion.ShowPopupSlide"/>, <see cref="PopupMotion.ShowPopupFade"/>), and fades out on close
    /// over 83 ms, linear (<see cref="PopupMotion.HidePopupFade"/>). The surface clips the slide, so the content
    /// appears to come out from under its edge.
    /// </summary>
    internal static T EnterFrom<T>(this T node, PopupNode popup, float distance = 50)
        where T : Node =>
        node.EnterTowards(popup, distance, opacity: true)
            .EnterTiming(StyleProperties.Translation, PopupMotion.ShowPopupSlide)
            .EnterTiming(StyleProperties.Opacity, PopupMotion.ShowPopupFade, PopupMotion.ShowPopupFadeDelay)
            .Exit(static s => s.Opacity(0))
            .ExitTiming(StyleProperties.Opacity, PopupMotion.HidePopupFade);

    /// <summary>
    /// A menu's entrance and exit, WinUI's <c>MenuPopupThemeTransition</c>: enters with a slide over 250 ms, fast out
    /// slow in (<see cref="PopupMotion.MenuOpen"/>), without an opening fade, and fades out on close over 83 ms, linear
    /// (<see cref="PopupMotion.MenuCloseFade"/>). WinUI slides by half the menu's height (two thirds for a submenu)
    /// under a clip that keeps it inside its final bounds; here the surface is the clip and the distance is
    /// <paramref name="distance"/>.
    /// </summary>
    internal static T EnterMenuFrom<T>(this T node, PopupNode popup, float distance = 50)
        where T : Node =>
        node.EnterTowards(popup, distance, opacity: false)
            .EnterTiming(StyleProperties.Translation, PopupMotion.MenuOpen)
            .Exit(static s => s.Opacity(0))
            .ExitTiming(StyleProperties.Opacity, PopupMotion.MenuCloseFade);

    private static T EnterTowards<T>(this T node, PopupNode popup, float distance, bool opacity)
        where T : Node
    {
        PopupDirection direction = popup.OpeningDirection;
        float dx = 0, dy = 0;
        switch (direction)
        {
            case PopupDirection.Above:
                dy = distance;
                break;
            case PopupDirection.Below:
                dy = -distance;
                break;
            case PopupDirection.Start:
                dx = popup.AnchorIsRightToLeft ? -distance : distance;
                break;
            default:
                dx = popup.AnchorIsRightToLeft ? distance : -distance;
                break;
        }

        return opacity ? node.Enter(s => s.Translate(dx, dy).Opacity(0)) : node.Enter(s => s.Translate(dx, dy));
    }
}

/// <summary>
/// The timings of WinUI's popup transitions. Those WinUI takes from Windows' animation data (its <c>ThemeGenerator</c>
/// reads <c>GetThemeAnimationTransform</c> for a storyboard of <c>vsanimation.h</c>) are Windows 11's values of those
/// storyboards; the rest are constants in WinUI's sources.
/// </summary>
internal static class PopupMotion
{
    /// <summary>Source: Windows' timing function 4, the decelerating curve of its popup and list storyboards: <c>cubic-bezier(0.1, 0.9, 0.2, 1)</c>.</summary>
    internal static readonly Easing Decelerate = Easing.CubicBezier(0.1f, 0.9f, 0.2f, 1);

    /// <summary>Source: <c>TAS_SHOWPOPUP</c>, its translation: 367 ms, <see cref="Decelerate"/>.</summary>
    internal static readonly Motion ShowPopupSlide = Motion.Milliseconds(367, Decelerate);

    /// <summary>Source: <c>TAS_SHOWPOPUP</c>, its opacity: 0 to 1 over 83 ms after 83 ms, linear.</summary>
    internal static readonly Motion ShowPopupFade = Motion.Milliseconds(83);

    /// <summary>Source: <c>TAS_SHOWPOPUP</c>, the start of its opacity transform: 83 ms.</summary>
    internal static readonly TimeSpan ShowPopupFadeDelay = TimeSpan.FromMilliseconds(83);

    /// <summary>Source: <c>TAS_FADEIN</c> (<c>FadeInThemeAnimation</c>, a tooltip's opening): 167 ms, linear.</summary>
    internal static readonly Motion FadeIn = Motion.Milliseconds(167);

    /// <summary>
    /// Source: <c>MenuPopupThemeTransition</c>'s slide, <c>s_OpenDuration</c> 250 ms, <c>cubic-bezier(0, 0, 0, 1)</c>
    /// (<c>MenuPopupThemeTransition_Partial.h</c>, <c>LayoutTransition_partial.cpp</c>).
    /// </summary>
    internal static readonly Motion MenuOpen = Motion.Milliseconds(250, Easing.FastOutSlowIn);

    /// <summary>Source: <c>TAS_HIDEPOPUP</c>, opacity to 0 over 83 ms, linear.</summary>
    internal static readonly Motion HidePopupFade = Motion.Milliseconds(83); // Source: TAS_HIDEPOPUP, opacity to 0 over 83 ms, linear.

    /// <summary>Source: <c>MenuPopupThemeTransition</c>, closing opacity fade over 83 ms, linear.</summary>
    internal static readonly Motion MenuCloseFade = Motion.Milliseconds(83); // Source: MenuPopupThemeTransition, closing opacity fade over 83 ms, linear.

    /// <summary>Source: <c>TAS_FADEOUT</c> (<c>FadeOutThemeAnimation</c>, a tooltip's closing): 167 ms, linear.</summary>
    internal static readonly Motion FadeOut = Motion.Milliseconds(167); // Source: TAS_FADEOUT (FadeOutThemeAnimation, a tooltip's closing): 167 ms, linear.
}
