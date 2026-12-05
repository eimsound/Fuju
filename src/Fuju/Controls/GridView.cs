using System.Runtime.InteropServices;
using Fuju.Accessibility;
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

    /// <summary>The shared style of an unselected grid tile: subtle hover/pressed fills, radius 4, and focus visual.</summary>
    public static Style Tile => s_tile ??= Freeze(new Style()
        .Background(TileBackground.Rest)
        .CornerRadius(ThemeMetrics.CornerRadius)
        .Cursor(CursorShape.Arrow)
        .Transition(StyleProperties.Background, ThemeMotion.StateChange)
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
        .Transition(StyleProperties.Background, ThemeMotion.StateChange)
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
/// Accessibility: as WinUI's GridView, a list box (multiselectable with <see cref="SelectionMode.Multiple"/>) whose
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
    private readonly ItemSelection<TKey> _selection = new();
    private readonly Func<int, TKey> _keyAt;
    private readonly Func<TKey, int> _indexOfKey;

    private readonly Scope? _ownerScope;
    private readonly ScrollViewNode _scroll;
    private readonly GridSurface _surface;

    private readonly List<T> _items = [];
    private readonly List<TKey> _keys = [];
    private readonly Dictionary<TKey, int> _indexByKey = [];
    private readonly Dictionary<TKey, GridViewTile> _tiles = [];
    private readonly List<TKey> _removeKeysBuffer = [];
    private readonly List<GridViewTile> _mountedOrderBuffer = [];

    private readonly Signal<bool> _focusInside = new(false);

    private TKey _currentKey = default!;
    private bool _hasCurrent;
    private int _columnCount = 1;
    private int _sourceVersion;
    private int _firstVisibleRow;
    private int _lastVisibleRow = -1;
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
        if (!float.IsFinite(itemWidth) || itemWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(itemWidth), "Item width must be positive and finite.");
        if (!float.IsFinite(itemHeight) || itemHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(itemHeight), "Item height must be positive and finite.");
        if (!float.IsFinite(spacing) || spacing < 0)
            throw new ArgumentOutOfRangeException(nameof(spacing), "Spacing must be non-negative and finite.");
        if ((selectedKeys is null) != (setSelectedKeys is null))
            throw new ArgumentException("selectedKeys and setSelectedKeys must both be supplied or both omitted.");

        _source = items;
        _key = key;
        _template = template;
        _invoked = onItemInvoked;
        ItemWidth = itemWidth;
        ItemHeight = itemHeight;
        Spacing = spacing;

        _selection.Mode = selectionMode;
        if (selectedKeys is not null && setSelectedKeys is not null)
            _selection.Bind(selectedKeys, setSelectedKeys);

        _keyAt = index => _keys[index];
        _indexOfKey = k => _indexByKey.TryGetValue(k, out int index) ? index : -1;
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

    /// <summary>The keys currently selected; reading it is tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _selection.Keys;

    /// <summary>How selection behaves in response to pointer and keyboard actions.</summary>
    public SelectionMode SelectionMode => _selection.Mode;

    /// <summary>The fixed width of each grid tile, in logical pixels.</summary>
    public float ItemWidth { get; }

    /// <summary>The fixed height of each grid tile, in logical pixels.</summary>
    public float ItemHeight { get; }

    /// <summary>The gap between columns and between rows, in logical pixels.</summary>
    public float Spacing { get; }

    /// <summary>The number of columns computed for the current viewport width; reading it is tracked.</summary>
    public int ColumnCount => Get(ref _columnCount);

    /// <inheritdoc/>
    /// <remarks>
    /// A list box of options when tiles can be selected, a plain list without selection: WinUI's GridView is UI
    /// Automation's List of ListItems, and its tiles form no rows, which ARIA's grid needs around its cells.
    /// </remarks>
    protected internal override SemanticRole SemanticRoleHint => SelectionMode == SelectionMode.None ? SemanticRole.List : SemanticRole.ListBox;

    private int Count => Get(ref _sourceVersion) >= 0 ? _items.Count : 0;

    internal ScrollViewNode Scroll => _scroll;

    internal bool IsKeySelected(TKey k) => _selection.Contains(k);

    /// <inheritdoc/>
    protected internal override void DescribeSemantics(SemanticsBuilder semantics)
    {
        if (SelectionMode == SelectionMode.Multiple)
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
        IEnumerable<T> sourceItems = _source() ?? throw new InvalidOperationException("GridView items factory returned null.");
        int oldCurrentIdx = _hasCurrent && _indexByKey.TryGetValue(_currentKey, out int idx0) ? idx0 : -1;
        Node? focusedNode = Host?.FocusedNode;
        bool focusWasInGrid = focusedNode is not null && IsAncestorOrSelf(focusedNode);

        _items.Clear();
        _keys.Clear();
        _indexByKey.Clear();

        int i = 0;
        foreach (T item in sourceItems)
        {
            TKey itemKey = _key(item);
            if (!_indexByKey.TryAdd(itemKey, i))
                throw new InvalidOperationException($"Duplicate key '{itemKey}' encountered in GridView items source.");
            _items.Add(item);
            _keys.Add(itemKey);
            i++;
        }

        // Remove stale tiles whose keys left the source, and update surviving tiles in place.
        _removeKeysBuffer.Clear();
        bool focusedTileDeleted = false;
        foreach (KeyValuePair<TKey, GridViewTile> pair in _tiles)
        {
            if (_indexByKey.TryGetValue(pair.Key, out int newIndex))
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
        {
            _mountedOrderBuffer.Clear();
            ReadOnlySpan<Node> existing = _surface.Children;
            for (int c = 0; c < existing.Length; c++)
            {
                if (existing[c] is GridViewTile surviving && surviving.Parent == _surface)
                    _mountedOrderBuffer.Add(surviving);
            }

            _mountedOrderBuffer.Sort(static (a, b) => a.IndexUntracked.CompareTo(b.IndexUntracked));
            _surface.ReplaceChildren(CollectionsMarshal.AsSpan(_mountedOrderBuffer));
            _mountedOrderBuffer.Clear();
        }

        if (_hasCurrent && !_indexByKey.ContainsKey(_currentKey))
        {
            if (_items.Count > 0)
            {
                int nextIdx = Math.Clamp(oldCurrentIdx >= 0 ? oldCurrentIdx : 0, 0, _items.Count - 1);
                _currentKey = _keys[nextIdx];
            }
            else
            {
                _hasCurrent = false;
                _currentKey = default!;
            }
        }

        if (focusedTileDeleted && focusWasInGrid)
        {
            if (_hasCurrent && _indexByKey.TryGetValue(_currentKey, out int fallbackIdx))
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
        _surface.RequestLayout();
        InvalidateSemantics();
    }

    private void OnScrollOrViewportChanged()
    {
        Point offset = _scroll.ScrollOffset;
        Size viewport = _scroll.ViewportSize;
        int cols = Math.Max(1, _columnCount);
        int count = _items.Count;
        int rowCount = count == 0 ? 0 : (count + cols - 1) / cols;
        (int firstRow, int lastRow) = ComputeVisibleRows(rowCount, offset.Y, viewport.Height, ItemHeight, Spacing);
        if (firstRow != _firstVisibleRow || lastRow != _lastVisibleRow)
            _surface.InvalidateOwnLayout();
    }

    private static (int First, int Last) ComputeVisibleRows(int rowCount, float scrollY, float viewportHeight, float itemHeight, float spacing)
    {
        if (rowCount <= 0)
            return (0, -1);
        if (!float.IsFinite(viewportHeight))
            return (0, rowCount - 1);
        if (viewportHeight <= 0)
            return (0, -1);

        float stride = itemHeight + spacing;
        int first = Math.Max(0, (int)MathF.Floor(MathF.Max(0, scrollY) / stride));
        if (first < rowCount && (first * stride) + itemHeight <= scrollY + 0.001f)
            first++;
        int last = Math.Min(rowCount - 1, (int)MathF.Floor((MathF.Max(0, scrollY) + viewportHeight - 0.001f) / stride));
        if (last < first)
            return (0, -1);
        return (first, last);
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

    private void SyncMountedInMeasure(int cols, int firstRow, int lastRow)
    {
        int count = _items.Count;
        int firstIdx = firstRow <= lastRow && count > 0 ? firstRow * cols : 0;
        int lastIdx = firstRow <= lastRow && count > 0 ? Math.Min(count - 1, ((lastRow + 1) * cols) - 1) : -1;

        Node? focusedNode = Host?.FocusedNode;

        // Determine which mounted tiles stay: inside visible range or holding keyboard focus.
        _removeKeysBuffer.Clear();
        foreach (KeyValuePair<TKey, GridViewTile> pair in _tiles)
        {
            int idx = pair.Value.IndexUntracked;
            bool inWindow = idx >= firstIdx && idx <= lastIdx;
            bool holdsFocus = focusedNode is not null && pair.Value.IsAncestorOrSelf(focusedNode);
            if (!inWindow && !holdsFocus)
                _removeKeysBuffer.Add(pair.Key);
        }

        bool structureChanged = false;
        for (int i = 0; i < _removeKeysBuffer.Count; i++)
        {
            if (_tiles.Remove(_removeKeysBuffer[i], out GridViewTile? tile))
            {
                tile.DisposeScope();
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
            _tiles.Add(itemKey, tile);
            structureChanged = true;
        }

        if (!structureChanged && _tiles.Count == _surface.Children.Length)
            return;

        _mountedOrderBuffer.Clear();
        foreach (GridViewTile tile in _tiles.Values)
            _mountedOrderBuffer.Add(tile);
        _mountedOrderBuffer.Sort(static (a, b) => a.IndexUntracked.CompareTo(b.IndexUntracked));
        _surface.ReplaceChildren(CollectionsMarshal.AsSpan(_mountedOrderBuffer));
        _mountedOrderBuffer.Clear();
    }

    private GridViewTile EnsureTileMounted(int index)
    {
        TKey itemKey = _keys[index];
        if (_tiles.TryGetValue(itemKey, out GridViewTile? existing))
            return existing;

        GridViewTile tile = CreateTile(index);
        _tiles.Add(itemKey, tile);
        _mountedOrderBuffer.Clear();
        foreach (GridViewTile itemTile in _tiles.Values)
            _mountedOrderBuffer.Add(itemTile);
        _mountedOrderBuffer.Sort(static (a, b) => a.IndexUntracked.CompareTo(b.IndexUntracked));
        _surface.ReplaceChildren(CollectionsMarshal.AsSpan(_mountedOrderBuffer));
        _mountedOrderBuffer.Clear();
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
        if (_hasCurrent && _indexByKey.TryGetValue(_currentKey, out int currentIdx) && _tiles.ContainsKey(_currentKey))
            return currentIdx;

        int cols = Math.Max(1, _columnCount);
        int firstVisible = Math.Clamp(_firstVisibleRow * cols, 0, _items.Count - 1);
        int lastVisible = _lastVisibleRow >= _firstVisibleRow
            ? Math.Clamp(((_lastVisibleRow + 1) * cols) - 1, firstVisible, _items.Count - 1)
            : firstVisible;

        for (int i = firstVisible; i <= lastVisible; i++)
        {
            if (_selection.Contains(_keys[i]) && _tiles.ContainsKey(_keys[i]))
                return i;
        }

        if (_tiles.ContainsKey(_keys[firstVisible]))
            return firstVisible;

        int fallback = int.MaxValue;
        foreach (GridViewTile tile in _tiles.Values)
        {
            if (tile.IndexUntracked < fallback)
                fallback = tile.IndexUntracked;
        }

        return fallback == int.MaxValue ? 0 : fallback;
    }

    private void OnTileFocusChanged(GridViewTile tile, bool focused)
    {
        if (focused)
        {
            _currentKey = tile.Key;
            _hasCurrent = true;
        }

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

        T item = _items[index];
        TKey itemKey = _keys[index];
        _currentKey = itemKey;
        _hasCurrent = true;

        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool toggle = (modifiers & (primary | KeyModifiers.Control)) != 0;
        bool range = (modifiers & KeyModifiers.Shift) != 0;

        ApplySelection(index, itemKey, shift: range, control: toggle);

        GridViewTile tile = EnsureTileMounted(index);
        if (tile.IsMounted)
            tile.Focus();

        if (clickCount == 2 && !range && !toggle)
            _invoked?.Invoke(item);
    }

    private void SelectTileFromAccessibility(int index)
    {
        if ((uint)index >= (uint)_items.Count)
            return;
        TKey itemKey = _keys[index];
        _currentKey = itemKey;
        _hasCurrent = true;
        _selection.SelectOnly(itemKey);
    }

    private void ApplySelection(int index, TKey itemKey, bool shift, bool control)
    {
        if (shift)
            _selection.SelectRange(index, _items.Count, _keyAt, _indexOfKey, add: control);
        else if (control)
            _selection.Toggle(itemKey);
        else
            _selection.SelectOnly(itemKey);
    }

    private void MoveTo(int targetIndex, bool shift, bool control)
    {
        if ((uint)targetIndex >= (uint)_items.Count)
            return;

        TKey targetKey = _keys[targetIndex];
        _currentKey = targetKey;
        _hasCurrent = true;

        if (shift)
            _selection.SelectRange(targetIndex, _items.Count, _keyAt, _indexOfKey, add: control);
        else if (!control)
            _selection.SelectOnly(targetKey);

        int cols = Math.Max(1, _columnCount);
        int row = targetIndex / cols;
        float stride = ItemHeight + Spacing;
        float itemTop = row * stride;
        float itemBottom = itemTop + ItemHeight;
        float scrollY = _scroll.CurrentOffsetUntracked.Y;
        float vpH = ResolveViewportHeight();
        if (float.IsFinite(vpH) && vpH > 0)
        {
            if (itemTop < scrollY)
                _scroll.ScrollTo(0, itemTop);
            else if (itemBottom > scrollY + vpH)
                _scroll.ScrollTo(0, itemBottom - vpH);
        }

        GridViewTile tile = EnsureTileMounted(targetIndex);
        if (tile.IsMounted)
            tile.Focus();
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this && !(e.Target is GridViewTile targetTile && targetTile.Owner == this))
            return;

        KeyModifiers modifiers = e.Modifiers;
        if ((modifiers & KeyModifiers.Alt) != 0)
            return;

        int count = _items.Count;
        if (count == 0)
            return;

        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool shift = (modifiers & KeyModifiers.Shift) != 0;
        bool control = (modifiers & (primary | KeyModifiers.Control)) != 0;
        bool rtl = IsRightToLeft;
        int cols = Math.Max(1, _columnCount);

        int index = e.Target is GridViewTile focusedTile
            ? focusedTile.IndexUntracked
            : (_hasCurrent && _indexByKey.TryGetValue(_currentKey, out int currentIdx) ? currentIdx : -1);
        if (index < 0 || index >= count)
            index = Math.Clamp(_firstVisibleRow * cols, 0, count - 1);

        float vpH = ResolveViewportHeight();
        float stride = ItemHeight + Spacing;
        int pageRows = float.IsFinite(vpH) && vpH > 0 ? Math.Max(1, (int)MathF.Floor((vpH + Spacing) / stride)) : 1;

        Key key = e.Key;
        switch (key.Named)
        {
            case NamedKey.ArrowLeft:
            case NamedKey.ArrowRight:
            {
                int delta = (key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1;
                MoveTo(Math.Clamp(index + delta, 0, count - 1), shift, control);
                e.Handled = true;
                return;
            }

            case NamedKey.ArrowUp:
            {
                int target = index >= cols ? index - cols : index;
                MoveTo(target, shift, control);
                e.Handled = true;
                return;
            }

            case NamedKey.ArrowDown:
            {
                int target = Math.Min(count - 1, index + cols);
                MoveTo(target, shift, control);
                e.Handled = true;
                return;
            }

            case NamedKey.Home:
                MoveTo(0, shift, control);
                e.Handled = true;
                return;

            case NamedKey.End:
                MoveTo(count - 1, shift, control);
                e.Handled = true;
                return;

            case NamedKey.PageUp:
            {
                int col = index % cols;
                int row = Math.Max(0, (index / cols) - pageRows);
                MoveTo((row * cols) + col, shift, control);
                e.Handled = true;
                return;
            }

            case NamedKey.PageDown:
            {
                int col = index % cols;
                int lastRow = (count - 1) / cols;
                int row = Math.Min(lastRow, (index / cols) + pageRows);
                MoveTo(Math.Min(count - 1, (row * cols) + col), shift, control);
                e.Handled = true;
                return;
            }

            case NamedKey.Enter:
                if (_invoked is null)
                    return;
                _invoked(_items[index]);
                e.Handled = true;
                return;

            default:
                if (key == Key.Space)
                {
                    TKey itemKey = _keys[index];
                    _currentKey = itemKey;
                    _hasCurrent = true;
                    ApplySelection(index, itemKey, shift, control);
                    e.Handled = true;
                    return;
                }

                if (control && !shift && key.IsCharacter && (key.CodePoint == 'a' || key.CodePoint == 'A'))
                {
                    if (_selection.Mode == SelectionMode.Multiple)
                    {
                        _selection.SelectAll(count, _keyAt);
                        e.Handled = true;
                    }
                }

                return;
        }
    }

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
        public void RequestLayout() => InvalidateLayout();

        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
        {
            int count = owner._items.Count;
            int cols = float.IsFinite(constraints.MaxWidth)
                ? Math.Max(1, (int)MathF.Floor((constraints.MaxWidth + owner.Spacing + 0.001f) / (owner.ItemWidth + owner.Spacing)))
                : Math.Max(1, count > 0 ? Math.Min(count, 4) : 1);

            owner.UpdateColumnCount(cols);

            int rowCount = count == 0 ? 0 : (count + cols - 1) / cols;
            float strideX = owner.ItemWidth + owner.Spacing;
            float strideY = owner.ItemHeight + owner.Spacing;
            float totalGridWidth = (cols * owner.ItemWidth) + (Math.Max(0, cols - 1) * owner.Spacing);
            float totalHeight = rowCount == 0 ? 0 : (rowCount * owner.ItemHeight) + (Math.Max(0, rowCount - 1) * owner.Spacing);
            float surfaceWidth = constraints.HasBoundedWidth ? MathF.Max(totalGridWidth, constraints.MaxWidth) : totalGridWidth;

            float viewportHeight = owner.ResolveViewportHeight();
            float scrollY = owner._scroll.CurrentOffsetUntracked.Y;
            (int firstRow, int lastRow) = ComputeVisibleRows(rowCount, scrollY, viewportHeight, owner.ItemHeight, owner.Spacing);
            owner._firstVisibleRow = firstRow;
            owner._lastVisibleRow = lastRow;

            owner.SyncMountedInMeasure(cols, firstRow, lastRow);

            bool rtl = pass.RightToLeft;
            Constraints tileConstraints = Constraints.Tight(new Size(owner.ItemWidth, owner.ItemHeight));
            ReadOnlySpan<Node> children = Children;
            for (int i = 0; i < children.Length; i++)
            {
                if (children[i] is not GridViewTile tile)
                    continue;
                tile.Measure(pass, tileConstraints);
                int idx = tile.IndexUntracked;
                int row = idx / cols;
                int col = idx % cols;
                float flowX = col * strideX;
                float x = padding.Left + (rtl ? surfaceWidth - flowX - owner.ItemWidth : flowX);
                float y = padding.Top + (row * strideY);
                tile.SetPosition(new Point(x, y));
            }

            return new Size(surfaceWidth, totalHeight);
        }
    }

    private sealed partial class GridViewTile : Layout
    {
        private readonly GridViewNode<T, TKey> _owner;
        private readonly StackLayout _contentHost;
        private readonly StackLayout _badge;
        private readonly Scope _tileScope;
        private Scope? _contentScope;
        private int _index;

        public GridViewTile(GridViewNode<T, TKey> owner, T item, TKey itemKey, int index, Func<T, Node> template)
        {
            _owner = owner;
            Item = item;
            Key = itemKey;
            _index = index;
            _tileScope = owner.CreateChildScope(this);

            _contentHost = UI.Stack()
                .AlignItems(Align.Stretch)
                .CornerRadius(ThemeMetrics.CornerRadius)
                .Clip();
            _badge = UI.Stack(
                    UI.Icon(Glyphs.Checkmark)
                        .Width(GridViewStyles.CheckmarkSize)
                        .Height(GridViewStyles.CheckmarkSize)
                        .AccessibilityHidden())
                .Width(GridViewStyles.SelectionBadgeSize)
                .Height(GridViewStyles.SelectionBadgeSize)
                .AlignItems(Align.Center)
                .Style(GridViewStyles.SelectionBadge)
                .AccessibilityHidden();

            AddChild(_contentHost);
            AddChild(_badge);

            Scope.Activation activation = _tileScope.Enter();
            try
            {
                _badge.Visible(() => _owner.IsKeySelected(Key));
                this.Style(() => _owner.IsKeySelected(Key) ? GridViewStyles.TileSelected : GridViewStyles.Tile)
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
        }

        public GridViewNode<T, TKey> Owner => _owner;

        public T Item { get; private set; }

        public TKey Key { get; }

        public int Index
        {
            get => Get(ref _index);
            set => Set(ref _index, value);
        }

        internal int IndexUntracked => _index;

        /// <inheritdoc/>
        protected internal override SemanticRole SemanticRoleHint => _owner.SelectionMode == SelectionMode.None ? SemanticRole.ListItem : SemanticRole.ListBoxOption;

        public void UpdateContent(T item, Func<T, Node> template)
        {
            Item = item;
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

        public void DisposeScope()
        {
            _contentScope?.Dispose();
            _contentScope = null;
            _tileScope.Dispose();
        }

        /// <inheritdoc/>
        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            Size tileSize = constraints.Constrain(new Size(_owner.ItemWidth, _owner.ItemHeight));
            float inset = GridViewStyles.SelectionBorderThickness;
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
                    float margin = GridViewStyles.SelectionBadgeMargin;
                    child.Place(MathF.Max(0, tileSize.Width - badgeSize.Width - margin), margin);
                }
            }

            return tileSize;
        }

        private sealed class TilePress(GridViewTile tile) : IPointerTracker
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
                    tile._owner.SelectTileFromAccessibility(tile.IndexUntracked);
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
