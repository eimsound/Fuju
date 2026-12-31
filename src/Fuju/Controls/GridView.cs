using System.Runtime.InteropServices;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// The looks, colours, and dimensions of <see cref="UI.GridView{T, TKey}"/>: tile surfaces, selection outline,
/// corner checkmark badge, and typography/motion tokens.
/// </summary>
public static class GridViewStyles
{
    private static Style? s_tile;
    private static Style? s_tileSelected;
    private static Style? s_selectionBadge;
    private static Style? s_groupHeader;

    /// <summary>The default width of each grid tile, in logical pixels.</summary>
    public const float DefaultItemWidth = 160;

    /// <summary>The default height of each grid tile, in logical pixels.</summary>
    public const float DefaultItemHeight = 120;

    /// <summary>The default spacing between columns and between rows, in logical pixels.</summary>
    public const float DefaultSpacing = 8;

    /// <summary>The thickness of the accent selection border around a selected tile, in logical pixels.</summary>
    public const float SelectionBorderThickness = 2;

    /// <summary>The side length of the top-end selection checkmark badge, in logical pixels.</summary>
    public const float SelectionBadgeSize = 18;

    /// <summary>The corner radius of the selection checkmark badge, in logical pixels.</summary>
    public const float SelectionBadgeCornerRadius = 2;

    /// <summary>The inset of the selection checkmark badge from the tile's top and end edges.</summary>
    public const float SelectionBadgeMargin = 4;

    /// <summary>The checkmark glyph size inside the selection badge, in logical pixels.</summary>
    public const float CheckmarkSize = 12;

    /// <summary>The default height of a group's header, in logical pixels: <c>GridViewHeaderItemMinHeight</c>, 44, and the 4 px margin under it.</summary>
    public const float DefaultGroupHeaderHeight = 48;

    /// <summary>
    /// Unselected tile fill across rest, hover, pressed, and disabled states:
    /// <c>SubtleFillColorTransparent</c>, <c>SubtleFillColorSecondary</c>, <c>SubtleFillColorTertiary</c>,
    /// and Window in high contrast.
    /// </summary>
    public static readonly StateTokens TileBackground = new(
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(Color.Transparent, Color.Transparent, HighContrastRole.Window));

    /// <summary>
    /// Selected tile fill across rest, hover, pressed, and disabled states:
    /// <c>SubtleFillColorSecondary</c> at rest, <c>SubtleFillColorTertiary</c> under pointer,
    /// <c>SubtleFillColorSecondary</c> pressed/disabled, Window in high contrast.
    /// </summary>
    public static readonly StateTokens TileSelectedBackground = new(
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.PressedFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window),
        CustomTokens.DefineAlias(ThemeColors.HoverFill, HighContrastRole.Window));

    /// <summary>
    /// Selected tile 2 px border brush across states: <c>AccentFillColorDefault</c> (Highlight in high contrast)
    /// and <c>AccentFillColorDisabled</c> (GrayText in high contrast) when disabled.
    /// </summary>
    public static readonly StateTokens SelectionBorder = new(
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight),
        CustomTokens.DefineAlias(ThemeColors.AccentDisabled, HighContrastRole.GrayText));

    /// <summary>Selection checkmark badge background: <c>AccentFillColorDefault</c>, Highlight in high contrast.</summary>
    public static readonly ColorToken SelectionBadgeBackground =
        CustomTokens.DefineAlias(ThemeColors.Accent, HighContrastRole.Highlight);

    /// <summary>Selection checkmark badge background when disabled: <c>AccentFillColorDisabled</c>, GrayText in high contrast.</summary>
    public static readonly ColorToken SelectionBadgeDisabledBackground =
        CustomTokens.DefineAlias(ThemeColors.AccentDisabled, HighContrastRole.GrayText);

    /// <summary>Selection checkmark glyph colour: <c>TextOnAccentFillColorPrimary</c>, HighlightText in high contrast.</summary>
    public static readonly ColorToken SelectionBadgeForeground =
        CustomTokens.DefineAlias(ThemeColors.OnAccent, HighContrastRole.HighlightText);

    /// <summary>Selection checkmark glyph colour when disabled: <c>TextOnAccentFillColorDisabled</c>, GrayText in high contrast.</summary>
    public static readonly ColorToken SelectionBadgeDisabledForeground =
        CustomTokens.DefineAlias(ThemeColors.OnAccentDisabled, HighContrastRole.GrayText);

    /// <summary>
    /// The shared style of an unselected grid tile: subtle hover/pressed fills, radius 4, and focus visual. The fills change at
    /// once, as those of WinUI's <c>GridViewItem</c>, which has no background transition, and of a list's rows do.
    /// </summary>
    public static Style Tile => s_tile ??= Freeze(new Style()
        .Background(TileBackground.Rest)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Cursor(CursorShape.Arrow)
        .Hover(static s => s.Background(TileBackground.Hover))
        .Pressed(static s => s.Background(TileBackground.Pressed))
        .Disabled(static s => s.Background(TileBackground.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The shared style of a selected grid tile: 2 px accent border, subtle fill, radius 4, and focus visual.</summary>
    public static Style TileSelected => s_tileSelected ??= Freeze(new Style()
        .Background(TileSelectedBackground.Rest)
        .Border(SelectionBorderThickness, SelectionBorder.Rest)
        .BackgroundInsideBorder(true)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Cursor(CursorShape.Arrow)
        .Hover(static s => s.Background(TileSelectedBackground.Hover).BorderColor(SelectionBorder.Hover))
        .Pressed(static s => s.Background(TileSelectedBackground.Pressed).BorderColor(SelectionBorder.Pressed))
        .Disabled(static s => s.Background(TileSelectedBackground.Disabled).BorderColor(SelectionBorder.Disabled))
        .FocusVisible(static s => s.FocusVisual()));

    /// <summary>The shared style of the top-end 18 x 18 selection checkmark badge inside a selected tile.</summary>
    public static Style SelectionBadge => s_selectionBadge ??= Freeze(new Style()
        .Background(SelectionBadgeBackground)
        .Foreground(SelectionBadgeForeground)
        .CornerRadius(SelectionBadgeCornerRadius)
        .Disabled(static s => s.Background(SelectionBadgeDisabledBackground).Foreground(SelectionBadgeDisabledForeground)));

    /// <summary>The style of a group's header: <c>GridViewHeaderItem</c>, 20 px text in the primary colour, inset 12,8,12,0 above a 4 px margin.</summary>
    public static Style GroupHeader => s_groupHeader ??= Freeze(new Style()
        .Foreground(ThemeColors.Foreground)
        .FontSize(20) // Source: GridViewHeaderItem_themeresources.xaml, GridViewHeaderItemThemeFontSize (20).
        .Padding(new Insets(12, 8, 12, 4))); // Source: GridViewHeaderItem_themeresources.xaml, padding 12,8,12,0 and margin 0,0,0,4.

    private static Style Freeze(Style style)
    {
        style.Freeze();
        return style;
    }
}

/// <summary>
/// A virtualized scrolling grid of uniformly sized tiles with single or extended multi-selection, dynamic responsive
/// columns, keyed container reuse, and full 2D keyboard navigation. Made by <see cref="UI.GridView{T, TKey}"/>.
/// </summary>
/// <typeparam name="T">The items' type.</typeparam>
/// <typeparam name="TKey">The key type identifying items across updates.</typeparam>
/// <remarks>
/// Accessibility: as WinUI's GridView, a list box (multiselectable with <see cref="SelectionMode.Multiple"/> and
/// <see cref="SelectionMode.Toggle"/>) whose
/// materialized tiles are options with their selected state and their position among all the items; with
/// <see cref="SelectionMode.None"/> a list of list items without a selected state.
/// </remarks>
public sealed partial class GridViewNode<T, TKey> : Layout
    where TKey : notnull
{
    private readonly Func<IEnumerable<T>> _source;
    private readonly Func<T, TKey> _key;
    private readonly Func<T, Node> _template;
    private readonly Action<T>? _invoked;
    private readonly ItemNavigator<TKey> _navigator = new();

    private readonly Scope? _ownerScope;
    private readonly ScrollViewNode _scroll;
    private readonly GridSurface _surface;

    // The items' groups, one without a header when the application gave none, and where each lies in the scrolled content.
    private readonly List<ItemGroup> _itemGroups = [];
    private readonly List<GroupPlace> _groups = [];
    private readonly Dictionary<object, int> _groupByKey = [];
    private readonly Dictionary<object, GroupHeader> _groupHeaders = [];
    private readonly List<object> _removeGroupsBuffer = [];
    private ItemGrouping<T>? _grouping;
    private int _groupingVersion;
    private float _groupHeaderHeight = GridViewStyles.DefaultGroupHeaderHeight;
    private Node? _header;
    private Node? _footer;
    private float _itemsTop;

    private float _itemWidth;
    private float _itemHeight;
    private float _spacing;
    private Action<T, Node>? _configure;
    private readonly Signal<Func<T, bool, Style?>?> _itemStyle = new(null);
    private readonly Signal<GridViewPresenter?> _presenter = new(null);
    private readonly Signal<bool> _showsCheckmark = new(true);
    private GridReorder? _reorder;
    private ItemDrag<T>? _drag;
    private Func<T, string>? _textOf;
    private bool _layoutPending = true;
    private bool _scrollPending;
    private TKey _scrollKey = default!;
    private ScrollAlignment _scrollAlignment;
    private int _scrollVersion;

    private readonly List<T> _items = [];
    private readonly List<TKey> _keys = [];
    private Dictionary<TKey, int> _indexByKey = [];
    private readonly Dictionary<TKey, GridViewTile> _tiles = [];
    private readonly List<TKey> _removeKeysBuffer = [];
    private readonly List<GridViewTile> _mountedOrderBuffer = [];
    private readonly List<Node> _childrenBuffer = [];

    private readonly Signal<bool> _focusInside = new(false);

    private int _columnCount = 1;
    private int _sourceVersion;
    private int _firstVisible;
    private int _lastVisible = -1;
    private bool _hasPendingViewport;
    private float _pendingViewportHeight = float.PositiveInfinity;

    internal GridViewNode(
        Func<IEnumerable<T>> items,
        Func<T, TKey> key,
        Func<T, Node> template,
        float itemWidth,
        float itemHeight,
        float spacing,
        SelectionMode selectionMode,
        Func<IReadOnlySet<TKey>>? selectedKeys,
        Action<IReadOnlySet<TKey>>? setSelectedKeys,
        Action<T>? onItemInvoked)
    {
        CheckSize(itemWidth, nameof(itemWidth));
        CheckSize(itemHeight, nameof(itemHeight));
        CheckSpacing(spacing, nameof(spacing));
        if ((selectedKeys is null) != (setSelectedKeys is null))
            throw new ArgumentException("selectedKeys and setSelectedKeys must both be supplied or both omitted.");

        _source = items;
        _key = key;
        _template = template;
        _invoked = onItemInvoked;
        _itemWidth = itemWidth;
        _itemHeight = itemHeight;
        _spacing = spacing;

        _navigator.Attach(this, new GridItemSource(this));
        _navigator.Selection.Mode = selectionMode;
        if (selectedKeys is not null && setSelectedKeys is not null)
            _navigator.Selection.Bind(selectedKeys, setSelectedKeys);

        _ownerScope = Scope.Current;

        _surface = new GridSurface(this);
        _scroll = UI.ScrollView(_surface, ScrollAxes.Vertical)
            .Role(SemanticRole.GenericContainer)
            .Focusable(false);
        AddChild(_scroll);

        this.Focusable(true)
            .TabStop(() => Count == 0);
        NodeInput.AddBehaviorKeyDown(this, e =>
        {
            if (e.Target == this)
                OnKey(e);
        });
        // Intercept before _scroll (Scroller) so arrow, page, Home/End, and Space keys navigate tiles instead of scrolling.
        NodeInput.AddBehaviorKeyDown(_surface, e =>
        {
            if (e.Target is GridViewTile tile && tile.Owner == this)
                OnKey(e);
        });

        new SourceComputation(this).Run();
        new ViewportComputation(this).Run();
    }

    /// <summary>The selection and the current item, as a list of the application's own rows has them.</summary>
    public ItemNavigator<TKey> Navigator => _navigator;

    /// <summary>The keys currently selected; reading it is tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _navigator.Selection.Keys;

    /// <summary>How selection behaves in response to pointer and keyboard actions; tracked.</summary>
    public SelectionMode SelectionMode
    {
        get => _navigator.Selection.Mode;
        set => _navigator.Selection.Mode = value;
    }

    /// <summary>The width of each grid tile, in logical pixels; tracked.</summary>
    public float ItemWidth
    {
        get => Get(ref _itemWidth);
        set
        {
            CheckSize(value, nameof(value));
            if (value == _itemWidth)
                return;
            Set(ref _itemWidth, value);
            RequestLayout();
        }
    }

    /// <summary>The height of each grid tile, in logical pixels; tracked.</summary>
    public float ItemHeight
    {
        get => Get(ref _itemHeight);
        set
        {
            CheckSize(value, nameof(value));
            if (value == _itemHeight)
                return;
            Set(ref _itemHeight, value);
            RequestLayout();
        }
    }

    /// <summary>The gap between columns and between rows, in logical pixels; tracked.</summary>
    public float Spacing
    {
        get => Get(ref _spacing);
        set
        {
            CheckSpacing(value, nameof(value));
            if (value == _spacing)
                return;
            Set(ref _spacing, value);
            RequestLayout();
        }
    }

    private static void CheckSize(float value, string name)
    {
        if (!float.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(name, "An item's width and height must be positive and finite.");
    }

    private static void CheckSpacing(float value, string name)
    {
        if (!float.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name, "Spacing must be non-negative and finite.");
    }

    private void RequestLayout()
    {
        _layoutPending = true;
        _surface.RequestLayout();
    }

    /// <summary>The scroll view the tiles are in: its position, and what scrolls it.</summary>
    public ScrollViewNode Scroll => _scroll;

    /// <summary>The item the keyboard is on and whether there is one; tracked.</summary>
    public (bool HasItem, TKey Key) CurrentItem => _navigator.CurrentItem;

    /// <summary>
    /// Makes an item current, as moving to it with the keyboard does without selecting it, and scrolls it into view. The
    /// keyboard focus moves to it if it is in the grid.
    /// </summary>
    /// <exception cref="ArgumentException">No item has the key.</exception>
    public void MoveCurrent(TKey key)
    {
        IndexOrThrow(key);
        _navigator.MoveCurrent(key);
    }

    /// <summary>
    /// Scrolls an item into view; asked for before the grid is laid out, as soon as it is.
    /// </summary>
    /// <param name="key">The item's key.</param>
    /// <param name="alignment">Where the item goes; as little as needed by default.</param>
    /// <exception cref="ArgumentException">No item has the key.</exception>
    public void ScrollToItem(TKey key, ScrollAlignment alignment = ScrollAlignment.Nearest)
    {
        int index = IndexOrThrow(key);
        _scrollPending = _layoutPending;
        if (_scrollPending)
        {
            _scrollKey = key;
            _scrollAlignment = alignment;
            _surface.RequestLayout();
        }
        else
        {
            ScrollToIndex(index, alignment);
        }
    }

    private int IndexOrThrow(TKey key) =>
        _indexByKey.TryGetValue(key, out int index) ? index : throw new ArgumentException("No item has the key.", nameof(key));

    internal GridViewPresenter Look => _presenter.Value ?? AppTheme.Design.Grids;

    internal void SetPresenter(GridViewPresenter presenter) => _presenter.Value = presenter;

    internal void SetItemStyle(Func<T, bool, Style?> style) => _itemStyle.Value = style;

    internal void SetShowsCheckmark(bool shows) => _showsCheckmark.Value = shows;

    internal void AddItemConfiguration(Action<T, Node> configure) => _configure += configure;

    internal void SetTextOf(Func<T, string> textOf) => _textOf = textOf;

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) => _navigator.Selection.Bind(selected, select);

    internal void SetReorder(Action<ListViewReorderEventArgs<T>> reorder, Func<T, bool>? canDrag, Func<ListViewReorderEventArgs<T>, bool>? canDrop)
    {
        _reorder ??= new GridReorder(this);
        _reorder.Reorder = reorder;
        _reorder.CanDrag = canDrag;
        _reorder.CanDrop = canDrop;
    }

    private ItemDrag<T> Drag => _drag ??= new ItemDrag<T>(this,
        item => ItemDrag.Together(_navigator.Selection, item, _key(item), _items.Count, i => _keys[i], i => _items[i]));

    internal void SetDragged(Func<IReadOnlyList<T>, DragContent?> content, Action<IReadOnlyList<T>, DragResult>? ended)
    {
        Drag.Content = content;
        Drag.Ended = ended;
    }

    internal void SetGrouping(ItemGrouping<T> grouping, float headerHeight)
    {
        CheckSize(headerHeight, nameof(headerHeight));
        foreach (GroupHeader header in _groupHeaders.Values)
        {
            header.DisposeScope();
            _surface.Detach(header);
        }

        _groupHeaders.Clear();
        SyncChildren();
        _grouping = grouping;
        _groupHeaderHeight = headerHeight;
        Set(ref _groupingVersion, _groupingVersion + 1);
        RequestLayout();
    }

    internal void SetHeader(Node? header) => SetEnd(ref _header, header);

    internal void SetFooter(Node? footer) => SetEnd(ref _footer, footer);

    private void SetEnd(ref Node? end, Node? content)
    {
        if (end is not null)
            _surface.Detach(end);
        end = content;
        SyncChildren();
        RequestLayout();
    }

    /// <summary>The number of columns computed for the current viewport width; reading it is tracked.</summary>
    public int ColumnCount => Get(ref _columnCount);

    /// <inheritdoc/>
    /// <remarks>
    /// A list box of options when tiles can be selected, a plain list without selection: WinUI's GridView is UI
    /// Automation's List of ListItems, and its tiles form no rows, which ARIA's grid needs around its cells.
    /// </remarks>
    protected internal override SemanticRole SemanticRoleHint => SelectionMode == SelectionMode.None ? SemanticRole.List : SemanticRole.ListBox;

    private int Count => Get(ref _sourceVersion) >= 0 ? _items.Count : 0;

    internal bool IsKeySelected(TKey k) => _navigator.Selection.Contains(k);

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (_navigator.Selection.AllowsMultiple)
            semantics.Multiselectable(true);
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (children.Count == 0)
            return constraints.Constrain(default);

        _hasPendingViewport = true;
        _pendingViewportHeight = constraints.MaxHeight;
        try
        {
            LayoutChild scroll = children[0];
            Size measured = scroll.Measure(constraints);
            Size constrained = constraints.Constrain(measured);
            scroll.Place(0, 0);
            return constrained;
        }
        finally
        {
            _hasPendingViewport = false;
        }
    }

    private void RebuildItems()
    {
        Get(ref _groupingVersion);
        IEnumerable<T> sourceItems = _source() ?? throw new InvalidOperationException("GridView items factory returned null.");
        (bool hasCurrent, TKey current) = _navigator.CurrentUntracked;
        int oldCurrentIdx = hasCurrent && _indexByKey.TryGetValue(current, out int idx0) ? idx0 : -1;
        Node? focusedNode = Host?.FocusedNode;
        bool focusWasInGrid = focusedNode is not null && IsAncestorOrSelf(focusedNode);

        NotePlaces();
        _items.Clear();
        _keys.Clear();
        _indexByKey.Clear();

        foreach (T item in sourceItems)
            _items.Add(item);
        ArrangeGroups();
        for (int i = 0; i < _items.Count; i++)
        {
            TKey itemKey = _key(_items[i]);
            if (!_indexByKey.TryAdd(itemKey, i))
                throw new InvalidOperationException($"Duplicate key '{itemKey}' encountered in GridView items source.");
            _keys.Add(itemKey);
        }

        // Remove stale tiles whose keys left the source, and update surviving tiles in place.
        _removeKeysBuffer.Clear();
        bool focusedTileDeleted = false;
        foreach (KeyValuePair<TKey, GridViewTile> pair in _tiles)
        {
            // A tile the application attached something to was made for the item as it was: it is made again for another.
            if (_indexByKey.TryGetValue(pair.Key, out int newIndex) && (_configure is null || EqualityComparer<T>.Default.Equals(pair.Value.Item, _items[newIndex])))
            {
                T newItem = _items[newIndex];
                pair.Value.Index = newIndex;
                if (!EqualityComparer<T>.Default.Equals(pair.Value.Item, newItem))
                    pair.Value.UpdateContent(newItem, _template);
            }
            else
            {
                if (focusedNode is not null && pair.Value.IsAncestorOrSelf(focusedNode))
                    focusedTileDeleted = true;
                _removeKeysBuffer.Add(pair.Key);
            }
        }

        bool detachedAny = false;
        for (int r = 0; r < _removeKeysBuffer.Count; r++)
        {
            TKey staleKey = _removeKeysBuffer[r];
            if (_tiles.Remove(staleKey, out GridViewTile? staleTile))
            {
                if (_indexByKey.ContainsKey(staleKey))
                {
                    if (_slidePending && !float.IsNaN(staleTile.Shown.X))
                        _rebuilt[staleKey] = staleTile.Shown;
                }
                else if (TryExit(staleTile))
                {
                    staleTile.DisposeScope();
                    detachedAny = true;
                    continue;
                }

                staleTile.DisposeScope();
                int childIdx = _surface.IndexOfChild(staleTile);
                if (childIdx >= 0)
                {
                    _surface.Detach(staleTile);
                    detachedAny = true;
                }
            }
        }

        _removeKeysBuffer.Clear();

        if (detachedAny)
            SyncChildren();

        if (hasCurrent && !_indexByKey.ContainsKey(current))
        {
            if (_items.Count > 0)
                _navigator.SetCurrent(_keys[Math.Clamp(oldCurrentIdx, 0, _items.Count - 1)]);
            else
                _navigator.ClearCurrent();
        }

        if (focusedTileDeleted && focusWasInGrid)
        {
            if (CurrentIndex is >= 0 and int fallbackIdx)
            {
                GridViewTile fallbackTile = EnsureTileMounted(fallbackIdx);
                fallbackTile.Focus();
            }
            else
            {
                Focus();
            }
        }

        Set(ref _sourceVersion, _sourceVersion + 1);
        RequestLayout();
        InvalidateSemantics();
    }

    private void ArrangeGroups()
    {
        _itemGroups.Clear();
        _groupByKey.Clear();
        if (_grouping is not { } grouping)
        {
            if (_items.Count > 0)
                _itemGroups.Add(new ItemGroup { Key = this, Count = _items.Count });
            return;
        }

        grouping.Arrange(_items, _itemGroups);
        for (int g = 0; g < _itemGroups.Count; g++)
            _groupByKey.Add(_itemGroups[g].Key, g);
    }

    private void OnScrollOrViewportChanged()
    {
        Get(ref _scrollVersion);
        Point offset = _scroll.ScrollOffset;
        Size viewport = _scroll.ViewportSize;
        if (_scrollPending && !_layoutPending && viewport.Height > 0)
        {
            _scrollPending = false;
            if (_indexByKey.TryGetValue(_scrollKey, out int index))
                ScrollToIndex(index, _scrollAlignment);
        }

        (int first, int last) = VisibleItems(offset.Y, viewport.Height);
        if (first != _firstVisible || last != _lastVisible || (_grouping is not null && !_layoutPending && HeadersChange(offset.Y, viewport.Height)))
            _surface.InvalidateOwnLayout();
        else
            _surface.PlacePinned();
    }

    // ---- Where the items are ----

    /// <summary>A group's place down the content: its header's top, its first row's, and its last row's end.</summary>
    private struct GroupPlace
    {
        public int Start;
        public int Count;
        public float Top;
        public float RowsTop;
        public float Bottom;
    }

    /// <summary>Lays the groups out one under another; returns where the last one ends.</summary>
    private float PlaceGroups(int columns, float top)
    {
        _itemsTop = top;
        _groups.Clear();
        float y = top;
        float header = _grouping is null ? 0 : _groupHeaderHeight;
        for (int g = 0; g < _itemGroups.Count; g++)
        {
            ItemGroup group = _itemGroups[g];
            int rows = (group.Count + columns - 1) / columns;
            if (g > 0)
                y += _spacing;
            float bottom = y + header + (rows * _itemHeight) + ((rows - 1) * _spacing);
            _groups.Add(new GroupPlace { Start = group.Start, Count = group.Count, Top = y, RowsTop = y + header, Bottom = bottom });
            y = bottom;
        }

        return y;
    }

    private int GroupOf(int index) => GroupOf(index, _groups);

    private static int GroupOf(int index, List<GroupPlace> groups)
    {
        int lo = 0;
        int hi = groups.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (groups[mid].Start <= index)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    /// <summary>The first group that ends below a height, or the number of groups.</summary>
    private int GroupEndingAfter(float y)
    {
        int lo = 0;
        int hi = _groups.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_groups[mid].Bottom > y + 0.001f)
                hi = mid;
            else
                lo = mid + 1;
        }

        return lo;
    }

    private int LaidOutColumns => Math.Max(1, _columnCount);

    private (int Column, float Top) PlaceOf(int index) => PlaceOf(index, _groups);

    private (int Column, float Top) PlaceOf(int index, List<GroupPlace> groups)
    {
        GroupPlace group = groups[GroupOf(index, groups)];
        int within = index - group.Start;
        int columns = LaidOutColumns;
        return (within % columns, group.RowsTop + (within / columns * (_itemHeight + _spacing)));
    }

    private (int First, int Last) VisibleItems(float scrollY, float viewportHeight)
    {
        if (_groups.Count == 0)
            return (0, -1);
        if (!float.IsFinite(viewportHeight))
            return (0, _items.Count - 1);
        if (viewportHeight <= 0)
            return (0, -1);

        float start = MathF.Max(0, scrollY);
        float end = start + viewportHeight - 0.001f;
        int columns = LaidOutColumns;
        float stride = _itemHeight + _spacing;
        int g = GroupEndingAfter(start);
        if (g == _groups.Count)
            return (0, -1);
        GroupPlace group = _groups[g];
        int row = Math.Max(0, (int)MathF.Floor((start - group.RowsTop) / stride));
        if (group.RowsTop + (row * stride) + _itemHeight <= start + 0.001f)
            row++;
        int first = group.Start + (row * columns);

        int last = -1;
        for (; g < _groups.Count && _groups[g].RowsTop <= end; g++)
        {
            group = _groups[g];
            row = (int)MathF.Floor((end - group.RowsTop) / stride);
            last = group.Start + Math.Min(group.Count - 1, ((row + 1) * columns) - 1);
        }

        return last < first ? (0, -1) : (first, last);
    }

    private (int First, int End) VisibleGroups(float scrollY, float viewportHeight)
    {
        if (_grouping is null)
            return (0, 0);
        if (!float.IsFinite(viewportHeight))
            return (0, _groups.Count);
        int first = GroupEndingAfter(MathF.Max(0, scrollY));
        int end = first;
        while (end < _groups.Count && _groups[end].Top < scrollY + viewportHeight)
            end++;
        return (first, end);
    }

    private bool HeadersChange(float scrollY, float viewportHeight)
    {
        (int first, int end) = VisibleGroups(scrollY, viewportHeight);
        for (int g = first; g < end; g++)
        {
            if (!_groupHeaders.ContainsKey(_itemGroups[g].Key))
                return true;
        }

        return _groupHeaders.Count > end - first;
    }

    /// <summary>The item in a column at a height, or the nearest one.</summary>
    private int ItemNear(float y, int column)
    {
        int g = Math.Min(GroupEndingAfter(y), _groups.Count - 1);
        GroupPlace group = _groups[g];
        int columns = LaidOutColumns;
        int row = Math.Clamp((int)MathF.Floor((y - group.RowsTop) / (_itemHeight + _spacing)), 0, (group.Count - 1) / columns);
        return group.Start + Math.Min(group.Count - 1, (row * columns) + column);
    }

    /// <summary>The item a row up or down in the same column, or as near to it as the row goes; the same one at the ends.</summary>
    private int ItemAcross(int index, bool down)
    {
        int g = GroupOf(index);
        GroupPlace group = _groups[g];
        int columns = LaidOutColumns;
        int within = index - group.Start;
        int column = within % columns;
        int lastRow = (group.Count - 1) / columns;
        if (down)
        {
            if (within / columns < lastRow || g == _groups.Count - 1)
                return group.Start + Math.Min(group.Count - 1, within + columns);
            group = _groups[g + 1];
            return group.Start + Math.Min(group.Count - 1, column);
        }

        if (within >= columns)
            return index - columns;
        if (g == 0)
            return index;
        group = _groups[g - 1];
        return group.Start + Math.Min(group.Count - 1, ((group.Count - 1) / columns * columns) + column);
    }

    /// <summary>The item in the same column a viewport up or down.</summary>
    private int ItemPageAway(int index, bool on)
    {
        float viewport = ResolveViewportHeight();
        float stride = _itemHeight + _spacing;
        int rows = float.IsFinite(viewport) && viewport > 0 ? Math.Max(1, (int)MathF.Floor((viewport + _spacing) / stride)) : 1;
        (int column, float top) = PlaceOf(index);
        return ItemNear(top + ((on ? rows : -rows) * stride), column);
    }

    private void ScrollToIndex(int index, ScrollAlignment alignment)
    {
        float viewport = ResolveViewportHeight();
        if (!float.IsFinite(viewport) || viewport <= 0 || _groups.Count == 0)
            return;
        float top = PlaceOf(index).Top;
        float bottom = top + _itemHeight;

        // The first row brings what is above it, and a group's header, which stays at the top, covers nothing.
        float start = index < LaidOutColumns ? 0 : _grouping is null ? top : top - _groupHeaderHeight;
        float scroll = _scroll.CurrentOffsetUntracked.Y;
        float target = alignment switch
        {
            ScrollAlignment.Start => start,
            ScrollAlignment.Center => top + ((_itemHeight - viewport) / 2),
            ScrollAlignment.End => bottom - viewport,
            _ => start < scroll ? start : bottom > scroll + viewport ? bottom - viewport : scroll,
        };
        if (target != scroll)
            _scroll.ScrollTo(0, target);
    }

    private float ResolveViewportHeight()
    {
        if (_hasPendingViewport)
            return _pendingViewportHeight;
        float measured = _scroll.ViewportSizeUntracked.Height;
        return measured > 0 ? measured : _pendingViewportHeight;
    }

    private void UpdateColumnCount(int cols)
    {
        if (cols != _columnCount)
            Set(ref _columnCount, cols);
    }

    private void SyncMountedInMeasure(int firstIdx, int lastIdx, int firstGroup, int endGroup)
    {
        Node? focusedNode = Host?.FocusedNode;

        // Determine which mounted tiles stay: inside visible range or holding keyboard focus.
        _removeKeysBuffer.Clear();
        foreach (KeyValuePair<TKey, GridViewTile> pair in _tiles)
        {
            int idx = pair.Value.IndexUntracked;
            bool inWindow = idx >= firstIdx && idx <= lastIdx;
            bool holdsFocus = focusedNode is not null && pair.Value.IsAncestorOrSelf(focusedNode);
            if (!inWindow && !holdsFocus && !IsLeaving(pair.Value))
                _removeKeysBuffer.Add(pair.Key);
        }

        bool structureChanged = false;
        for (int i = 0; i < _removeKeysBuffer.Count; i++)
        {
            if (_tiles.Remove(_removeKeysBuffer[i], out GridViewTile? tile))
            {
                bool exits = _slidePending && TryExit(tile); // It went further away than it could slide.
                tile.DisposeScope();
                if (!exits)
                    _surface.Detach(tile);
                structureChanged = true;
            }
        }

        _removeKeysBuffer.Clear();

        for (int idx = firstIdx; idx <= lastIdx; idx++)
        {
            TKey itemKey = _keys[idx];
            if (_tiles.ContainsKey(itemKey))
                continue;
            GridViewTile tile = CreateTile(idx);
            if (_slidePending && _appearing && !TryComeFrom(itemKey, out _))
            {
                tile.Appears = true;
                ItemTransitions.Appear(tile);
            }

            _tiles.Add(itemKey, tile);
            structureChanged = true;
        }

        _removeGroupsBuffer.Clear();
        foreach (KeyValuePair<object, GroupHeader> pair in _groupHeaders)
        {
            bool stays = _groupByKey.TryGetValue(pair.Key, out int g)
                && ((g >= firstGroup && g < endGroup) || (focusedNode is not null && pair.Value.IsAncestorOrSelf(focusedNode)));
            if (!stays)
                _removeGroupsBuffer.Add(pair.Key);
        }

        foreach (object key in _removeGroupsBuffer)
        {
            _groupHeaders.Remove(key, out GroupHeader? header);
            header!.DisposeScope();
            _surface.Detach(header);
            structureChanged = true;
        }

        _removeGroupsBuffer.Clear();
        for (int g = firstGroup; g < endGroup; g++)
        {
            object key = _itemGroups[g].Key;
            if (_groupHeaders.ContainsKey(key))
                continue;
            _groupHeaders.Add(key, new GroupHeader(this, key));
            structureChanged = true;
        }

        if (!structureChanged && _surface.Children.Length == _tiles.Count + _exiting.Count + _groupHeaders.Count + (_header is null ? 0 : 1) + (_footer is null ? 0 : 1))
            return;
        SyncChildren();
    }

    /// <summary>Puts the surface's children in reading order: the header, each group's header before its tiles, the footer.</summary>
    private void SyncChildren()
    {
        _mountedOrderBuffer.Clear();
        foreach (GridViewTile tile in _tiles.Values)
            _mountedOrderBuffer.Add(tile);
        _mountedOrderBuffer.Sort(static (a, b) => a.IndexUntracked.CompareTo(b.IndexUntracked));
        _childrenBuffer.Clear();
        if (_header is not null)
            _childrenBuffer.Add(_header);
        int next = 0;
        for (int g = 0; g < _itemGroups.Count && _groupHeaders.Count > 0; g++)
        {
            if (!_groupHeaders.TryGetValue(_itemGroups[g].Key, out GroupHeader? header))
                continue;
            while (next < _mountedOrderBuffer.Count && _mountedOrderBuffer[next].IndexUntracked < _itemGroups[g].Start)
                _childrenBuffer.Add(_mountedOrderBuffer[next++]);
            _childrenBuffer.Add(header);
        }

        while (next < _mountedOrderBuffer.Count)
            _childrenBuffer.Add(_mountedOrderBuffer[next++]);
        if (_footer is not null)
            _childrenBuffer.Add(_footer);
        foreach (GridViewTile tile in _exiting)
            _childrenBuffer.Add(tile);
        _surface.ReplaceChildren(CollectionsMarshal.AsSpan(_childrenBuffer));
        _childrenBuffer.Clear();
        _mountedOrderBuffer.Clear();
    }

    private GridViewTile EnsureTileMounted(int index)
    {
        TKey itemKey = _keys[index];
        if (_tiles.TryGetValue(itemKey, out GridViewTile? existing))
            return existing;

        GridViewTile tile = CreateTile(index);
        _tiles.Add(itemKey, tile);
        SyncChildren();
        return tile;
    }

    private GridViewTile CreateTile(int index)
    {
        T item = _items[index];
        TKey itemKey = _keys[index];
        return new GridViewTile(this, item, itemKey, index, _template);
    }

    private bool IsTabEntry(GridViewTile tile)
    {
        if (Get(ref _sourceVersion) < 0 || _items.Count == 0)
            return false;

        int entryIndex = ResolveTabEntryIndex();
        return tile.Index == entryIndex;
    }

    private int ResolveTabEntryIndex()
    {
        if (CurrentIndex is >= 0 and int current && CanEnter(_keys[current]))
            return current;

        int firstVisible = Math.Clamp(_firstVisible, 0, _items.Count - 1);
        int lastVisible = Math.Clamp(_lastVisible, firstVisible, _items.Count - 1);

        for (int i = firstVisible; i <= lastVisible; i++)
        {
            if (_navigator.Selection.Contains(_keys[i]) && CanEnter(_keys[i]))
                return i;
        }

        if (CanEnter(_keys[firstVisible]))
            return firstVisible;

        int fallback = int.MaxValue;
        foreach (GridViewTile tile in _tiles.Values)
        {
            if (tile.IndexUntracked < fallback && tile.IsEnabled)
                fallback = tile.IndexUntracked;
        }

        return fallback == int.MaxValue ? 0 : fallback;
    }

    private int CurrentIndex => _navigator.CurrentUntracked is (true, var key) && _indexByKey.TryGetValue(key, out int index) ? index : -1;

    private bool CanEnter(TKey key) => _tiles.TryGetValue(key, out GridViewTile? tile) && tile.IsEnabled;

    private void OnTileFocusChanged(GridViewTile tile, bool focused)
    {
        if (focused)
        {
            _navigator.SetCurrent(tile.Key);
        }

        tile.TellContent(focused);
        _focusInside.Value = focused || IsFocusInsideTiles();
    }

    private bool IsFocusInsideTiles()
    {
        if (Host?.FocusedNode is not { } focused)
            return false;
        foreach (GridViewTile tile in _tiles.Values)
        {
            if (tile.IsAncestorOrSelf(focused))
                return true;
        }

        return false;
    }

    private void OnTilePressed(int index, KeyModifiers modifiers, int clickCount)
    {
        if ((uint)index >= (uint)_items.Count)
            return;

        bool invokes = _navigator.Choose(index, modifiers);
        GridViewTile tile = EnsureTileMounted(index);
        if (tile.IsMounted)
            tile.Focus();
        if (invokes && clickCount == 2)
            _invoked?.Invoke(_items[index]);
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this && !(e.Target is GridViewTile targetTile && targetTile.Owner == this))
            return;

        KeyModifiers modifiers = e.Modifiers;
        if (e.Key.Named == NamedKey.ContextMenu || (e.Key.Named == NamedKey.F10 && modifiers == KeyModifiers.Shift))
        {
            // The focus is the tile's, above what the template made: a menu there is asked for first, then one on the tile.
            if (e.Target is GridViewTile { Content: { } content } && Host is { } host)
                e.Handled = ContextRequests.Raise(host, content, ContextRequestSource.Keyboard, null);
            return;
        }

        _navigator.HandleKey(e);
    }

    /// <summary>The items in rows, one group under another: the arrows across a row go on to the next one, those down keep the column.</summary>
    private sealed class GridItemSource(GridViewNode<T, TKey> grid) : ItemSource<TKey>
    {
        public override int Count => grid._items.Count;

        public override int FirstVisibleIndex => grid._firstVisible;

        internal override bool ItemsTakeFocus => true;

        internal override bool HasText => grid._textOf is not null;

        public override TKey KeyAt(int index) => grid._keys[index];

        public override int IndexOf(TKey key) => grid._indexByKey.TryGetValue(key, out int index) ? index : -1;

        public override Node? NodeOf(int index) => grid._tiles.TryGetValue(grid._keys[index], out GridViewTile? tile) ? tile : null;

        public override bool IsEnabled(int index) => NodeOf(index) is not { IsEnabled: false };

        public override string? TextOf(int index) => grid._textOf?.Invoke(grid._items[index]);

        public override bool Invoke(int index)
        {
            if (grid._invoked is not { } invoked)
                return false;
            invoked(grid._items[index]);
            return true;
        }

        internal override bool CanReorder => grid._reorder is not null && grid._grouping is null;

        internal override bool Reorder(int index, ItemMove move) => grid._reorder!.Step(index, back: (move is ItemMove.Up or ItemMove.Left) != grid.IsRightToLeft);

        /// <summary>Scrolls to the item, whose tile takes the focus if the grid has it.</summary>
        public override void Reveal(int index)
        {
            grid.ScrollToItem(grid._keys[index]);
            if ((grid.IsFocused || Reactive.Untracked(() => grid._focusInside.Value)) && grid.EnsureTileMounted(index) is { IsMounted: true } tile)
                tile.Focus();
        }

        public override int Move(int index, ItemMove move)
        {
            int last = Count - 1;
            int to = move switch
            {
                ItemMove.Up or ItemMove.Down => grid.ItemAcross(index, down: move == ItemMove.Down),
                ItemMove.Left or ItemMove.Right => Math.Clamp(index + ((move == ItemMove.Right) != grid.IsRightToLeft ? 1 : -1), 0, last),
                ItemMove.First => 0,
                ItemMove.Last => last,
                _ => grid.ItemPageAway(index, on: move == ItemMove.PageDown),
            };

            // A tile the application disabled takes no focus: the next one the same way does, if there is one. Whether one
            // out of view is, only its tile can say.
            int step = move == ItemMove.First || (to >= index && move != ItemMove.Last) ? 1 : -1;
            while ((uint)to < (uint)Count && !grid.EnsureTileMounted(to).IsEnabled)
                to += step;
            return (uint)to < (uint)Count ? to : index;
        }
    }

    private Style StyleOf(T item, bool selected) => _itemStyle.Value?.Invoke(item, selected) ?? Look.Tile(selected);

    private Scope CreateChildScope(Node anchor) => new(_ownerScope ?? Host?.RootScope, anchor);

    private sealed class SourceComputation(GridViewNode<T, TKey> owner) : Computation
    {
        private protected override void Execute() => owner.RebuildItems();
    }

    private sealed class ViewportComputation(GridViewNode<T, TKey> owner) : Computation
    {
        private protected override void Execute() => owner.OnScrollOrViewportChanged();
    }

    private sealed class GridSurface(GridViewNode<T, TKey> owner) : Node
    {
        private GroupHeader? _pinned;
        private float _pinnedBottom;
        private bool _hasMark;
        private Rect _mark;

        public void RequestLayout() => InvalidateLayout();

        /// <summary>Takes a tile out whose exit is over.</summary>
        public void Remove(GridViewTile tile)
        {
            if (IndexOfChild(tile) is >= 0 and int index)
                RemoveChildAt(index);
        }

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            float itemWidth = owner._itemWidth;
            float spacing = owner._spacing;
            int count = owner._items.Count;
            int cols = float.IsFinite(constraints.MaxWidth)
                ? Math.Max(1, (int)MathF.Floor((constraints.MaxWidth + spacing + 0.001f) / (itemWidth + spacing)))
                : Math.Max(1, count > 0 ? Math.Min(count, 4) : 1);

            owner.UpdateColumnCount(cols);

            float totalGridWidth = (cols * itemWidth) + (Math.Max(0, cols - 1) * spacing);
            float surfaceWidth = constraints.HasBoundedWidth ? MathF.Max(totalGridWidth, constraints.MaxWidth) : totalGridWidth;
            _width = surfaceWidth;
            _rtl = pass.RightToLeft;
            _origin = new Point(padding.Left, padding.Top);

            var across = new Constraints(surfaceWidth, surfaceWidth, 0, float.PositiveInfinity);
            float top = 0;
            if (owner._header is { } header)
            {
                top = header.Measure(pass, across).Height;
                header.SetPosition(new Point(padding.Left, padding.Top));
            }

            float totalHeight = owner.PlaceGroups(cols, top);
            float viewportHeight = owner.ResolveViewportHeight();
            float scrollY = owner._scroll.CurrentOffsetUntracked.Y;
            (int first, int last) = owner.VisibleItems(scrollY, viewportHeight);
            (int firstGroup, int endGroup) = owner.VisibleGroups(scrollY, viewportHeight);
            owner._firstVisible = first;
            owner._lastVisible = last;
            owner.SyncMountedInMeasure(first, last, firstGroup, endGroup);

            Constraints tileConstraints = Constraints.Tight(new Size(itemWidth, owner._itemHeight));
            Constraints headerConstraints = Constraints.Tight(new Size(surfaceWidth, owner._groupHeaderHeight));
            ReadOnlySpan<Node> children = Children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] is GridViewTile tile)
                {
                    tile.Measure(pass, tileConstraints);
                    if (tile.IsExiting)
                        continue; // It stays where it was.
                    (int column, float y) = owner.PlaceOf(tile.IndexUntracked);
                    tile.Place = PointOf(column, y);
                    tile.IsPlaced = true;
                }
                else if (children[i] is GroupHeader group)
                {
                    group.Measure(pass, headerConstraints);
                }
            }

            PlacePinned();
            PlaceTiles();
            owner.BeginSlide();
            if (owner._footer is { } footer)
            {
                Size size = footer.Measure(pass, across);
                footer.SetPosition(new Point(padding.Left, padding.Top + totalHeight));
                totalHeight += size.Height;
            }

            owner._layoutPending = false;
            if (owner._scrollPending)
                Set(ref owner._scrollVersion, owner._scrollVersion + 1); // Scrolled to once the extent is known, after this layout.
            return new Size(surfaceWidth, totalHeight);
        }

        private float _width;
        private bool _rtl;
        private Point _origin;

        /// <summary>The place of a tile in a column, its row's top given.</summary>
        public Point PointOf(int column, float top)
        {
            float along = column * (owner._itemWidth + owner._spacing);
            return new Point(_origin.X + (_rtl ? _width - along - owner._itemWidth : along), _origin.Y + top);
        }

        /// <summary>Puts each tile and header at its place, or as far from it as it still has to slide.</summary>
        public void PlaceTiles()
        {
            float remaining = owner.SlideRemaining;
            foreach (GridViewTile tile in owner._tiles.Values)
            {
                if (tile.IsPlaced)
                    tile.SetPosition(new Point(tile.Place.X + (tile.Slide.X * remaining), tile.Place.Y + (tile.Slide.Y * remaining)));
            }

            PlacePinned();
        }

        /// <summary>
        /// Puts each group's header over its tiles, the topmost one at the viewport's top until its group's end pushes it out
        /// (ItemsWrapGrid.AreStickyGroupHeadersEnabled, on by default).
        /// </summary>
        public void PlacePinned()
        {
            if (owner._groupHeaders.Count == 0)
            {
                _pinned = null;
                return;
            }

            float scrollY = owner._scroll.CurrentOffsetUntracked.Y;
            GroupHeader? pinned = null;
            float pinnedBottom = 0;
            foreach (KeyValuePair<object, GroupHeader> pair in owner._groupHeaders)
            {
                if (!owner._groupByKey.TryGetValue(pair.Key, out int g) || g >= owner._groups.Count)
                    continue;
                GroupPlace group = owner._groups[g];
                float height = owner._groupHeaderHeight;
                float y = group.Top + (pair.Value.Slide * owner.SlideRemaining);
                if (scrollY > group.Top && scrollY < group.Bottom)
                {
                    y = MathF.Min(scrollY, group.Bottom - height);
                    pinned = pair.Value;
                    pinnedBottom = y + height;
                }

                pair.Value.SetPosition(new Point(0, y));
                pair.Value.IsPlaced = true;
            }

            if (pinned == _pinned && pinnedBottom == _pinnedBottom)
                return;
            _pinned = pinned;
            _pinnedBottom = pinnedBottom;
            InvalidateOwnPaint();
        }

        /// <summary>Shows where a dragged tile would go, or nothing.</summary>
        public void Mark(Rect? line)
        {
            if (line.HasValue == _hasMark && line.GetValueOrDefault() == _mark)
                return;
            _hasMark = line.HasValue;
            _mark = line.GetValueOrDefault();
            InvalidateOwnPaint();
        }

        /// <inheritdoc/>
        protected internal override Node? HitTestChildren(float lx, float ly) =>
            _pinned is { } pinned && ly < _pinnedBottom ? pinned.HitTest(lx, ly) ?? this : base.HitTestChildren(lx, ly);

        /// <inheritdoc/>
        protected internal override void PaintChildren(PaintContext context)
        {
            if (_pinned is not { } pinned)
            {
                base.PaintChildren(context);
            }
            else
            {
                // The header has no fill of its own over what the application put behind the grid: the tiles end under it.
                if (context.PushClip(new Rect(0, _pinnedBottom, Size.Width, MathF.Max(0, Size.Height - _pinnedBottom)), default))
                {
                    foreach (Node child in Children)
                    {
                        if (child != pinned)
                            child.PaintTree(context);
                    }

                    context.PopClip();
                }

                pinned.PaintTree(context);
            }

            if (_hasMark)
                context.FillQuad(_mark, Host!.PaintEnvironment.Theme.Get(ListViewStyles.DropIndicator), default, default, new CornerRadii(1));
        }
    }

    /// <summary>A group's header, across the whole grid: the application's content in the presenter's surface.</summary>
    private sealed class GroupHeader : Layout
    {
        private readonly Scope _scope;

        public GroupHeader(GridViewNode<T, TKey> owner, object key)
        {
            _scope = owner.CreateChildScope(this);
            Scope.Activation activation = _scope.Enter();
            try
            {
                AddChild(owner.Look.GroupHeader(owner._grouping!.Header(key)));
                this.Heading(2);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        /// <summary>Where it stood before a change of the items; NaN without one.</summary>
        public float Shown { get; set; } = float.NaN;

        /// <summary>How far from its place its slide starts.</summary>
        public float Slide { get; set; }

        public bool IsPlaced { get; set; }

        public void DisposeScope() => _scope.Dispose();

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Size size = constraints.Constrain(default);
            children[0].Measure(Constraints.Tight(size));
            children[0].Place(0, 0);
            return size;
        }
    }

    private sealed partial class GridViewTile : Layout
    {
        private readonly GridViewNode<T, TKey> _owner;
        private readonly StackLayout _contentHost;
        private readonly Node? _badge;
        private readonly float _inset;
        private readonly float _badgeMargin;
        private readonly Scope _tileScope;
        private Scope? _contentScope;
        private int _index;
        private T _item;

        public GridViewTile(GridViewNode<T, TKey> owner, T item, TKey itemKey, int index, Func<T, Node> template)
        {
            _owner = owner;
            _item = item;
            Key = itemKey;
            _index = index;
            _tileScope = owner.CreateChildScope(this);

            _contentHost = UI.Stack()
                .AlignItems(Align.Stretch)
                .CornerRadius(ThemeMetrics.CornerRadius)
                .Clip();

            AddChild(_contentHost);
            GridViewPresenter look = owner.Look;
            _inset = look.ContentInset;
            _badgeMargin = look.SelectionMarkMargin;

            Scope.Activation activation = _tileScope.Enter();
            try
            {
                if (look.SelectionMark() is { } badge)
                {
                    _badge = badge;
                    AddChild(badge);
                    badge.AccessibilityHidden();
                    badge.Visible(() => _owner._showsCheckmark.Value && _owner.IsKeySelected(Key));
                }

                this.Style(() => _owner.StyleOf(Item, _owner.IsKeySelected(Key)))
                    .Focusable(true)
                    .TabStop(() => !_owner._focusInside.Value && _owner.IsTabEntry(this))
                    .OnFocusChanged(focused => _owner.OnTileFocusChanged(this, focused));
            }
            finally
            {
                Scope.Exit(activation);
            }

            Interaction.Tracker = new TilePress(this);
            Interaction.Semantics = new TileSemantics(this);

            UpdateContent(item, template);
            activation = _tileScope.Enter();
            try
            {
                owner._drag?.Attach(this, () => Item);
                owner._configure?.Invoke(item, this);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        public GridViewNode<T, TKey> Owner => _owner;

        public T Item => Get(ref _item);

        /// <summary>What the template made.</summary>
        public Node Content => _contentHost.Children[0];

        public TKey Key { get; }

        public int Index
        {
            get => Get(ref _index);
            set => Set(ref _index, value);
        }

        internal int IndexUntracked => _index;

        /// <summary>Where the tile goes, and whether a layout has said so yet.</summary>
        public Point Place { get; set; }

        public bool IsPlaced { get; set; }

        /// <summary>Where the tile was shown before a change of the items; NaN without one.</summary>
        public Point Shown { get; set; } = new(float.NaN, float.NaN);

        /// <summary>How far from its place its slide starts.</summary>
        public Point Slide { get; set; }

        /// <summary>Whether it fades in at its place rather than sliding to it.</summary>
        public bool Appears { get; set; }

        /// <inheritdoc/>
        protected internal override SemanticRole SemanticRoleHint => _owner.SelectionMode == SelectionMode.None ? SemanticRole.ListItem : SemanticRole.ListBoxOption;

        public void UpdateContent(T item, Func<T, Node> template)
        {
            Set(ref _item, item);
            _contentScope?.Dispose();
            _contentScope = new Scope(_tileScope, this);
            Node? content;
            Scope.Activation activation = _contentScope.Enter();
            try
            {
                content = template(item);
            }
            finally
            {
                Scope.Exit(activation);
            }

            if (content is null)
                throw new InvalidOperationException("GridView item template returned null.");

            if (_contentHost.Children.Length > 0)
                _contentHost.Detach(_contentHost.Children[0]);
            _contentHost.ReplaceChildren([content]);
        }

        /// <summary>Has what the template made take itself to be focused with the tile, for a tooltip on it, unless it takes focus itself.</summary>
        public void TellContent(bool focused)
        {
            if (!WindowInput.IsFocusable(Content))
                TableCell.Tell(Content, focused && InteractionState is { IsFocusVisible: true });
        }

        public void DisposeScope()
        {
            _contentScope?.Dispose();
            _contentScope = null;
            _tileScope.Dispose();
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Size tileSize = constraints.Constrain(new Size(_owner._itemWidth, _owner._itemHeight));
            float inset = _inset;
            float innerWidth = MathF.Max(0, tileSize.Width - (2 * inset));
            float innerHeight = MathF.Max(0, tileSize.Height - (2 * inset));

            for (int i = 0; i < children.Count; i++)
            {
                LayoutChild child = children[i];
                if (child.Node == _contentHost)
                {
                    child.Measure(Constraints.Tight(new Size(innerWidth, innerHeight)));
                    child.Place(inset, inset);
                }
                else if (child.Node == _badge)
                {
                    Size badgeSize = child.Measure(new Constraints(0, tileSize.Width, 0, tileSize.Height));
                    float margin = _badgeMargin;
                    child.Place(MathF.Max(0, tileSize.Width - badgeSize.Width - margin), margin);
                }
            }

            return tileSize;
        }

        private sealed class TilePress(GridViewTile tile) : IItemPress
        {
            private KeyModifiers _modifiers;
            private int _clicks;

            public void PointerPressed(Point position)
            {
            }

            public void PointerPressed(in PointerEvent pointerEvent)
            {
                _modifiers = pointerEvent.Modifiers;
                _clicks = pointerEvent.ClickCount;
            }

            public void PointerMoved(Point position)
            {
            }

            public bool PointerReleased(Point position)
            {
                Point local = PointerTracking.ToLocal(tile, position);
                if (local.X < 0 || local.Y < 0 || local.X >= tile.Size.Width || local.Y >= tile.Size.Height)
                    return false;
                tile._owner.OnTilePressed(tile.IndexUntracked, _modifiers, _clicks);
                return false;
            }

            public void PointerCancelled()
            {
            }
        }

        private sealed class TileSemantics(GridViewTile tile) : ISemanticBehaviour
        {
            // An option with its selected state and its place among all the items, or a list item without selection.
            public void Describe(SemanticsBuilder semantics)
            {
                semantics.PositionInSet(tile.Index + 1, tile._owner.Count);
                if (tile._owner.SelectionMode == SelectionMode.None)
                    return;
                semantics.Role(SemanticRole.ListBoxOption).Selected(tile._owner.IsKeySelected(tile.Key)).Actions(SemanticActions.Click);
            }

            public bool Perform(Node node, in SemanticActionRequest request)
            {
                if (request.Action == SemanticAction.Click && node.IsEffectivelyEnabled)
                {
                    tile._owner._navigator.Select(tile.IndexUntracked);
                    return true;
                }

                return false;
            }
        }
    }
}

public static partial class UI
{
    /// <summary>
    /// A Fluent 2 / WinUI <c>GridView</c>: a vertically scrolling, virtualized grid of uniform tiles supporting keyed
    /// reuse across source updates, single or extended multi-selection, responsive column wrapping, and 2D keyboard navigation.
    /// </summary>
    /// <typeparam name="T">The items' type.</typeparam>
    /// <typeparam name="TKey">The key type identifying items across updates.</typeparam>
    /// <param name="items">The tracked sequence of items.</param>
    /// <param name="key">Identifies each item across changes; keys must be unique.</param>
    /// <param name="template">Creates the node subtree for each materialized item.</param>
    /// <param name="itemWidth">The uniform tile width in logical pixels; <c>160</c> by default.</param>
    /// <param name="itemHeight">The uniform tile height in logical pixels; <c>120</c> by default.</param>
    /// <param name="spacing">The spacing between columns and rows in logical pixels; <c>8</c> by default.</param>
    /// <param name="selectionMode">Whether items select singly, multiply, or not at all; <see cref="SelectionMode.Single"/> by default.</param>
    /// <param name="selectedKeys">Reads the bound selection set, or <see langword="null"/> for internal state.</param>
    /// <param name="setSelectedKeys">Writes the bound selection set, paired with <paramref name="selectedKeys"/>.</param>
    /// <param name="onItemInvoked">Called when an item is invoked via <c>Enter</c> or double click.</param>
    /// <remarks>
    /// Accessibility: a list box of options with their selected state and position (a list of list items when nothing
    /// can be selected); see <see cref="GridViewNode{T, TKey}"/>.
    /// </remarks>
    public static GridViewNode<T, TKey> GridView<T, TKey>(
        Func<IEnumerable<T>> items,
        Func<T, TKey> key,
        Func<T, Node> template,
        float itemWidth = GridViewStyles.DefaultItemWidth,
        float itemHeight = GridViewStyles.DefaultItemHeight,
        float spacing = GridViewStyles.DefaultSpacing,
        SelectionMode selectionMode = SelectionMode.Single,
        Func<IReadOnlySet<TKey>>? selectedKeys = null,
        Action<IReadOnlySet<TKey>>? setSelectedKeys = null,
        Action<T>? onItemInvoked = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(template);
        return new GridViewNode<T, TKey>(
            items, key, template, itemWidth, itemHeight, spacing, selectionMode, selectedKeys, setSelectedKeys, onItemInvoked);
    }
}
