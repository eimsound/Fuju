using Fuju.Platform;

namespace Fuju;

/// <summary>
/// What shows behind a window's content, or behind a popup's content shape: the solid colour, nothing (transparent), or
/// a material of a particular system, stated for each system in that system's own vocabulary.
/// </summary>
/// <remarks>
/// <para>
/// Each system's materials have their own names and their own situations, and do not correspond one to one, so an
/// application states, per system, which of that system's materials it wants: <see cref="Windows"/>,
/// <see cref="MacOS"/>, <see cref="Linux"/>, <see cref="IOS"/>. A system for which nothing is stated shows the solid
/// colour; so does Android, which has no part here (its platform reports <see cref="MaterialSupport.None"/>). Only
/// <see cref="Solid"/> and <see cref="Transparent"/> mean the same everywhere. The descriptions are plain data in the
/// core; only the named system's platform acts on its part, so one application source states them all without
/// conditional compilation:
/// </para>
/// <code>
/// Backdrop = new Backdrop
/// {
///     Windows = WindowsBackdrop.Mica,
///     MacOS = MacBackdrop.VisualEffect(MacVisualEffectMaterial.WindowBackground),
///     Linux = LinuxBackdrop.Blur,
///     IOS = IOSBackdrop.Blur(IOSBlurStyle.SystemMaterial),
/// }
/// </code>
/// </remarks>
public readonly struct Backdrop : IEquatable<Backdrop>
{
    private readonly bool _transparent;

    private Backdrop(bool transparent) => _transparent = transparent;

    /// <summary>The solid colour on every system: the window's background, or for a popup its content's own background.</summary>
    public static Backdrop Solid => default;

    /// <summary>
    /// Nothing, on every system: the surface is transparent and what is behind the window shows through where the
    /// content does not paint. Meaningful for windows; a popup's content paints its own background.
    /// </summary>
    public static Backdrop Transparent => new(true);

    /// <summary>Whether this is <see cref="Transparent"/>.</summary>
    public bool IsTransparent => _transparent;

    /// <summary>Whether no system has a material stated and it is not transparent: the solid colour everywhere.</summary>
    public bool IsSolid => !_transparent && Windows.Material == WindowsMaterial.None && MacOS.Kind == MacBackdropKind.None && Linux == LinuxBackdrop.None &&
        IOS.Kind == IOSBackdropKind.None;

    /// <summary>The material on Windows; none (the solid colour) by default.</summary>
    public WindowsBackdrop Windows { get; init; }

    /// <summary>The material on macOS; none (the solid colour) by default.</summary>
    public MacBackdrop MacOS { get; init; }

    /// <summary>The material on Linux; none (the solid colour) by default.</summary>
    public LinuxBackdrop Linux { get; init; }

    /// <summary>The material on iOS and iPadOS; none (the solid colour) by default.</summary>
    public IOSBackdrop IOS { get; init; }

    /// <inheritdoc/>
    public bool Equals(Backdrop other) => _transparent == other._transparent && Windows == other.Windows && MacOS == other.MacOS && Linux == other.Linux &&
        IOS == other.IOS;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Backdrop other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_transparent, Windows, MacOS, (int)Linux, IOS);

    /// <summary>Whether two backdrops are equal.</summary>
    public static bool operator ==(Backdrop left, Backdrop right) => left.Equals(right);

    /// <summary>Whether two backdrops differ.</summary>
    public static bool operator !=(Backdrop left, Backdrop right) => !left.Equals(right);
}

/// <summary>Windows' system backdrop materials (Windows 11), by Microsoft's names.</summary>
public enum WindowsMaterial : byte
{
    /// <summary>None: the solid colour.</summary>
    None,

    /// <summary>
    /// Mica: an opaque material tinted by the desktop wallpaper, for the base layer of long-lived windows
    /// (<c>DWMSBT_MAINWINDOW</c>; <c>MicaBackdrop</c> in WinUI). Behind a popup it is not offered: the popup gets the solid colour.
    /// </summary>
    Mica,

    /// <summary>
    /// Mica Alt: the more strongly tinted variant, for windows with tabs in the title bar (<c>DWMSBT_TABBEDWINDOW</c>;
    /// <c>MicaKind.BaseAlt</c>). Not offered behind a popup.
    /// </summary>
    MicaAlt,

    /// <summary>
    /// Acrylic: the translucent, blurred material of transient, light-dismiss surfaces (flyouts, menus) and of
    /// windows that are not the main one (<c>DWMSBT_TRANSIENTWINDOW</c> for a window; behind a popup, WinUI's acrylic
    /// recipe with <see cref="WindowsBackdrop.AcrylicTint"/>).
    /// </summary>
    Acrylic,
}

/// <summary>A material on Windows, in Microsoft's vocabulary: which material and, for acrylic, its tint.</summary>
public readonly struct WindowsBackdrop : IEquatable<WindowsBackdrop>
{
    /// <summary>Mica (see <see cref="WindowsMaterial.Mica"/>).</summary>
    public static WindowsBackdrop Mica => new() { Material = WindowsMaterial.Mica };

    /// <summary>Mica Alt (see <see cref="WindowsMaterial.MicaAlt"/>).</summary>
    public static WindowsBackdrop MicaAlt => new() { Material = WindowsMaterial.MicaAlt };

    /// <summary>Acrylic with the tint of the theme in effect (see <see cref="WindowsMaterial.Acrylic"/>).</summary>
    public static WindowsBackdrop Acrylic => new() { Material = WindowsMaterial.Acrylic };

    /// <summary>The material.</summary>
    public WindowsMaterial Material { get; init; }

    /// <summary>
    /// For acrylic behind a popup, the tint (<c>AcrylicBrush.TintColor</c>, <c>TintOpacity</c>,
    /// <c>TintLuminosityOpacity</c>); <see langword="null"/>, the default, for Fluent's
    /// <c>AcrylicInAppFillColorDefaultBrush</c> in the theme in effect. A window's acrylic is the system's
    /// (<c>DWMSBT_TRANSIENTWINDOW</c> takes no tint).
    /// </summary>
    public MaterialTint? AcrylicTint { get; init; }

    /// <inheritdoc/>
    public bool Equals(WindowsBackdrop other) => Material == other.Material && Nullable.Equals(AcrylicTint, other.AcrylicTint);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is WindowsBackdrop other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Material, AcrylicTint);

    /// <summary>Whether two backdrops are equal.</summary>
    public static bool operator ==(WindowsBackdrop left, WindowsBackdrop right) => left.Equals(right);

    /// <summary>Whether two backdrops differ.</summary>
    public static bool operator !=(WindowsBackdrop left, WindowsBackdrop right) => !left.Equals(right);
}

/// <summary>Which kind of macOS material a <see cref="MacBackdrop"/> is.</summary>
public enum MacBackdropKind : byte
{
    /// <summary>None: the solid colour.</summary>
    None,

    /// <summary>An <c>NSVisualEffectView</c> with a vibrancy material.</summary>
    VisualEffect,

    /// <summary>Liquid Glass: an <c>NSGlassEffectView</c> (macOS 26 and later).</summary>
    Glass,
}

/// <summary>
/// <c>NSVisualEffectMaterial</c>: AppKit's semantic vibrancy materials, by Apple's names and values (macOS 27 SDK,
/// <c>NSVisualEffectView.h</c>; the deprecated appearance-based ones are left out). Apple asks that a material be
/// chosen by its intended use, not by the colour it seems to give.
/// </summary>
public enum MacVisualEffectMaterial : byte
{
    /// <summary>The material used by window title bars.</summary>
    Titlebar = 3,

    /// <summary>The material used in some table views, menus, etc., to indicate selection.</summary>
    Selection = 4,

    /// <summary>The material used by menus.</summary>
    Menu = 5,

    /// <summary>The material used in the background of <c>NSPopover</c> windows.</summary>
    Popover = 6,

    /// <summary>The material used in the background of window sidebars.</summary>
    Sidebar = 7,

    /// <summary>The material used in various in-line header or footer views (e.g., by <c>NSTableView</c>).</summary>
    HeaderView = 10,

    /// <summary>The material used as the background of sheet windows.</summary>
    Sheet = 11,

    /// <summary>The material used by opaque window backgrounds.</summary>
    WindowBackground = 12,

    /// <summary>The material used as the background of heads-up display (HUD) windows.</summary>
    HUDWindow = 13,

    /// <summary>The material used as the background of full-screen modal UI.</summary>
    FullScreenUI = 15,

    /// <summary>The material used as the background of tool tips.</summary>
    ToolTip = 17,

    /// <summary>The material used as the opaque background of content (e.g., by <c>NSScrollView</c>, <c>NSTableView</c>).</summary>
    ContentBackground = 18,

    /// <summary>The material used under window backgrounds.</summary>
    UnderWindowBackground = 21,

    /// <summary>The material used as the background behind document pages.</summary>
    UnderPageBackground = 22,
}

/// <summary><c>NSVisualEffectBlendingMode</c>.</summary>
public enum MacBlendingMode : byte
{
    /// <summary>Blend with the area behind the window (such as the Desktop or other windows); what sheets and popovers use.</summary>
    BehindWindow,

    /// <summary>Blend with the area behind the view in the window; what toolbars use.</summary>
    WithinWindow,
}

/// <summary><c>NSVisualEffectState</c>.</summary>
public enum MacVisualEffectState : byte
{
    /// <summary>Use the active look only when the containing window is active.</summary>
    FollowsWindowActiveState,

    /// <summary>Use the active look always.</summary>
    Active,

    /// <summary>Use the inactive look always.</summary>
    Inactive,
}

/// <summary><c>NSGlassEffectViewStyle</c>.</summary>
public enum MacGlassStyle : byte
{
    /// <summary>Standard glass: blurs and adjusts the luminosity of what is behind; for components with text (alerts, sidebars, popovers).</summary>
    Regular,

    /// <summary>Clear glass: highly translucent; only for components over visually rich backgrounds (photos, video).</summary>
    Clear,
}

/// <summary>A material on macOS, in AppKit's vocabulary: a vibrancy material or Liquid Glass, with its options.</summary>
public readonly struct MacBackdrop : IEquatable<MacBackdrop>
{
    /// <summary>
    /// An <c>NSVisualEffectView</c> with <paramref name="material"/>, <paramref name="blending"/> (behind the window by
    /// default, as sheets and popovers blend) and <paramref name="state"/>.
    /// </summary>
    public static MacBackdrop VisualEffect(MacVisualEffectMaterial material, MacBlendingMode blending = MacBlendingMode.BehindWindow,
        MacVisualEffectState state = MacVisualEffectState.FollowsWindowActiveState) =>
        new() { Kind = MacBackdropKind.VisualEffect, Material = material, Blending = blending, State = state };

    /// <summary>
    /// Liquid Glass, an <c>NSGlassEffectView</c> of <paramref name="style"/>, optionally tinted towards
    /// <paramref name="tint"/> (<c>tintColor</c>). The glass's corner radius is the shape's.
    /// </summary>
    public static MacBackdrop Glass(MacGlassStyle style = MacGlassStyle.Regular, Color? tint = null) =>
        new() { Kind = MacBackdropKind.Glass, GlassStyle = style, GlassTint = tint };

    /// <summary>Which kind of material, or none.</summary>
    public MacBackdropKind Kind { get; init; }

    /// <summary>For <see cref="MacBackdropKind.VisualEffect"/>, the material.</summary>
    public MacVisualEffectMaterial Material { get; init; }

    /// <summary>For <see cref="MacBackdropKind.VisualEffect"/>, the blending mode.</summary>
    public MacBlendingMode Blending { get; init; }

    /// <summary>For <see cref="MacBackdropKind.VisualEffect"/>, the state. A popup never becomes key; it uses the active look whatever this says.</summary>
    public MacVisualEffectState State { get; init; }

    /// <summary>For <see cref="MacBackdropKind.Glass"/>, the style.</summary>
    public MacGlassStyle GlassStyle { get; init; }

    /// <summary>For <see cref="MacBackdropKind.Glass"/>, the colour the glass is tinted towards, if any.</summary>
    public Color? GlassTint { get; init; }

    /// <inheritdoc/>
    public bool Equals(MacBackdrop other) =>
        Kind == other.Kind && Material == other.Material && Blending == other.Blending && State == other.State &&
        GlassStyle == other.GlassStyle && Nullable.Equals(GlassTint, other.GlassTint);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MacBackdrop other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, (int)Material, (int)Blending, (int)State, (int)GlassStyle, GlassTint);

    /// <summary>Whether two backdrops are equal.</summary>
    public static bool operator ==(MacBackdrop left, MacBackdrop right) => left.Equals(right);

    /// <summary>Whether two backdrops differ.</summary>
    public static bool operator !=(MacBackdrop left, MacBackdrop right) => !left.Equals(right);
}

/// <summary>
/// A material on Linux, in the compositors' vocabulary: the background effect of <c>ext-background-effect-v1</c>
/// (Wayland) or KWin's blur behind a window (<c>_KDE_NET_WM_BLUR_BEHIND_REGION</c>, X11). Neither has a tint; Fuju paints
/// the acrylic tint over the blur.
/// </summary>
public enum LinuxBackdrop : byte
{
    /// <summary>None: the solid colour.</summary>
    None,

    /// <summary>The compositor's blur of what is behind (<c>ext_background_effect_manager_v1.capability.blur</c>), where it offers one.</summary>
    Blur,
}

/// <summary>Which kind of iOS material an <see cref="IOSBackdrop"/> is.</summary>
public enum IOSBackdropKind : byte
{
    /// <summary>None: the solid colour.</summary>
    None,

    /// <summary>A <c>UIVisualEffectView</c> with a <c>UIBlurEffect</c> of a system material.</summary>
    Blur,

    /// <summary>Liquid Glass: a <c>UIVisualEffectView</c> with a <c>UIGlassEffect</c>, where the system has it.</summary>
    Glass,
}

/// <summary>
/// <c>UIBlurEffectStyle</c>'s system materials, by Apple's names and values (iOS 27 SDK, <c>UIBlurEffect.h</c>): the
/// styles that adapt to light and dark, from the thinnest to the thickest. The traditional styles and the always-light
/// and always-dark variants are left out: the material takes the content's theme.
/// </summary>
public enum IOSBlurStyle : byte
{
    /// <summary><c>UIBlurEffectStyleSystemUltraThinMaterial</c>: the most translucent.</summary>
    SystemUltraThinMaterial = 6,

    /// <summary><c>UIBlurEffectStyleSystemThinMaterial</c>.</summary>
    SystemThinMaterial = 7,

    /// <summary><c>UIBlurEffectStyleSystemMaterial</c>.</summary>
    SystemMaterial = 8,

    /// <summary><c>UIBlurEffectStyleSystemThickMaterial</c>.</summary>
    SystemThickMaterial = 9,

    /// <summary><c>UIBlurEffectStyleSystemChromeMaterial</c>: the thickest.</summary>
    SystemChromeMaterial = 10,
}

/// <summary><c>UIGlassEffectStyle</c>.</summary>
public enum IOSGlassStyle : byte
{
    /// <summary>Standard glass (<c>UIGlassEffectStyleRegular</c>): for surfaces with text, such as menus and popovers.</summary>
    Regular,

    /// <summary>Clear glass (<c>UIGlassEffectStyleClear</c>): highly translucent; only over visually rich backgrounds (photos, video).</summary>
    Clear,
}

/// <summary>A material on iOS and iPadOS, in UIKit's vocabulary: a blur of a system material or Liquid Glass, with its options.</summary>
/// <remarks>
/// It shows behind a popup. The application's window fills the screen with nothing of the system's behind it, so a
/// window's backdrop shows the solid colour there. Liquid Glass shows where the system has <c>UIGlassEffect</c>, which
/// the platform looks for when it runs; elsewhere the popup shows its solid colour.
/// </remarks>
public readonly struct IOSBackdrop : IEquatable<IOSBackdrop>
{
    /// <summary>A <c>UIBlurEffect</c> of <paramref name="style"/>.</summary>
    public static IOSBackdrop Blur(IOSBlurStyle style) => new() { Kind = IOSBackdropKind.Blur, BlurStyle = style };

    /// <summary>
    /// Liquid Glass, a <c>UIGlassEffect</c> of <paramref name="style"/>, optionally tinted towards
    /// <paramref name="tint"/> (<c>tintColor</c>). The glass takes the shape's corner radii.
    /// </summary>
    public static IOSBackdrop Glass(IOSGlassStyle style = IOSGlassStyle.Regular, Color? tint = null) =>
        new() { Kind = IOSBackdropKind.Glass, GlassStyle = style, GlassTint = tint };

    /// <summary>Which kind of material, or none.</summary>
    public IOSBackdropKind Kind { get; init; }

    /// <summary>For <see cref="IOSBackdropKind.Blur"/>, the style.</summary>
    public IOSBlurStyle BlurStyle { get; init; }

    /// <summary>For <see cref="IOSBackdropKind.Glass"/>, the style.</summary>
    public IOSGlassStyle GlassStyle { get; init; }

    /// <summary>For <see cref="IOSBackdropKind.Glass"/>, the colour the glass is tinted towards, if any.</summary>
    public Color? GlassTint { get; init; }

    /// <inheritdoc/>
    public bool Equals(IOSBackdrop other) =>
        Kind == other.Kind && BlurStyle == other.BlurStyle && GlassStyle == other.GlassStyle && Nullable.Equals(GlassTint, other.GlassTint);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is IOSBackdrop other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine((int)Kind, (int)BlurStyle, (int)GlassStyle, GlassTint);

    /// <summary>Whether two backdrops are equal.</summary>
    public static bool operator ==(IOSBackdrop left, IOSBackdrop right) => left.Equals(right);

    /// <summary>Whether two backdrops differ.</summary>
    public static bool operator !=(IOSBackdrop left, IOSBackdrop right) => !left.Equals(right);
}

/// <summary>
/// The tint of Fluent's acrylic recipe (WinUI's <c>AcrylicBrush</c>: a luminosity blend with the tint colour at
/// <see cref="LuminosityOpacity"/>, then a colour blend with the tint colour at <see cref="TintOpacity"/>), which a
/// platform that composes the material itself applies over the blurred backdrop, and which the core paints over a bare
/// blur.
/// </summary>
public readonly struct MaterialTint : IEquatable<MaterialTint>
{
    /// <summary>Creates a tint.</summary>
    /// <param name="TintColor">The tint colour; its alpha is ignored.</param>
    /// <param name="TintOpacity">The opacity of the colour blend, from 0 to 1.</param>
    /// <param name="LuminosityOpacity">The opacity of the luminosity blend, from 0 to 1.</param>
    public MaterialTint(Color TintColor, float TintOpacity, float LuminosityOpacity)
    {
        this.TintColor = TintColor;
        this.TintOpacity = TintOpacity;
        this.LuminosityOpacity = LuminosityOpacity;
    }

    /// <summary>The tint colour; its alpha is ignored.</summary>
    public Color TintColor { get; init; }

    /// <summary>The opacity of the colour blend, from 0 to 1 (<c>TintOpacity</c>).</summary>
    public float TintOpacity { get; init; }

    /// <summary>The opacity of the luminosity blend, from 0 to 1 (<c>TintLuminosityOpacity</c>).</summary>
    public float LuminosityOpacity { get; init; }

    /// <inheritdoc/>
    public bool Equals(MaterialTint other) => TintColor == other.TintColor && TintOpacity.Equals(other.TintOpacity) && LuminosityOpacity.Equals(other.LuminosityOpacity);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MaterialTint other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(TintColor, TintOpacity, LuminosityOpacity);

    /// <summary>Whether two tints are equal.</summary>
    public static bool operator ==(MaterialTint left, MaterialTint right) => left.Equals(right);

    /// <summary>Whether two tints differ.</summary>
    public static bool operator !=(MaterialTint left, MaterialTint right) => !left.Equals(right);
}
