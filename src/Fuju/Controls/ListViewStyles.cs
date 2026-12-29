using Fuju.Animation;
using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>The looks of <see cref="UI.ListView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, Node}, Orientation)"/>'s items, matching WinUI's <c>ListViewItem</c> Fluent 2 style.</summary>
public static class ListViewStyles
{
    private static Style? s_item, s_itemSelected, s_checkBox, s_checkBoxChecked, s_groupHeader;

    /// <summary>Unselected item backplate fill across rest, hover, pressed and disabled states.</summary>
    public static readonly StateTokens ItemBackground = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>Selected item backplate fill across rest, hover, pressed and disabled states.</summary>
    public static readonly StateTokens ItemBackgroundSelected = new(
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>Unselected item text and icon foregrounds across states.</summary>
    public static readonly StateTokens ItemForeground = new(
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary>Selected item text and icon foregrounds across states.</summary>
    public static readonly StateTokens ItemForegroundSelected = new(
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary>Unselected item border brush (transparent normally, Highlight on hover in high contrast).</summary>
    public static readonly StateTokens ItemBorder = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>Selected item border brush in high contrast.</summary>
    public static readonly StateTokens ItemBorderSelected = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.GrayText));

    /// <summary>Selected item accent pill indicator colour.</summary>
    public static readonly ColorToken SelectionIndicator =
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight);

    /// <summary>Selected item accent pill indicator colour when disabled.</summary>
    public static readonly ColorToken SelectionIndicatorDisabled =
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText);

    /// <summary>Drag-and-drop insertion indicator line colour.</summary>
    public static readonly ColorToken DropIndicator =
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight);

    /// <summary>How long the accent pill indicator fades in and out: 83 ms, linear.</summary>
    public static readonly MotionToken SelectionIndicatorFade =
        MotionToken.Define(Motion.Milliseconds(83, Easing.Linear)); // Source: ListViewBaseItemPresenter_Partial.cpp, the indicator's opacity.

    /// <summary>How long the accent pill indicator takes to grow, and to shorten while the item is pressed: 167 ms.</summary>
    public static readonly MotionToken SelectionIndicatorGrow =
        MotionToken.Define(Motion.Milliseconds(167, Easing.CubicBezier(0.167f, 0.167f, 0, 1))); // Source: ListViewBaseItemPresenter_Partial.cpp, its vertical scale.

    /// <summary>A row's check box while its item is not selected.</summary>
    public static Style CheckBox => s_checkBox ??= Freeze(new Style()
        .Border(1, CheckBoxBorder)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Disabled(static s => s.BorderColor(CheckBoxBorderDisabled)));

    /// <summary>A row's check box while its item is selected.</summary>
    public static Style CheckBoxChecked => s_checkBoxChecked ??= Freeze(new Style()
        .Background(CheckBoxFill)
        .Foreground(CheckBoxGlyph)
        .Border(1, CheckBoxFill)
        .BackgroundInsideBorder(true)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Disabled(static s => s.Background(CheckBoxFillDisabled).BorderColor(CheckBoxFillDisabled).Foreground(CheckBoxGlyphDisabled)));

    /// <summary>The border of a row's empty check box, enabled.</summary>
    public static readonly ColorToken CheckBoxBorder = CustomTokens.DefineAlias(ThemeColors.StrongBorder, HighContrastRole.ButtonText);

    /// <summary>The border of a row's empty check box, disabled.</summary>
    public static readonly ColorToken CheckBoxBorderDisabled = CustomTokens.DefineAlias(ThemeColors.StrongFillDisabled, HighContrastRole.GrayText);

    /// <summary>The fill of a row's checked check box, enabled.</summary>
    public static readonly ColorToken CheckBoxFill = CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight);

    /// <summary>The fill of a row's checked check box, disabled.</summary>
    public static readonly ColorToken CheckBoxFillDisabled = CustomTokens.DefineAlias(ThemeColors.AccentDisabled, HighContrastRole.GrayText);

    /// <summary>The check mark of a row's check box, enabled.</summary>
    public static readonly ColorToken CheckBoxGlyph = CustomTokens.DefineAlias(ThemeColors.OnAccent, HighContrastRole.HighlightText);

    /// <summary>The check mark of a row's check box, disabled.</summary>
    public static readonly ColorToken CheckBoxGlyphDisabled = CustomTokens.DefineAlias(ThemeColors.OnAccentDisabled, HighContrastRole.Window);

    /// <summary>A group's header: 20 px text (<c>ListViewHeaderItemThemeFontSize</c>).</summary>
    public static Style GroupHeader => s_groupHeader ??= Freeze(new Style().Foreground(ThemeColors.Foreground).FontSize(20));

    /// <summary>An item's backplate: <c>CornerRadius</c>, backgrounds, foregrounds and borders across states.</summary>
    public static Style Item => s_item ??= Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Foreground(ItemForeground.Rest)
        .BorderColor(ItemBorder.Rest)
        .BorderWidth(1)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Hover(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover).BorderColor(ItemBorder.Hover))
        .Pressed(static s => s.Background(ItemBackground.Pressed).Foreground(ItemForeground.Pressed).BorderColor(ItemBorder.Pressed))
        .Disabled(static s => s.Background(ItemBackground.Disabled).Foreground(ItemForeground.Disabled).BorderColor(ItemBorder.Disabled)));

    /// <summary>A selected item's backplate.</summary>
    public static Style ItemSelected => s_itemSelected ??= Freeze(new Style()
        .Background(ItemBackgroundSelected.Rest)
        .Foreground(ItemForegroundSelected.Rest)
        .BorderColor(ItemBorderSelected.Rest)
        .BorderWidth(1)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Hover(static s => s.Background(ItemBackgroundSelected.Hover).Foreground(ItemForegroundSelected.Hover).BorderColor(ItemBorderSelected.Hover))
        .Pressed(static s => s.Background(ItemBackgroundSelected.Pressed).Foreground(ItemForegroundSelected.Pressed).BorderColor(ItemBorderSelected.Pressed))
        .Disabled(static s => s.Background(ItemBackgroundSelected.Disabled).Foreground(ItemForegroundSelected.Disabled).BorderColor(ItemBorderSelected.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}
