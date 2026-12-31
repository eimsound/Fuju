# `Fuju.Styling`

Generated from Fuju by `tools/docs/ApiReference.cs`; do not edit. [All namespaces](README.md)

| Type | Summary |
|---|---|
| [`BorderStyle`](#borderstyle) | How a node's border is drawn along its sides: whole, dashed, dotted, or by a `Graphics.DashPattern` of its own. |
| [`ListViewStyles`](#listviewstyles) | The looks of `UI.ListView`'s items, matching WinUI's `ListViewItem` Fluent 2 style. |
| [`StateTokens`](#statetokens) | A colour token for each of the four interaction states of one part of a control. |
| [`Style`](#style) | A set of visual properties, each a value or a theme token, with optional state layers and transitions. Used in two ways: as the overrides of a state style, written in place (`.Hover(s => s.Background(...))`), and as a shared, named style built once and applied to many nodes with `.Style(...)`, which is how controls get their look (see `ButtonStyles`). |
| [`StyleProperties`](#styleproperties) | The properties a `Styling.Style` can set, as flags: for transitions and for state styles. |
| [`TableViewStyles`](#tableviewstyles) | The looks of `UI.TableView`'s rows, cells and header: WinUI's `TableView` (`controls/dev/TableView/TableView.xaml`) and its `TabularSurface*` brushes (`controls/dev/CommonStyles/TabularSurfaces_themeresources.xaml`), whose light and dark values are the WinUI tokens named in that file's comments; see `FluentTokens.md`, "Data controls". |
| [`TreeViewStyles`](#treeviewstyles) | The looks of `UI.TreeView`'s items, from WinUI's `TreeView_themeresources.xaml`. |

## BorderStyle

`sealed class BorderStyle : IEquatable<BorderStyle>`

How a node's border is drawn along its sides: whole, dashed, dotted, or by a `Graphics.DashPattern` of its own.

**Constructors**

- `BorderStyle(DashPattern pattern, StrokeCap cap = StrokeCap.Butt)`: A border drawn by a pattern. A pattern that `DashPattern.IsSolid` draws it whole.

**Properties**

- `DashPattern? Pattern { get; }`: The pattern of a border made with one, or `null`.
- `StrokeCap Cap { get; }`: The shape of the ends of a pattern's dashes.
- `bool IsSolid { get; }`: Whether the border is drawn whole.
- `static BorderStyle Dashed { get; }`: Dashes of two or three times the border's width (CSS `dashed`).
- `static BorderStyle Dotted { get; }`: Dots as wide as the border, their own width apart (CSS `dotted`): round ones, or square ones where the border is under three device pixels wide.
- `static BorderStyle Solid { get; }`: A whole border; the default.

**Methods**

- `bool Equals(BorderStyle? other)`: (Inherited documentation.)
- `override bool Equals(object? obj)`: (Inherited documentation.)
- `override int GetHashCode()`: (Inherited documentation.)


## ListViewStyles

`static class ListViewStyles`

The looks of `UI.ListView`'s items, matching WinUI's `ListViewItem` Fluent 2 style.

**Fields**

- `static readonly ColorToken CheckBoxBorder`: The border of a row's empty check box, enabled.
- `static readonly ColorToken CheckBoxBorderDisabled`: The border of a row's empty check box, disabled.
- `static readonly ColorToken CheckBoxFill`: The fill of a row's checked check box, enabled.
- `static readonly ColorToken CheckBoxFillDisabled`: The fill of a row's checked check box, disabled.
- `static readonly ColorToken CheckBoxGlyph`: The check mark of a row's check box, enabled.
- `static readonly ColorToken CheckBoxGlyphDisabled`: The check mark of a row's check box, disabled.
- `static readonly ColorToken DropIndicator`: Drag-and-drop insertion indicator line colour.
- `static readonly ColorToken SelectionIndicator`: Selected item accent pill indicator colour.
- `static readonly ColorToken SelectionIndicatorDisabled`: Selected item accent pill indicator colour when disabled.
- `static readonly MotionToken SelectionIndicatorFade`: How long the accent pill indicator fades in and out: 83 ms, linear.
- `static readonly MotionToken SelectionIndicatorGrow`: How long the accent pill indicator takes to grow, and to shorten while the item is pressed: 167 ms.
- `static readonly StateTokens ItemBackground`: Unselected item backplate fill across rest, hover, pressed and disabled states.
- `static readonly StateTokens ItemBackgroundSelected`: Selected item backplate fill across rest, hover, pressed and disabled states.
- `static readonly StateTokens ItemBorder`: Unselected item border brush (transparent normally, Highlight on hover in high contrast).
- `static readonly StateTokens ItemBorderSelected`: Selected item border brush in high contrast.
- `static readonly StateTokens ItemForeground`: Unselected item text and icon foregrounds across states.
- `static readonly StateTokens ItemForegroundSelected`: Selected item text and icon foregrounds across states.

**Properties**

- `static Style CheckBox { get; }`: A row's check box while its item is not selected.
- `static Style CheckBoxChecked { get; }`: A row's check box while its item is selected.
- `static Style GroupHeader { get; }`: A group's header: 20 px text (`ListViewHeaderItemThemeFontSize`).
- `static Style Item { get; }`: An item's backplate: `CornerRadius`, backgrounds, foregrounds and borders across states.
- `static Style ItemSelected { get; }`: A selected item's backplate.


## StateTokens

`sealed class StateTokens`

A colour token for each of the four interaction states of one part of a control.

**Constructors**

- `StateTokens(ColorToken rest, ColorToken hover, ColorToken pressed, ColorToken disabled)`: A colour token for each of the four interaction states of one part of a control.

**Properties**

- `ColorToken Disabled { get; }`: Disabled.
- `ColorToken Hover { get; }`: Under the pointer.
- `ColorToken Pressed { get; }`: Pressed.
- `ColorToken Rest { get; }`: At rest.


## Style

`sealed class Style`

A set of visual properties, each a value or a theme token, with optional state layers and transitions. Used in two ways: as the overrides of a state style, written in place (`.Hover(s => s.Background(...))`), and as a shared, named style built once and applied to many nodes with `.Style(...)`, which is how controls get their look (see `ButtonStyles`).

**Constructors**

- `Style()`: Creates an empty style.

**Properties**

- `StyleProperties Properties { get; }`: The properties this style sets, not counting its state layers.
- `bool IsFrozen { get; }`: Whether the style can no longer change: a node uses it.

**Methods**

- `Style Background(Color color)`: Sets the background colour.
- `Style Background(ColorToken token)`: Sets the background colour to a theme token.
- `Style BackgroundInsideBorder(bool inside = true)`: Draws the background inside the border (WinUI's `BackgroundSizing="InnerBorderEdge"`) rather than under it, so that a translucent border shows what is behind the node rather than the background.
- `Style Border(float width, Color color)`: Sets a border of one width and colour.
- `Style Border(float width, ColorToken token)`: Sets a border of one width and a colour token.
- `Style Border(float width, StrokeToken token)`: Sets a border of one width and a theme stroke.
- `Style BorderColor(Color color)`: Sets the border colour.
- `Style BorderColor(ColorToken token)`: Sets the border colour to a theme token.
- `Style BorderColor(StrokeToken token)`: Sets the border to a theme stroke, such as Fluent's elevation borders.
- `Style BorderStyle(BorderStyle style)`: Draws the border whole, dashed or dotted (CSS `border-style`), on every side that has a width, round the corners and in whatever colour it has.
- `Style BorderStyle(ThemeToken<BorderStyle> token)`: Draws the border in a style the theme gives.
- `Style BorderWidth(Insets widths)`: Sets a border width per side, in direction-relative terms (start and end follow the layout direction).
- `Style BorderWidth(float width)`: Sets the same border width on every side. Borders are drawn inside the bounds and take no layout space.
- `Style Color(Color color)`: Sets the text colour; the same as `Style.Foreground`.
- `Style Color(ColorToken token)`: Sets the text colour to a theme token; the same as `Style.Foreground`.
- `Style CornerRadius(CornerRadii radii)`: Rounds each physical corner by its own radius; the corners stay where they are in right-to-left layout.
- `Style CornerRadius(MetricToken token)`: Rounds every corner by a theme metric, such as `ThemeMetrics.CornerRadius`.
- `Style CornerRadius(RelativeCornerRadii radii)`: Rounds each corner by its own radius in start/end terms, which mirror in right-to-left layout: `.CornerRadius(RelativeCornerRadii.Start(4))` for the first part of a segmented control.
- `Style CornerRadius(float radius)`: Rounds every corner by the same radius.
- `Style Cursor(CursorShape cursor)`: Sets the cursor the node gets when the style is applied to it.
- `Style Disabled(Action<Style> layer)`: Overrides paint properties while the node or an ancestor is disabled; the other states then do not apply.
- `Style DragOver(Action<Style> layer)`: Overrides paint properties while a compatible drag is over the node and the node is its drop target (see `.DropTarget(...)`). Takes precedence over every other state but disabled, as the node modifier `.DragOver(...)` does; in a style picked by a function it is that style's drag-over look.
- `Style Elevation(ElevationToken token)`: Casts the shadow of a depth, drawn with the scene's shadow primitive under the node's rounded bounds and cut out where the node is, so a translucent background does not show it.
- `Style FocusVisible(Action<Style> layer)`: Overrides paint properties while the node has keyboard focus. Takes precedence over `Style.Focused`.
- `Style FocusVisual()`: Draws Fluent's focus visual: an outer band of `ThemeColors.FocusOuter` around an inner one of `ThemeColors.FocusInner`, with the widths and margin of `Theming.ThemeMetrics` (2, 1 and 3).
- `Style FocusVisual(ColorToken outer, ColorToken inner)`: Draws a two-band focus visual in theme colours, with Fluent's widths and margin.
- `Style FocusVisual(float horizontal, float vertical)`: Draws Fluent's focus visual with a control's own `FocusVisualMargin`: it starts `horizontal` outside the bounds at the sides and `vertical` above and below (WinUI's `FocusVisualMargin="-7,-3,-7,-3"` is 7 and 3).
- `Style Focused(Action<Style> layer)`: Overrides paint properties while the node has focus. Takes precedence over hover and pressed.
- `Style Font(FontFamily family)`: Sets the font family list, inherited by text in the subtree.
- `Style FontFeatures(FontFeatures features)`: Sets OpenType feature settings, such as `FontFeatures.TabularFigures`, inherited by text in the subtree and combined per feature with those its ancestors set: the nearer setting of a feature wins.
- `Style FontSize(float size)`: Sets the font size in logical pixels, inherited by text in the subtree.
- `Style FontVariations(FontVariations variations)`: Sets variable font axis settings, such as `FontVariations.Width(85)`, inherited by text in the subtree and combined per axis with those its ancestors set: the nearer setting of an axis wins.
- `Style FontWeight(int weight)`: Sets the font weight (100 to 900), inherited by text in the subtree.
- `Style Foreground(Color color)`: Sets the foreground colour: the colour of text in this node and its descendants that set none.
- `Style Foreground(ColorToken token)`: Sets the foreground colour to a theme token.
- `Style Hover(Action<Style> layer)`: Overrides paint properties while the pointer is over the node.
- `Style Italic(bool italic = true)`: Sets whether text in the subtree is italic.
- `Style Language(string? language)`: Sets the language of the text in the subtree, as a BCP 47 tag (`"ja"`, `"zh-Hans"`, `"en-GB"`); `null` inherits it from the parent, and at the root from `Window.Language`. See `Modifiers.Language`.
- `Style LetterSpacing(float em)`: Sets the space added after each character, in ems (fractions of the font size: 0.05 adds a twentieth of it), inherited by text in the subtree; negative tightens.
- `Style LineHeight(float height)`: Sets the line height in logical pixels, inherited; `Single.NaN` for the font's own.
- `Style Opacity(float opacity)`: Sets the opacity of the node and its subtree as one group, from 0 to 1: below one, the subtree is composited through an offscreen layer (see `Node.GroupOpacity`).
- `Style OpticalSizing(OpticalSizing sizing)`: Sets whether a variable font's optical size follows the font size, inherited by text in the subtree.
- `Style Padding(Insets padding)`: Sets the padding the node gets when the style is applied to it, in direction-relative terms (start and end follow the layout direction). A fixed value: padding belongs to layout.
- `Style Pressed(Action<Style> layer)`: Overrides paint properties while the node is pressed. Takes precedence over hover.
- `Style Ring(Color color, float width = 2f, float offset = 1f)`: Draws a ring around the outside of the node, above its content, such as a focus ring. It takes no layout space and follows the node's corner radii.
- `Style Rotate(float degrees)`: Turns the node and its subtree about its transform origin by an angle in degrees, clockwise on screen, without layout: where it is drawn, hit and reported to accessibility. A transition turns it through the angles between, so that 0 to 360 is a whole turn.
- `Style Scale(float scale)`: Scales the node and its subtree about its transform origin (its centre unless `Style.TransformOrigin` says otherwise), without layout: where it is drawn, hit and reported to accessibility.
- `Style Scale(float x, float y)`: Scales the node and its subtree on each axis about its transform origin, without layout; a negative scale mirrors it. See `Style.Scale`.
- `Style Shadow(Elevation elevation)`: Casts explicit shadows.
- `Style TextEdges(TextTopEdge top, TextBottomEdge bottom)`: Sets where a text's box starts above its first line and ends below its last (the `.TextEdges(...)` modifier), inherited by text in the subtree.
- `Style TextSpacingTrim(TextSpacingTrim trim)`: Sets whether adjacent full-width Chinese and Japanese punctuation marks give up the blank between them (`TextSpacingTrim.Normal`, the default), inherited by text in the subtree.
- `Style TextStyle(TextStyleToken token)`: Sets an entry of the theme's type ramp, inherited, such as `FluentTextStyles.Body`.
- `Style Transform(in AffineTransform matrix)`: Maps the node and its subtree by an affine matrix, after its scale and turn, about its transform origin, without layout: a skew, or a map given whole. A transition moves each of its six numbers on its own.
- `Style TransformOrigin(float x, float y)`: The point the node scales and turns about, as a fraction of its box: (0, 0) its top-left corner, (0.5, 0.5) its centre, the default. Physical, as the translation is.
- `Style Transition(StyleProperties properties, Motion motion)`: Animates changes of some properties over a duration and curve, including those caused by state changes.
- `Style Transition(StyleProperties properties, MotionToken motion)`: Animates changes of some properties with a theme motion, such as `ThemeMotion.StateChange`.
- `Style Transition(StyleProperties properties, Spring spring)`: Animates changes of some properties on a spring.
- `Style Transition(StyleProperties properties, ThemeToken<Spring> spring)`: Animates changes of some properties on a spring each theme defines: a design's spring tokens, set per theme with `ThemeBuilder.Set`.
- `Style Translate(float x, float y)`: Moves the node and its subtree, without layout: where it is drawn, hit and reported to accessibility. The offset is physical: a positive x moves right in right-to-left layout too.
- `void Freeze()`: Freezes the style, as its first use by a node does: from then on it can be shared and not changed. A style built once in a static property is frozen there, so that a mistake shows at once.


## StyleProperties

`[Flags] enum StyleProperties : uint`

The properties a `Styling.Style` can set, as flags: for transitions and for state styles.

**Fields**

- `Background = 1`: The background colour.
- `BackgroundSizing = 1024`: Whether the background is drawn inside the border rather than under it.
- `BorderColor = 2`: The border colour or brush.
- `BorderStyle = 16384`: Whether the border is whole, dashed or dotted.
- `BorderWidths = 4`: The border widths.
- `Colors = 19`: The colours: background, border and foreground.
- `CornerRadii = 8`: The corner radii.
- `FontFamily = 65536`: The font family, inherited. Changes layout.
- `FontFeatures = 8388608`: OpenType feature settings, inherited and combined per feature. Changes layout.
- `FontSize = 131072`: The font size, inherited. Changes layout.
- `FontVariations = 16777216`: Variable font axis settings, inherited and combined per axis. Changes layout.
- `FontWeight = 262144`: The font weight, inherited. Changes layout.
- `Foreground = 16`: The foreground (text) colour, inherited by descendants.
- `Italic = 524288`: Italic or not, inherited. Changes layout.
- `Language = 4194304`: The language of the text (a BCP 47 tag), inherited. Changes layout: it steers font fallback and shaping.
- `LetterSpacing = 33554432`: The letter spacing, inherited. Changes layout.
- `LineHeight = 1048576`: The line height, inherited. Changes layout.
- `Matrix = 4096`: An affine map of the node and its subtree, after its scale and turn, about its transform origin; applied when painting and hit testing.
- `None = 0`: None.
- `Opacity = 32`: The opacity of the node and its subtree.
- `OpticalSizing = 67108864`: Whether a variable font's optical size follows the font size, inherited. Changes layout.
- `Paint = 65535`: Every property that only changes how a node is painted; these are the ones state styles may set.
- `Ring = 256`: The ring drawn around the node, such as the focus visual.
- `Rotation = 2048`: The turn of the node and its subtree about its transform origin, applied when painting and hit testing.
- `Scale = 128`: The scale of the node and its subtree on each axis about its transform origin, applied when painting and hit testing.
- `Shadow = 512`: The shadow.
- `Text = 536805376`: The inherited text properties that change layout.
- `TextEdges = 268435456`: Where a text's box starts above its first line and ends below its last, inherited. Changes layout.
- `TextSpacingTrim = 134217728`: Whether adjacent full-width punctuation marks give up the blank between them, inherited. Changes layout.
- `TextStyle = 2097152`: A text style token (family, size, line height and weight at once), inherited. Changes layout.
- `Transform = 14528`: Everything that transforms the node: translation, scale, turn, matrix and transform origin.
- `TransformOrigin = 8192`: The point the node scales and turns about, as a fraction of its box.
- `Translation = 64`: The translation of the node and its subtree, applied when painting and hit testing.


## TableViewStyles

`static class TableViewStyles`

The looks of `UI.TableView`'s rows, cells and header: WinUI's `TableView` (`controls/dev/TableView/TableView.xaml`) and its `TabularSurface*` brushes (`controls/dev/CommonStyles/TabularSurfaces_themeresources.xaml`), whose light and dark values are the WinUI tokens named in that file's comments; see `FluentTokens.md`, "Data controls".

**Fields**

- `static readonly ColorToken Divider`: The 1 px grid lines: under each row, at each cell's end edge, under the header and around the table (`TabularSurfaceGridLineBrush`, `…HeaderSeparatorBrush`, `…OuterBorderBrush`: `DividerStrokeColorDefault`, GrayText in high contrast).
- `static readonly ColorToken HeaderForegroundStatic`: The text of a header that does not sort: `TabularSurfaceHeaderForegroundBrush` (WindowText in high contrast).
- `static readonly ColorToken HeaderGlyph`: The sort indicator and the sort priority: `SortIndicatorForeground` (`TextFillColorPrimary`, WindowText in high contrast).
- `static readonly ColorToken ResizeLine`: The resize gripper's 1 px line, shown while it is dragged: `ResizeGripperSeparatorBrush` (`ControlStrongStrokeColorDefault`, Highlight in high contrast).
- `static readonly ColorToken RowForegroundSelected`: A selected row's text: `TabularSurfaceRowForegroundSelected` (`TextFillColorPrimary`; the high-contrast outline states leave the text WindowText).
- `static readonly StateTokens GroupHeaderBackground`: A group's header: transparent at rest, `TableViewGroupHeaderBackgroundPointerOverBrush` (`SubtleFillColorSecondary`) and `…PressedBrush` (`SubtleFillColorTertiary`); ButtonFace, and Highlight under the pointer and pressed, in high contrast.
- `static readonly StateTokens GroupHeaderForeground`: A group's header's text and chevron: `TableViewGroupHeaderForegroundBrush` (`TextFillColorPrimary`); ButtonText, and HighlightText over Highlight, in high contrast.
- `static readonly StateTokens HeaderBackground`: A sortable header's fill: transparent at rest and under the pointer (WinUI's `PointerOver` state sets nothing), `TabularSurfaceHeaderBackgroundPressed` (`SubtleFillColorTertiary`) pressed; in high contrast ButtonFace (`…BackgroundSortable`), Highlight under the pointer and pressed.
- `static readonly StateTokens HeaderForeground`: A sortable header cell's text: `TabularSurfaceHeaderForeground`, `…PointerOver`, `…Pressed` (`TextFillColorSecondary`; in high contrast ButtonText, HighlightText under the pointer and pressed); disabled `TabularSurfaceRowForegroundDisabledBrush`.
- `static readonly StateTokens RowBackground`: A row's backplate, inset 3,2,3,2 (`TableViewSelectionIndicatorMargin`) and rounded 4: `TabularSurfaceRowBackground`, `…PointerOver`, `…Pressed`, `…Disabled`. In high contrast the row keeps its resting Window fill in every state (the `HighContrast*` states change only the outline).
- `static readonly StateTokens RowBackgroundSelected`: A selected row's backplate: `TabularSurfaceRowBackgroundSelected`, `…SelectedPointerOver`, `…SelectedPressed`, `…SelectedDisabled`; Window in high contrast.
- `static readonly StateTokens RowForeground`: A row's text: `TabularSurfaceRowForeground` (`TextFillColorPrimary`, WindowText in high contrast) in every state; `…Disabled` (`TextFillColorDisabled`, GrayText).
- `static readonly StateTokens RowOutline`: The 1 px outline of a row's backplate (`PART_SelectionIndicator`) when the row is not selected: none in light and dark; in high contrast Highlight under the pointer and pressed (`HighContrastPointerOver`, `HighContrastPressed`).
- `static readonly StateTokens SelectionOutline`: The selection indicator, a 1 px outline of the selected row's backplate: `TabularSurfaceSelectionIndicatorBrush` (`AccentFillColorDefault`); in high contrast Highlight (`HighContrastSelected`), ButtonText under the pointer and pressed; disabled `TabularSurfaceSelectionIndicatorDisabledBrush` (`AccentFillColorDisabled`, GrayText).

**Properties**

- `static ColorToken SelectionIndicator { get; }`: The selection indicator at rest: `TableViewStyles.SelectionOutline`'s resting colour.
- `static Style GroupHeader { get; }`: The style of a group's header.
- `static Style Header { get; }`: A header cell of a column that does not sort: WinUI keeps it in its `Normal` state.
- `static Style HeaderSortable { get; }`: A header cell of a sortable column.
- `static Style Row { get; }`: A row: the text colours per state; the row draws its backplate and outline itself (`TableViewStyles.RowBackground`).
- `static Style RowSelected { get; }`: A selected row.


## TreeViewStyles

`static class TreeViewStyles`

The looks of `UI.TreeView`'s items, from WinUI's `TreeView_themeresources.xaml`.

**Fields**

- `static readonly ColorToken DropIndicator`: The line or outline shown where a dragged item would drop (`SystemControlHighlightAccentBrush` / Highlight).
- `static readonly ColorToken SelectionIndicator`: `TreeViewItemSelectionIndicatorForeground`; disabled: `…ForegroundDisabled`.
- `static readonly ColorToken SelectionIndicatorDisabled`: `TreeViewItemSelectionIndicatorForegroundDisabled`.
- `static readonly StateTokens ItemBackground`: `TreeViewItemBackground`, `…PointerOver`, `…Pressed`, `…Disabled`.
- `static readonly StateTokens ItemBackgroundSelected`: `TreeViewItemBackgroundSelected`, `…SelectedPointerOver`, `…SelectedPressed`, `…SelectedDisabled`.
- `static readonly StateTokens ItemBorder`: `TreeViewItemBorderBrush` in high contrast (the border is 0 px elsewhere): Highlight under the pointer and selected.
- `static readonly StateTokens ItemBorderSelected`: A selected item's border in high contrast: `TreeViewItemBorderBrushSelected` (Highlight), ButtonText under the pointer.
- `static readonly StateTokens ItemForeground`: `TreeViewItemForeground`, `…PointerOver`, `…Pressed` (secondary), `…Disabled`; also the chevron's colour.
- `static readonly StateTokens ItemForegroundSelected`: `TreeViewItemForegroundSelected`, `…SelectedPointerOver`, `…SelectedPressed`, `…SelectedDisabled`.

**Properties**

- `static Style Item { get; }`: An item's backplate: `ControlCornerRadius`, the background and text of each state.
- `static Style ItemSelected { get; }`: A selected item's backplate.
