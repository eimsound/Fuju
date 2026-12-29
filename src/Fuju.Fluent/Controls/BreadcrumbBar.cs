using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>
/// The looks of <see cref="FluentUI.BreadcrumbBar{T}(Func{IEnumerable{T}}, Func{T, string}, Action{T, int})"/>, from WinUI's
/// <c>BreadcrumbBar_themeresources.xaml</c>.
/// </summary>
public static class BreadcrumbBarStyles
{
    /// <summary>The padding of each breadcrumb item and of the ellipsis button: 6 horizontal, 4 vertical.</summary>
    public static Insets ItemPadding => new(6, 4);

    /// <summary>The symmetric horizontal padding around each chevron separator.</summary>
    public static Insets SeparatorPadding => new(4, 0);

    /// <summary>The item label font size, in logical pixels.</summary>
    public const float FontSize = 14;

    /// <summary>The chevron separator glyph's size, in logical pixels.</summary>
    public const float SeparatorSize = 12;

    /// <summary>The ellipsis overflow glyph's size, in logical pixels.</summary>
    public const float EllipsisIconSize = 16;

    /// <summary>The semibold font weight of the current (last) breadcrumb item.</summary>
    public const int CurrentItemFontWeight = 600;

    /// <summary>Item and ellipsis backgrounds: subtle transparent, secondary on hover, tertiary pressed.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Ancestor item and ellipsis foregrounds: secondary at rest, primary on hover/press, disabled when disabled.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>The current (last) item's text colour: <c>TextFillColorPrimary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken CurrentItemForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.WindowText);

    /// <summary>The chevron separator's colour: <c>TextFillColorSecondary</c>, WindowText in high contrast.</summary>
    public static readonly ColorToken SeparatorForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.WindowText);

    /// <summary>The disabled colour for the current item and separators: <c>TextFillColorDisabled</c>, GrayText in high contrast.</summary>
    public static readonly ColorToken DisabledForeground =
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText);

    private static Style? s_item;
    private static Style? s_currentItem;
    private static Style? s_separator;

    /// <summary>An ancestor breadcrumb button: subtle hover/pressed fills, 6 x 4 padding, control corner radius and focus visual.</summary>
    public static Style Item => s_item ??= Freeze(new Style()
        .Background(ItemBackground.Rest)
        .Foreground(ItemForeground.Rest)
        .CornerRadius(FluentMetrics.ControlCornerRadius)
        .Padding(ItemPadding)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
        .Hover(static s => s.Background(ItemBackground.Hover).Foreground(ItemForeground.Hover))
        .Pressed(static s => s.Background(ItemBackground.Pressed).Foreground(ItemForeground.Pressed))
        .Disabled(static s => s.Background(ItemBackground.Disabled).Foreground(ItemForeground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The ellipsis overflow button: shares the ancestor button look.</summary>
    public static Style EllipsisButton => Item;

    /// <summary>The current (last) breadcrumb label: primary foreground and 6 x 4 padding, non-interactive.</summary>
    public static Style CurrentItem => s_currentItem ??= Freeze(new Style()
        .Foreground(CurrentItemForeground)
        .Padding(ItemPadding)
        .Disabled(static s => s.Foreground(DisabledForeground)));

    /// <summary>A chevron separator: secondary foreground and symmetric horizontal padding.</summary>
    public static Style Separator => s_separator ??= Freeze(new Style()
        .Foreground(SeparatorForeground)
        .Padding(SeparatorPadding)
        .Disabled(static s => s.Foreground(DisabledForeground)));

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A breadcrumb navigation bar that packs items from the end towards the start and collapses overflowing leading items
/// into an ellipsis drop-down menu: WinUI's <c>BreadcrumbBar</c>. Made by
/// <see cref="FluentUI.BreadcrumbBar{T}(Func{IEnumerable{T}}, Func{T, string}, Action{T, int})"/>.
/// </summary>
/// <typeparam name="T">The type of items in the breadcrumb trail.</typeparam>
/// <remarks>
/// <para>
/// When all items and chevron separators fit within the available width, they are laid out in sequence and the ellipsis
/// button is hidden. When they overflow, the ellipsis button and a separator appear at the start, followed by as many
/// trailing items as fit; the current (last) item always remains visible and truncates on a single line if necessary.
/// Opening the ellipsis button presents a menu of all collapsed items in order from index 0 to
/// <see cref="CollapsedCount"/> minus one. When the trail changes, an item equal to the one before it at its place keeps
/// its button, and with it the focus.
/// </para>
/// <para>
/// An item's label may be content of the application's own; <c>.ItemContainer(...)</c> changes the node of each item. The
/// ellipsis menu shows the same content in a row that is the collapsed item's node there.
/// </para>
/// <para>
/// Keyboard: the arrows towards the start and the end move among the ellipsis button and the ancestor items shown, and
/// stop at the ends; <c>Tab</c> visits each of them.
/// </para>
/// <para>
/// Accessibility: role navigation, named <see cref="ControlStrings.Breadcrumb"/> unless the application names or labels
/// it (<c>.AccessibleName(...)</c>, <c>.LabelledBy(...)</c>); the ellipsis button is named <see cref="ControlStrings.More"/> with menu semantics;
/// ancestor items are buttons; chevron separators are hidden from assistive technologies; the current item is a label
/// that is the current page (<see cref="SemanticCurrent.Page"/>), as ARIA's breadcrumb pattern marks it.
/// </para>
/// </remarks>
public sealed partial class BreadcrumbBarNode<T> : Layout
{
    private readonly Func<T, ContentSlot> _label;
    private readonly Action<T, int> _onItemClicked;
    private readonly StackLayout _ellipsisButton;

    // WinUI's BreadcrumbBar moves with the left and right keys, without wrapping, and leaves every item a Tab stop
    // (BreadcrumbBar.cpp, OnChildPreviewKeyDown): each item is a section of its own.
    private readonly FocusGroup _focus = new() { Orientation = Orientation.Horizontal, HomeAndEnd = false };
    private readonly OverflowRowNode<Crumb> _row;
    private readonly Signal<Action<T, Node>?> _configure = new(null);
    private int _sections;

    internal BreadcrumbBarNode(Func<IEnumerable<T>> items, Func<T, ContentSlot> label, Action<T, int> onItemClicked)
    {
        _label = label;
        _onItemClicked = onItemClicked;

        _ellipsisButton = UI.Stack(UI.Icon(Glyphs.More).Width(BreadcrumbBarStyles.EllipsisIconSize).Height(BreadcrumbBarStyles.EllipsisIconSize))
            .AlignItems(Align.Center)
            .Style(BreadcrumbBarStyles.EllipsisButton);
        _ellipsisButton.Semantics(static s => s.Name(ControlStrings.Current.More));
        _focus.Add(_ellipsisButton, section: _sections++);

        _row = UI.OverflowRow(
                () => Crumbs(items()),
                static crumb => crumb.Index,
                CreateItem,
                row => _ellipsisButton.MenuFlyout(() => BuildOverflowMenu(row)),
                OverflowEdge.Start)
            .AlignItems(Align.Baseline) // The items' text on one baseline, the separators and the ellipsis centred on its letters.
            .KeepLastItem(true);
        AddChild(_row);
        this.Role(SemanticRole.Navigation);
    }

    /// <summary>The overflow ellipsis button, shown when leading items collapse.</summary>
    public Node EllipsisButton => _ellipsisButton;

    /// <summary>How many leading items are currently collapsed into the ellipsis menu; tracked.</summary>
    public int CollapsedCount => _row.OverflowedCount;

    /// <summary>Adds to what is done with each item's node, those there already included: they are made again.</summary>
    internal void ConfigureItems(Action<T, Node> configure) => _configure.Value = Reactive.Untracked(() => _configure.Value) + configure;

    /// <inheritdoc/>
    protected override void DescribeSemantics(SemanticsBuilder semantics) => semantics.DefaultName(ControlStrings.Current.Breadcrumb);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild row = children[0];
        Size size = row.Measure(constraints);
        row.Place(0, 0);
        return constraints.Constrain(size);
    }

    /// <summary>
    /// An item after the chevron that separates it from the one before, or from the ellipsis button when that is collapsed.
    /// The item takes the width that is left, so that the current one can be made narrower.
    /// </summary>
    private static RowLayout AfterSeparator(Node item) =>
        UI.Row(
            UI.Stack(UI.Icon(Glyphs.ChevronEnd).Width(BreadcrumbBarStyles.SeparatorSize).Height(BreadcrumbBarStyles.SeparatorSize))
                .AlignItems(Align.Center)
                .Style(BreadcrumbBarStyles.Separator)
                .AccessibilityHidden(),
            item.Grow())
            .AlignItems(Align.Baseline);

    private List<Crumb> Crumbs(IEnumerable<T>? items)
    {
        var crumbs = new List<Crumb>();
        if (items is null)
            return crumbs;
        Action<T, Node>? configure = _configure.Value;
        foreach (T item in items)
            crumbs.Add(new Crumb(item, _label(item) ?? string.Empty, crumbs.Count, isCurrent: false, configure));
        if (crumbs.Count > 0)
        {
            Crumb last = crumbs[^1];
            crumbs[^1] = new Crumb(last.Item, last.Label, last.Index, isCurrent: true, configure);
        }

        return crumbs;
    }

    private Node CreateItem(Crumb crumb)
    {
        // The size and weight are on the item, so that content of the application's own inherits them.
        StackLayout item;
        if (crumb.IsCurrent)
        {
            item = UI.Stack(crumb.Label.ToNode(static text => text.MaxLines(1).AccessibleCurrent(SemanticCurrent.Page)))
                .FontWeight(BreadcrumbBarStyles.CurrentItemFontWeight)
                .Style(BreadcrumbBarStyles.CurrentItem);
            if (!crumb.Label.IsText)
                item.Role(SemanticRole.Group).AccessibleCurrent(SemanticCurrent.Page);
        }
        else
        {
            item = UI.Stack(crumb.Label.ToNode(static text => text.MaxLines(1)))
                .Style(BreadcrumbBarStyles.Item)
                .Clickable(() => _onItemClicked(crumb.Item, crumb.Index));
            _focus.Add(item, section: _sections++);
        }

        item.FontSize(BreadcrumbBarStyles.FontSize).AlignItems(Align.Center);
        if (!crumb.Label.IsText)
            item.AccessibleName(crumb.Label);
        crumb.Configure?.Invoke(crumb.Item, item);
        return crumb.Index == 0 ? item : AfterSeparator(item);
    }

    private MenuEntry[] BuildOverflowMenu(OverflowRowNode<Crumb> row)
    {
        Crumb[] collapsed = row.GetOverflowedItems();
        var entries = new MenuEntry[collapsed.Length];
        for (int i = 0; i < collapsed.Length; i++)
        {
            Crumb crumb = collapsed[i];
            entries[i] = UI.MenuFlyoutItem(crumb.Label, () => _onItemClicked(crumb.Item, crumb.Index));
            if (crumb.Configure is { } configure)
                entries[i].ConfigureContainer = row => configure(crumb.Item, row);
        }

        return entries;
    }

    /// <summary>An item at its place in the trail; while all of it stays equal, the item keeps its node.</summary>
    private readonly struct Crumb(T item, ContentSlot label, int index, bool isCurrent, Action<T, Node>? configure) : IEquatable<Crumb>
    {
        public T Item { get; } = item;

        public ContentSlot Label { get; } = label;

        public int Index { get; } = index;

        public bool IsCurrent { get; } = isCurrent;

        /// <summary>What <c>.ItemContainer(...)</c> does with the item's node.</summary>
        public Action<T, Node>? Configure { get; } = configure;

        /// <summary>The label's text or name when the trail was read. One that is tracked changes in the item's node by itself.</summary>
        private string? Name { get; } = Reactive.Untracked(() => label.Name);

        public bool Equals(Crumb other) =>
            Index == other.Index && IsCurrent == other.IsCurrent && Label.IsText == other.Label.IsText && Name == other.Name &&
            Configure == other.Configure && EqualityComparer<T>.Default.Equals(Item, other.Item);

        public override bool Equals(object? obj) => obj is Crumb other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Index, Name);

        public static bool operator ==(Crumb left, Crumb right) => left.Equals(right);

        public static bool operator !=(Crumb left, Crumb right) => !left.Equals(right);
    }
}

public static partial class FluentUI
{
    /// <summary>
    /// A breadcrumb navigation bar over a tracked sequence of items: WinUI's <c>BreadcrumbBar</c>. Ancestor items
    /// invoke <paramref name="onItemClicked"/> when clicked; leading items that overflow collapse into an ellipsis menu.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The tracked sequence of breadcrumb items, from root to current.</param>
    /// <param name="label">Returns the display label for each item.</param>
    /// <param name="onItemClicked">Called with the clicked item and its index in <paramref name="items"/>.</param>
    /// <remarks><inheritdoc cref="BreadcrumbBarNode{T}" path="/remarks"/></remarks>
    public static BreadcrumbBarNode<T> BreadcrumbBar<T>(Func<IEnumerable<T>> items, Func<T, string> label, Action<T, int> onItemClicked)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onItemClicked);
        return new BreadcrumbBarNode<T>(items, item => label(item), onItemClicked);
    }

    /// <summary>
    /// A breadcrumb navigation bar whose items show content of the application's own, as WinUI's <c>BreadcrumbBar</c> with
    /// an <c>ItemTemplate</c>: <c>BreadcrumbBar(() =&gt; Path, f =&gt; Slot(() =&gt; Row(Icon(f.Icon), Text(f.Name)), f.Name), Open)</c>.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The tracked sequence of breadcrumb items, from root to current.</param>
    /// <param name="label">
    /// Returns what each item shows, in the bar and in the ellipsis menu. Give content a name, which typing finds in the
    /// menu. An item that stays equal at its place keeps its content: bind what changes inside it.
    /// </param>
    /// <param name="onItemClicked">Called with the clicked item and its index in <paramref name="items"/>.</param>
    /// <remarks><inheritdoc cref="BreadcrumbBarNode{T}" path="/remarks"/></remarks>
    public static BreadcrumbBarNode<T> BreadcrumbBar<T>(Func<IEnumerable<T>> items, Func<T, ContentSlot> label, Action<T, int> onItemClicked)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(onItemClicked);
        return new BreadcrumbBarNode<T>(items, label, onItemClicked);
    }

    /// <summary>
    /// A breadcrumb navigation bar over a tracked sequence of strings: WinUI's <c>BreadcrumbBar</c>.
    /// </summary>
    /// <param name="items">The tracked sequence of breadcrumb labels, from root to current.</param>
    /// <param name="onItemClicked">Called with the clicked label and its index in <paramref name="items"/>.</param>
    /// <remarks><inheritdoc cref="BreadcrumbBarNode{T}" path="/remarks"/></remarks>
    public static BreadcrumbBarNode<string> BreadcrumbBar(Func<IEnumerable<string>> items, Action<string, int> onItemClicked)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(onItemClicked);
        return new BreadcrumbBarNode<string>(items, static s => s, onItemClicked);
    }
}

public static partial class FluentModifiers
{
    /// <summary>
    /// Changes the node of each breadcrumb item, with any modifier:
    /// <c>.ItemContainer((folder, node) =&gt; node.TestId(folder.Name).ContextMenu(...))</c>. Called again, it adds to what
    /// was said before.
    /// </summary>
    /// <remarks>
    /// The node is the button of an ancestor item, its row in the ellipsis menu while the item is collapsed, and the box
    /// around the current item's label. The function runs once for each node the bar makes, a row each time the menu opens,
    /// after the bar's own modifiers, and is not tracked.
    /// </remarks>
    /// <param name="bar">The breadcrumb bar.</param>
    /// <param name="configure">Changes the node of an item.</param>
    public static BreadcrumbBarNode<T> ItemContainer<T>(this BreadcrumbBarNode<T> bar, Action<T, Node> configure)
    {
        ArgumentNullException.ThrowIfNull(bar);
        ArgumentNullException.ThrowIfNull(configure);
        bar.ConfigureItems(configure);
        return bar;
    }
}
