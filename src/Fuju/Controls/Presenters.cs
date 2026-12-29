using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// How the core's popups look: the surface of a flyout (<c>.Flyout(...)</c>), of a menu and of a tooltip, the room they
/// leave for their shadow, the material behind them and how they enter and leave. The core keeps what they do: where they
/// open and stay on screen, how they are dismissed, where focus goes, what assistive technology is told.
/// </summary>
/// <remarks>
/// A design supplies its own through <see cref="Design.Popups"/>, overriding what it draws differently. This class's own
/// look is plain: the core's surface colours (<see cref="ThemeColors.Surface"/>, <see cref="ThemeColors.SurfaceBorder"/>),
/// a small radius, the popup shadow (<see cref="ThemeElevation.Popup"/>), no material and no motion.
/// </remarks>
public class PopupPresenter
{
    private Style? _surface;
    private Style? _toolTip;

    /// <summary>The gap between a flyout or menu and the node it opens from.</summary>
    public virtual float TargetGap => 4; // Ours: a hairline of air between the target and its popup.

    /// <summary>The room around a flyout's or menu's surface for its shadow, inside the popup.</summary>
    public virtual float ShadowMargin => 24; // Ours: wide enough for the popup elevation's blur and offset.

    /// <summary>The room around a tooltip's surface for its shadow.</summary>
    public virtual float ToolTipShadowMargin => 24; // Ours: as for the other popups.

    /// <summary>What shows behind a flyout; <see cref="Backdrop.Solid"/>, the surface's own fill, by default.</summary>
    public virtual Backdrop FlyoutBackdrop => Backdrop.Solid;

    /// <summary>What shows behind a menu.</summary>
    public virtual Backdrop MenuBackdrop => Backdrop.Solid;

    /// <summary>What shows behind a tooltip.</summary>
    public virtual Backdrop ToolTipBackdrop => Backdrop.Solid;

    /// <summary>The style of a popup's surface, which the default <see cref="Flyout(Node)"/> and <see cref="MenuPresenter.Surface"/> apply.</summary>
    public virtual Style Surface => _surface ??= Frozen(new Style()
        .Background(ThemeColors.Surface)
        .Border(1, ThemeColors.SurfaceBorder)
        .Foreground(ThemeColors.Foreground)
        .BackgroundInsideBorder()
        .CornerRadius(6) // Ours: a soft corner, smaller than a window's.
        .Elevation(ThemeElevation.Popup));

    /// <summary>
    /// A flyout's surface around the content the application gave it. Content taller or wider than the surface allows
    /// must scroll: the default puts it in a scroll view (<c>UI.ScrollView</c>) that takes no focus.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <returns>The surface, the root of the popup.</returns>
    public virtual Node Flyout(Node content)
    {
        ScrollViewNode scroll = UI.ScrollView(UI.Stack(content).Padding(12)); // Ours: room for the content to breathe.
        scroll.Focusable(false);
        return UI.Stack(scroll).Style(Surface).MinWidth(96).MaxWidth(456).MinHeight(40).MaxHeight(758); // Ours: bounds that keep a flyout a flyout.
    }

    /// <summary>
    /// The surface of a flyout with options of its own. The default takes the surface <see cref="Flyout(Node)"/> makes,
    /// sets the bounds the options give on it, and their padding on the node the content was put in. A design whose
    /// flyout is made otherwise overrides it.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="options">What differs from the design's flyouts.</param>
    /// <returns>The surface, the root of the popup.</returns>
    public virtual Node Flyout(Node content, FlyoutOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Node surface = Flyout(content);
        if (options.Padding is { } padding)
            content.Parent?.Padding(padding);
        if (options.MinWidth is { } minWidth)
            surface.MinWidth(minWidth);
        if (options.MaxWidth is { } maxWidth)
            surface.MaxWidth(maxWidth);
        if (options.MinHeight is { } minHeight)
            surface.MinHeight(minHeight);
        if (options.MaxHeight is { } maxHeight)
            surface.MaxHeight(maxHeight);
        return surface;
    }

    /// <summary>A tooltip's surface around its content, which is short text or a small node.</summary>
    /// <param name="content">The content.</param>
    /// <returns>The surface, the root of the popup.</returns>
    public virtual Node ToolTip(Node content) =>
        UI.Stack(content).Padding(8, 4, 8, 5).MaxWidth(320).Style(_toolTip ??= Frozen(new Style() // Ours: a compact label.
            .Background(ThemeColors.Surface)
            .Border(1, ThemeColors.SurfaceBorder)
            .Foreground(ThemeColors.Foreground)
            .BackgroundInsideBorder()
            .CornerRadius(4) // Ours: tighter than a flyout's.
            .FontSize(12)
            .Elevation(ThemeElevation.Popup)));

    /// <summary>Gives a flyout's surface its entrance and exit, as it opens in <paramref name="popup"/>; none by default.</summary>
    /// <param name="surface">The surface <see cref="Flyout(Node)"/> made, or the drop-down of a control that opens like a flyout.</param>
    /// <param name="popup">The popup, which says which side of its target it opened on (<see cref="PopupNode.OpeningDirection"/>).</param>
    /// <returns>The surface.</returns>
    public virtual Node AnimateFlyout(Node surface, PopupNode popup) => surface;

    /// <summary>Gives a menu's or submenu's surface its entrance and exit; none by default.</summary>
    /// <param name="surface">The surface <see cref="MenuPresenter.Surface"/> made.</param>
    /// <param name="popup">The popup.</param>
    /// <returns>The surface.</returns>
    public virtual Node AnimateMenu(Node surface, PopupNode popup) => surface;

    /// <summary>Gives a tooltip's surface its entrance and exit; none by default.</summary>
    /// <param name="surface">The surface <see cref="ToolTip"/> made.</param>
    /// <returns>The surface.</returns>
    public virtual Node AnimateToolTip(Node surface) => surface;

    /// <summary>Freezes a style made once, so that it can be shared.</summary>
    protected static Style Frozen(Style style)
    {
        ArgumentNullException.ThrowIfNull(style);
        style.Freeze();
        return style;
    }
}

/// <summary>
/// How the core's drawn menus look: a menu's surface, its items, separators and headers, where a submenu opens beside its item, and
/// a menu bar's items. The core keeps what they do: the keyboard, type-ahead, submenu timing, invoking entries in the code
/// that attached them, the system's own menus where it has them, and what assistive technology is told.
/// </summary>
/// <remarks>
/// A design supplies its own through <see cref="Design.Menus"/>. The default lays an item out as a row: a column for check
/// marks when any entry of the menu is checkable, a column for icons when any has one, the text, the accelerator and a
/// submenu's arrow. A design can keep that row and change only its styles and spacing, or build items of its own in
/// <see cref="Item"/>.
/// </remarks>
public class MenuPresenter
{
    private Style? _item;
    private Style? _secondary;
    private Style? _separator;
    private Style? _openItem;
    private Style? _openItemSource;
    private Style? _openSecondary;
    private Style? _openSecondarySource;
    private Style? _barItem;
    private Style? _openBarItem;

    /// <summary>
    /// A menu's surface around its entries. <paramref name="entries"/> is the column of entries, inside
    /// <paramref name="scroll"/>, which takes no focus; the default pads the column and puts the scroll view in
    /// <see cref="PopupPresenter.Surface"/>.
    /// </summary>
    /// <param name="scroll">The scroll view around the entries.</param>
    /// <param name="entries">The column of entries.</param>
    /// <returns>The surface, the root of the menu's popup.</returns>
    public virtual Node Surface(ScrollViewNode scroll, ColumnLayout entries)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(entries);
        entries.Padding(0, 4, 0, 4); // Ours: as much air as between items.
        return UI.Stack(scroll).Style(AppTheme.Design.Popups.Surface).MinWidth(96).MinHeight(32); // Ours: a menu is at least a short word wide.
    }

    /// <summary>
    /// A menu's header: the text that names the entries after it. It is not a row (the core attaches no click, focus or
    /// traversal to it, and leaves it out of the semantic tree, where it names the group of its entries), so a presenter
    /// only decides how the words look. The default is the accelerator's size in the secondary colour, starting where an
    /// item's content starts.
    /// </summary>
    /// <param name="entry">The header entry.</param>
    /// <returns>The node placed in the menu.</returns>
    public virtual Node Header(MenuEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Node text = Label(entry, AcceleratorSize).Style(SecondaryStyle);
        // Ours: secondary text a step below the items', starting where an item's content starts, with air above it.
        Insets inset = new(ItemMargin.Start + ItemPadding.Start, 8, ItemMargin.End + ItemPadding.End, 4);
        return UI.Stack(text).Padding(inset).AlignItems(Align.Stretch);
    }

    /// <summary>
    /// A group of entries: the items and headers between two separators, or between a separator and the menu's start or
    /// end. The default returns the column as it is. A design whose groups are surfaces of their own (Material's
    /// grouped menus, whose corners round by the group's place) wraps it, and may make <see cref="Separator"/> a gap.
    /// </summary>
    /// <remarks>
    /// The core keeps what the entries do inside the wrapper: the arrows and type-ahead walk the items of every group as
    /// one list, and a header still names its own entries. Runs with no entry (separators next to each other, or at an
    /// end) are no group. Only Fuju's drawn menus have groups; a system's own menu shows separators.
    /// <para>
    /// When a group is wrapped, its own shadow shows around it: the menu's scroll view lets its content paint into the
    /// popup's margin (<see cref="PopupPresenter.ShadowMargin"/>) on each side the entries are not scrolled past, so a
    /// design whose <see cref="Surface"/> draws nothing around the scroll view needs nothing more. What is scrolled out
    /// of view is not drawn there, nor the shadow beyond an edge the entries continue past.
    /// </para>
    /// </remarks>
    /// <param name="entries">The group's column of entries, laid out as the menu's column lays them out.</param>
    /// <param name="index">Which group, from 0 at the top.</param>
    /// <param name="count">How many groups the menu has.</param>
    /// <returns>The node placed in the menu's column.</returns>
    public virtual Node Group(ColumnLayout entries, int index, int count) => entries;

    /// <summary>A separator between groups of entries.</summary>
    /// <returns>The separator, across the menu.</returns>
    public virtual Node Separator() =>
        UI.Stack(UI.Stack().Height(1).Style(SeparatorStyle)).Padding(0, 4, 0, 4).AlignItems(Align.Stretch); // Ours: a hairline with the items' air.

    /// <summary>
    /// The nodes of an entry that is neither a separator nor a header: the row the pointer and keyboard act on, which the core makes
    /// clickable and enables or disables, and the node placed in the menu, which may be the row or contain it.
    /// </summary>
    /// <param name="entry">The entry: a <see cref="MenuFlyoutItemEntry"/>, <see cref="ToggleMenuFlyoutItemEntry"/>, <see cref="RadioMenuFlyoutItemEntry"/> or <see cref="MenuFlyoutSubItemEntry"/>.</param>
    /// <param name="checkColumn">Whether some entry of the menu is checkable, so that every item keeps room for a check mark.</param>
    /// <param name="iconColumn">Whether some entry of the menu has an icon, so that every item keeps room for one.</param>
    /// <returns>The row and the node placed in the menu.</returns>
    public virtual MenuFlyoutItemNodes Item(MenuEntry entry, bool checkColumn, bool iconColumn)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var row = new RowLayout();
        if (checkColumn)
        {
            Node mark = entry switch
            {
                ToggleMenuFlyoutItemEntry toggle => UI.Icon(Glyphs.Checkmark).Width(12).Height(12).Opacity(() => toggle.IsChecked() ? 1 : 0),
                RadioMenuFlyoutItemEntry radio => UI.Icon(Glyphs.Dot).Width(12).Height(12).Opacity(() => radio.IsSelected() ? 1 : 0),
                _ => UI.Spacer().Width(12).Height(12),
            };
            row.Add(UI.Stack(mark).Padding(end: CheckGap));
        }

        if (iconColumn)
        {
            Node icon = entry.IconContent is { } slot ? UI.Icon(slot) : UI.Spacer().Width(16).Height(16);
            row.Add(UI.Stack(icon).Padding(end: IconGap));
        }

        row.Add(Label(entry, TextSize).Grow());
        if (entry.Accelerator is { } accelerator)
        {
            TextNode accel = UI.Text(accelerator).FontSize(AcceleratorSize).Style(SecondaryStyle);
            accel.InteractionStateFrom(row);
            row.Add(UI.Stack(accel).Padding(start: TrailingGap));
        }

        if (entry is MenuFlyoutSubItemEntry opener)
        {
            IconNode arrow = UI.Icon(Glyphs.ChevronEnd).Width(12).Height(12).Style(() => opener.IsOpen ? OpenSecondaryStyle : SecondaryStyle);
            arrow.InteractionStateFrom(row);
            row.Add(UI.Stack(arrow).Padding(start: TrailingGap));
        }

        // The marks, icon and arrow centred on the label's letters, the accelerator on its baseline, the whole centred in the item.
        row.AlignItems(Align.Baseline).Padding(ItemPadding).MinHeight(ItemMinHeight);
        if (entry is MenuFlyoutSubItemEntry sub)
            row.Style(() => sub.IsOpen ? OpenItemStyle : ItemStyle);
        else
            row.Style(ItemStyle);
        return new MenuFlyoutItemNodes(row, UI.Stack(row).Padding(ItemMargin).AlignItems(Align.Stretch));
    }

    /// <summary>An entry's text, or its content, which inherits the size.</summary>
    private static Node Label(MenuEntry entry, float size) => entry.TextContent.IsText
        ? entry.TextContent.ToNode(t => t.FontSize(size))
        : UI.Stack(entry.TextContent.ToNode()).FontSize(size);

    /// <summary>How far a submenu reaches back over its item: a negative gap overlaps.</summary>
    public virtual float SubMenuGap => 0; // Ours: a submenu starts at its menu's edge.

    /// <summary>How far a submenu is moved from its item's top, so that its first item is level with the item.</summary>
    public virtual Point SubMenuOffset => new(0, -5); // Ours: the surface's border and the column's top padding.

    /// <summary>The style of an item's row, with its fill and text in every state.</summary>
    protected virtual Style ItemStyle => _item ??= PopupPresenterFreeze(new Style()
        .Foreground(ThemeColors.Foreground)
        .CornerRadius(4) // Ours: the item's highlight follows the surface's soft corners.
        .Hover(static s => s.Background(ThemeColors.HoverFill).Foreground(ThemeColors.HoverForeground))
        .Pressed(static s => s.Background(ThemeColors.PressedFill).Foreground(ThemeColors.HoverForeground))
        .Disabled(static s => s.Foreground(ThemeColors.ForegroundDisabled))
        .FocusVisible(static s => s.Background(ThemeColors.HoverFill).Foreground(ThemeColors.HoverForeground).FocusVisual()));

    /// <summary>
    /// The style of an item's row while its submenu is open, so that the way to the submenu stays marked once the pointer
    /// or the focus is in it. The default is <see cref="ItemStyle"/> with its hover look at rest, as WinUI's
    /// <c>SubMenuOpened</c> state has the pointer-over fill.
    /// </summary>
    protected virtual Style OpenItemStyle => HoveredAtRest(ItemStyle, ref _openItem, ref _openItemSource);

    private Style OpenSecondaryStyle => HoveredAtRest(SecondaryStyle, ref _openSecondary, ref _openSecondarySource);

    private static Style HoveredAtRest(Style style, ref Style? made, ref Style? source)
    {
        if (made is not null && source == style)
            return made;
        Style open = style.CopyProperties();
        if (style.HoverLayer is { } hover)
            open.MergeFrom(hover);
        open.HoverLayer = style.HoverLayer;
        open.PressedLayer = style.PressedLayer;
        open.FocusedLayer = style.FocusedLayer;
        open.FocusVisibleLayer = style.FocusVisibleLayer;
        open.DisabledLayer = style.DisabledLayer;
        open.DragOverLayer = style.DragOverLayer;
        open.PaddingValue = style.PaddingValue;
        open.CursorValue = style.CursorValue;
        open.AppendTransitions(style.Transitions);
        source = style;
        return made = PopupPresenterFreeze(open);
    }

    /// <summary>The style of an item's accelerator and submenu arrow, which follow the row's state.</summary>
    protected virtual Style SecondaryStyle => _secondary ??= PopupPresenterFreeze(new Style()
        .Foreground(ThemeColors.ForegroundSecondary)
        .Hover(static s => s.Foreground(ThemeColors.HoverForeground))
        .Pressed(static s => s.Foreground(ThemeColors.HoverForeground))
        .Disabled(static s => s.Foreground(ThemeColors.ForegroundDisabled))
        .FocusVisible(static s => s.Foreground(ThemeColors.HoverForeground)));

    /// <summary>The style of a separator's line, 1 px high.</summary>
    protected virtual Style SeparatorStyle => _separator ??= PopupPresenterFreeze(new Style().Background(ThemeColors.Divider));

    /// <summary>The padding inside an item's row.</summary>
    protected virtual Insets ItemPadding => new(10, 4, 10, 4); // Ours: room around the text.

    /// <summary>The room around an item's row, inside the menu.</summary>
    protected virtual Insets ItemMargin => new(4, 0, 4, 0); // Ours: the highlight stays clear of the surface's edge.

    /// <summary>The least height of an item's row.</summary>
    protected virtual float ItemMinHeight => 28; // Ours: a comfortable target for a pointer.

    /// <summary>The size of an item's text.</summary>
    protected virtual float TextSize => 14; // Ours: the default text size.

    /// <summary>The size of an item's accelerator text.</summary>
    protected virtual float AcceleratorSize => 12; // Ours: a step below the item's text.

    /// <summary>The space after the check mark column.</summary>
    protected virtual float CheckGap => 12; // Ours: as after an icon.

    /// <summary>The space after the icon column.</summary>
    protected virtual float IconGap => 12; // Ours: a clear gap before the text.

    /// <summary>The space before the accelerator and the submenu arrow.</summary>
    protected virtual float TrailingGap => 24; // Ours: keeps the accelerator apart from the text.

    /// <summary>The least height of a menu bar.</summary>
    public virtual float BarMinHeight => 32; // Ours: an item and a little air.

    /// <summary>The padding of a menu bar around its items.</summary>
    public virtual Insets BarPadding => new(4, 0, 4, 0); // Ours: the items' highlight stays clear of the edges.

    /// <summary>The space between a menu bar's items.</summary>
    public virtual float BarGap => 0; // Ours: items touch, as their padding separates them.

    /// <summary>The style of a menu bar's item: closed, or while its menu is open.</summary>
    /// <param name="open">Whether the item's menu is open.</param>
    public virtual Style BarItem(bool open) => open
        ? _openBarItem ??= BuildBarItem(open: true)
        : _barItem ??= BuildBarItem(open: false);

    /// <summary>
    /// What a menu bar's item shows inside its button, which the core makes and gives <see cref="BarItem"/>'s style: the
    /// title, 14 px on one line. A design that marks or animates the item in another way adds its parts here; they can
    /// follow the button's state.
    /// </summary>
    /// <param name="title">The item's title.</param>
    /// <returns>The node inside the button.</returns>
    public virtual Node BarItemContent(ContentSlot title)
    {
        ArgumentNullException.ThrowIfNull(title);
        return title.IsText ? title.ToNode(static t => t.FontSize(14).MaxLines(1)) : UI.Stack(title.ToNode()).FontSize(14); // Ours: the default text size, as a menu item's.
    }

    /// <summary>
    /// The surface of a text's edit bar: the menu a finger opens on text (a text box's or a selection area's), its
    /// commands short buttons in a row, as phones show it. <paramref name="commands"/> is the row; the default pads it
    /// and puts it in <see cref="PopupPresenter.Surface"/>.
    /// </summary>
    /// <param name="commands">The row of commands and the dividers between them.</param>
    /// <returns>The surface, the root of the bar's popup.</returns>
    public virtual Node EditBarSurface(RowLayout commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.Padding(4, 4, 4, 4).AlignItems(Align.Stretch); // Ours: as much air as around a menu's items.
        return UI.Stack(commands).Style(AppTheme.Design.Popups.Surface);
    }

    /// <summary>A command of a text's edit bar: its text as a button, the node the core makes clickable.</summary>
    /// <param name="entry">The command.</param>
    /// <returns>The button.</returns>
    public virtual Node EditBarItem(MenuEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var row = new RowLayout();
        row.Add(Label(entry, TextSize));
        return row.AlignItems(Align.Center).Padding(12, 0, 12, 0).MinHeight(40).Style(ItemStyle); // Ours: room for a fingertip; with the surface's padding the bar is 48 high, Material's touch target.
    }

    /// <summary>The divider between two commands of a text's edit bar.</summary>
    /// <returns>The divider, as high as the bar.</returns>
    public virtual Node EditBarSeparator() =>
        UI.Stack(UI.Stack().Width(1).Grow().Style(SeparatorStyle)).Padding(2, 10, 2, 10).AlignItems(Align.Stretch); // Ours: a hairline, shorter than the buttons.

    private static Style BuildBarItem(bool open)
    {
        Style style = new Style()
            .Foreground(open ? ThemeColors.HoverForeground : ThemeColors.Foreground)
            .CornerRadius(4) // Ours: as a menu item's.
            .Padding(new Insets(10, 4, 10, 4)) // Ours: as a menu item's.
            .Cursor(CursorShape.Arrow)
            .Hover(static s => s.Background(ThemeColors.HoverFill).Foreground(ThemeColors.HoverForeground))
            .Pressed(static s => s.Background(ThemeColors.PressedFill).Foreground(ThemeColors.HoverForeground))
            .Disabled(static s => s.Foreground(ThemeColors.ForegroundDisabled))
            .FocusVisible(static s => s.FocusVisual());
        if (open)
            style.Background(ThemeColors.PressedFill);
        return PopupPresenterFreeze(style);
    }

    private static Style PopupPresenterFreeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>The nodes of a menu item: see <see cref="MenuPresenter.Item"/>.</summary>
/// <remarks>A plain struct rather than a record struct; see the note in Geometry.cs.</remarks>
public readonly struct MenuFlyoutItemNodes
{
    /// <summary>Creates the nodes of an item.</summary>
    /// <param name="Row">The node the pointer and keyboard act on.</param>
    /// <param name="Outer">The node placed in the menu: <paramref name="Row"/> or one that contains it.</param>
    public MenuFlyoutItemNodes(Node Row, Node Outer)
    {
        ArgumentNullException.ThrowIfNull(Row);
        ArgumentNullException.ThrowIfNull(Outer);
        this.Row = Row;
        this.Outer = Outer;
    }

    /// <summary>The node the pointer and keyboard act on.</summary>
    public Node Row { get; }

    /// <summary>The node placed in the menu.</summary>
    public Node Outer { get; }
}

/// <summary>
/// How the core's text fields look (<c>TextField</c>, <c>TextArea</c>, <c>PasswordBox</c>): the frame around the text, the
/// header above it and the description below, a validation message, and the buttons inside the frame's end (clear, reveal,
/// <c>EndButton</c>). The core keeps the editing: the caret and selection, input methods, the keyboard and the clipboard,
/// undo, scrolling, what assistive technology is told.
/// </summary>
/// <remarks>A design supplies its own through <see cref="Design.TextFields"/>.</remarks>
public class TextFieldPresenter
{
    private Style? _field;
    private Style? _header;
    private Style? _description;
    private Style? _validation;
    private Style? _innerButton;

    /// <summary>The frame: fill, border and corners in every state, the padding around the text and the text cursor.</summary>
    public virtual Style Field => _field ??= Freeze(new Style()
        .Background(ThemeColors.Surface)
        .Foreground(ThemeColors.Foreground)
        .Border(1, ThemeColors.SurfaceBorder)
        .CornerRadius(4) // Ours: as a menu item's.
        .BackgroundInsideBorder(true)
        .Padding(new Insets(8, 5, 8, 6)) // Ours: room for the caret at either end.
        .Cursor(CursorShape.Text)
        .Hover(static s => s.BorderColor(ThemeColors.ForegroundSecondary))
        .Focused(static s => s.BorderColor(ThemeColors.Accent))
        .Disabled(static s => s.Foreground(ThemeColors.ForegroundDisabled).BorderColor(ThemeColors.Divider)));

    /// <summary>The least height of a field.</summary>
    public virtual float MinHeight => 32; // Ours: a line of text and the padding.

    /// <summary>The least width of a field.</summary>
    public virtual float MinWidth => 64; // Ours: a few characters.

    /// <summary>The header's style (<c>.Header(...)</c>).</summary>
    public virtual Style Header => _header ??= Freeze(new Style()
        .Foreground(ThemeColors.Foreground)
        .Disabled(static s => s.Foreground(ThemeColors.ForegroundDisabled)));

    /// <summary>The space between the header and the frame.</summary>
    public virtual float HeaderGap => 4; // Ours: the header belongs to the field below it.

    /// <summary>The description's style (<c>.HelpText(...)</c>).</summary>
    public virtual Style Description => _description ??= Freeze(new Style().Foreground(ThemeColors.ForegroundSecondary));

    /// <summary>The style of a validation message's text (<c>.Validation(...)</c>), whose colour <see cref="ValidationMessageColor"/> gives.</summary>
    public virtual Style ValidationText => _validation ??= Freeze(new Style().FontSize(12)); // Ours: a step below the field's text.

    /// <summary>The space between the frame and a validation message.</summary>
    public virtual float ValidationGap => 2; // Ours: the message belongs to the field above it.

    /// <summary>The colour of a validation message of a state.</summary>
    /// <param name="state">The state; not <see cref="ValidationState.None"/>.</param>
    public virtual ColorToken ValidationMessageColor(ValidationState state) =>
        state == ValidationState.Error ? ThemeColors.Critical : ThemeColors.ForegroundSecondary;

    /// <summary>The colour of a validation message's icon of a state.</summary>
    /// <param name="state">The state; not <see cref="ValidationState.None"/>.</param>
    public virtual ColorToken ValidationIconColor(ValidationState state) => state switch
    {
        ValidationState.Error => ThemeColors.Critical,
        ValidationState.Warning => ThemeColors.Caution,
        _ => ThemeColors.Success,
    };

    /// <summary>The frame's border while the field shows an error, at rest and under the pointer.</summary>
    public virtual ColorToken ErrorBorder => ThemeColors.Critical;

    /// <summary>A button inside the frame's end: its fill and glyph colour in every state.</summary>
    public virtual Style InnerButton => _innerButton ??= Freeze(new Style()
        .Foreground(ThemeColors.ForegroundSecondary)
        .CornerRadius(3) // Ours: inside the frame's own corners.
        .Cursor(CursorShape.Arrow)
        .Hover(static s => s.Background(ThemeColors.HoverFill).Foreground(ThemeColors.HoverForeground))
        .Pressed(static s => s.Background(ThemeColors.PressedFill).Foreground(ThemeColors.HoverForeground)));

    /// <summary>The width of a button inside the frame.</summary>
    public virtual float InnerButtonWidth => 28; // Ours: a square at the field's least height.

    /// <summary>How far the buttons inside the frame keep from its end, top and bottom.</summary>
    public virtual float InnerButtonInset => 4; // Ours: as the menu items' margin.

    /// <summary>The space between two buttons inside the frame.</summary>
    public virtual float InnerButtonGap => 2; // Ours: they read as a group.

    /// <summary>Freezes a style made once, so that it can be shared.</summary>
    protected static Style Freeze(Style style)
    {
        ArgumentNullException.ThrowIfNull(style);
        style.Freeze();
        return style;
    }
}
