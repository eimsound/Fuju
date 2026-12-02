using Fuju.Controls;
using System.Runtime.InteropServices;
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
/// <see cref="CollapsedCount"/> minus one.
/// </para>
/// <para>
/// Accessibility: role navigation; the ellipsis button is named <see cref="ControlStrings.More"/> with menu semantics;
/// ancestor items are buttons; chevron separators are hidden from assistive technologies; the current item is a label.
/// </para>
/// </remarks>
public sealed partial class BreadcrumbBarNode<T> : Layout
{
    private readonly Func<IEnumerable<T>> _items;
    private readonly Func<T, string> _label;
    private readonly Action<T, int> _onItemClicked;
    private readonly List<T> _snapshot = [];
    private readonly List<string> _labels = [];
    private readonly List<Node> _itemNodes = [];
    private readonly List<Node> _separators = [];
    private readonly List<Node> _childrenBuffer = [];
    private readonly StackLayout _ellipsisButton;
    private readonly StackLayout _ellipsisSeparator;
    private readonly BreadcrumbStrip _strip;
    private int _collapsedCount;

    internal BreadcrumbBarNode(Func<IEnumerable<T>> items, Func<T, string> label, Action<T, int> onItemClicked)
    {
        _items = items;
        _label = label;
        _onItemClicked = onItemClicked;

        _ellipsisButton = UI.Stack(UI.Icon(Glyphs.More).Width(BreadcrumbBarStyles.EllipsisIconSize).Height(BreadcrumbBarStyles.EllipsisIconSize))
            .AlignItems(Align.Center)
            .Style(BreadcrumbBarStyles.EllipsisButton);
        _ellipsisButton.MenuFlyout(BuildOverflowMenu);
        _ellipsisButton.Semantics(static s => s.Name(ControlStrings.Current.More));
        _ellipsisButton.IsVisible = false;

        _ellipsisSeparator = CreateSeparator();
        _ellipsisSeparator.IsVisible = false;

        _strip = new BreadcrumbStrip(this);
        AddChild(_strip);
        this.Role(SemanticRole.Navigation);
        Effect.Start(RebuildItems);
    }

    /// <summary>The overflow ellipsis button, shown when leading items collapse.</summary>
    public Node EllipsisButton => _ellipsisButton;

    /// <summary>How many leading items are currently collapsed into the ellipsis menu; tracked.</summary>
    public int CollapsedCount
    {
        get => Get(ref _collapsedCount);
        private set => Set(ref _collapsedCount, value);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);
        LayoutChild strip = children[0];
        Size size = strip.Measure(constraints);
        strip.Place(0, 0);
        return constraints.Constrain(size);
    }

    private static StackLayout CreateSeparator() =>
        UI.Stack(UI.Icon(Glyphs.ChevronEnd).Width(BreadcrumbBarStyles.SeparatorSize).Height(BreadcrumbBarStyles.SeparatorSize))
            .AlignItems(Align.Center)
            .Style(BreadcrumbBarStyles.Separator)
            .AccessibilityHidden();

    private void RebuildItems()
    {
        _snapshot.Clear();
        _labels.Clear();
        if (_items() is { } seq)
        {
            foreach (T item in seq)
            {
                _snapshot.Add(item);
                _labels.Add(_label(item) ?? string.Empty);
            }
        }

        for (int i = 0; i < _itemNodes.Count; i++)
            _strip.Detach(_itemNodes[i]);
        for (int i = 0; i < _separators.Count; i++)
            _strip.Detach(_separators[i]);
        _itemNodes.Clear();
        _separators.Clear();

        _childrenBuffer.Clear();
        _childrenBuffer.Add(_ellipsisButton);
        _childrenBuffer.Add(_ellipsisSeparator);

        int count = _snapshot.Count;
        for (int i = 0; i < count; i++)
        {
            if (i < count - 1)
            {
                int index = i;
                T item = _snapshot[i];
                StackLayout button = UI.Stack(UI.Text(_labels[i]).FontSize(BreadcrumbBarStyles.FontSize).MaxLines(1))
                    .AlignItems(Align.Center)
                    .Style(BreadcrumbBarStyles.Item)
                    .Clickable(() => _onItemClicked(item, index));
                _itemNodes.Add(button);
                _childrenBuffer.Add(button);

                StackLayout separator = CreateSeparator();
                _separators.Add(separator);
                _childrenBuffer.Add(separator);
            }
            else
            {
                StackLayout current = UI.Stack(
                        UI.Text(_labels[i])
                            .FontSize(BreadcrumbBarStyles.FontSize)
                            .FontWeight(BreadcrumbBarStyles.CurrentItemFontWeight)
                            .MaxLines(1))
                    .AlignItems(Align.Center)
                    .Style(BreadcrumbBarStyles.CurrentItem);
                _itemNodes.Add(current);
                _childrenBuffer.Add(current);
            }
        }

        if (count <= 1)
        {
            _ellipsisButton.IsVisible = false;
            _ellipsisSeparator.IsVisible = false;
            CollapsedCount = 0;
        }

        _strip.ReplaceChildren(CollectionsMarshal.AsSpan(_childrenBuffer));
        _childrenBuffer.Clear();
    }

    private MenuEntry[] BuildOverflowMenu()
    {
        int count = Math.Min(_collapsedCount, _snapshot.Count);
        if (count <= 0)
            return [];
        var entries = new MenuEntry[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            T item = _snapshot[i];
            entries[i] = UI.MenuFlyoutItem(_label(item) ?? string.Empty, () => _onItemClicked(item, index));
        }

        return entries;
    }

    /// <summary>
    /// Measures and packs the breadcrumb strip directly over all child nodes (visible and collapsed alike), so
    /// overflowing items can expand again when space grows without being skipped by <see cref="Layout"/>.
    /// </summary>
    private sealed class BreadcrumbStrip(BreadcrumbBarNode<T> owner) : Node
    {
        private float[] _itemWidths = [];
        private float[] _sepWidths = [];

        /// <inheritdoc/>
        protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            int count = owner._itemNodes.Count;
            if (count == 0)
            {
                owner._ellipsisButton.IsVisible = false;
                owner._ellipsisSeparator.IsVisible = false;
                owner.CollapsedCount = 0;
                return constraints.Constrain(default);
            }

            float availableWidth = constraints.HasBoundedWidth ? constraints.MaxWidth : float.PositiveInfinity;
            float maxHeight = constraints.MaxHeight;
            bool rtl = pass.IsRightToLeft;

            if (count == 1)
            {
                owner._ellipsisButton.IsVisible = false;
                owner._ellipsisSeparator.IsVisible = false;
                owner.CollapsedCount = 0;

                Node only = owner._itemNodes[0];
                only.IsVisible = true;
                Size onlySize = only.Measure(pass, new Constraints(0, availableWidth, 0, maxHeight));
                Size ownSingle = constraints.Constrain(onlySize);
                Place(only, 0, ownSingle.Width, ownSingle.Height, padding, rtl);
                return ownSingle;
            }

            EnsureScratch(count);
            int last = count - 1;
            Node lastNode = owner._itemNodes[last];
            lastNode.IsVisible = true;
            Size lastSize = lastNode.Measure(pass, new Constraints(0, availableWidth, 0, maxHeight));
            _itemWidths[last] = lastSize.Width;

            float totalWidth = lastSize.Width;
            int measuredFrom = last;
            for (int i = last - 1; i >= 0; i--)
            {
                Node sep = owner._separators[i];
                Node item = owner._itemNodes[i];
                sep.IsVisible = true;
                item.IsVisible = true;
                Size sepSize = sep.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                Size itemSize = item.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
                _sepWidths[i] = sepSize.Width;
                _itemWidths[i] = itemSize.Width;
                totalWidth += sepSize.Width + itemSize.Width;
                measuredFrom = i;
                if (totalWidth > availableWidth)
                    break;
            }

            if (totalWidth <= availableWidth)
            {
                owner._ellipsisButton.IsVisible = false;
                owner._ellipsisSeparator.IsVisible = false;
                owner.CollapsedCount = 0;

                float rowHeight = lastSize.Height;
                for (int i = 0; i < last; i++)
                {
                    rowHeight = MathF.Max(rowHeight, MathF.Max(owner._itemNodes[i].Bounds.Size.Height, owner._separators[i].Bounds.Size.Height));
                }

                Size ownAll = constraints.Constrain(new Size(totalWidth, rowHeight));
                float flowX = 0;
                for (int i = 0; i < count; i++)
                {
                    Node item = owner._itemNodes[i];
                    Place(item, flowX, ownAll.Width, ownAll.Height, padding, rtl);
                    flowX += _itemWidths[i];
                    if (i < last)
                    {
                        Node sep = owner._separators[i];
                        Place(sep, flowX, ownAll.Width, ownAll.Height, padding, rtl);
                        flowX += _sepWidths[i];
                    }
                }

                return ownAll;
            }

            // Overflow: show ellipsis + separator at the start and greedily keep trailing items.
            owner._ellipsisButton.IsVisible = true;
            owner._ellipsisSeparator.IsVisible = true;
            Size ellipsisSize = owner._ellipsisButton.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
            Size ellipsisSepSize = owner._ellipsisSeparator.Measure(pass, new Constraints(0, float.PositiveInfinity, 0, maxHeight));
            float ellipsisBlock = ellipsisSize.Width + ellipsisSepSize.Width;

            float maxLastWidth = MathF.Max(0, availableWidth - ellipsisBlock);
            if (lastSize.Width > maxLastWidth)
            {
                pass.AllowRemeasure();
                lastSize = lastNode.Measure(pass, new Constraints(0, maxLastWidth, 0, maxHeight));
                _itemWidths[last] = lastSize.Width;
            }

            float used = ellipsisBlock + lastSize.Width;
            int firstVisible = last;
            int minAncestor = Math.Max(1, measuredFrom);
            for (int i = last - 1; i >= minAncestor; i--)
            {
                float needed = _sepWidths[i] + _itemWidths[i];
                if (used + needed > availableWidth)
                    break;
                used += needed;
                firstVisible = i;
            }

            for (int i = 0; i < firstVisible; i++)
            {
                owner._itemNodes[i].IsVisible = false;
                owner._separators[i].IsVisible = false;
            }

            owner.CollapsedCount = firstVisible;

            float visibleHeight = MathF.Max(MathF.Max(ellipsisSize.Height, ellipsisSepSize.Height), lastSize.Height);
            for (int i = firstVisible; i < last; i++)
            {
                visibleHeight = MathF.Max(visibleHeight, MathF.Max(owner._itemNodes[i].Bounds.Size.Height, owner._separators[i].Bounds.Size.Height));
            }

            Size ownOverflow = constraints.Constrain(new Size(used, visibleHeight));
            float x = 0;
            Place(owner._ellipsisButton, x, ownOverflow.Width, ownOverflow.Height, padding, rtl);
            x += ellipsisSize.Width;
            Place(owner._ellipsisSeparator, x, ownOverflow.Width, ownOverflow.Height, padding, rtl);
            x += ellipsisSepSize.Width;

            for (int i = firstVisible; i < count; i++)
            {
                Node item = owner._itemNodes[i];
                Place(item, x, ownOverflow.Width, ownOverflow.Height, padding, rtl);
                x += _itemWidths[i];
                if (i < last)
                {
                    Node sep = owner._separators[i];
                    Place(sep, x, ownOverflow.Width, ownOverflow.Height, padding, rtl);
                    x += _sepWidths[i];
                }
            }

            return ownOverflow;
        }

        private static void Place(Node node, float flowX, float totalWidth, float rowHeight, in Edges padding, bool rtl)
        {
            float x = rtl ? padding.Left + totalWidth - flowX - node.Bounds.Size.Width : padding.Left + flowX;
            float y = padding.Top + ((rowHeight - node.Bounds.Size.Height) / 2);
            node.SetPosition(new Point(x, y));
        }

        private void EnsureScratch(int count)
        {
            if (_itemWidths.Length >= count)
                return;
            int size = Math.Max(count, Math.Max(4, _itemWidths.Length * 2));
            _itemWidths = new float[size];
            _sepWidths = new float[size];
        }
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
