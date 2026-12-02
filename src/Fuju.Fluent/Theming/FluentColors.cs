using Fuju.Theming;
using Fuju.Styling;
using Fuju.Controls;
namespace Fuju.Fluent;

/// <summary>
/// The Fluent colour tokens, named after WinUI's resource keys (<c>Common_themeresources_any.xaml</c>), followed by
/// the control-family tokens of buttons, which alias global tokens in light and dark and follow WinUI's
/// high-contrast button brushes there. See <c>FluentTokens.md</c> for the sources.
/// </summary>
/// <remarks>
/// The tokens are defined when the class is first read. Where Fluent names what the core draws, the token is the core's
/// own (<see cref="ThemeColors"/>), so setting either in a theme sets both.
/// </remarks>
public static class FluentColors
{
    /// <summary><c>TextFillColorPrimary</c>: <c>#E4000000</c> light, <c>#FFFFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextFillColorPrimary = ThemeColors.Foreground;

    /// <summary><c>TextFillColorSecondary</c>: <c>#9E000000</c> light, <c>#C5FFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextFillColorSecondary = ThemeColors.ForegroundSecondary;

    /// <summary><c>TextFillColorTertiary</c>: <c>#72000000</c> light, <c>#87FFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextFillColorTertiary = ColorToken.Define(Color.Argb(0x72000000), Color.Argb(0x87FFFFFF), HighContrastRole.WindowText);

    /// <summary><c>TextFillColorDisabled</c>: <c>#5C000000</c> light, <c>#5DFFFFFF</c> dark, GrayText in high contrast.</summary>
    public static readonly ColorToken TextFillColorDisabled = ThemeColors.ForegroundDisabled;

    /// <summary><c>TextFillColorInverse</c>: <c>#FFFFFFFF</c> light, <c>#E4000000</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextFillColorInverse = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xE4000000), HighContrastRole.WindowText);

    /// <summary><c>AccentTextFillColorPrimary</c>: a shade of the accent colour; WindowText in high contrast.</summary>
    public static readonly ColorToken AccentTextFillColorPrimary = ThemeColors.Link;

    /// <summary><c>AccentTextFillColorSecondary</c>: a shade of the accent colour; WindowText in high contrast.</summary>
    public static readonly ColorToken AccentTextFillColorSecondary = ThemeColors.LinkPointerOver;

    /// <summary><c>AccentTextFillColorTertiary</c>: a shade of the accent colour; WindowText in high contrast.</summary>
    public static readonly ColorToken AccentTextFillColorTertiary = ThemeColors.LinkPressed;

    /// <summary><c>AccentTextFillColorDisabled</c>: <c>#5C000000</c> light, <c>#5DFFFFFF</c> dark, GrayText in high contrast.</summary>
    public static readonly ColorToken AccentTextFillColorDisabled = ThemeColors.LinkDisabled;

    /// <summary><c>TextOnAccentFillColorSelectedText</c>: <c>#FFFFFFFF</c> light, <c>#FFFFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextOnAccentFillColorSelectedText = ThemeColors.SelectionForeground;

    /// <summary><c>TextOnAccentFillColorPrimary</c>: <c>#FFFFFFFF</c> light, <c>#FF000000</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextOnAccentFillColorPrimary = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFF000000), HighContrastRole.WindowText);

    /// <summary><c>TextOnAccentFillColorSecondary</c>: <c>#B3FFFFFF</c> light, <c>#80000000</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken TextOnAccentFillColorSecondary = ColorToken.Define(Color.Argb(0xB3FFFFFF), Color.Argb(0x80000000), HighContrastRole.WindowText);

    /// <summary><c>TextOnAccentFillColorDisabled</c>: <c>#FFFFFFFF</c> light, <c>#87FFFFFF</c> dark, GrayText in high contrast.</summary>
    public static readonly ColorToken TextOnAccentFillColorDisabled = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0x87FFFFFF), HighContrastRole.GrayText);

    /// <summary><c>ControlFillColorDefault</c>: <c>#B3FFFFFF</c> light, <c>#0FFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlFillColorDefault = ColorToken.Define(Color.Argb(0xB3FFFFFF), Color.Argb(0x0FFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlFillColorSecondary</c>: <c>#80F9F9F9</c> light, <c>#15FFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlFillColorSecondary = ColorToken.Define(Color.Argb(0x80F9F9F9), Color.Argb(0x15FFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlFillColorTertiary</c>: <c>#4DF9F9F9</c> light, <c>#08FFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlFillColorTertiary = ColorToken.Define(Color.Argb(0x4DF9F9F9), Color.Argb(0x08FFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlFillColorQuarternary</c>: <c>#C2F3F3F3</c> light, <c>#0FFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlFillColorQuarternary = ColorToken.Define(Color.Argb(0xC2F3F3F3), Color.Argb(0x0FFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlFillColorDisabled</c>: <c>#4DF9F9F9</c> light, <c>#0BFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlFillColorDisabled = ColorToken.Define(Color.Argb(0x4DF9F9F9), Color.Argb(0x0BFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlFillColorTransparent</c>: <c>#00FFFFFF</c> light, <c>#00FFFFFF</c> dark, transparent in high contrast.</summary>
    public static readonly ColorToken ControlFillColorTransparent = ColorToken.Define(Color.Argb(0x00FFFFFF), Color.Argb(0x00FFFFFF), HighContrastRole.Transparent);

    /// <summary><c>ControlFillColorInputActive</c>: <c>#FFFFFFFF</c> light, <c>#B31E1E1E</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlFillColorInputActive = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xB31E1E1E), HighContrastRole.ButtonFace);

    /// <summary><c>ControlStrongFillColorDefault</c>: <c>#72000000</c> light, <c>#8BFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlStrongFillColorDefault = ColorToken.Define(Color.Argb(0x72000000), Color.Argb(0x8BFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlStrongFillColorDisabled</c>: <c>#51000000</c> light, <c>#3FFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlStrongFillColorDisabled = ColorToken.Define(Color.Argb(0x51000000), Color.Argb(0x3FFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlSolidFillColorDefault</c>: <c>#FFFFFFFF</c> light, <c>#FF454545</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlSolidFillColorDefault = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFF454545), HighContrastRole.ButtonFace);

    /// <summary><c>SubtleFillColorTransparent</c>: <c>#00FFFFFF</c> light, <c>#00FFFFFF</c> dark, transparent in high contrast.</summary>
    public static readonly ColorToken SubtleFillColorTransparent = ColorToken.Define(Color.Argb(0x00FFFFFF), Color.Argb(0x00FFFFFF), HighContrastRole.Transparent);

    /// <summary><c>SubtleFillColorSecondary</c>: <c>#09000000</c> light, <c>#0FFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken SubtleFillColorSecondary = ColorToken.Define(Color.Argb(0x09000000), Color.Argb(0x0FFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>SubtleFillColorTertiary</c>: <c>#06000000</c> light, <c>#0AFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken SubtleFillColorTertiary = ColorToken.Define(Color.Argb(0x06000000), Color.Argb(0x0AFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>SubtleFillColorDisabled</c>: <c>#00FFFFFF</c> light, <c>#00FFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken SubtleFillColorDisabled = ColorToken.Define(Color.Argb(0x00FFFFFF), Color.Argb(0x00FFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlAltFillColorTransparent</c>: <c>#00FFFFFF</c> light, <c>#00FFFFFF</c> dark, transparent in high contrast.</summary>
    public static readonly ColorToken ControlAltFillColorTransparent = ColorToken.Define(Color.Argb(0x00FFFFFF), Color.Argb(0x00FFFFFF), HighContrastRole.Transparent);

    /// <summary><c>ControlAltFillColorSecondary</c>: <c>#06000000</c> light, <c>#19000000</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlAltFillColorSecondary = ColorToken.Define(Color.Argb(0x06000000), Color.Argb(0x19000000), HighContrastRole.ButtonFace);

    /// <summary><c>ControlAltFillColorTertiary</c>: <c>#0F000000</c> light, <c>#0BFFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlAltFillColorTertiary = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x0BFFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlAltFillColorQuarternary</c>: <c>#18000000</c> light, <c>#12FFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlAltFillColorQuarternary = ColorToken.Define(Color.Argb(0x18000000), Color.Argb(0x12FFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlAltFillColorDisabled</c>: <c>#00FFFFFF</c> light, <c>#00FFFFFF</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlAltFillColorDisabled = ColorToken.Define(Color.Argb(0x00FFFFFF), Color.Argb(0x00FFFFFF), HighContrastRole.ButtonFace);

    /// <summary><c>ControlOnImageFillColorDefault</c>: <c>#C9FFFFFF</c> light, <c>#B31C1C1C</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlOnImageFillColorDefault = ColorToken.Define(Color.Argb(0xC9FFFFFF), Color.Argb(0xB31C1C1C), HighContrastRole.ButtonFace);

    /// <summary><c>ControlOnImageFillColorSecondary</c>: <c>#FFF3F3F3</c> light, <c>#FF1A1A1A</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlOnImageFillColorSecondary = ColorToken.Define(Color.Argb(0xFFF3F3F3), Color.Argb(0xFF1A1A1A), HighContrastRole.ButtonFace);

    /// <summary><c>ControlOnImageFillColorTertiary</c>: <c>#FFEBEBEB</c> light, <c>#FF131313</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlOnImageFillColorTertiary = ColorToken.Define(Color.Argb(0xFFEBEBEB), Color.Argb(0xFF131313), HighContrastRole.ButtonFace);

    /// <summary><c>ControlOnImageFillColorDisabled</c>: <c>#00FFFFFF</c> light, <c>#FF1E1E1E</c> dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ControlOnImageFillColorDisabled = ColorToken.Define(Color.Argb(0x00FFFFFF), Color.Argb(0xFF1E1E1E), HighContrastRole.ButtonFace);

    /// <summary><c>AccentFillColorDefault</c>: a shade of the accent colour; Window in high contrast.</summary>
    public static readonly ColorToken AccentFillColorDefault = ColorToken.DefineAccent(AccentShade.Dark1, AccentShade.Light2, HighContrastRole.Window);

    /// <summary><c>AccentFillColorSecondary</c>: a shade of the accent colour; Window in high contrast.</summary>
    public static readonly ColorToken AccentFillColorSecondary = ColorToken.DefineAccent(AccentShade.Dark1, AccentShade.Light2, HighContrastRole.Window, 0.9f);

    /// <summary><c>AccentFillColorTertiary</c>: a shade of the accent colour; Window in high contrast.</summary>
    public static readonly ColorToken AccentFillColorTertiary = ColorToken.DefineAccent(AccentShade.Dark1, AccentShade.Light2, HighContrastRole.Window, 0.8f);

    /// <summary><c>AccentFillColorDisabled</c>: <c>#37000000</c> light, <c>#28FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken AccentFillColorDisabled = ColorToken.Define(Color.Argb(0x37000000), Color.Argb(0x28FFFFFF), HighContrastRole.Window);

    /// <summary><c>AccentFillColorSelectedTextBackground</c>: a shade of the accent colour; Window in high contrast.</summary>
    public static readonly ColorToken AccentFillColorSelectedTextBackground = ThemeColors.SelectionBackground;

    /// <summary><c>ControlStrokeColorDefault</c>: <c>#0F000000</c> light, <c>#12FFFFFF</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorDefault = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x12FFFFFF), HighContrastRole.ButtonText);

    /// <summary><c>ControlStrokeColorSecondary</c>: <c>#29000000</c> light, <c>#18FFFFFF</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorSecondary = ColorToken.Define(Color.Argb(0x29000000), Color.Argb(0x18FFFFFF), HighContrastRole.ButtonText);

    /// <summary><c>ControlStrokeColorOnAccentDefault</c>: <c>#14FFFFFF</c> light, <c>#14FFFFFF</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorOnAccentDefault = ColorToken.Define(Color.Argb(0x14FFFFFF), Color.Argb(0x14FFFFFF), HighContrastRole.ButtonText);

    /// <summary><c>ControlStrokeColorOnAccentSecondary</c>: <c>#66000000</c> light, <c>#23000000</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorOnAccentSecondary = ColorToken.Define(Color.Argb(0x66000000), Color.Argb(0x23000000), HighContrastRole.ButtonText);

    /// <summary><c>ControlStrokeColorOnAccentTertiary</c>: <c>#37000000</c> light, <c>#37000000</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorOnAccentTertiary = ColorToken.Define(Color.Argb(0x37000000), Color.Argb(0x37000000), HighContrastRole.ButtonText);

    /// <summary><c>ControlStrokeColorOnAccentDisabled</c>: <c>#0F000000</c> light, <c>#33000000</c> dark, GrayText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorOnAccentDisabled = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x33000000), HighContrastRole.GrayText);

    /// <summary><c>ControlStrokeColorForStrongFillWhenOnImage</c>: <c>#59FFFFFF</c> light, <c>#6B000000</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrokeColorForStrongFillWhenOnImage = ColorToken.Define(Color.Argb(0x59FFFFFF), Color.Argb(0x6B000000), HighContrastRole.ButtonText);

    /// <summary><c>CardStrokeColorDefault</c>: <c>#0F000000</c> light, <c>#19000000</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken CardStrokeColorDefault = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x19000000), HighContrastRole.WindowText);

    /// <summary><c>CardStrokeColorDefaultSolid</c>: <c>#FFEBEBEB</c> light, <c>#FF1C1C1C</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken CardStrokeColorDefaultSolid = ColorToken.Define(Color.Argb(0xFFEBEBEB), Color.Argb(0xFF1C1C1C), HighContrastRole.WindowText);

    /// <summary><c>ControlStrongStrokeColorDefault</c>: <c>#72000000</c> light, <c>#8BFFFFFF</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrongStrokeColorDefault = ColorToken.Define(Color.Argb(0x72000000), Color.Argb(0x8BFFFFFF), HighContrastRole.ButtonText);

    /// <summary><c>ControlStrongStrokeColorDisabled</c>: <c>#37000000</c> light, <c>#28FFFFFF</c> dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ControlStrongStrokeColorDisabled = ColorToken.Define(Color.Argb(0x37000000), Color.Argb(0x28FFFFFF), HighContrastRole.ButtonText);

    /// <summary><c>SurfaceStrokeColorDefault</c>: <c>#66757575</c> light, <c>#66757575</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SurfaceStrokeColorDefault = ColorToken.Define(Color.Argb(0x66757575), Color.Argb(0x66757575), HighContrastRole.WindowText);

    /// <summary><c>SurfaceStrokeColorFlyout</c>: <c>#0F000000</c> light, <c>#33000000</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SurfaceStrokeColorFlyout = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x33000000), HighContrastRole.WindowText);

    /// <summary><c>SurfaceStrokeColorInverse</c>: <c>#15FFFFFF</c> light, <c>#0F000000</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SurfaceStrokeColorInverse = ColorToken.Define(Color.Argb(0x15FFFFFF), Color.Argb(0x0F000000), HighContrastRole.WindowText);

    /// <summary><c>DividerStrokeColorDefault</c>: <c>#0F000000</c> light, <c>#15FFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken DividerStrokeColorDefault = ColorToken.Define(Color.Argb(0x0F000000), Color.Argb(0x15FFFFFF), HighContrastRole.WindowText);

    /// <summary><c>FocusStrokeColorOuter</c>: <c>#E4000000</c> light, <c>#FFFFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken FocusStrokeColorOuter = ThemeColors.FocusOuter;

    /// <summary><c>FocusStrokeColorInner</c>: <c>#B3FFFFFF</c> light, <c>#B3000000</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken FocusStrokeColorInner = ThemeColors.FocusInner;

    /// <summary><c>CardBackgroundFillColorDefault</c>: <c>#B3FFFFFF</c> light, <c>#0DFFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken CardBackgroundFillColorDefault = ColorToken.Define(Color.Argb(0xB3FFFFFF), Color.Argb(0x0DFFFFFF), HighContrastRole.Window);

    /// <summary><c>CardBackgroundFillColorSecondary</c>: <c>#80F6F6F6</c> light, <c>#08FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken CardBackgroundFillColorSecondary = ColorToken.Define(Color.Argb(0x80F6F6F6), Color.Argb(0x08FFFFFF), HighContrastRole.Window);

    /// <summary><c>CardBackgroundFillColorTertiary</c>: <c>#FFFFFFFF</c> light, <c>#12FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken CardBackgroundFillColorTertiary = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0x12FFFFFF), HighContrastRole.Window);

    /// <summary><c>SmokeFillColorDefault</c>: <c>#4D000000</c> light, <c>#4D000000</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SmokeFillColorDefault = ColorToken.Define(Color.Argb(0x4D000000), Color.Argb(0x4D000000), HighContrastRole.Window);

    /// <summary><c>LayerFillColorDefault</c>: <c>#80FFFFFF</c> light, <c>#4C3A3A3A</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerFillColorDefault = ColorToken.Define(Color.Argb(0x80FFFFFF), Color.Argb(0x4C3A3A3A), HighContrastRole.Window);

    /// <summary><c>LayerFillColorAlt</c>: <c>#FFFFFFFF</c> light, <c>#0DFFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerFillColorAlt = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0x0DFFFFFF), HighContrastRole.Window);

    /// <summary><c>LayerOnAcrylicFillColorDefault</c>: <c>#40FFFFFF</c> light, <c>#09FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerOnAcrylicFillColorDefault = ColorToken.Define(Color.Argb(0x40FFFFFF), Color.Argb(0x09FFFFFF), HighContrastRole.Window);

    /// <summary><c>LayerOnAccentAcrylicFillColorDefault</c>: <c>#40FFFFFF</c> light, <c>#09FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerOnAccentAcrylicFillColorDefault = ColorToken.Define(Color.Argb(0x40FFFFFF), Color.Argb(0x09FFFFFF), HighContrastRole.Window);

    /// <summary><c>LayerOnMicaBaseAltFillColorDefault</c>: <c>#B3FFFFFF</c> light, <c>#733A3A3A</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerOnMicaBaseAltFillColorDefault = ColorToken.Define(Color.Argb(0xB3FFFFFF), Color.Argb(0x733A3A3A), HighContrastRole.Window);

    /// <summary><c>LayerOnMicaBaseAltFillColorSecondary</c>: <c>#0A000000</c> light, <c>#0FFFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerOnMicaBaseAltFillColorSecondary = ColorToken.Define(Color.Argb(0x0A000000), Color.Argb(0x0FFFFFFF), HighContrastRole.Window);

    /// <summary><c>LayerOnMicaBaseAltFillColorTertiary</c>: <c>#FFF9F9F9</c> light, <c>#FF2C2C2C</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerOnMicaBaseAltFillColorTertiary = ColorToken.Define(Color.Argb(0xFFF9F9F9), Color.Argb(0xFF2C2C2C), HighContrastRole.Window);

    /// <summary><c>LayerOnMicaBaseAltFillColorTransparent</c>: <c>#00000000</c> light, <c>#00FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken LayerOnMicaBaseAltFillColorTransparent = ColorToken.Define(Color.Argb(0x00000000), Color.Argb(0x00FFFFFF), HighContrastRole.Window);

    /// <summary><c>SolidBackgroundFillColorBase</c>: <c>#FFF3F3F3</c> light, <c>#FF202020</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorBase = ThemeColors.WindowBackground;

    /// <summary><c>SolidBackgroundFillColorSecondary</c>: <c>#FFEEEEEE</c> light, <c>#FF1C1C1C</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorSecondary = ColorToken.Define(Color.Argb(0xFFEEEEEE), Color.Argb(0xFF1C1C1C), HighContrastRole.Window);

    /// <summary><c>SolidBackgroundFillColorTertiary</c>: <c>#FFF9F9F9</c> light, <c>#FF282828</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorTertiary = ColorToken.Define(Color.Argb(0xFFF9F9F9), Color.Argb(0xFF282828), HighContrastRole.Window);

    /// <summary><c>SolidBackgroundFillColorQuarternary</c>: <c>#FFFFFFFF</c> light, <c>#FF2C2C2C</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorQuarternary = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFF2C2C2C), HighContrastRole.Window);

    /// <summary><c>SolidBackgroundFillColorQuinary</c>: <c>#FFFDFDFD</c> light, <c>#FF333333</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorQuinary = ColorToken.Define(Color.Argb(0xFFFDFDFD), Color.Argb(0xFF333333), HighContrastRole.Window);

    /// <summary><c>SolidBackgroundFillColorSenary</c>: <c>#FFFFFFFF</c> light, <c>#FF373737</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorSenary = ColorToken.Define(Color.Argb(0xFFFFFFFF), Color.Argb(0xFF373737), HighContrastRole.Window);

    /// <summary><c>SolidBackgroundFillColorTransparent</c>: <c>#00F3F3F3</c> light, <c>#00202020</c> dark, transparent in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorTransparent = ColorToken.Define(Color.Argb(0x00F3F3F3), Color.Argb(0x00202020), HighContrastRole.Transparent);

    /// <summary><c>SolidBackgroundFillColorBaseAlt</c>: <c>#FFDADADA</c> light, <c>#FF0A0A0A</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SolidBackgroundFillColorBaseAlt = ColorToken.Define(Color.Argb(0xFFDADADA), Color.Argb(0xFF0A0A0A), HighContrastRole.Window);

    /// <summary><c>SystemFillColorSuccess</c>: <c>#FF0F7B0F</c> light, <c>#FF6CCB5F</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SystemFillColorSuccess = ColorToken.Define(Color.Argb(0xFF0F7B0F), Color.Argb(0xFF6CCB5F), HighContrastRole.WindowText);

    /// <summary><c>SystemFillColorCaution</c>: <c>#FF9D5D00</c> light, <c>#FFFCE100</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SystemFillColorCaution = ColorToken.Define(Color.Argb(0xFF9D5D00), Color.Argb(0xFFFCE100), HighContrastRole.WindowText);

    /// <summary><c>SystemFillColorCritical</c>: <c>#FFC42B1C</c> light, <c>#FFFF99A4</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SystemFillColorCritical = ColorToken.Define(Color.Argb(0xFFC42B1C), Color.Argb(0xFFFF99A4), HighContrastRole.WindowText);

    /// <summary><c>SystemFillColorNeutral</c>: <c>#72000000</c> light, <c>#8BFFFFFF</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SystemFillColorNeutral = ColorToken.Define(Color.Argb(0x72000000), Color.Argb(0x8BFFFFFF), HighContrastRole.WindowText);

    /// <summary><c>SystemFillColorSolidNeutral</c>: <c>#FF8A8A8A</c> light, <c>#FF9D9D9D</c> dark, WindowText in high contrast.</summary>
    public static readonly ColorToken SystemFillColorSolidNeutral = ColorToken.Define(Color.Argb(0xFF8A8A8A), Color.Argb(0xFF9D9D9D), HighContrastRole.WindowText);

    /// <summary><c>SystemFillColorAttentionBackground</c>: <c>#80F6F6F6</c> light, <c>#08FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorAttentionBackground = ColorToken.Define(Color.Argb(0x80F6F6F6), Color.Argb(0x08FFFFFF), HighContrastRole.Window);

    /// <summary><c>SystemFillColorSuccessBackground</c>: <c>#FFDFF6DD</c> light, <c>#FF393D1B</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorSuccessBackground = ColorToken.Define(Color.Argb(0xFFDFF6DD), Color.Argb(0xFF393D1B), HighContrastRole.Window);

    /// <summary><c>SystemFillColorCautionBackground</c>: <c>#FFFFF4CE</c> light, <c>#FF433519</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorCautionBackground = ColorToken.Define(Color.Argb(0xFFFFF4CE), Color.Argb(0xFF433519), HighContrastRole.Window);

    /// <summary><c>SystemFillColorCriticalBackground</c>: <c>#FFFDE7E9</c> light, <c>#FF442726</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorCriticalBackground = ColorToken.Define(Color.Argb(0xFFFDE7E9), Color.Argb(0xFF442726), HighContrastRole.Window);

    /// <summary><c>SystemFillColorNeutralBackground</c>: <c>#06000000</c> light, <c>#08FFFFFF</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorNeutralBackground = ColorToken.Define(Color.Argb(0x06000000), Color.Argb(0x08FFFFFF), HighContrastRole.Window);

    /// <summary><c>SystemFillColorSolidAttentionBackground</c>: <c>#FFF7F7F7</c> light, <c>#FF2E2E2E</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorSolidAttentionBackground = ColorToken.Define(Color.Argb(0xFFF7F7F7), Color.Argb(0xFF2E2E2E), HighContrastRole.Window);

    /// <summary><c>SystemFillColorSolidNeutralBackground</c>: <c>#FFF3F3F3</c> light, <c>#FF2E2E2E</c> dark, Window in high contrast.</summary>
    public static readonly ColorToken SystemFillColorSolidNeutralBackground = ColorToken.Define(Color.Argb(0xFFF3F3F3), Color.Argb(0xFF2E2E2E), HighContrastRole.Window);

    /// <summary><c>SystemFillColorAttention</c>: a shade of the accent colour; WindowText in high contrast.</summary>
    public static readonly ColorToken SystemFillColorAttention = ColorToken.DefineAccent(AccentShade.Accent, AccentShade.Light2, HighContrastRole.WindowText);

    /// <summary><c>SystemAccentColor</c>: a shade of the accent colour; Highlight in high contrast.</summary>
    public static readonly ColorToken SystemAccentColor = ColorToken.DefineAccent(AccentShade.Accent, AccentShade.Accent, HighContrastRole.Highlight);

    /// <summary><c>ButtonBackground</c>: <see cref="ControlFillColorDefault"/> in light and dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ButtonBackground = ColorToken.DefineAlias(ControlFillColorDefault, HighContrastRole.ButtonFace);

    /// <summary><c>ButtonBackgroundPointerOver</c>: <see cref="ControlFillColorSecondary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken ButtonBackgroundPointerOver = ColorToken.DefineAlias(ControlFillColorSecondary, HighContrastRole.HighlightText);

    /// <summary><c>ButtonBackgroundPressed</c>: <see cref="ControlFillColorTertiary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken ButtonBackgroundPressed = ColorToken.DefineAlias(ControlFillColorTertiary, HighContrastRole.HighlightText);

    /// <summary><c>ButtonBackgroundDisabled</c>: <see cref="ControlFillColorDisabled"/> in light and dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken ButtonBackgroundDisabled = ColorToken.DefineAlias(ControlFillColorDisabled, HighContrastRole.ButtonFace);

    /// <summary><c>ButtonForeground</c>: <see cref="TextFillColorPrimary"/> in light and dark, ButtonText in high contrast.</summary>
    public static readonly ColorToken ButtonForeground = ColorToken.DefineAlias(TextFillColorPrimary, HighContrastRole.ButtonText);

    /// <summary><c>ButtonForegroundPointerOver</c>: <see cref="TextFillColorPrimary"/> in light and dark, Highlight in high contrast.</summary>
    public static readonly ColorToken ButtonForegroundPointerOver = ColorToken.DefineAlias(TextFillColorPrimary, HighContrastRole.Highlight);

    /// <summary><c>ButtonForegroundPressed</c>: <see cref="TextFillColorSecondary"/> in light and dark, Highlight in high contrast.</summary>
    public static readonly ColorToken ButtonForegroundPressed = ColorToken.DefineAlias(TextFillColorSecondary, HighContrastRole.Highlight);

    /// <summary><c>ButtonForegroundDisabled</c>: <see cref="TextFillColorDisabled"/> in light and dark, GrayText in high contrast.</summary>
    public static readonly ColorToken ButtonForegroundDisabled = ColorToken.DefineAlias(TextFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>AccentButtonBackground</c>: <see cref="AccentFillColorDefault"/> in light and dark, Highlight in high contrast.</summary>
    public static readonly ColorToken AccentButtonBackground = ColorToken.DefineAlias(AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary><c>AccentButtonBackgroundPointerOver</c>: <see cref="AccentFillColorSecondary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken AccentButtonBackgroundPointerOver = ColorToken.DefineAlias(AccentFillColorSecondary, HighContrastRole.HighlightText);

    /// <summary><c>AccentButtonBackgroundPressed</c>: <see cref="AccentFillColorTertiary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken AccentButtonBackgroundPressed = ColorToken.DefineAlias(AccentFillColorTertiary, HighContrastRole.HighlightText);

    /// <summary><c>AccentButtonBackgroundDisabled</c>: <see cref="AccentFillColorDisabled"/> in light and dark, ButtonFace in high contrast.</summary>
    public static readonly ColorToken AccentButtonBackgroundDisabled = ColorToken.DefineAlias(AccentFillColorDisabled, HighContrastRole.ButtonFace);

    /// <summary><c>AccentButtonForeground</c>: <see cref="TextOnAccentFillColorPrimary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken AccentButtonForeground = ColorToken.DefineAlias(TextOnAccentFillColorPrimary, HighContrastRole.HighlightText);

    /// <summary><c>AccentButtonForegroundPointerOver</c>: <see cref="TextOnAccentFillColorPrimary"/> in light and dark, Highlight in high contrast.</summary>
    public static readonly ColorToken AccentButtonForegroundPointerOver = ColorToken.DefineAlias(TextOnAccentFillColorPrimary, HighContrastRole.Highlight);

    /// <summary><c>AccentButtonForegroundPressed</c>: <see cref="TextOnAccentFillColorSecondary"/> in light and dark, Highlight in high contrast.</summary>
    public static readonly ColorToken AccentButtonForegroundPressed = ColorToken.DefineAlias(TextOnAccentFillColorSecondary, HighContrastRole.Highlight);

    /// <summary><c>AccentButtonForegroundDisabled</c>: <see cref="TextOnAccentFillColorDisabled"/> in light and dark, GrayText in high contrast.</summary>
    public static readonly ColorToken AccentButtonForegroundDisabled = ColorToken.DefineAlias(TextOnAccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary><c>SubtleButtonBackground</c>: <see cref="SubtleFillColorTransparent"/> in light and dark, transparent in high contrast.</summary>
    public static readonly ColorToken SubtleButtonBackground = ColorToken.DefineAlias(SubtleFillColorTransparent, HighContrastRole.Transparent);

    /// <summary><c>SubtleButtonBackgroundPointerOver</c>: <see cref="SubtleFillColorSecondary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken SubtleButtonBackgroundPointerOver = ColorToken.DefineAlias(SubtleFillColorSecondary, HighContrastRole.HighlightText);

    /// <summary><c>SubtleButtonBackgroundPressed</c>: <see cref="SubtleFillColorTertiary"/> in light and dark, HighlightText in high contrast.</summary>
    public static readonly ColorToken SubtleButtonBackgroundPressed = ColorToken.DefineAlias(SubtleFillColorTertiary, HighContrastRole.HighlightText);

    /// <summary><c>SubtleButtonBackgroundDisabled</c>: <see cref="SubtleFillColorDisabled"/> in light and dark, transparent in high contrast.</summary>
    public static readonly ColorToken SubtleButtonBackgroundDisabled = ColorToken.DefineAlias(SubtleFillColorDisabled, HighContrastRole.Transparent);

    /// <summary>
    /// The background of inline code in running text (<c>Span(...).Background(...)</c>): <see cref="SubtleFillColorSecondary"/>
    /// in light and dark, Window in high contrast, under <see cref="InlineCodeForeground"/>. Not a WinUI key; see
    /// <c>FluentTokens.md</c>, "Inline code".
    /// </summary>
    // Ours: the Toolkit's MarkdownTextBlock (CommunityToolkit/Labs-Windows, MarkdownThemes.cs) uses
    // CardBackgroundFillColorSecondary inside a border; a span has no border, so the subtle pointer-over fill stands in.
    public static readonly ColorToken InlineCodeBackground = ColorToken.DefineAlias(SubtleFillColorSecondary, HighContrastRole.Window);

    /// <summary>
    /// The text colour of inline code: <see cref="TextFillColorPrimary"/> in light and dark, WindowText in high contrast,
    /// so that it reads on <see cref="InlineCodeBackground"/> in every theme. Not a WinUI key; see <c>FluentTokens.md</c>.
    /// </summary>
    // Source: CommunityToolkit/Labs-Windows, components/MarkdownTextBlock/src/MarkdownThemes.cs, InlineCodeForeground.
    public static readonly ColorToken InlineCodeForeground = ColorToken.DefineAlias(TextFillColorPrimary, HighContrastRole.WindowText);
}
