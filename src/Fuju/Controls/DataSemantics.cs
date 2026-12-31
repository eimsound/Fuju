namespace Fuju;

/// <summary>
/// What a table is, for accessibility and tests, kept in its interaction data (<c>Interaction.Semantics</c>): UI
/// Automation's DataGrid control type with the Grid, Table and Selection patterns (ARIA's <c>grid</c>).
/// </summary>
public sealed partial class TableViewSemantics
{
    private readonly TableViewNode _table;

    internal TableViewSemantics(TableViewNode table) => _table = table;

    /// <summary>The number of rows in the whole source, not only those created (Grid.RowCount, <c>aria-rowcount</c>).</summary>
    public int RowCount => _table.Body.Count;

    /// <summary>The number of columns shown (Grid.ColumnCount, <c>aria-colcount</c>).</summary>
    public int ColumnCount => _table.ShownCount;

    /// <summary>The header text of a column, counted among those shown, the name of its column header (Table.GetColumnHeaders).</summary>
    public string ColumnHeader(int column) => _table.HeaderOf(column);

    /// <summary>The selection mode: whether several rows can be selected (Selection.CanSelectMultiple, <c>aria-multiselectable</c>).</summary>
    public SelectionMode SelectionMode => _table.SelectionModeUntyped;

    /// <summary>The first and last row indices on screen, for a screen reader's position and for scrolling into view.</summary>
    public (int First, int Last) VisibleRows => (_table.Body.FirstVisibleIndex, _table.Body.LastVisibleIndex);
}

/// <summary>
/// What a table row is: a data item (UI Automation DataItem, ARIA <c>row</c>) at an index of the whole source
/// (<c>aria-rowindex</c>, counted from 1 by ARIA, from 0 here, where the header row is 0), selected or not when the table
/// selects; each of its cells carries the same selected state.
/// </summary>
public sealed partial class TableViewRowSemantics
{
    private readonly TableRowNode _row;

    internal TableViewRowSemantics(TableRowNode row) => _row = row;

    /// <summary>The row's index in the whole source; -1 once it has left.</summary>
    public int Index => _row.Table.Body.IndexOfNode(_row.Parent is TableGroupedRow grouped ? grouped : _row);

    /// <summary>Whether the row is selected (SelectionItem.IsSelected, <c>aria-selected</c>).</summary>
    public bool IsSelected => _row.Table.IsRowSelected(_row.Item);

    /// <summary>Whether the table selects rows at all (its selection mode is not <see cref="SelectionMode.None"/>).</summary>
    internal bool IsSelectable => _row.Table.SelectionModeUntyped != SelectionMode.None;

    /// <summary>Selects the row alone, as a click does (SelectionItem.Select).</summary>
    public void Select() => _row.Table.OnRowPressed(_row.Item, 0, KeyModifiers.None, 1);
}

/// <summary>
/// What a table's header cell is: a column header (UI Automation HeaderItem, ARIA <c>columnheader</c>) with Invoke when
/// the column sorts, and its sort state (<c>aria-sort</c>).
/// </summary>
public sealed partial class TableViewColumnHeaderSemantics
{
    private readonly TableViewNode _table;

    private readonly TableCell _cell;

    internal TableViewColumnHeaderSemantics(TableViewNode table, TableCell cell)
    {
        _table = table;
        _cell = cell;
    }

    /// <summary>The column's index among those shown.</summary>
    public int Column => _cell.Column;

    /// <summary>The header's text: the column header's name.</summary>
    public string Name => _table.HeaderOf(Column);

    /// <summary>Whether a click sorts by the column (Invoke is available).</summary>
    public bool IsSortable => _table.IsSortable(Column);

    /// <summary>Whether the column sorts the rows and in which direction: <see langword="null"/> when it does not; tracked.</summary>
    public bool? SortsDescending
    {
        get
        {
            (int position, bool descending, int _) = _table.SortStateOf(Column);
            return position < 0 ? null : descending;
        }
    }

    /// <summary>Sorts by the column, as a click does (Invoke).</summary>
    public void Invoke() => _table.OnHeaderClicked(Column, KeyModifiers.None);
}

/// <summary>
/// What a tree is: UI Automation's Tree control type with the Selection pattern (ARIA <c>tree</c>).
/// </summary>
public sealed partial class TreeViewSemantics
{
    private readonly TreeViewNode _tree;

    internal TreeViewSemantics(TreeViewNode tree) => _tree = tree;

    /// <summary>The selection mode (Selection.CanSelectMultiple, <c>aria-multiselectable</c>).</summary>
    public SelectionMode SelectionMode => _tree.SelectionModeUntyped;

    /// <summary>The number of visible rows (the flattened tree).</summary>
    public int VisibleCount => _tree.Body.Count;
}

/// <summary>
/// What a tree item is: UI Automation's TreeItem with ExpandCollapse and SelectionItem, and its place in the hierarchy
/// (Level, PositionInSet, SizeOfSet; ARIA's <c>aria-level</c>, <c>aria-posinset</c>, <c>aria-setsize</c>, <c>aria-expanded</c>).
/// </summary>
public sealed partial class TreeViewItemSemantics
{
    private readonly TreeViewNode _tree;
    private readonly object _item;

    internal TreeViewItemSemantics(TreeViewNode tree, object item, int depth)
    {
        _tree = tree;
        _item = item;
        Level = depth + 1;
    }

    /// <summary>The item's level, 1 for a root (UIA Level, <c>aria-level</c>).</summary>
    public int Level { get; }

    /// <summary>The item's position among its siblings, from 1, and their number (PositionInSet, SizeOfSet); (0, 0) once it has left.</summary>
    public (int Position, int Size) PositionInSet => _tree.PositionInSet(_item);

    /// <summary>Whether the item can be expanded: false for a leaf (ExpandCollapseState.LeafNode); tracked.</summary>
    public bool CanExpand => _tree.CanExpandItem(_item);

    /// <summary>Whether the item is expanded (ExpandCollapse.ExpandCollapseState, <c>aria-expanded</c>); tracked.</summary>
    public bool IsExpanded => _tree.IsExpandedItem(_item);

    /// <summary>Whether its children are loading (busy, <c>aria-busy</c>); tracked.</summary>
    public bool IsLoading => _tree.IsLoadingItem(_item);

    /// <summary>Whether the item is selected (SelectionItem.IsSelected); tracked.</summary>
    public bool IsSelected => _tree.IsSelected(_item);

    /// <summary>
    /// Whether the item is checked: <see langword="null"/> while only some of the items under it are (ToggleState.Indeterminate,
    /// <c>aria-checked="mixed"</c>); tracked. Only while <see cref="IsCheckable"/>.
    /// </summary>
    public bool? IsChecked => _tree.IsPartiallySelected(_item) ? null : _tree.IsSelected(_item);

    /// <summary>Whether the item has a check box that goes with those under it; tracked.</summary>
    public bool IsCheckable => _tree.SelectionModeUntyped == SelectionMode.Toggle && _tree.ShowsCheckBoxes && _tree.CascadesSelection;

    /// <summary>Whether the tree selects items at all (its selection mode is not <see cref="SelectionMode.None"/>).</summary>
    internal bool IsSelectable => _tree.SelectionModeUntyped != SelectionMode.None;

    /// <summary>Expands or collapses the item (ExpandCollapse.Expand and Collapse).</summary>
    public void SetExpanded(bool expanded)
    {
        if (Reactive.Untracked(() => _tree.IsExpandedItem(_item)) != expanded)
            _tree.Toggle(_item);
    }

    /// <summary>Selects the item alone, as a click does (SelectionItem.Select).</summary>
    public void Select() => _tree.SelectOnly(_item);
}

/// <summary>
/// What a list view is: a list box (ARIA <c>listbox</c>; UI Automation's List control type with the Selection pattern)
/// whose items are options, or, with <see cref="SelectionMode.None"/>, a plain list (ARIA <c>list</c>) of list items.
/// </summary>
public sealed partial class ListViewSemantics
{
    private readonly ListViewNode _list;

    internal ListViewSemantics(ListViewNode list) => _list = list;

    /// <summary>The selection mode (Selection.CanSelectMultiple, <c>aria-multiselectable</c>).</summary>
    public SelectionMode SelectionMode => _list.SelectionModeUntyped;

    /// <summary>The total number of items in the list.</summary>
    public int ItemCount => _list.Body.Count;
}

/// <summary>
/// What a list view item is: an option (ARIA <c>option</c>; UI Automation's ListItem with SelectionItem) with its selected
/// state, or a list item without one in a list that selects nothing, and its position in the whole list
/// (<c>aria-posinset</c>, <c>aria-setsize</c>, <c>aria-selected</c>).
/// </summary>
public sealed partial class ListViewItemSemantics
{
    private readonly ListViewNode _list;
    private readonly object _item;

    internal ListViewItemSemantics(ListViewNode list, object item)
    {
        _list = list;
        _item = item;
    }

    /// <summary>The item's 1-based position and total item count; (0, 0) once it has left.</summary>
    public (int Position, int Size) PositionInSet => _list.PositionInSet(_item);

    /// <summary>Whether the item is selected (SelectionItem.IsSelected); tracked.</summary>
    public bool IsSelected => _list.IsSelected(_item);

    /// <summary>Whether the list selects items at all (its selection mode is not <see cref="SelectionMode.None"/>).</summary>
    internal bool IsSelectable => _list.SelectionModeUntyped != SelectionMode.None;

    /// <summary>Selects the item alone, as a click does (SelectionItem.Select).</summary>
    public void Select() => _list.SelectOnly(_item);
}
