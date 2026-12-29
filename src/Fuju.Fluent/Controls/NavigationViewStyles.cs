using Fuju.Graphics;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of <see cref="NavigationViewNode"/>, from WinUI's <c>NavigationView_themeresources.xaml</c>.</summary>
public static class NavigationViewStyles
{
    private static Style? s_item, s_selectedItem, s_paneButton, s_overlayPane, s_contentFrame, s_flatContentFrame;

    /// <summary>The navigation pane's width when expanded, in logical pixels.</summary>
    public const float ExpandedPaneWidth = 280;

    /// <summary>The navigation pane's width when compact (icons only), in logical pixels.</summary>
    public const float CompactPaneWidth = 48;

    /// <summary>The top navigation strip's height in <see cref="NavigationPaneMode.Top"/>, in logical pixels.</summary>
    public const float TopBarHeight = 48;

    /// <summary>The minimal mode header strip height, in logical pixels.</summary>
    public const float MinimalHeaderHeight = 40;

    /// <summary>The height of a navigation item row, in logical pixels.</summary>
    public const float ItemHeight = 36;

    /// <summary>The thickness of the selection indicator pill, in logical pixels.</summary>
    public const float PillThickness = 3;

    /// <summary>The resting length of the selection indicator pill, in logical pixels.</summary>
    public const float PillLength = 16;

    /// <summary>The corner radius of the selection indicator pill, in logical pixels.</summary>
    public const float PillRadius = 1.5f;

    /// <summary>Selection indicator pill fill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectionIndicator = ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Section header foreground: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken HeaderForeground = ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>Content host fill: <c>LayerFillColorDefault</c>, Window in high contrast.</summary>
    public static readonly ColorToken ContentBackground = ColorToken.DefineAlias(FluentColors.LayerFillColorDefault, HighContrastRole.Window);

    /// <summary>Content host border: <c>CardStrokeColorDefault</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken ContentBorder = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>Overlay pane background in compact/minimal modes: <c>SolidBackgroundFillColorBase</c>, Window in high contrast.</summary>
    public static readonly ColorToken OverlayPaneBackground = ColorToken.DefineAlias(FluentColors.SolidBackgroundFillColorBase, HighContrastRole.Window);

    /// <summary>Overlay pane border: <c>SurfaceStrokeColorFlyout</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken OverlayPaneBorder = ColorToken.DefineAlias(FluentColors.SurfaceStrokeColorFlyout, HighContrastRole.WindowText);

    /// <summary>Unselected navigation item backgrounds: transparent, subtle secondary on hover, subtle tertiary when pressed.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Selected navigation item backgrounds: subtle secondary at rest, subtle tertiary on hover and press.</summary>
    public static readonly StateTokens SelectedItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Unselected navigation item foregrounds: primary, secondary pressed, disabled.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected navigation item foregrounds.</summary>
    public static readonly StateTokens SelectedItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>An unselected navigation item: radius 4, subtle fills, 83 ms transition, and keyboard focus visual.</summary>
    public static Style Item => s_item ??= BuildItem(selected: false);

    /// <summary>A selected navigation item: secondary subtle fill at rest, tertiary on hover/press.</summary>
    public static Style SelectedItem => s_selectedItem ??= BuildItem(selected: true);

    /// <summary>Pane navigation buttons (back and hamburger toggle): subtle fills, radius 4, 83 ms transition, and keyboard focus visual.</summary>
    public static Style PaneButton => s_paneButton ??= Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Foreground(ItemForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover))
        .Pressed(static s => s.Background(ItemBackground.Pressed).Foreground(ItemForeground.Pressed))
        .Disabled(static s => s.Background(ItemBackground.Disabled).Foreground(ItemForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>Overlay pane look when opened over content in compact or minimal mode.</summary>
    public static Style OverlayPane => s_overlayPane ??= Freeze(new Style()
        .Background(OverlayPaneBackground)
        .BackgroundInsideBorder(true)
        .BorderWidth(new Insets(0, 0, 1, 0))
        .BorderColor(OverlayPaneBorder)
        .CornerRadius(RelativeCornerRadii.End(8))
        .Elevation(FluentElevation.Flyout));

    /// <summary>Content host in left modes: <c>LayerFillColorDefault</c>, 1 px top-start card border, and 8 px top-start radius.</summary>
    public static Style ContentFrame => s_contentFrame ??= Freeze(new Style()
        .Background(ContentBackground)
        .BackgroundInsideBorder(true)
        .BorderWidth(new Insets(1, 1, 0, 0))
        .BorderColor(ContentBorder)
        .CornerRadius(new RelativeCornerRadii(8, 0, 0, 0)));

    /// <summary>Content host in minimal and top modes: <c>LayerFillColorDefault</c> with a 1 px top border.</summary>
    public static Style FlatContentFrame => s_flatContentFrame ??= Freeze(new Style()
        .Background(ContentBackground)
        .BackgroundInsideBorder(true)
        .BorderWidth(new Insets(0, 1, 0, 0))
        .BorderColor(ContentBorder)
        .CornerRadius(0));

    private static Style BuildItem(bool selected)
    {
        StateTokens bg = selected ? SelectedItemBackground : ItemBackground;
        StateTokens fg = selected ? SelectedItemForeground : ItemForeground;
        return Freeze(new Style()
            .Background(bg.Rest)
            .Foreground(fg.Rest)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(bg.Hover).Foreground(fg.Hover))
            .Pressed(s => s.Background(bg.Pressed).Foreground(fg.Pressed))
            .Disabled(s => s.Background(bg.Disabled).Foreground(fg.Disabled))
            .FocusVisible(static s => s.FocusVisual()));
    }

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}
