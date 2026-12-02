using Fuju.Platform;
using Fuju.Theming;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The user's appearance settings on Windows, for <see cref="IPlatform.Appearance"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Dark:</b> the <c>AppsUseLightTheme</c> value of
/// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize</c> is zero ("Choose your app mode: Dark");
/// light when it is missing.
/// </para>
/// <para>
/// <b>Accent:</b> entry 3 of <c>AccentPalette</c> under <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent</c>,
/// which is the colour <c>UISettings.GetColorValue(UIColorType.Accent)</c> returns and WinUI uses as
/// <c>SystemAccentColor</c>. The desktop window manager's colorization colour (<c>DwmGetColorizationColor</c>) is only
/// the fallback where there is no palette: on Windows 11 it is the title-bar shade, which is not the accent.
/// The whole palette is reported too (<see cref="SystemAppearance.AccentPalette"/>): the theme draws with Windows' own
/// shades, as WinUI does through <c>UISettings</c>, instead of deriving them.
/// </para>
/// <para>
/// <b>High contrast:</b> <c>SPI_GETHIGHCONTRAST</c> with <c>HCF_HIGHCONTRASTON</c>; the palette is then the system
/// colours (<c>GetSysColor</c>) the contrast theme defines. <b>Reduced motion:</b> <c>SPI_GETCLIENTAREAANIMATION</c>
/// off ("Animation effects" in Settings, Accessibility, Visual effects).
/// </para>
/// <para>
/// <b>Changes</b> are broadcast to top-level windows (a message-only window never sees them) as
/// <c>WM_SETTINGCHANGE</c> (app mode and accent: <c>ImmersiveColorSet</c>; contrast and animation: their
/// <c>SPI_SET*</c> actions), <c>WM_SYSCOLORCHANGE</c>, <c>WM_THEMECHANGED</c> and <c>WM_DWMCOLORIZATIONCOLORCHANGED</c>.
/// Every <see cref="Win32Window"/> passes them to <see cref="WindowsPlatform"/>, which reads the settings again and
/// reports only an actual change, once, however many windows received the broadcast.
/// </para>
/// <para>
/// <b>Text size</b> (<see cref="SystemAppearance.TextScale"/>): <c>UISettings.TextScaleFactor</c>, whose change no
/// broadcast announces; its own event re-reads the settings. See <see cref="Win32TextScale"/>.
/// </para>
/// </remarks>
internal static unsafe class Win32Appearance
{
    /// <summary>
    /// Whether the taskbar and the rest of the system's own surfaces are dark: the <c>SystemUsesLightTheme</c> value (the
    /// Windows mode chosen in Settings), which can differ from the app mode.
    /// </summary>
    internal static bool IsTaskbarDark() => Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER,
        "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize\0", "SystemUsesLightTheme\0", out uint light) && light == 0;

    /// <summary>Reads the current settings, leaving scroll bars auto-hiding until a scroll bar asks.</summary>
    internal static SystemAppearance Read() => ReadWithScrollBars(null);

    /// <summary>
    /// Reads the current settings, reading the scroll-bar setting only when <paramref name="scrollBarsAlwaysShown"/> is
    /// given (by <see cref="IPlatformScrollBarWatch.WatchScrollBars"/>, once something shows a scroll bar).
    /// </summary>
    internal static SystemAppearance ReadWithScrollBars(Func<bool>? scrollBarsAlwaysShown)
    {
        bool dark = Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER,
            "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize\0", "AppsUseLightTheme\0", out uint light) && light == 0;

        Color? accent = ReadAccent(out AccentPalette? palette);

        HIGHCONTRASTW contrast = new() { Size = (uint)sizeof(HIGHCONTRASTW) };
        bool highContrast = User32.SystemParametersInfoW(User32.SPI_GETHIGHCONTRAST, contrast.Size, &contrast, 0) != 0 &&
                            (contrast.Flags & User32.HCF_HIGHCONTRASTON) != 0;

        int animation = 1;
        bool reducesMotion = User32.SystemParametersInfoW(User32.SPI_GETCLIENTAREAANIMATION, 0, &animation, 0) != 0 && animation == 0;

        return Win32Settings.Read(new SystemAppearance(dark, highContrast, reducesMotion, accent, highContrast ? ReadHighContrastColors() : null)
        {
            AccentPalette = palette,
            ScrollBars = scrollBarsAlwaysShown?.Invoke() == true ? ScrollBarMode.AlwaysShown : ScrollBarMode.AutoHide,
            ReducesTransparency = !Win32Window.TransparencyEffectsOn(),
            TextScale = Win32TextScale.Read(),
        });
    }

    /// <summary>
    /// The accent: the shell's accent palette's base entry, else the colorization colour, else none; and the whole
    /// palette when the shell has one.
    /// </summary>
    internal static Color? ReadAccent(out AccentPalette? shades)
    {
        Span<byte> palette = stackalloc byte[32];
        int read = Advapi32.TryReadBinary(Advapi32.HKEY_CURRENT_USER,
            "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Accent\0", "AccentPalette\0", palette);
        shades = read >= 28 ? FromPalette(palette) : null;
        if (read >= 16)
            return FromPaletteEntry(palette, 3);

        uint colorization;
        int opaque;
        return Dwmapi.DwmGetColorizationColor(&colorization, &opaque) >= 0 ? FromArgb(colorization) : null;
    }

    /// <summary>
    /// An entry of <c>AccentPalette</c>: eight four-byte entries (red, green, blue, unused), from the lightest shade
    /// (Light3) to the darkest (Dark3), the accent itself at index 3.
    /// </summary>
    internal static Color FromPaletteEntry(ReadOnlySpan<byte> palette, int index) =>
        Color.Rgb(palette[index * 4], palette[index * 4 + 1], palette[index * 4 + 2]);

    /// <summary>
    /// The palette's first seven entries as the theme's shades: Light3, Light2, Light1, the accent, Dark1, Dark2, Dark3
    /// (the same as <c>UISettings.GetColorValue</c>'s <c>AccentLight3</c> to <c>AccentDark3</c>). The eighth entry
    /// is another hue, not a shade, and is not used.
    /// </summary>
    internal static AccentPalette FromPalette(ReadOnlySpan<byte> palette) => new(
        Accent: FromPaletteEntry(palette, 3),
        Light1: FromPaletteEntry(palette, 2),
        Light2: FromPaletteEntry(palette, 1),
        Light3: FromPaletteEntry(palette, 0),
        Dark1: FromPaletteEntry(palette, 4),
        Dark2: FromPaletteEntry(palette, 5),
        Dark3: FromPaletteEntry(palette, 6));

    /// <summary>
    /// "Always show scrollbars" (Settings, Accessibility, Visual effects): <c>DynamicScrollbars</c> under
    /// <c>HKCU\Control Panel\Accessibility</c>, zero when it is on, missing or non-zero (auto-hiding) by default, as
    /// WinUI reads it (<c>DXamlCore::ShouldUseDynamicScrollbars_CheckRegistryKey</c>). WinUI's bars stay over the content
    /// either way, so "on" is <see cref="ScrollBarMode.AlwaysShown"/>. Reached only through
    /// <see cref="IPlatformScrollBarWatch.WatchScrollBars"/>, so applications without scroll bars carry none of it.
    /// </summary>
    internal static bool IsScrollBarsAlwaysShown() =>
        Advapi32.TryReadDword(Advapi32.HKEY_CURRENT_USER, "Control Panel\\Accessibility\0", "DynamicScrollbars\0", out uint dynamic) && dynamic == 0;

    /// <summary>The scroll-bar mode from <see cref="IsScrollBarsAlwaysShown"/>.</summary>
    internal static ScrollBarMode ReadScrollBars() =>
        IsScrollBarsAlwaysShown() ? ScrollBarMode.AlwaysShown : ScrollBarMode.AutoHide;

    /// <summary>The system colours a contrast theme sets, in the roles WinUI's high-contrast resources give them.</summary>
    internal static HighContrastColors ReadHighContrastColors() => new(
        Window: FromColorRef(User32.GetSysColor(User32.COLOR_WINDOW)),
        WindowText: FromColorRef(User32.GetSysColor(User32.COLOR_WINDOWTEXT)),
        ButtonFace: FromColorRef(User32.GetSysColor(User32.COLOR_BTNFACE)),
        ButtonText: FromColorRef(User32.GetSysColor(User32.COLOR_BTNTEXT)),
        Highlight: FromColorRef(User32.GetSysColor(User32.COLOR_HIGHLIGHT)),
        HighlightText: FromColorRef(User32.GetSysColor(User32.COLOR_HIGHLIGHTTEXT)),
        GrayText: FromColorRef(User32.GetSysColor(User32.COLOR_GRAYTEXT)),
        Hotlight: FromColorRef(User32.GetSysColor(User32.COLOR_HOTLIGHT)));

    /// <summary>A <c>COLORREF</c> (<c>0x00BBGGRR</c>) as an opaque colour.</summary>
    internal static Color FromColorRef(uint value) =>
        Color.Rgb((byte)value, (byte)(value >> 8), (byte)(value >> 16));

    /// <summary>A <c>0xAARRGGBB</c> value as an opaque colour: the colorization colour's alpha is a blend amount.</summary>
    internal static Color FromArgb(uint value) =>
        Color.Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
}
