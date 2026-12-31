using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>One item in a <see cref="SelectorBarNode"/>: its label, optional icon, and enabled condition.</summary>
public sealed class SelectorBarItem : IItemEntry
{
    internal SelectorBarItem(ContentSlot text, IconSlot? icon, Func<bool>? isEnabled)
    {
        TextContent = text;
        IconContent = icon;
        IsEnabled = isEnabled;
    }

    /// <summary>The item's text, or the name given with other content; empty for content without a name.</summary>
    public string Text => TextContent.Name ?? "";

    /// <summary>What the item shows as its text.</summary>
    public ContentSlot TextContent { get; }

    /// <summary>The icon's path; <see langword="null"/> for none and for an icon that is not a path.</summary>
    public VectorPath? Icon => IconContent?.Path;

    /// <summary>The 16 px icon shown before the text, if any.</summary>
    public IconSlot? IconContent { get; }

    /// <summary>Whether the item can be selected; tracked. <see langword="null"/> for always enabled.</summary>
    public Func<bool>? IsEnabled { get; }

    /// <inheritdoc/>
    public Action<Node>? ConfigureContainer { get; set; }

    internal ChoiceParts Parts => new(this, TextContent, IconContent, IsEnabled);
}

/// <summary>
/// The Fluent 2 looks and geometry of <see cref="SelectorBarNode"/>, from WinUI's
/// <c>SelectorBar_themeresources.xaml</c> and <c>SelectorBarItem_themeresources.xaml</c>.
/// </summary>
public static class SelectorBarStyles
{
    private static Style? s_item, s_selectedItem;

    /// <summary>The horizontal gap between adjacent selector bar items, in logical pixels.</summary>
    public const float ItemSpacing = 4;

    /// <summary>The minimum height of a selector bar item, in logical pixels.</summary>
    public const float ItemMinHeight = 36;

    /// <summary>The side length of an item's icon, in logical pixels.</summary>
    public const float IconSize = 16;

    /// <summary>The gap between an item's icon and its text, in logical pixels.</summary>
    public const float IconSpacing = 8;

    /// <summary>The height of the bottom selection indicator pill, in logical pixels.</summary>
    public const float IndicatorHeight = 3;

    /// <summary>The horizontal inset from each edge of the selected item to the selection indicator pill, in logical pixels.</summary>
    public const float IndicatorInset = 12;

    /// <summary>The minimum width of the bottom selection indicator pill, in logical pixels.</summary>
    public const float IndicatorMinWidth = 16;

    /// <summary>The padding inside each selector bar item: 12 horizontal, 6 vertical.</summary>
    public static Insets ItemPadding => new(12, 6);

    /// <summary>Item backgrounds across rest, hover, pressed and disabled states.</summary>
    public static readonly StateTokens ItemBackground = new(
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorSecondary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTertiary, HighContrastRole.Highlight),
        ColorToken.DefineAlias(FluentColors.SubtleFillColorTransparent, HighContrastRole.Transparent));

    /// <summary>Unselected item text and icon foregrounds across states.</summary>
    public static readonly StateTokens ItemForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.ButtonText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Selected item text and icon foregrounds across states.</summary>
    public static readonly StateTokens SelectedForeground = new(
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorPrimary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorSecondary, HighContrastRole.HighlightText),
        ColorToken.DefineAlias(FluentColors.TextFillColorDisabled, HighContrastRole.GrayText));

    /// <summary>Bottom selection indicator pill fill: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectionIndicator =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDefault, HighContrastRole.Highlight);

    /// <summary>Bottom selection indicator pill fill when disabled.</summary>
    public static readonly ColorToken SelectionIndicatorDisabled =
        ColorToken.DefineAlias(FluentColors.AccentFillColorDisabled, HighContrastRole.GrayText);

    /// <summary>The unselected item style.</summary>
    public static Style Item => s_item ??= BuildItem(selected: false);

    /// <summary>The selected item style, with semibold text.</summary>
    public static Style SelectedItem => s_selectedItem ??= BuildItem(selected: true);

    private static Style BuildItem(bool selected)
    {
        StateTokens fg = selected ? SelectedForeground : ItemForeground;
        Style style = new Style()
            .Background(ItemBackground.Rest)
            .Foreground(fg.Rest)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Padding(ItemPadding)
            .Cursor(CursorShape.Arrow)
            .Transition(StyleProperties.Background, FluentMotion.ButtonBackground)
            .Hover(s => s.Background(ItemBackground.Hover).Foreground(fg.Hover))
            .Pressed(s => s.Background(ItemBackground.Pressed).Foreground(fg.Pressed))
            .Disabled(s => s.Background(ItemBackground.Disabled).Foreground(fg.Disabled))
            .FocusVisible(static s => s.FocusVisual());
        if (selected)
            style.FontWeight(600);
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A Fluent 2 selector bar made by <see cref="FluentUI.SelectorBar(Func{int}, Action{int}, SelectorBarItem[])"/>:
/// a horizontal row of selectable items with an animated bottom selection indicator and single-tab-stop roving
/// keyboard focus (WinUI's <c>SelectorBar</c>).
/// </summary>
/// <remarks>
/// <para>
/// Items that do not fit scroll sideways, without a scroll bar; the selected and the focused one are brought into view.
/// </para>
/// <para>
/// Accessibility: role <see cref="SemanticRole.TabList"/>; each item has role <see cref="SemanticRole.Tab"/> with
/// the SelectionItem pattern.
/// </para>
/// </remarks>
public sealed partial class SelectorBarNode : Layout
{
    // Ours: around the items inside the scrolling container, so that it does not cut the focus visual off (3 px outside
    // an item), and a whole number of device pixels at every quarter scale.
    private const float Room = 4;

    private readonly ChoiceSource _source;
    private readonly FocusGroup _focus = new() { Orientation = Orientation.Horizontal, SelectsOnMove = true };
    private readonly ItemRow _row = new();
    private readonly SelectionIndicatorNode _content;
    private readonly ScrollViewNode _scroll;
    private bool _revealsSelected;
    private float _lastWidth = -1;

    internal SelectorBarNode(ChoiceSource source)
    {
        _source = source;
        foreach (Node node in source.Nodes(CreateButton))
            _row.Add(node);
        _row.Padding(Room);
        _content = UI.SelectionIndicator(_row, Orientation.Horizontal, Indicator.Instance);
        _scroll = UI.ScrollView(_content, ScrollAxes.Horizontal).ScrollBars(false);
        _scroll.Focusable(false).Role(SemanticRole.GenericContainer); // The items are the tab list's own to assistive technologies.
        AddChild(_scroll);
        this.Role(SemanticRole.TabList);
        Binding<int>.Start(this, () => SelectedIndex, static (n, _) =>
        {
            var bar = (SelectorBarNode)n;
            bar._revealsSelected = true;
            bar.InvalidateLayout();
        });
    }

    /// <summary>
    /// The selected item's index, or -1 when none is: when the bound index is negative, the bound key is no item's, or
    /// there are no items. An index past the last item is the last one. Tracked.
    /// </summary>
    public int SelectedIndex => _source.SelectedIndex;

    /// <summary>The item buttons in order, for styling and tests.</summary>
    public ReadOnlySpan<Node> ItemButtons => _source.Buttons(_row);

    private Node CreateButton(Func<ChoiceParts> parts, bool changes, Func<bool> isSelected, Action select)
    {
        RowLayout button = ChoiceParts.Button(parts, changes, SelectorBarStyles.IconSize, SelectorBarStyles.IconSpacing);
        button.Style(() => isSelected() ? SelectorBarStyles.SelectedItem : SelectorBarStyles.Item)
            .Selectable(isSelected, select, enterSelects: true)
            .Role(SemanticRole.Tab)
            .OnFocusChanged(focused =>
            {
                if (focused)
                    Reveal(button);
            });
        _focus.Add(button);
        Reactive.Untracked(parts).Entry.ApplyItemContainer(button);
        return button;
    }

    /// <summary>Scrolls an item into view between the bar's own edges, which are <see cref="Room"/> inside the container's.</summary>
    private void Reveal(Node button)
    {
        (float offset, float viewport) = Reactive.Untracked(() => (_scroll.ScrollOffset.X, _scroll.ViewportSize.Width));
        Rect box = button.Bounds;
        float start = ResolvedDirection == LayoutDirection.RightToLeft ? _row.Bounds.Width - box.Right : box.X;
        float end = start + box.Width;
        if (start - Room < offset || box.Width > viewport - (Room * 2))
            _scroll.ScrollTo(start - Room, 0);
        else if (end + Room > offset + viewport)
            _scroll.ScrollTo(end + Room - viewport, 0);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        const float Both = Room * 2;
        LayoutChild scroll = children[0];
        Size size = scroll.Measure(new Constraints(
            constraints.MinWidth + Both, constraints.MaxWidth + Both, constraints.MinHeight + Both, constraints.MaxHeight + Both));
        scroll.Place(-Room, -Room);
        if (_revealsSelected || size.Width != _lastWidth)
        {
            _revealsSelected = false;
            _lastWidth = size.Width;
            int selected = Reactive.Untracked(() => SelectedIndex);
            if ((uint)selected < (uint)ItemButtons.Length)
                Reveal(ItemButtons[selected]);
        }

        return new Size(size.Width - Both, size.Height - Both);
    }

    /// <inheritdoc/>
    protected override TextLine GetFirstLine()
    {
        // A scrolling container has no line to align by; this one scrolls sideways only, so its items' line stays.
        _ = _scroll.FirstLine;
        TextLine line = _content.FirstLine;
        return line.IsNone ? line : line.Offset(_scroll.Bounds.Y);
    }

    /// <inheritdoc/>
    protected override TextLine GetLastLine() => GetFirstLine(); // One row of items.

    /// <summary>The items beside each other, all as high as the bar.</summary>
    private sealed class ItemRow : Layout
    {
        public void Add(Node node) => AddChild(node);

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            float itemHeight = MathF.Min(MathF.Max(SelectorBarStyles.ItemMinHeight, constraints.MinHeight), constraints.MaxHeight);
            float x = 0;
            float height = itemHeight;
            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                Size size = child.Measure(new Constraints(0, constraints.MaxWidth, itemHeight, itemHeight));
                child.Place(x, 0);
                x += size.Width + (i + 1 < children.Count ? SelectorBarStyles.ItemSpacing : 0);
                height = MathF.Max(height, size.Height);
            }

            return constraints.Constrain(new Size(x, height));
        }
    }

    /// <summary>The bar under the selected item: as wide as its content, both ends moving together.</summary>
    private sealed class Indicator : SelectionIndicatorPresenter
    {
        public static readonly Indicator Instance = new();

        public override float Thickness => SelectorBarStyles.IndicatorHeight;

        public override float Length(float itemLength) =>
            MathF.Min(MathF.Max(SelectorBarStyles.IndicatorMinWidth, itemLength - (SelectorBarStyles.IndicatorInset * 2)), MathF.Max(0, itemLength));

        public override ColorToken Color(bool isEnabled) =>
            isEnabled ? SelectorBarStyles.SelectionIndicator : SelectorBarStyles.SelectionIndicatorDisabled;

        public override Motion LeadingMotion(Theme theme) => theme.Get(FluentMotion.ControlNormal);
    }
}

public static partial class FluentUI
{
    /// <summary>Creates an item for <see cref="SelectorBar(Func{int}, Action{int}, global::Fuju.Fluent.SelectorBarItem[])"/>.</summary>
    /// <param name="text">The item's label. An icon alone is <c>Slot(() =&gt; Icon(path), name)</c>, which names it for assistive technologies.</param>
    /// <param name="icon">An optional 16 px icon before the label.</param>
    /// <param name="isEnabled">Whether the item can be chosen; tracked. <see langword="null"/> for always enabled.</param>
    public static global::Fuju.Fluent.SelectorBarItem SelectorBarItem(ContentSlot text, IconSlot? icon = null, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(text, icon, isEnabled);
    }

    /// <summary>
    /// A selector bar bound to <paramref name="selectedIndex"/> and <paramref name="select"/>: a horizontal strip of
    /// items with a sliding bottom selection indicator and single-<c>Tab</c>-stop roving arrow navigation. Items that do
    /// not fit scroll sideways.
    /// </summary>
    /// <param name="selectedIndex">Reads the selected item index, negative for none; tracked.</param>
    /// <param name="select">Selects an item index.</param>
    /// <param name="items">The items in order.</param>
    /// <remarks>Accessibility: role <see cref="SemanticRole.TabList"/>; each item is a <see cref="SemanticRole.Tab"/> with the SelectionItem pattern.</remarks>
    public static SelectorBarNode SelectorBar(Func<int> selectedIndex, Action<int> select, params global::Fuju.Fluent.SelectorBarItem[] items)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(items);
        return new SelectorBarNode(ChoiceSource.Fixed(selectedIndex, select, Array.ConvertAll(items, static i =>
            (i ?? throw new ArgumentNullException(nameof(items), "A selector bar item cannot be null.")).Parts)));
    }

    /// <summary>An uncontrolled selector bar that keeps its own selection, starting at the first item.</summary>
    /// <param name="items">The items in order.</param>
    /// <remarks><inheritdoc cref="SelectorBar(Func{int}, Action{int}, global::Fuju.Fluent.SelectorBarItem[])" path="/remarks"/></remarks>
    public static SelectorBarNode SelectorBar(params global::Fuju.Fluent.SelectorBarItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var selected = new Signal<int>(0);
        return SelectorBar(() => selected.Value, i => selected.Value = i, items);
    }

    /// <summary>
    /// A selector bar over the application's own list, selecting by key: items come, go and change places as the list
    /// does, and one that stays keeps its focus and the indicator.
    /// </summary>
    /// <param name="items">The items, as <c>For</c> takes them; tracked.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique.</param>
    /// <param name="item">
    /// Describes an item (<see cref="SelectorBarItem(ContentSlot, IconSlot?, Func{bool}?)"/>). Tracked: called again when what it
    /// read changes or another value arrives with the same key, which updates what the item shows; its
    /// <c>.ItemContainer(...)</c> is applied once, when the item enters the list.
    /// </param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Selects an item by key.</param>
    /// <remarks><inheritdoc cref="SelectorBar(Func{int}, Action{int}, global::Fuju.Fluent.SelectorBarItem[])" path="/remarks"/></remarks>
    public static SelectorBarNode SelectorBar<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, global::Fuju.Fluent.SelectorBarItem> item,
        Func<TKey?> selected, Action<TKey> select)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        return new SelectorBarNode(ChoiceSource.Keyed(items, key, v => item(v).Parts, selected, select));
    }
}
