using Fuju.Platform;

namespace Fuju;

/// <summary>
/// How the system shows scroll bars: the user's "always show scroll bars" setting, together with where the system
/// puts a bar that stays: over the content or beside it (<see cref="SystemAppearance.ScrollBars"/>).
/// </summary>
/// <remarks>
/// <para>
/// What each platform reports (see <c>Theming/FluentTokens.md</c> for the sources):
/// </para>
/// <list type="bullet">
/// <item><b>Windows</b>: Settings, Accessibility, Visual effects, "Always show scrollbars" (the <c>DynamicScrollbars</c>
/// value under <c>HKCU\Control Panel\Accessibility</c>, which WinUI reads): off is <see cref="AutoHide"/>, on is
/// <see cref="AlwaysShown"/>. WinUI's <c>ScrollViewer</c> keeps its bars over the content either way (its
/// <c>ScrollContentPresenter</c> spans the bars' row and column) and shows them expanded.</item>
/// <item><b>macOS</b>: System Settings, Appearance, "Show scroll bars": AppKit resolves "Automatically based on mouse or
/// trackpad", "When scrolling" and "Always" into <c>NSScroller.preferredScrollerStyle</c>; the overlay style is
/// <see cref="AutoHide"/> and the legacy style, whose bars take space from the content, is <see cref="AlwaysBeside"/>.
/// "Automatically" changes with the pointing devices connected, and the platform reports that change too.</item>
/// <item><b>Linux</b>: GNOME's <c>org.gnome.desktop.interface</c> <c>overlay-scrolling</c> (Settings, Accessibility,
/// "Always Show Scroll Bars"), read through the desktop portal: false is <see cref="AlwaysBeside"/>, as GTK then gives
/// its bars their own space. Desktops that expose no such setting report <see cref="AutoHide"/>.</item>
/// </list>
/// </remarks>
public enum ScrollBarMode : byte
{
    /// <summary>
    /// Over the content: a thin indicator while the content scrolls or the pointer moves over it, fading out after
    /// two seconds, expanding into a full bar under the pointer. The default.
    /// </summary>
    AutoHide,

    /// <summary>Over the content, always shown as the full bar with its track and arrows.</summary>
    AlwaysShown,

    /// <summary>Always shown as the full bar, beside the content: the viewport gives up the bar's space.</summary>
    AlwaysBeside,
}
