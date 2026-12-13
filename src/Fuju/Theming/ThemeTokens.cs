using Fuju.Animation;

namespace Fuju.Theming;

// The tokens the core draws with itself, whatever design the application's controls follow. A design system's theme
// sets them (theme.With(b => b.Set(ThemeColors.Foreground, ...))); their defaults are the values of Fluent Design 2,
// Fuju's default look, from WinUI's Common_themeresources_any.xaml.

/// <summary>
/// The colours the core draws with itself: text and icons that set no colour, the window behind its content, the focus
/// visual and selected text. A design system's theme sets them; by default they are Fluent's.
/// </summary>
public static class ThemeColors
{
    /// <summary>Text and icons that set no colour: <c>#E4000000</c> light, white dark, WindowText in high contrast.</summary>
    // Source: WinUI's TextFillColorPrimary.
    public static readonly ColorToken Foreground = ColorToken.Define(Color.Argb(0xE4000000), Color.Argb(0xFFFFFFFF), HighContrastRole.WindowText);

    /// <summary>Text of less importance, such as a text field's placeholder: <c>#9E000000</c> light, <c>#C5FFFFFF</c> dark, WindowText in high contrast.</summary>
    // Source: WinUI's TextFillColorSecondary.
    public static readonly ColorToken ForegroundSecondary = ColorToken.Define(Color.Argb(0x9E000000), Color.Argb(0xC5FFFFFF), HighContrastRole.WindowText);

    /// <summary>Text of a disabled control: <c>#5C000000</c> light, <c>#5DFFFFFF</c> dark, GrayText in high contrast.</summary>
    // Source: WinUI's TextFillColorDisabled.
    public static readonly ColorToken ForegroundDisabled = ColorToken.Define(Color.Argb(0x5C000000), Color.Argb(0x5DFFFFFF), HighContrastRole.GrayText);

    /// <summary>
    /// The window behind its content where <see cref="Window.Background"/> sets none and no backdrop shows:
    /// <c>#F3F3F3</c> light, <c>#202020</c> dark, Window in high contrast.
    /// </summary>
    // Source: WinUI's SolidBackgroundFillColorBase.
    public static readonly ColorToken WindowBackground = ColorToken.Define(Color.Argb(0xFFF3F3F3), Color.Argb(0xFF202020), HighContrastRole.Window);

    /// <summary>The outer band of the focus visual (<c>Style.FocusVisual()</c>): <c>#E4000000</c> light, white dark, WindowText in high contrast.</summary>
    // Source: WinUI's FocusStrokeColorOuter.
    public static readonly ColorToken FocusOuter = ColorToken.Define(Color.Argb(0xE4000000), Color.Argb(0xFFFFFFFF), HighContrastRole.WindowText);

    /// <summary>The inner band of the focus visual: <c>#B3FFFFFF</c> light, <c>#B3000000</c> dark, Window in high contrast.</summary>
    // Source: WinUI's FocusStrokeColorInner.
    public static readonly ColorToken FocusInner = ColorToken.Define(Color.Argb(0xB3FFFFFF), Color.Argb(0xB3000000), HighContrastRole.Window);

    /// <summary>The background of selected text: the accent colour, Window in high contrast.</summary>
    // Source: WinUI's AccentFillColorSelectedTextBackground (SystemAccentColor).
    public static readonly ColorToken SelectionBackground = ColorToken.DefineAccent(AccentShade.Accent, AccentShade.Accent, HighContrastRole.Window);

    /// <summary>Selected text: white, WindowText in high contrast.</summary>
    // Source: WinUI's TextOnAccentFillColorSelectedText.
    public static readonly ColorToken SelectionForeground = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFFFFFFFF), HighContrastRole.WindowText);

    /// <summary>A link in text (<c>UI.Hyperlink</c>): a shade of the accent colour, WindowText in high contrast.</summary>
    // Source: WinUI's Hyperlink, AccentTextFillColorPrimary.
    public static readonly ColorToken Link = ColorToken.DefineAccent(AccentShade.Dark2, AccentShade.Light3, HighContrastRole.WindowText);

    /// <summary>A link under the pointer.</summary>
    // Source: WinUI's Hyperlink, AccentTextFillColorSecondary.
    public static readonly ColorToken LinkPointerOver = ColorToken.DefineAccent(AccentShade.Dark3, AccentShade.Light3, HighContrastRole.WindowText);

    /// <summary>A link while pressed.</summary>
    // Source: WinUI's Hyperlink, AccentTextFillColorTertiary.
    public static readonly ColorToken LinkPressed = ColorToken.DefineAccent(AccentShade.Dark1, AccentShade.Light2, HighContrastRole.WindowText);

    /// <summary>A disabled link: <c>#5C000000</c> light, <c>#5DFFFFFF</c> dark, GrayText in high contrast.</summary>
    // Source: WinUI's Hyperlink, AccentTextFillColorDisabled.
    public static readonly ColorToken LinkDisabled = ColorToken.Define(Color.Argb(0x5C000000), Color.Argb(0x5DFFFFFF), HighContrastRole.GrayText);

    /// <summary>The fill of a popup's surface (a flyout, a menu, a tooltip): white light, <c>#2B2B2B</c> dark, Window in high contrast.</summary>
    // Ours: a plain surface a step above the window in either variant.
    public static readonly ColorToken Surface = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFF2B2B2B), HighContrastRole.Window);

    /// <summary>The border of a popup's surface: black at 12% light, white at 20% dark, WindowText in high contrast.</summary>
    // Ours: a hairline that separates the surface from any background.
    public static readonly ColorToken SurfaceBorder = ColorToken.Define(Color.Argb(0x1F000000), Color.Argb(0x33FFFFFF), HighContrastRole.WindowText);

    /// <summary>The fill of an item under the pointer, such as a menu item: black at 6% light, white at 8% dark, Highlight in high contrast.</summary>
    // Ours: a faint wash that keeps the text readable.
    public static readonly ColorToken HoverFill = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x14FFFFFF), HighContrastRole.Highlight);

    /// <summary>The fill of an item while pressed or open: black at 10% light, white at 5% dark, Highlight in high contrast.</summary>
    // Ours: a step from the hover fill, as pressed items usually are.
    public static readonly ColorToken PressedFill = ColorToken.Define(Color.Argb(0x1A000000), Color.Argb(0x0DFFFFFF), HighContrastRole.Highlight);

    /// <summary>Text on <see cref="HoverFill"/> and <see cref="PressedFill"/>: <see cref="Foreground"/>, HighlightText in high contrast.</summary>
    public static readonly ColorToken HoverForeground = ColorToken.DefineAlias(Foreground, HighContrastRole.HighlightText);

    /// <summary>The accent's fill, such as a focused field's border or a selection mark: a shade of the accent colour, Highlight in high contrast.</summary>
    public static readonly ColorToken Accent = ColorToken.DefineAccent(AccentShade.Dark1, AccentShade.Light2, HighContrastRole.Highlight);

    /// <summary>The accent's fill when disabled: <c>#37000000</c> light, <c>#28FFFFFF</c> dark, GrayText in high contrast.</summary>
    // Source: WinUI's AccentFillColorDisabled.
    public static readonly ColorToken AccentDisabled = ColorToken.Define(Color.Argb(0x37000000), Color.Argb(0x28FFFFFF), HighContrastRole.GrayText);

    /// <summary>Text and glyphs on <see cref="Accent"/>: white light, black dark, HighlightText in high contrast.</summary>
    // Source: WinUI's TextOnAccentFillColorPrimary.
    public static readonly ColorToken OnAccent = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFF000000), HighContrastRole.HighlightText);

    /// <summary>Text and glyphs on <see cref="AccentDisabled"/>: white light, <c>#87FFFFFF</c> dark, GrayText in high contrast.</summary>
    // Source: WinUI's TextOnAccentFillColorDisabled.
    public static readonly ColorToken OnAccentDisabled = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0x87FFFFFF), HighContrastRole.GrayText);

    /// <summary>A line that must stand out, such as a column's resize line: <c>#72000000</c> light, <c>#8BFFFFFF</c> dark, Highlight in high contrast.</summary>
    // Source: WinUI's ControlStrongStrokeColorDefault.
    public static readonly ColorToken StrongBorder = ColorToken.Define(Color.Argb(0x72000000), Color.Argb(0x8BFFFFFF), HighContrastRole.Highlight);

    /// <summary>A fill that must stand out on any background, such as a scroll bar's thumb: <c>#72000000</c> light, <c>#8BFFFFFF</c> dark, ButtonText in high contrast.</summary>
    // Source: WinUI's ControlStrongFillColorDefault.
    public static readonly ColorToken StrongFill = ColorToken.Define(Color.Argb(0x72000000), Color.Argb(0x8BFFFFFF), HighContrastRole.ButtonText);

    /// <summary><see cref="StrongFill"/> of a disabled part: <c>#51000000</c> light, <c>#3FFFFFFF</c> dark, GrayText in high contrast.</summary>
    // Source: WinUI's ControlStrongFillColorDisabled.
    public static readonly ColorToken StrongFillDisabled = ColorToken.Define(Color.Argb(0x51000000), Color.Argb(0x3FFFFFFF), HighContrastRole.GrayText);

    /// <summary>What reports an error, such as a field's validation: red, WindowText in high contrast.</summary>
    // Ours: a red that reads on either background.
    public static readonly ColorToken Critical = ColorToken.Define(Color.Argb(0xFFD13438), Color.Argb(0xFFFF6B6B), HighContrastRole.WindowText);

    /// <summary>What warns: amber, WindowText in high contrast.</summary>
    // Ours: an amber that reads on either background.
    public static readonly ColorToken Caution = ColorToken.Define(Color.Argb(0xFFB35900), Color.Argb(0xFFFFB900), HighContrastRole.WindowText);

    /// <summary>What reports success: green, WindowText in high contrast.</summary>
    // Ours: a green that reads on either background.
    public static readonly ColorToken Success = ColorToken.Define(Color.Argb(0xFF107C10), Color.Argb(0xFF6CCB5F), HighContrastRole.WindowText);

    /// <summary>A line between groups, such as a menu separator: black at 12% light, white at 12% dark, WindowText in high contrast.</summary>
    // Ours: as visible as the surface's border.
    public static readonly ColorToken Divider = ColorToken.Define(Color.Argb(0x1F000000), Color.Argb(0x1FFFFFFF), HighContrastRole.WindowText);
}

/// <summary>The shadows the core casts itself. By default they follow the shadow recipe of <see cref="Elevation.ForDepth"/>.</summary>
public static class ThemeElevation
{
    /// <summary>A popup (a flyout, a menu, a tooltip): depth 16, none in high contrast.</summary>
    // Ours: deep enough to lift a popup off any content.
    public static readonly ElevationToken Popup = ElevationToken.Define(Elevation.ForDepth(16, false), Elevation.ForDepth(16, true), default);
}

/// <summary>The lengths the core draws with itself: those of the focus visual. By default they are Fluent's.</summary>
public static class ThemeMetrics
{
    /// <summary>How far outside a node its focus visual starts, 3.</summary>
    // Source: WinUI's FocusVisualMargin="-3".
    public static readonly MetricToken FocusMargin = MetricToken.Define(3);

    /// <summary>The width of the focus visual's outer band, 2.</summary>
    // Source: WinUI's FocusVisualPrimaryThickness.
    public static readonly MetricToken FocusOuterThickness = MetricToken.Define(2);

    /// <summary>The corner radius of controls and the parts the core draws, such as a table's rows, 4.</summary>
    // Source: WinUI's ControlCornerRadius.
    public static readonly MetricToken CornerRadius = MetricToken.Define(4);

    /// <summary>The width of the focus visual's inner band, 1.</summary>
    // Source: WinUI's FocusVisualSecondaryThickness.
    public static readonly MetricToken FocusInnerThickness = MetricToken.Define(1);
}

/// <summary>
/// The text styles that need no design system: that of text that sets none (by default Fluent's, Segoe UI Variable at
/// 14 where the system has it), small text, and code.
/// </summary>
public static class ThemeTextStyles
{
    /// <summary>Text without a style: 14 at the font's own line height, regular, in Segoe UI Variable where the system has it and the interface font elsewhere.</summary>
    // Source: WinUI's TextBlock defaults (ControlContentThemeFontSize 14, ContentControlThemeFontFamily).
    public static readonly TextStyleToken Default = TextStyleToken.Define(DefaultText.Value);

    /// <summary>Small text, such as a column's sort priority: 12 on a 16 line.</summary>
    // Source: Fluent's caption size, 12/16.
    public static readonly TextStyleToken Small = TextStyleToken.Define(DefaultText.Small);

    /// <summary>
    /// Code, and text set in columns, as an editor or a terminal shows it: the system's monospaced family
    /// (<see cref="FontFamily.Monospace"/>), 14 on a 20 line, regular.
    /// </summary>
    // Source: Fluent's body size, 14/20, in the family every system names monospace.
    public static readonly TextStyleToken Code = TextStyleToken.Define(DefaultText.Code);
}

/// <summary>
/// The value of <see cref="ThemeTextStyles.Default"/>, and what a text style resolves to when no token is given; a class
/// of its own so that reading it defines no token.
/// </summary>
internal static class DefaultText
{
    private static readonly FontFamily s_family = new("Segoe UI Variable Text", "Segoe UI Variable", "Segoe UI");

    public static TextStyle Value => new(s_family, 14);

    public static TextStyle Small => new(s_family, 12, 16);

    public static TextStyle Code => new(FontFamily.Monospace, 14, 20);
}

/// <summary>The motion the core uses itself: how a node enters and exits when <c>.Enter</c> and <c>.Exit</c> name none. By default it is Fluent's.</summary>
public static class ThemeMotion
{
    /// <summary>Entering, 250 ms, fast out slow in.</summary>
    // Source: WinUI's ControlNormalAnimationDuration with the FastOutSlowIn curve.
    public static readonly MotionToken Enter = MotionToken.Define(Motion.Milliseconds(250, Easing.FastOutSlowIn));

    /// <summary>A colour or opacity changing with a state, such as a row's fill under the pointer: 83 ms, linear.</summary>
    // Source: WinUI's ControlFasterAnimationDuration.
    public static readonly MotionToken StateChange = MotionToken.Define(Motion.Milliseconds(83));

    /// <summary>Exiting, 167 ms, fast out slow in.</summary>
    // Source: Fluent's motion guidance, a direct exit (ControlFastAnimationDuration).
    public static readonly MotionToken Exit = MotionToken.Define(Motion.Milliseconds(167, Easing.FastOutSlowIn));
}
