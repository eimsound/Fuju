using Fuju.Styling;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The colour tokens of the progress bar and the progress ring, from WinUI's <c>ProgressBar_themeresources.xaml</c> and
/// <c>ProgressRing_themeresources.xaml</c>. Defined on first use: a progress bar alone defines these few, nothing else.
/// </summary>
public static class ProgressTokens
{
    /// <summary><c>ProgressBarForeground</c>, <c>ProgressRingForegroundThemeBrush</c>: <c>AccentFillColorDefault</c>; Highlight in high contrast.</summary>
    public static readonly ColorToken Foreground = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary><c>ProgressBarBackground</c>, the 1 px track: <c>ControlStrongStrokeColorDefault</c>; Window in high contrast.</summary>
    public static readonly ColorToken Track = ColorToken.DefineAlias(FluentColors.ControlStrongStrokeColorDefault, HighContrastRole.Window);

    /// <summary><c>ProgressBarBorderBrush</c>, drawn only in high contrast (1 px there, 0 otherwise): WindowText.</summary>
    public static readonly ColorToken Border = ColorToken.DefineAlias(FluentColors.ControlStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary><c>ProgressBarPausedForegroundColor</c>: <c>SystemFillColorCaution</c>; WindowText in high contrast.</summary>
    public static readonly ColorToken Paused = ColorToken.DefineAlias(FluentColors.SystemFillColorCaution, HighContrastRole.WindowText);

    /// <summary><c>ProgressBarErrorForegroundColor</c>: <c>SystemFillColorCritical</c>; Hotlight in high contrast.</summary>
    public static readonly ColorToken Error = ColorToken.DefineAlias(FluentColors.SystemFillColorCritical, HighContrastRole.Hotlight);

    /// <summary><c>ProgressRingBackgroundThemeBrush</c>: transparent (no visible track); ButtonFace in high contrast.</summary>
    public static readonly ColorToken RingTrack = ColorToken.DefineAlias(FluentColors.ControlFillColorTransparent, HighContrastRole.ButtonFace);
}
