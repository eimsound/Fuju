using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>The looks of <see cref="UI.ListView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, Node}, Orientation)"/>'s items, matching WinUI's <c>ListViewItem</c> Fluent 2 style.</summary>
public static class ListViewStyles
{
    private static Style? s_item, s_itemSelected;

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
