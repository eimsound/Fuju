using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>The looks of <see cref="UI.TreeView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, IEnumerable{T}?}, Func{T, Node}, Func{T, bool}?)"/>'s items, from WinUI's <c>TreeView_themeresources.xaml</c>.</summary>
public static class TreeViewStyles
{
    private static Style? s_item, s_itemSelected;

    /// <summary><c>TreeViewItemBackground</c>, <c>…PointerOver</c>, <c>…Pressed</c>, <c>…Disabled</c>.</summary>
    public static readonly StateTokens ItemBackground = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary><c>TreeViewItemBackgroundSelected</c>, <c>…SelectedPointerOver</c>, <c>…SelectedPressed</c>, <c>…SelectedDisabled</c>.</summary>
    public static readonly StateTokens ItemBackgroundSelected = new(
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary><c>TreeViewItemForeground</c>, <c>…PointerOver</c>, <c>…Pressed</c> (secondary), <c>…Disabled</c>; also the chevron's colour.</summary>
    public static readonly StateTokens ItemForeground = new(
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary><c>TreeViewItemForegroundSelected</c>, <c>…SelectedPointerOver</c>, <c>…SelectedPressed</c>, <c>…SelectedDisabled</c>.</summary>
    public static readonly StateTokens ItemForegroundSelected = new(
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary><c>TreeViewItemBorderBrush</c> in high contrast (the border is 0 px elsewhere): Highlight under the pointer and selected.</summary>
    public static readonly StateTokens ItemBorder = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>A selected item's border in high contrast: <c>TreeViewItemBorderBrushSelected</c> (Highlight), ButtonText under the pointer.</summary>
    public static readonly StateTokens ItemBorderSelected = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.GrayText));

    /// <summary><c>TreeViewItemSelectionIndicatorForeground</c>; disabled: <c>…ForegroundDisabled</c>.</summary>
    public static readonly ColorToken SelectionIndicator = CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight);

    /// <summary><c>TreeViewItemSelectionIndicatorForegroundDisabled</c>.</summary>
    public static readonly ColorToken SelectionIndicatorDisabled = CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText);

    /// <summary>The line or outline shown where a dragged item would drop (<c>SystemControlHighlightAccentBrush</c> / Highlight).</summary>
    public static readonly ColorToken DropIndicator = CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight);

    /// <summary>An item's backplate: <c>ControlCornerRadius</c>, the background and text of each state.</summary>
    public static Style Item => s_item ??= Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Foreground(ItemForeground.Rest)
        .BorderColor(ItemBorder.Rest)
        .BorderWidth(1) // TreeViewItemBorderThemeThickness is 1 in high contrast; elsewhere the border is transparent.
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
