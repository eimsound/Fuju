using Fuju.Theming;

namespace Fuju.Styling;

/// <summary>
/// The looks of <see cref="UI.TableView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, TableViewColumn{T}[])"/>'s rows, cells and header: WinUI's <c>TableView</c>
/// (<c>controls/dev/TableView/TableView.xaml</c>) and its <c>TabularSurface*</c> brushes
/// (<c>controls/dev/CommonStyles/TabularSurfaces_themeresources.xaml</c>), whose light and dark values are the WinUI
/// tokens named in that file's comments; see <c>FluentTokens.md</c>, "Data controls".
/// </summary>
public static class TableViewStyles
{
    private static Style? s_groupHeader, s_row, s_rowSelected, s_header, s_headerSortable;

    /// <summary>
    /// A row's backplate, inset 3,2,3,2 (<c>TableViewSelectionIndicatorMargin</c>) and rounded 4:
    /// <c>TabularSurfaceRowBackground</c>, <c>…PointerOver</c>, <c>…Pressed</c>, <c>…Disabled</c>. In high contrast the row
    /// keeps its resting Window fill in every state (the <c>HighContrast*</c> states change only the outline).
    /// </summary>
    public static readonly StateTokens RowBackground = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>A selected row's backplate: <c>TabularSurfaceRowBackgroundSelected</c>, <c>…SelectedPointerOver</c>, <c>…SelectedPressed</c>, <c>…SelectedDisabled</c>; Window in high contrast.</summary>
    public static readonly StateTokens RowBackgroundSelected = new(
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window));

    /// <summary>A row's text: <c>TabularSurfaceRowForeground</c> (<c>TextFillColorPrimary</c>, WindowText in high contrast) in every state; <c>…Disabled</c> (<c>TextFillColorDisabled</c>, GrayText).</summary>
    public static readonly StateTokens RowForeground = new(
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.WindowText),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.WindowText),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.WindowText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary>A selected row's text: <c>TabularSurfaceRowForegroundSelected</c> (<c>TextFillColorPrimary</c>; the high-contrast outline states leave the text WindowText).</summary>
    public static readonly ColorToken RowForegroundSelected = CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.WindowText);

    /// <summary>
    /// The 1 px outline of a row's backplate (<c>PART_SelectionIndicator</c>) when the row is not selected: none in light
    /// and dark; in high contrast Highlight under the pointer and pressed (<c>HighContrastPointerOver</c>, <c>HighContrastPressed</c>).
    /// </summary>
    public static readonly StateTokens RowOutline = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Transparent),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Transparent));

    /// <summary>
    /// The selection indicator, a 1 px outline of the selected row's backplate: <c>TabularSurfaceSelectionIndicatorBrush</c>
    /// (<c>AccentFillColorDefault</c>); in high contrast Highlight (<c>HighContrastSelected</c>), ButtonText under the
    /// pointer and pressed; disabled <c>TabularSurfaceSelectionIndicatorDisabledBrush</c> (<c>AccentFillColorDisabled</c>, GrayText).
    /// </summary>
    public static readonly StateTokens SelectionOutline = new(
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.AccentDisabled, HighContrastRole.GrayText));

    /// <summary>The selection indicator at rest: <see cref="SelectionOutline"/>'s resting colour.</summary>
    public static ColorToken SelectionIndicator => SelectionOutline.Rest;

    /// <summary>
    /// The 1 px grid lines: under each row, at each cell's end edge, under the header and around the table
    /// (<c>TabularSurfaceGridLineBrush</c>, <c>…HeaderSeparatorBrush</c>, <c>…OuterBorderBrush</c>: <c>DividerStrokeColorDefault</c>, GrayText in high contrast).
    /// </summary>
    public static readonly ColorToken Divider = CustomTokens.DefineAlias(ThemeColors.Divider, HighContrastRole.GrayText);

    /// <summary>The resize gripper's 1 px line, shown while it is dragged: <c>ResizeGripperSeparatorBrush</c> (<c>ControlStrongStrokeColorDefault</c>, Highlight in high contrast).</summary>
    public static readonly ColorToken ResizeLine = CustomTokens.DefineAlias(ThemeColors.StrongBorder, HighContrastRole.Highlight);

    /// <summary>
    /// A sortable header cell's text: <c>TabularSurfaceHeaderForeground</c>, <c>…PointerOver</c>, <c>…Pressed</c>
    /// (<c>TextFillColorSecondary</c>; in high contrast ButtonText, HighlightText under the pointer and pressed); disabled
    /// <c>TabularSurfaceRowForegroundDisabledBrush</c>.
    /// </summary>
    public static readonly StateTokens HeaderForeground = new(
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.HighlightText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.HighlightText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary>The text of a header that does not sort: <c>TabularSurfaceHeaderForegroundBrush</c> (WindowText in high contrast).</summary>
    public static readonly ColorToken HeaderForegroundStatic = CustomTokens.DefineAlias(ThemeColors.ForegroundSecondary, HighContrastRole.WindowText);

    /// <summary>
    /// A sortable header's fill: transparent at rest and under the pointer (WinUI's <c>PointerOver</c> state sets nothing),
    /// <c>TabularSurfaceHeaderBackgroundPressed</c> (<c>SubtleFillColorTertiary</c>) pressed; in high contrast ButtonFace
    /// (<c>…BackgroundSortable</c>), Highlight under the pointer and pressed.
    /// </summary>
    public static readonly StateTokens HeaderBackground = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>The sort indicator and the sort priority: <c>SortIndicatorForeground</c> (<c>TextFillColorPrimary</c>, WindowText in high contrast).</summary>
    public static readonly ColorToken HeaderGlyph = CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.WindowText);

    /// <summary>
    /// A group's header: transparent at rest, <c>TableViewGroupHeaderBackgroundPointerOverBrush</c>
    /// (<c>SubtleFillColorSecondary</c>) and <c>…PressedBrush</c> (<c>SubtleFillColorTertiary</c>); ButtonFace, and Highlight
    /// under the pointer and pressed, in high contrast.
    /// </summary>
    public static readonly StateTokens GroupHeaderBackground = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonFace),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.ButtonFace));

    /// <summary>A group's header's text and chevron: <c>TableViewGroupHeaderForegroundBrush</c> (<c>TextFillColorPrimary</c>); ButtonText, and HighlightText over Highlight, in high contrast.</summary>
    public static readonly StateTokens GroupHeaderForeground = new(
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.ButtonText),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.HighlightText),
        CustomTokens.DefineAlias(ThemeColors.Foreground, HighContrastRole.HighlightText),
        CustomTokens.DefineAlias(ThemeColors.ForegroundDisabled, HighContrastRole.GrayText));

    /// <summary>The style of a group's header.</summary>
    public static Style GroupHeader => s_groupHeader ??= Freeze(new Style()
        .Background(GroupHeaderBackground.Rest)
        .Foreground(GroupHeaderForeground.Rest)
        .Hover(static s => s.Background(GroupHeaderBackground.Hover).Foreground(GroupHeaderForeground.Hover))
        .Pressed(static s => s.Background(GroupHeaderBackground.Pressed).Foreground(GroupHeaderForeground.Pressed))
        .Disabled(static s => s.Background(GroupHeaderBackground.Disabled).Foreground(GroupHeaderForeground.Disabled)));

    /// <summary>A row: the text colours per state; the row draws its backplate and outline itself (<see cref="RowBackground"/>).</summary>
    public static Style Row => s_row ??= Freeze(new Style()
        .Foreground(RowForeground.Rest)
        .Hover(static s => s.Foreground(RowForeground.Hover))
        .Pressed(static s => s.Foreground(RowForeground.Pressed))
        .Disabled(static s => s.Foreground(RowForeground.Disabled)));

    /// <summary>A selected row.</summary>
    public static Style RowSelected => s_rowSelected ??= Freeze(new Style()
        .Foreground(RowForegroundSelected)
        .Hover(static s => s.Foreground(RowForegroundSelected))
        .Pressed(static s => s.Foreground(RowForegroundSelected))
        .Disabled(static s => s.Foreground(RowForeground.Disabled)));

    /// <summary>A header cell of a column that does not sort: WinUI keeps it in its <c>Normal</c> state.</summary>
    public static Style Header => s_header ??= Freeze(new Style()
        .Foreground(HeaderForegroundStatic)
        .Disabled(static s => s.Foreground(HeaderForeground.Disabled)));

    /// <summary>A header cell of a sortable column.</summary>
    public static Style HeaderSortable => s_headerSortable ??= Freeze(new Style()
        .Background(HeaderBackground.Rest)
        .Foreground(HeaderForeground.Rest)
        .Hover(static s => s.Background(HeaderBackground.Hover).Foreground(HeaderForeground.Hover))
        .Pressed(static s => s.Background(HeaderBackground.Pressed).Foreground(HeaderForeground.Pressed))
        .Disabled(static s => s.Background(HeaderBackground.Disabled).Foreground(HeaderForeground.Disabled)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}
