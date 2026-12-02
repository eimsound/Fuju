using Fuju.Theming;

namespace Gallery;

/// <summary>
/// The gallery's own design values: its shell's layout and the colours of its code view. Everything about the
/// controls comes from the framework; these are the gallery's decisions, defined once as tokens so that they follow
/// light, dark and high contrast.
/// </summary>
public static class GalleryTokens
{
    /// <summary>The navigation pane's width when open (WinUI Gallery's NavigationView OpenPaneLength).</summary>
    public const float PaneWidth = 320;

    /// <summary>The navigation pane's width when it shows icons only.</summary>
    public const float CompactPaneWidth = 48;

    /// <summary>
    /// Below this window width (a phone, a narrow window) the pane leaves the page the whole width and opens over it
    /// (WinUI NavigationView's minimal mode, from its compact threshold).
    /// </summary>
    public const float NarrowWindowWidth = 640;

    /// <summary>The title bar's height.</summary>
    public const float TitleBarHeight = 48;

    /// <summary>
    /// How far the traffic lights move on macOS (<see cref="Window.WindowButtonsOffset"/>) to sit centred in a custom title
    /// bar of <paramref name="barHeight"/> points, as far in from the leading edge as they are down from the top.
    /// </summary>
    public static Point WindowButtonsOffset(float barHeight)
    {
        // Ours: the system puts the traffic lights of a custom title bar 8 points from the top and 11 from the leading
        // edge, 14 tall.
        const float Top = 8, Leading = 11, Height = 14;
        float gap = (barHeight - Height) / 2;
        return new Point(gap - Leading, gap - Top);
    }

    /// <summary>The width a window button takes on systems where the application draws them.</summary>
    public const float CaptionButtonWidth = 46;

    /// <summary>The page content's maximum width, so that long lines stay readable on a wide window.</summary>
    public const float ContentMaxWidth = 1000;

    /// <summary>The monospaced family of the code view.</summary>
    public static readonly FontFamily Code = new("Cascadia Mono", "Cascadia Code", "Consolas", "SF Mono", "Menlo", "DejaVu Sans Mono", "Noto Sans Mono", "monospace");

    /// <summary>The page area's background, over the window's backdrop.</summary>
    public static readonly ColorToken PageBackground = ColorToken.DefineAlias(FluentColors.LayerFillColorDefault, HighContrastRole.Window);

    /// <summary>The page area's edge.</summary>
    public static readonly ColorToken PageBorder = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>An example's demonstration area.</summary>
    public static readonly ColorToken ExampleBackground = ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorDefault, HighContrastRole.Window);

    /// <summary>An example's code area.</summary>
    public static readonly ColorToken CodeBackground = ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorSecondary, HighContrastRole.Window);

    /// <summary>The selected navigation item's pill.</summary>
    public static readonly ColorToken SelectionPill = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Keywords in the code view (Visual Studio's colours).</summary>
    public static readonly ColorToken CodeKeyword = ColorToken.Define(Color.Hex(0x0000FF), Color.Hex(0x569CD6), HighContrastRole.Hotlight);

    /// <summary>Type names in the code view.</summary>
    public static readonly ColorToken CodeType = ColorToken.Define(Color.Hex(0x2B91AF), Color.Hex(0x4EC9B0), HighContrastRole.WindowText);

    /// <summary>String literals in the code view.</summary>
    public static readonly ColorToken CodeString = ColorToken.Define(Color.Hex(0xA31515), Color.Hex(0xD69D85), HighContrastRole.WindowText);

    /// <summary>Comments in the code view.</summary>
    public static readonly ColorToken CodeComment = ColorToken.Define(Color.Hex(0x008000), Color.Hex(0x57A64A), HighContrastRole.GrayText);

    /// <summary>Numbers in the code view.</summary>
    public static readonly ColorToken CodeNumber = ColorToken.Define(Color.Hex(0x098658), Color.Hex(0xB5CEA8), HighContrastRole.WindowText);

    /// <summary>Everything else in the code view.</summary>
    public static readonly ColorToken CodeText = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);
}
