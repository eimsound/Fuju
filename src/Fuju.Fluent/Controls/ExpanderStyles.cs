using Fuju.Animation;
using Fuju.Styling;
using Fuju.Controls;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>The looks of <see cref="FluentUI.Expander(string, Func{Node}, Func{bool}?, Action{bool}?)"/>, from WinUI's <c>Expander_themeresources.xaml</c>.</summary>
public static class ExpanderStyles
{
    private static Style? s_header, s_expanded, s_collapsed, s_chevron, s_content;

    /// <summary><c>ExpanderHeaderBackground</c>: <c>CardBackgroundFillColorDefault</c>.</summary>
    public static readonly ColorToken HeaderBackground = ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorDefault, HighContrastRole.ButtonFace);

    /// <summary><c>ExpanderHeaderForeground</c>: <c>TextFillColorPrimary</c>.</summary>
    public static readonly StateTokens HeaderForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary><c>ExpanderHeaderBorderBrush</c>: <c>CardStrokeColorDefault</c>.</summary>
    public static readonly StateTokens HeaderBorder = new(
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.GrayText));

    /// <summary><c>ExpanderChevron*Background</c>: transparent, the subtle fills under the pointer and pressed.</summary>
    public static readonly StateTokens ChevronBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.ButtonFace),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.ButtonFace));

    /// <summary><c>ExpanderContentBackground</c>: <c>CardBackgroundFillColorSecondary</c>.</summary>
    public static readonly ColorToken ContentBackground = ColorToken.DefineAlias(FluentColors.CardBackgroundFillColorSecondary, HighContrastRole.Window);

    /// <summary><c>ExpanderContentBorderBrush</c>: <c>CardStrokeColorDefault</c>.</summary>
    public static readonly ColorToken ContentBorder = ColorToken.DefineAlias(FluentColors.CardStrokeColorDefault, HighContrastRole.WindowText);

    /// <summary>The content sliding out from behind the header: 333 ms, <c>cubic-bezier(0, 0, 0, 1)</c>. For <see cref="UI.Collapsible"/> too.</summary>
    public static readonly MotionToken ExpandMotion = MotionToken.Define(Motion.Milliseconds(333, Easing.FastOutSlowIn)); // Source: Expander_themeresources.xaml, the expand storyboard (333 ms, 0,0,0,1).

    /// <summary>The content sliding back behind the header: 167 ms, <c>cubic-bezier(1, 1, 0, 1)</c>. For <see cref="UI.Collapsible"/> too.</summary>
    public static readonly MotionToken CollapseMotion = MotionToken.Define(Motion.Milliseconds(167, Easing.CubicBezier(1, 1, 0, 1))); // Source: Expander_themeresources.xaml, the collapse storyboard (167 ms, 1,1,0,1).

    /// <summary>The header: its fill, border and text colours in every state, the focus visual.</summary>
    public static Style Header => s_header ??= Freeze(new Style()
        .Background(HeaderBackground)
        .BorderColor(HeaderBorder.Rest)
        .Foreground(HeaderForeground.Rest)
        .BackgroundInsideBorder()
        .Hover(static s => s.BorderColor(HeaderBorder.Hover).Foreground(HeaderForeground.Hover))
        .Pressed(static s => s.BorderColor(HeaderBorder.Pressed).Foreground(HeaderForeground.Pressed))
        .Disabled(static s => s.BorderColor(HeaderBorder.Disabled).Foreground(HeaderForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The header while expanded: rounded at the top only, the content below closing the card.</summary>
    public static Style HeaderExpanded => s_expanded ??= Freeze(new Style().CornerRadius(new CornerRadii(4, 4, 0, 0)));

    /// <summary>The header while collapsed: rounded at every corner (at once, as in WinUI, while the content still slides away).</summary>
    public static Style HeaderCollapsed => s_collapsed ??= Freeze(new Style().CornerRadius(FluentMetrics.ControlCornerRadius));

    /// <summary>The 32 px chevron button, which follows the header's state.</summary>
    public static Style Chevron => s_chevron ??= Freeze(new Style()
        .Background(ChevronBackground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Hover(static s => s.Background(ChevronBackground.Hover))
        .Pressed(static s => s.Background(ChevronBackground.Pressed))
        .Disabled(static s => s.Background(ChevronBackground.Disabled)));

    /// <summary>The content: the secondary card fill, the card border on three sides, the bottom corners rounded.</summary>
    public static Style Content => s_content ??= Freeze(new Style()
        .Background(ContentBackground)
        .BorderColor(ContentBorder)
        .BackgroundInsideBorder()
        .CornerRadius(new CornerRadii(0, 0, 4, 4)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}
