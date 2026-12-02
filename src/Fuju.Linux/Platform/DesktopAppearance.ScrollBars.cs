using Fuju.Platform;

namespace Fuju.Linux.Platform;

// The scroll-bar setting, kept apart from the rest of the portal reading. Hooks in DesktopAppearance.cs: the case for
// OverlayScrollingKey in Apply, and ScrollBars in Current. The key is added to no request: ReadAll already asks for
// the whole org.gnome.desktop.interface namespace, and SettingChanged reports it.
internal sealed partial class DesktopAppearance
{
    /// <summary>
    /// GNOME's <c>org.gnome.desktop.interface</c> <c>overlay-scrolling</c> (Settings, Accessibility, "Always Show
    /// Scroll Bars" turns it off), which GTK follows: off, its scrolled windows give their bars space of their own.
    /// </summary>
    internal const string OverlayScrollingKey = "overlay-scrolling";

    // True until the portal says otherwise: desktops without the key (KDE's portal has none) keep auto-hiding bars.
    private bool _gnomeOverlayScrolling = true;

    /// <summary>What the setting means for Fuju's bars: <see cref="ScrollBarMode.AlwaysBeside"/> when overlay scrolling is off.</summary>
    private ScrollBarMode ScrollBars => _gnomeOverlayScrolling ? ScrollBarMode.AutoHide : ScrollBarMode.AlwaysBeside;
}
