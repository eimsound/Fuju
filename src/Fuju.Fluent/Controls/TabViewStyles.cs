using Fuju.Styling;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of <see cref="FluentUI.TabView(TabViewItem[])"/> and of the keyed tabs (<see cref="FluentUI.TabView{T, TKey}"/>), from WinUI's <c>TabView_themeresources.xaml</c>.</summary>
public static class TabViewStyles
{
    private static Style? s_header, s_selected, s_unselected, s_close, s_scroll, s_content;

    /// <summary><c>TabViewItemHeaderBackground*</c>: transparent, the Mica-alt layer fills under the pointer and pressed.</summary>
    public static readonly StateTokens HeaderBackground = new(
        ColorToken.DefineAlias(FluentColors.LayerOnMicaBaseAltFillColorTransparent, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.LayerOnMicaBaseAltFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.LayerOnMicaBaseAltFillColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.LayerOnMicaBaseAltFillColorTransparent, HighContrastRole.Window));

    /// <summary><c>TabViewItemHeaderForeground*</c>: secondary text, tertiary pressed.</summary>
    public static readonly StateTokens HeaderForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorTertiary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary><c>TabViewItemHeaderBackgroundSelected</c>: <c>SolidBackgroundFillColorTertiary</c>; also the content's fill.</summary>
    public static readonly ColorToken SelectedBackground = ColorToken.DefineAlias(FluentColors.SolidBackgroundFillColorTertiary, HighContrastRole.Window);

    /// <summary><c>TabViewItemHeaderForegroundSelected</c>: <c>TextFillColorPrimary</c>.</summary>
    public static readonly ColorToken SelectedForeground = ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.Highlight);

    /// <summary><c>TabViewBorderBrush</c>: the strip's bottom line and the selected tab's border, <c>CardStrokeColorDefault</c>.</summary>
    public static readonly ColorToken Line = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.Highlight);

    /// <summary><c>TabViewItemSeparator</c>: <c>DividerStrokeColorDefault</c>.</summary>
    public static readonly ColorToken Separator = ColorToken.DefineAlias(FluentColors.DividerStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary><c>TabViewItemHeaderCloseButton*</c> and the scroll buttons: transparent, the subtle fills under the pointer and pressed.</summary>
    public static readonly StateTokens ButtonBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Window));

    /// <summary>The close and scroll buttons' glyphs.</summary>
    public static readonly StateTokens ButtonForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Every tab header: the top corners rounded 8 px, the focus visual.</summary>
    public static Style Header => s_header ??= Freeze(new Style()
        .CornerRadius(new CornerRadii(8, 8, 0, 0))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>An unselected tab.</summary>
    public static Style UnselectedHeader => s_unselected ??= Freeze(new Style()
        .Background(HeaderBackground.Rest).Foreground(HeaderForeground.Rest)
        .Hover(static s => s.Background(HeaderBackground.Hover).Foreground(HeaderForeground.Hover))
        .Pressed(static s => s.Background(HeaderBackground.Pressed).Foreground(HeaderForeground.Pressed))
        .Disabled(static s => s.Background(HeaderBackground.Disabled).Foreground(HeaderForeground.Disabled)));

    /// <summary>The selected tab: the content's fill, the border on its top and sides; hover and press change nothing.</summary>
    public static Style SelectedHeader => s_selected ??= Freeze(new Style()
        .Background(SelectedBackground).Foreground(SelectedForeground).BorderColor(Line));

    /// <summary>A close button: 32 x 24, radius 4.</summary>
    public static Style CloseButton => s_close ??= Button();

    /// <summary>A scroll button.</summary>
    public static Style ScrollButton => s_scroll ??= Button();

    /// <summary>The content area: the selected tab's fill.</summary>
    public static Style Content => s_content ??= Freeze(new Style().Background(SelectedBackground));

    private static Style Button() => Freeze(new Style()
        .Background(ButtonBackground.Rest).Foreground(ButtonForeground.Rest).CornerRadius(FluentMetrics.ControlCornerRadius)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ButtonBackground.Hover).Foreground(ButtonForeground.Hover))
        .Pressed(static s => s.Background(ButtonBackground.Pressed).Foreground(ButtonForeground.Pressed))
        .Disabled(static s => s.Background(ButtonBackground.Disabled).Foreground(ButtonForeground.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}
