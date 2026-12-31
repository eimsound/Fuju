using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A table: rows from a keyed source under a header of columns, creating only the rows and cells in or near view, so
    /// that it stays fast over hundreds of thousands of rows and dozens of columns.
    /// </summary>
    /// <param name="rows">The tracked sequence of rows, as for <c>List</c>; it may be a LINQ query.</param>
    /// <param name="key">Identifies a row across changes; keys must be unique. Selection is by key.</param>
    /// <param name="columns">The columns, from the start edge: <c>TableViewColumn("Name", (Order o) =&gt; Text(o.Name), Star)</c>.</param>
    /// <remarks>
    /// <para>
    /// <b>Layout.</b> WinUI's <c>TableView</c> at its standard density: a 1 px border rounded 4 px, the header row
    /// (32 px) at the top, rows 32 px high unless <c>.RowHeight(…)</c> says otherwise, 1 px grid lines under each row and
    /// between cells. Cells have 12 px of padding at each side and are clipped to their column. When the columns are wider than the table it scrolls
    /// across, creating only the cells in view; <c>.FrozenColumns(n)</c> keeps the first columns in place meanwhile.
    /// The table needs a bounded size: give it <c>.Grow()</c> in a column or a fixed size.
    /// </para>
    /// <para>
    /// <b>Columns.</b> Dragging a header's end edge resizes its column (WinUI's 8 px gripper), double-clicking the edge
    /// fits the column to the widest cell in view; with the keyboard, <c>Alt</c>+<c>Left</c> and <c>Alt</c>+<c>Right</c>
    /// resize the current column by 8 px, 32 px with <c>Shift</c> (WinUI's <c>ResizeGripper</c>).
    /// </para>
    /// <para>
    /// <b>Sorting.</b> A click on a sortable column's header cycles it ascending, descending and unsorted; with
    /// <c>Shift</c> it adds the column to the sort instead of replacing it. The table <i>reports</i> the requested sort
    /// (<c>.Sort(() =&gt; Sort, s =&gt; Sort = s)</c>) and the application orders the rows it supplies, or the table
    /// sorts them itself with the columns' <c>SortBy</c> keys (<c>.SortRows()</c>).
    /// </para>
    /// <para>
    /// <b>Selection and keyboard.</b> See <see cref="SelectionMode"/>; single by default. The table is one <c>Tab</c>
    /// stop with a current cell: the arrows move it by row and by cell (mirrored in right-to-left layout), <c>Home</c>
    /// and <c>End</c> to the row's first and last cell, with <c>Control</c> to the first and last row, <c>Page Up</c>
    /// and <c>Page Down</c> by a viewport; <c>Up</c> from the first row reaches the header, where <c>Enter</c> or
    /// <c>Space</c> sorts. <c>Enter</c> on a row, or a double click, invokes it (<c>.OnRowInvoked(…)</c>).
    /// </para>
    /// <para>
    /// Accessibility: role grid with its row and column counts (the header row included) and its selection mode; the
    /// header is a row (row 0) of column headers (name from the header, sort direction as <c>aria-sort</c> does); each
    /// row is a row at its index in the whole source; each cell a grid cell at its row and column. When the table
    /// selects, a row and each of its cells carry the row's selected state (UI Automation's adapter reads it on cells).
    /// </para>
    /// </remarks>
    public static TableViewNode<T, TKey> TableView<T, TKey>(Func<IEnumerable<T>> rows, Func<T, TKey> key, params TableViewColumn<T>[] columns)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(columns);
        if (columns.Length == 0)
            throw new ArgumentException("A table needs at least one column.", nameof(columns));
        return new TableViewNode<T, TKey>(rows, key, columns, null);
    }

    /// <summary>
    /// A table whose columns come from a tracked function, so that they can be added, removed, shown, hidden and put in
    /// another order while the table is open; otherwise as
    /// <see cref="TableView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, TableViewColumn{T}[])"/>.
    /// </summary>
    /// <param name="rows">The tracked sequence of rows.</param>
    /// <param name="key">Identifies a row across changes; keys must be unique.</param>
    /// <param name="columns">
    /// The tracked sequence of columns, from the start edge: a <see cref="StateList{T}"/>, or a query over the application's
    /// state. No two columns may have the same id.
    /// </param>
    /// <remarks>
    /// A column is matched across changes by its id (<see cref="TableViewColumn{T}.WithId"/>), or as an object without one.
    /// The scroll position, the widths the user gave columns, the current cell and the sort stay with their columns; a
    /// column that comes back under its id has the width it had. A column object that is replaced by another with the
    /// same id has its cells built again; one that only moves keeps them.
    /// </remarks>
    public static TableViewNode<T, TKey> TableView<T, TKey>(Func<IEnumerable<T>> rows, Func<T, TKey> key, Func<IEnumerable<TableViewColumn<T>>> columns)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(columns);
        return new TableViewNode<T, TKey>(rows, key, null, columns);
    }
}

/// <summary>What a request for a column's menu carries; see <c>.OnColumnMenu(…)</c>.</summary>
public sealed class TableViewColumnMenuEventArgs
{
    internal TableViewColumnMenuEventArgs(int column, Node header, bool byKeyboard)
    {
        Column = column;
        Header = header;
        ByKeyboard = byKeyboard;
    }

    /// <summary>The column's index.</summary>
    public int Column { get; }

    /// <summary>The column's header cell, to anchor a menu or flyout to.</summary>
    public Node Header { get; }

    /// <summary>
    /// Whether the menu key or <c>Shift</c>+<c>F10</c> asked for it; <see langword="false"/> for a secondary click or a long
    /// press on the header.
    /// </summary>
    public bool ByKeyboard { get; }
}

/// <summary>The non-generic part of a table, for its internal parts and for accessibility.</summary>
public abstract class TableViewNode : Node
{
    /// <summary>
    /// The header row's height: WinUI's <c>TableViewHeaderCellPaddingMedium</c> (12,6,12,6) around a 20 px line of the
    /// 14 px <c>TableViewHeaderFontSize</c> (<c>TableView_themeresources.xaml</c>).
    /// </summary>
    public const float HeaderHeight = 32;

    /// <summary>The rows' height unless <c>.RowHeight(…)</c> changes it: WinUI's <c>TableViewRowMinHeightMedium</c>, the standard density.</summary>
    public const float DefaultRowHeight = 32;

    /// <summary>The padding at each side of a cell and a header cell: WinUI's <c>TableViewCellPaddingMedium</c> and <c>TableViewHeaderCellPaddingMedium</c> (12 at the sides).</summary>
    public const float CellPadding = 12;

    /// <summary>How far an <c>Alt</c>+arrow resizes the current column: WinUI's <c>ResizeGripper</c> <c>c_defaultKeyboardIncrement</c>.</summary>
    public const float ResizeStep = 8;

    /// <summary>The table's outer border: WinUI's <c>TableView</c> <c>BorderThickness</c> 1.</summary>
    public const float OuterBorder = 1;

    /// <summary>What <c>Shift</c> multiplies <see cref="ResizeStep"/> by: WinUI's <c>ResizeGripper</c> <c>c_largeIncrementMultiplier</c>.</summary>
    public const float ResizeLargeStepFactor = 4;

    private protected TableViewNode()
    {
    }

    private int _widthsVersion;

    /// <summary>The number of columns, the hidden ones included; tracked. A column's index is its place among them.</summary>
    public abstract int ColumnCount { get; }

    /// <summary>A column's current width, as laid out; 0 while it is hidden. Tracked.</summary>
    public float ColumnWidth(int column)
    {
        Get(ref _widthsVersion);
        int shown = ShownIndexOf(column);
        return shown < 0 ? 0 : ColumnLayout.WidthOf(shown);
    }

    /// <summary>
    /// The width the user or <see cref="SetColumnWidth"/> gave a column, or <see cref="float.NaN"/> while it has its declared
    /// one: what an application saves to restore the layout later. Tracked.
    /// </summary>
    public float ColumnWidthOverride(int column)
    {
        Get(ref _widthsVersion);
        return OverrideOf(column);
    }

    /// <summary>
    /// Gives a column a width, as dragging its header's edge does, kept within the column's smallest and largest;
    /// <see cref="float.NaN"/> gives it back its declared width. It does not call <c>.OnColumnResized(…)</c>.
    /// </summary>
    /// <param name="column">The column's index.</param>
    /// <param name="width">The width, in logical pixels.</param>
    public void SetColumnWidth(int column, float width)
    {
        if (!float.IsNaN(width))
            ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Reactive.Untracked(() => ColumnCount));
        OverrideWidth(column, width);
        WidthsChanged();
    }

    /// <summary>Gives a column the width of the widest cell in view and its header, as double-clicking its header's edge does.</summary>
    /// <param name="column">The column's index; nothing happens while it is hidden.</param>
    public void FitColumn(int column)
    {
        int shown = ShownIndexOf(column);
        if (shown >= 0)
            FitShown(shown, byUser: false);
    }

    /// <summary>Gives every column back its declared width.</summary>
    public void ResetColumnWidths()
    {
        for (int i = Reactive.Untracked(() => ColumnCount) - 1; i >= 0; i--)
            OverrideWidth(i, float.NaN);
        WidthsChanged();
    }

    /// <summary>Tells what read a column's width that it may have changed.</summary>
    private protected void WidthsChanged() => Set(ref _widthsVersion, _widthsVersion + 1);

    private protected abstract float OverrideOf(int column);

    private protected abstract void OverrideWidth(int column, float width);

    /// <summary>How many columns are shown. The internal parts count only these: their column is an index among them.</summary>
    internal abstract int ShownCount { get; }

    /// <summary>The index among the shown columns of a column, or -1 while it is hidden.</summary>
    private protected abstract int ShownIndexOf(int column);

    /// <summary>The header row.</summary>
    internal abstract TableLine HeaderLine { get; }

    /// <summary>The header row's current height: 0 when the table shows none.</summary>
    internal abstract float HeaderExtent { get; }

    /// <summary>What draws the table: its own presenter, or the design's (<see cref="Design.Tables"/>).</summary>
    internal TableViewPresenter Look => _presenter.Value ?? AppTheme.Design.Tables;

    private readonly Signal<TableViewPresenter?> _presenter = new(null);

    internal void SetPresenter(TableViewPresenter presenter)
    {
        _presenter.Value = presenter;
        InvalidatePaint();
        InvalidateRows();
    }

    private protected abstract void InvalidateRows();

    internal abstract TableViewGridLines Lines { get; }

    /// <summary>The style of a row; tracked.</summary>
    internal abstract Style? RowStyleOf(object row);

    /// <summary>What every other row is filled with, if anything.</summary>
    internal abstract ColorToken? AlternateFill { get; }

    /// <summary>Whether the user can move a column by its header.</summary>
    internal abstract bool CanMove(int column);

    /// <summary>Moves a column among the shown ones, as the user asked.</summary>
    internal abstract void MoveShown(int from, int to);

    internal abstract void OnResized(int column);

    // ---- Groups ----

    internal abstract object? GroupStartingAt(object row);

    internal abstract bool IsGroupOpen(object group);

    internal abstract bool IsGroupFocused(object group);

    internal abstract void ToggleGroup(object group);

    internal abstract void GoToGroup(object group);

    internal abstract Node CreateGroupHeader(object group);

    /// <summary>The height of a group's header.</summary>
    internal abstract float GroupExtent { get; }

    /// <summary>The rows' height, or NaN for rows as high as their cells.</summary>
    internal abstract float RowExtentNow { get; }

    internal abstract TableColumnLayout ColumnLayout { get; }

    internal abstract ListNode Body { get; }

    internal abstract SelectionMode SelectionModeUntyped { get; }

    /// <summary>Creates the content of a cell; called inside the cell's scope.</summary>
    internal abstract Node CreateCell(object row, int column);

    internal abstract Align AlignmentOf(int column);

    internal abstract string HeaderOf(int column);

    /// <summary>The header's name for assistive technology, or null for content that names itself.</summary>
    internal abstract string? HeaderNameOf(int column);

    /// <summary>What a header shows, as a new node.</summary>
    internal abstract Node CreateHeader(int column);

    /// <summary>Applies what the application said about a header, a row or a cell to its node.</summary>
    internal abstract void ConfigureHeader(int column, Node cell);

    internal abstract void ConfigureRow(object row, Node node);

    /// <summary>Has a row's node start the drags of its rows, if they can be dragged.</summary>
    internal abstract void AttachDrag(object row, Node node);

    internal abstract void ConfigureCell(object row, int column, Node cell);

    internal abstract bool IsSortable(int column);

    internal abstract bool IsResizable(int column);

    /// <summary>Where a column is in the sort and in which direction, as of now; tracked.</summary>
    internal abstract (int Position, bool Descending, int Count) SortStateOf(int column);

    internal abstract void OnHeaderClicked(int column, KeyModifiers modifiers);

    /// <summary>Asks the application for a column's menu; whether it handles such requests (<c>.OnColumnMenu</c>).</summary>
    internal abstract bool OnHeaderMenu(int column, Node header, bool byKeyboard);

    internal abstract void OnRowPressed(object row, int column, KeyModifiers modifiers, int clickCount);

    /// <summary>The current cell's column if <paramref name="row"/> is the current row and focus shows, else -1; tracked.</summary>
    internal abstract int FocusedColumnOf(object row);

    /// <summary>The header's focused column, or -1; tracked.</summary>
    internal abstract int FocusedHeaderColumn { get; }

    /// <summary>A row's selection; tracked.</summary>
    internal abstract bool IsRowSelected(object row);

    /// <summary>Whether <paramref name="row"/> is currently the last row in the presented table.</summary>
    internal abstract bool IsLastRow(object row);

    /// <summary>Whether the last header column reaches the table's outer end edge (not short of it or stopped before a vertical bar).</summary>
    internal abstract bool HeaderReachesEndEdge { get; }

    /// <summary>Records the natural width of content in a column; grows an Auto column at the next frame.</summary>
    internal abstract void ReportNatural(int column, float width);

    internal abstract void ResizeShown(int column, float width);

    internal abstract void FitShown(int column, bool byUser);

    /// <summary>The scroll position across, as the rows and the header see it.</summary>
    internal float CrossOffset => Body.CrossOffsetUntracked;
}

/// <summary>A table; see <see cref="UI.TableView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, TableViewColumn{T}[])"/>.</summary>
/// <typeparam name="T">The rows' type.</typeparam>
/// <typeparam name="TKey">The rows' key type.</typeparam>
public sealed partial class TableViewNode<T, TKey> : TableViewNode
    where TKey : notnull
{
    // The columns, the hidden ones included; which of them are shown, in order; and where each is among those, or -1.
    private TableViewColumn<T>[] _columns = [];
    private int[] _shown = [];
    private int[] _shownOf = [];
    private readonly Func<IEnumerable<TableViewColumn<T>>>? _columnSource;
    private TableViewColumn<T>[] _given; // The columns the table was made with, in the user's order, without a source.
    private int _givenVersion;
    private int _columnsRevision;
    private object? _userMoved; // The identity of the column the user moved, until the columns changed.
    private int _userMovedTo; // The shown place they moved it to.
    private int _frozen;
    private readonly Dictionary<object, float> _hiddenWidths = []; // The widths given to columns not shown, by identity.
    private readonly TableColumnLayout _layout = new();
    private bool _reorders;
    private Action<TableViewColumnReorderedEventArgs>? _reordered;
    private Action<TableViewColumnResizedEventArgs>? _resized;
    private readonly List<int> _fitted = [];
    private readonly List<int> _fittedByUser = [];
    private readonly List<object> _userFits = []; // The identities of the columns the user asked to fit.

    private readonly Func<IEnumerable<T>> _source;
    private readonly Func<T, TKey> _key;
    private readonly ListNode<T, TKey> _list;
    private readonly TableHeaderRow _header;
    private readonly ItemNavigator<TKey> _navigator = new();
    private readonly RowSource _rowSource;

    // Sorting: the request (bound or kept here) and whether the table orders the rows itself.
    private Func<TableViewSort> _sort;
    private Action<TableViewSort> _setSort;
    private readonly Signal<TableViewSort> _ownSort = new(TableViewSort.None);
    private bool _sortBound;
    private readonly List<SortKey<T>> _presentedKeys = []; // What the presented rows were ordered by.
    private int _sortKeysVersion;
    private readonly Signal<bool> _sortsRows = new(false);
    private readonly List<T> _sortInput = [];
    private readonly List<T> _sortOutput = [];
    private int[] _permutation = [];
    private TableViewSort? _presentedSort;
    private int[] _scratch = [];

    // Where in the navigator's current row the keyboard is: tracked, so that rows show the focus visual on the cell.
    private int _currentColumn;
    private bool _headerCurrent;
    private int _currentVersion;
    private int _columnsVersion;
    private bool _columnsPending;
    private float _rowHeight = DefaultRowHeight;
    private bool _rowHeightSet;
    private TableViewDensity _density;
    private bool _showsHeader = true;
    private TableViewGridLines _lines;
    private ColorToken? _alternate;
    private readonly Signal<Func<T, Style?>?> _rowStyle = new(null);
    private readonly Signal<bool> _isEmpty = new(false);
    private Node? _empty;
    private Action<T, Node>? _configureRow;
    private float _innerWidth;
    private float _vKept;
    private float _hKept;
    private bool _measuringList;

    private Action<T>? _invoked;
    private Action<TableViewColumnMenuEventArgs>? _menu;

    internal TableViewNode(Func<IEnumerable<T>> rows, Func<T, TKey> key, TableViewColumn<T>[]? columns, Func<IEnumerable<TableViewColumn<T>>>? columnSource)
    {
        _given = columns is null ? [] : (TableViewColumn<T>[])columns.Clone();
        _columnSource = columnSource;
        _source = rows;
        _key = key;
        _sort = () => _ownSort.Value;
        _setSort = s => _ownSort.Value = s;

        new ColumnsComputation(this).Run(); // Before the parts, which are made for the columns.
        _header = new TableHeaderRow(this);
        _list = new ListNode<T, TKey>(Present, key, row => _grouping is null ? new TableRowNode(this, row!) : new TableGroupedRow(this, row!), Orientation.Vertical);
        _list.Role(SemanticRole.GenericContainer); // Rows are the grid's, not a list's.
        _list.ItemsTakePresses = true; // Rows are pressed, not selected as text.
        _list.FixedItemExtent = _rowHeight;
        _list.ContentCrossExtent = 0;
        NodeInput.Of(_list).Focusability = Focusability.NotFocusable;
        _list.AddCrossFollower(_header);
        _list.SetAfterMeasure(OnListMeasured);
        AddChild(_header);
        AddChild(_list);
        _isEmpty.Value = _list.Count == 0;

        Interaction.Semantics = new TableViewSemantics(this);
        _rowSource = new RowSource(this);
        _navigator.Attach(this, _rowSource);
        this.OnControlKeyDown(OnKey, first: true); // What is not a row's: resizing, menus and the header.
        Binding<int>.Start(this, () => Get(ref _columnsVersion), static (n, _) => ((TableViewNode<T, TKey>)n).ApplyColumnGrowth());
    }

    /// <inheritdoc/>
    public override int ColumnCount
    {
        get
        {
            Get(ref _columnsRevision);
            return _columns.Length;
        }
    }

    /// <summary>The columns, the hidden ones included; tracked.</summary>
    public ReadOnlySpan<TableViewColumn<T>> Columns
    {
        get
        {
            Get(ref _columnsRevision);
            return _columns;
        }
    }

    /// <summary>The index of the column with an id, or -1; tracked.</summary>
    public int IndexOfColumn(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Get(ref _columnsRevision);
        return FindColumn(id);
    }

    private int FindColumn(string id)
    {
        for (int i = 0; i < _columns.Length; i++)
        {
            if (_columns[i].Id == id)
                return i;
        }

        return -1;
    }

    /// <summary>The list of rows inside the table: its scroll position, visible range and materialised rows.</summary>
    public ListNode<T, TKey> Rows => _list;

    /// <summary>How many leading columns, the hidden ones among them included, stay in place while the others scroll across.</summary>
    public int FrozenColumnCount
    {
        get => Math.Min(_frozen, _columns.Length);
        set
        {
            _frozen = Math.Max(0, value);
            ApplyFrozen();
        }
    }

    private void ApplyFrozen()
    {
        int shown = 0;
        while (shown < _shown.Length && _shown[shown] < _frozen)
            shown++;
        if (shown == _layout.FrozenRequest)
            return;
        _layout.FrozenRequest = shown;
        InvalidateLayout();
    }

    /// <summary>
    /// The heights of the header and the rows; <see cref="RowExtent"/>, once set, decides the rows' instead.
    /// </summary>
    public TableViewDensity Density
    {
        get => _density;
        set
        {
            if (value == _density)
                return;
            _density = value;
            if (!_rowHeightSet)
            {
                _rowHeight = DensityHeight;
                ApplyRowExtent();
            }

            InvalidateLayout();
        }
    }

    // Source: TableView_themeresources.xaml, TableViewRowMinHeightSmall, Medium and Large, and the header's padding of 2, 6 and 10 around a 20 px line.
    private float DensityHeight => _density switch
    {
        TableViewDensity.Compact => 24,
        TableViewDensity.Comfortable => 40,
        _ => DefaultRowHeight,
    };

    /// <summary>Whether the header row shows. True by default.</summary>
    public bool ShowsHeader
    {
        get => _showsHeader;
        set
        {
            if (value == _showsHeader)
                return;
            _showsHeader = value;
            _header.IsVisible = value;
            if (!value && _headerCurrent)
                SetPlace(_currentColumn);
            InvalidateLayout();
            InvalidateSemantics();
        }
    }

    /// <summary>Which grid lines show between the cells. <see cref="TableViewGridLines.All"/> by default.</summary>
    public TableViewGridLines GridLineKind
    {
        get => _lines;
        set
        {
            if (value == _lines)
                return;
            _lines = value;
            InvalidateRows();
        }
    }

    /// <summary>The rows' height, or <see cref="float.NaN"/> for rows as high as their content (measured, a slower path).</summary>
    public float RowExtent
    {
        get => _rowHeight;
        set
        {
            if (value.Equals(_rowHeight))
                return;
            _rowHeight = value;
            _rowHeightSet = true;
            ApplyRowExtent();
        }
    }

    private void ApplyRowExtent()
    {
        // With groups' headers among them the list's items differ in height, and it measures them.
        _list.FixedItemExtent = _grouping is null ? _rowHeight : float.NaN;
        if (_grouping is null)
            return;
        foreach (Node row in _list.Children)
            row.InvalidateOwnLayout();
    }

    /// <summary>How many rows can be selected.</summary>
    public SelectionMode SelectionKind
    {
        get => _navigator.Selection.Mode;
        set => _navigator.Selection.Mode = value;
    }

    /// <summary>The selection and the current row, as a list of the application's own rows has them.</summary>
    public ItemNavigator<TKey> Navigator => _navigator;

    /// <summary>The selected rows' keys; tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _navigator.Selection.Keys;

    /// <summary>The sort the table shows (and applies, with <c>.SortRows()</c>); tracked.</summary>
    public TableViewSort CurrentSort => _sort() ?? TableViewSort.None;

    /// <summary>Whether the table orders the rows itself by the columns' sort keys.</summary>
    public bool SortsRows => Reactive.Untracked(() => _sortsRows.Value);

    /// <summary>The current row's key and whether there is one (not while the keyboard is on a group's header), and the current cell's column; tracked.</summary>
    public (bool HasRow, TKey Key, int Column) CurrentCell
    {
        get
        {
            Get(ref _currentVersion);
            (bool hasRow, TKey key) = _navigator.CurrentItem;
            return (hasRow && !OnGroupHeader(CurrentIndex), key, _currentColumn < _shown.Length ? _shown[_currentColumn] : 0);
        }
    }

    internal override TableColumnLayout ColumnLayout => _layout;

    internal override ListNode Body => _list;

    internal override SelectionMode SelectionModeUntyped => _navigator.Selection.Mode;

    internal void BindSort(Func<TableViewSort> sort, Action<TableViewSort> setSort, bool sortsRows)
    {
        ArgumentNullException.ThrowIfNull(sort);
        ArgumentNullException.ThrowIfNull(setSort);
        _sort = sort;
        _setSort = setSort;
        _sortBound = true;
        _sortsRows.Value = sortsRows;
    }

    internal void KeepSort(bool sortsRows) => _sortsRows.Value = sortsRows;

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) => _navigator.Selection.Bind(selected, select);

    internal void SetInvoked(Action<T> invoked) => _invoked = invoked;

    internal void SetColumnMenu(Action<TableViewColumnMenuEventArgs> menu) => _menu = menu;

    internal void SetResized(Action<TableViewColumnResizedEventArgs> resized) => _resized = resized;

    internal void EnableReorder(Action<TableViewColumnReorderedEventArgs>? reordered)
    {
        _reorders = true;
        _reordered = reordered;
        Set(ref _columnsRevision, _columnsRevision + 1); // The headers read whether they can be dragged.
    }

    internal void SetRowStyle(Func<T, Style?>? style) => _rowStyle.Value = style;

    internal void SetAlternate(ColorToken? color)
    {
        _alternate = color;
        InvalidateRows();
    }

    internal void SetEmpty(Func<Node> content)
    {
        if (_empty is not null)
            throw new InvalidOperationException("The table already has content for when it is empty.");
        _empty = UI.Stack(UI.Show(() => _isEmpty.Value, content)).AlignItems(Align.Center);
        _empty.Visible(() => _isEmpty.Value);
        AddChild(_empty);
    }

    private protected override void InvalidateRows()
    {
        foreach (Node row in _list.Children)
        {
            row.InvalidatePaint();
            TableGroupedRow.In(row)?.InvalidatePaintOfCells();
        }
    }

    /// <summary>Makes a row current, as a click does without selecting, and scrolls it into view.</summary>
    public void MoveCurrent(TKey key, int column = 0)
    {
        int index = _list.IndexOf(key);
        if (index < 0)
            throw new ArgumentException("No row has the key.", nameof(key));
        SetPlace(Math.Max(0, column < 0 || column >= _columns.Length ? 0 : _shownOf[column]));
        _navigator.MoveCurrent(key);
    }

    // ---- Sorting ----

    /// <summary>The rows as the list receives them: the source, ordered by the sort when the table sorts.</summary>
    private IEnumerable<T> Present()
    {
        Get(ref _groupingVersion);
        return _grouping is { } grouping ? Grouped(grouping) : Ordered(_source());
    }

    private IEnumerable<T> Ordered(IEnumerable<T> rows)
    {
        if (!_sortsRows.Value)
            return rows;
        TableViewSort sort = _sort() ?? TableViewSort.None;
        _presentedKeys.Clear();
        if (sort.Count > 0)
            Get(ref _sortKeysVersion);
        if (!sort.Equals(_presentedSort))
        {
            if (_presentedSort is not null)
                _list?.StartAtTopOnNextChange(); // A new order is shown from its start.
            _presentedSort = sort;
        }

        if (sort.Count == 0)
            return rows;

        List<T> input = _sortInput;
        CopyRows(rows, input);
        Reactive.Untracked(() =>
        {
            SortRowsNow(input, sort);
            return 0;
        });
        return _sortOutput;
    }

    private static void CopyRows(IEnumerable<T> rows, List<T> into)
    {
        into.Clear();

        // Not a test for IReadOnlyList<T>: a cast to that covariant interface keeps its type data for every list and
        // array type (about 16 KB); arrays, lists and state lists are copied directly instead.
        if (rows is T[] array)
        {
            into.AddRange(array);
        }
        else if (rows is List<T> rowList)
        {
            into.AddRange(rowList);
        }
        else if (rows is StateList<T> state)
        {
            for (int i = 0; i < state.Count; i++)
                into.Add(state[i]);
        }
        else
        {
            foreach (T row in rows)
                into.Add(row);
        }
    }

    private void SortRowsNow(List<T> input, TableViewSort sort)
    {
        int count = input.Count;
        var comparer = new RowComparer(sort.Count);
        for (int i = 0; i < sort.Count; i++)
        {
            TableViewSortColumn c = sort[i];
            if (KeyOf(c) is { } key)
            {
                _presentedKeys.Add(key);
                key.Prepare(input);
                comparer.Add(key, c.Descending);
            }
        }

        if (_permutation.Length < count)
            _permutation = new int[count];
        for (int i = 0; i < count; i++)
            _permutation[i] = i;
        if (comparer.Count > 0)
            StableIndexSort.Sort(_permutation, ref _scratch, count, comparer);
        comparer.Release();

        List<T> output = _sortOutput;
        output.Clear();
        for (int i = 0; i < count; i++)
            output.Add(input[_permutation[i]]);
        input.Clear();
    }

    private sealed class RowComparer(int capacity) : StableIndexSort.IComparer
    {
        private readonly SortKey<T>[] _keys = new SortKey<T>[capacity];
        private readonly bool[] _descending = new bool[capacity];

        public int Count { get; private set; }

        public void Add(SortKey<T> key, bool descending)
        {
            _keys[Count] = key;
            _descending[Count] = descending;
            Count++;
        }

        public int Compare(int a, int b)
        {
            for (int i = 0; i < Count; i++)
            {
                int c = _keys[i].Compare(a, b);
                if (c != 0)
                    return _descending[i] ? -c : c;
            }

            return 0;
        }

        public void Release()
        {
            for (int i = 0; i < Count; i++)
                _keys[i].Release();
        }
    }

    /// <summary>The column a sort names, or -1 if the table has none such.</summary>
    private int ColumnOf(TableViewSortColumn sorted) =>
        sorted.ColumnId is { } id ? FindColumn(id) : sorted.Column < _columns.Length ? sorted.Column : -1;

    private SortKey<T>? KeyOf(TableViewSortColumn sorted) => ColumnOf(sorted) is >= 0 and int column ? _columns[column].SortKey : null;

    internal override (int Position, bool Descending, int Count) SortStateOf(int column)
    {
        Get(ref _columnsRevision);
        TableViewSort sort = _sort() ?? TableViewSort.None;
        int position = -1;
        bool descending = false;
        int count = 0;
        for (int i = 0; i < sort.Count; i++)
        {
            int sorted = ColumnOf(sort[i]);
            if (sorted < 0)
                continue;
            if (column < _shown.Length && sorted == _shown[column])
            {
                position = count;
                descending = sort[i].Descending;
            }

            count++;
        }

        return (position, descending, count);
    }

    internal override void OnHeaderClicked(int column, KeyModifiers modifiers)
    {
        if (!IsSortable(column))
            return;
        int index = _shown[column];
        bool add = (modifiers & KeyModifiers.Shift) != 0;
        TableViewSort current = (Reactive.Untracked(_sort) ?? TableViewSort.None).Named(i => i < _columns.Length ? _columns[i].Id : null);
        TableViewSort next = _columns[index].Id is { } id ? current.Toggle(id, add) : current.Toggle(index, add);
        if (!_sortsRows.Value)
            _list.StartAtTopOnNextChange(); // The application's rows in the new order arrive with its next change.
        _setSort(next);
    }

    internal override bool OnHeaderMenu(int column, Node header, bool byKeyboard)
    {
        if (_menu is not { } menu)
            return false;
        menu(new TableViewColumnMenuEventArgs(_shown[column], header, byKeyboard));
        return true;
    }

    // ---- Columns ----

    private sealed class ColumnsComputation(TableViewNode<T, TKey> table) : Computation
    {
        private protected override void Execute() => table.UpdateColumns();
    }

    private void UpdateColumns()
    {
        // Tracked: the source, each column's visibility and what is changed on a column later.
        var next = new List<TableViewColumn<T>>();
        if (_columnSource is { } source)
        {
            foreach (TableViewColumn<T> column in source() ?? throw new InvalidOperationException("A table's columns function returned null."))
                next.Add(column);
        }
        else
        {
            Get(ref _givenVersion);
            next.AddRange(_given);
        }

        var visible = new bool[next.Count];
        for (int i = 0; i < visible.Length; i++)
        {
            next[i].Follow();
            visible[i] = next[i].IsVisible;
        }

        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            ApplyColumns(next.ToArray(), visible);
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    /// <summary>Installs the columns; what belongs to a column (its width, sort, cells, the current cell) follows its identity.</summary>
    private void ApplyColumns(TableViewColumn<T>[] columns, bool[] visible)
    {
        var indexOf = new Dictionary<object, int>(columns.Length);
        for (int i = 0; i < columns.Length; i++)
        {
            if (!indexOf.TryAdd(columns[i].Identity, i))
                throw new InvalidOperationException("A table received the same column twice: " + (columns[i].Id ?? columns[i].Header));
        }

        TableViewColumn<T>[] old = _columns;
        int[] oldShown = _shown;
        var newIndex = new int[old.Length];
        for (int i = 0; i < old.Length; i++)
            newIndex[i] = indexOf.TryGetValue(old[i].Identity, out int at) ? at : -1;

        int count = 0;
        foreach (bool shows in visible)
            count += shows ? 1 : 0;
        var shown = new int[count];
        var shownOf = new int[columns.Length];
        for (int i = 0, k = 0; i < columns.Length; i++)
        {
            shownOf[i] = visible[i] ? k : -1;
            if (visible[i])
                shown[k++] = i;
        }

        // Among the shown columns: where each old one is now (by identity, and only while it is the same object, whose
        // cells stay), and where each new one was.
        var moved = new int[oldShown.Length];
        var cells = new int[oldShown.Length];
        var from = new int[count];
        Array.Fill(from, -1);
        for (int k = 0; k < oldShown.Length; k++)
        {
            int index = newIndex[oldShown[k]];
            moved[k] = index < 0 ? -1 : shownOf[index];
            cells[k] = moved[k] >= 0 && columns[index] == old[oldShown[k]] ? moved[k] : -1;
            if (moved[k] >= 0)
                from[moved[k]] = k;
            else if (!float.IsNaN(_layout.UserWidthOf(k)) && (index >= 0 || old[oldShown[k]].Id is not null))
                _hiddenWidths[old[oldShown[k]].Identity] = _layout.UserWidthOf(k);
        }

        var tracks = new GridTrack[count];
        var minimums = new float[count];
        var maximums = new float[count];
        for (int k = 0; k < count; k++)
        {
            TableViewColumn<T> column = columns[shown[k]];
            tracks[k] = column.Width;
            minimums[k] = column.MinimumWidth;
            maximums[k] = column.MaximumWidth;
        }

        _columns = columns;
        _shown = shown;
        _shownOf = shownOf;
        _layout.Reset(tracks, minimums, maximums, from);
        for (int k = 0; k < count; k++)
        {
            if (from[k] < 0 && _hiddenWidths.Remove(columns[shown[k]].Identity, out float width))
                _layout.SetUserWidth(k, width);
        }

        ApplyFrozen();

        // The current cell stays on its column, or on the one now in its place.
        int current = _currentColumn < moved.Length ? moved[_currentColumn] : -1;
        _currentColumn = current >= 0 ? current : Math.Clamp(_currentColumn, 0, Math.Max(0, count - 1));

        if (!_sortBound)
            FollowColumns(newIndex);
        SortKeysMayHaveChanged();

        if (_header is not null)
        {
            _header.RemapColumns(cells, moved);
            foreach (Node node in _list.Children)
            {
                if (TableGroupedRow.In(node) is { } row)
                    row.RemapColumns(cells, moved);
            }
        }

        Set(ref _currentVersion, _currentVersion + 1);
        Set(ref _columnsRevision, _columnsRevision + 1);
        WidthsChanged();
        InvalidateLayout();

        // A column the user moved is where they put it (a function of columns may leave it where it was).
        if (_userMoved is { } identity)
        {
            _userMoved = null;
            if (_userMovedTo < count && columns[shown[_userMovedTo]].Identity.Equals(identity))
                Accessibility.MoveAnnouncement.Announce(this, columns[shown[_userMovedTo]].Header, _header?.CellAt(_userMovedTo), _userMovedTo, count);
        }
    }

    /// <summary>Has the sort name the same columns by their new indices, without starting at the top as another order would.</summary>
    private void FollowColumns(int[] newIndex)
    {
        TableViewSort sort = Reactive.Untracked(_sort) ?? TableViewSort.None;
        TableViewSort next = sort.Remap(newIndex, id => FindColumn(id) >= 0);
        if (ReferenceEquals(next, sort))
            return;
        if (next.Count == sort.Count && sort.Equals(_presentedSort))
            _presentedSort = next;
        _setSort(next);
    }

    private void SortKeysMayHaveChanged()
    {
        if (!_sortsRows.Peek())
            return;
        TableViewSort sort = Reactive.Untracked(_sort) ?? TableViewSort.None;
        int used = 0;
        for (int i = 0; i < sort.Count; i++)
        {
            if (KeyOf(sort[i]) is not { } key)
                continue;
            if (used >= _presentedKeys.Count || _presentedKeys[used] != key)
            {
                used = -1;
                break;
            }

            used++;
        }

        if (used != _presentedKeys.Count)
            Set(ref _sortKeysVersion, _sortKeysVersion + 1);
    }

    /// <summary>
    /// Moves a column, for a table whose columns were given directly: with a function of columns, change what it reads
    /// instead. The sort, the widths and the current cell stay with their columns.
    /// </summary>
    /// <param name="column">The column's index.</param>
    /// <param name="newIndex">Its index once it has been taken out and inserted again.</param>
    /// <exception cref="InvalidOperationException">The columns come from a function.</exception>
    public void MoveColumn(int column, int newIndex)
    {
        if (_columnSource is not null)
            throw new InvalidOperationException("The table's columns come from a function: change the state it reads.");
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, _given.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(newIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(newIndex, _given.Length);
        if (column == newIndex)
            return;
        var order = new List<TableViewColumn<T>>(_given);
        TableViewColumn<T> moved = order[column];
        order.RemoveAt(column);
        order.Insert(newIndex, moved);
        var indices = new int[_given.Length];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = order.IndexOf(_given[i]);
        _given = order.ToArray();
        if (_sortBound)
            FollowColumns(indices); // The table changed what the indices in the application's sort mean.
        Set(ref _givenVersion, _givenVersion + 1);
    }

    // The columns that stay in place move only among themselves, as in WinUI (TableView::IsColumnMoveAllowed).
    internal override bool CanMove(int column)
    {
        Get(ref _columnsRevision);
        int frozen = _layout.FrozenRequest;
        return _reorders && column < _shown.Length && (column < frozen ? frozen : _shown.Length - frozen) > 1;
    }

    internal override void MoveShown(int from, int to)
    {
        int frozen = _layout.FrozenRequest;
        if (!CanMove(from) || from == to || (uint)to >= (uint)_shown.Length || (from < frozen) != (to < frozen))
            return;

        // Next to the shown column whose place it takes, so that hidden ones between them stay where they are
        // (TableView::ColumnReorderTargetIndex).
        int old = _shown[from];
        int next = _shown[to];
        string? id = _columns[old].Id;
        _userMoved = _columns[old].Identity;
        _userMovedTo = to;
        if (_columnSource is null)
            MoveColumn(old, next);
        _reordered?.Invoke(new TableViewColumnReorderedEventArgs(id, old, next));
    }

    internal override void OnResized(int column)
    {
        // The width given, which the next layout puts in effect.
        if (_resized is { } resized && column < _shown.Length)
            resized(new TableViewColumnResizedEventArgs(_shown[column], _columns[_shown[column]].Id, _layout.UserWidthOf(column)));
    }

    internal override int ShownCount
    {
        get
        {
            Get(ref _columnsRevision);
            return _shown.Length;
        }
    }

    private protected override int ShownIndexOf(int column)
    {
        Get(ref _columnsRevision);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, _columns.Length);
        return _shownOf[column];
    }

    private protected override float OverrideOf(int column) => ShownIndexOf(column) is >= 0 and int shown
        ? _layout.UserWidthOf(shown)
        : _hiddenWidths.TryGetValue(_columns[column].Identity, out float width) ? width : float.NaN;

    private protected override void OverrideWidth(int column, float width)
    {
        if (_shownOf[column] is >= 0 and int shown)
            ResizeShown(shown, width);
        else if (float.IsNaN(width))
            _hiddenWidths.Remove(_columns[column].Identity);
        else
            _hiddenWidths[_columns[column].Identity] = width;
    }

    internal override TableLine HeaderLine => _header;

    internal override float HeaderExtent => _showsHeader ? DensityHeight : 0;

    internal override TableViewGridLines Lines => _lines;

    internal override ColorToken? AlternateFill => _alternate;

    internal override Style? RowStyleOf(object row) => _rowStyle.Value?.Invoke((T)row) ?? Look.Row(IsRowSelected(row));

    internal override Node CreateCell(object row, int column) =>
        _columns[_shown[column]].Cell((T)row) ?? throw new InvalidOperationException("A table column's cell returned null.");

    internal override Align AlignmentOf(int column) => _columns[_shown[column]].CellAlignment;

    internal override string HeaderOf(int column)
    {
        Get(ref _columnsRevision);
        return column < _shown.Length ? _columns[_shown[column]].Header : "";
    }

    internal override string? HeaderNameOf(int column)
    {
        Get(ref _columnsRevision);
        return column < _shown.Length ? _columns[_shown[column]].HeaderContent.Name : null;
    }

    internal override Node CreateHeader(int column) => _columns[_shown[column]].HeaderContent.ToNode();

    internal override void ConfigureHeader(int column, Node cell) => _columns[_shown[column]].ApplyItemContainer(cell);

    internal override void ConfigureRow(object row, Node node)
    {
        if (_configureRow is { } configure)
            Unfollowed(configure, (T)row, node);
    }

    internal override void ConfigureCell(object row, int column, Node cell)
    {
        if (_columns[_shown[column]].ConfigureCell is { } configure)
            Unfollowed(configure, (T)row, cell);
    }

    private static void Unfollowed(Action<T, Node> configure, T row, Node node)
    {
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            configure(row, node);
        }
        finally
        {
            Computation.Current = tracking;
        }
    }

    private ItemDrag<T>? _drag;

    internal override void AttachDrag(object row, Node node) => _drag?.Attach(node, () => (T)row);

    internal void SetDragged(Func<IReadOnlyList<T>, DragContent?> content, Action<IReadOnlyList<T>, DragResult>? ended)
    {
        if (_drag is null)
        {
            _drag = new ItemDrag<T>(this, row => ItemDrag.Together(_navigator.Selection, row, _key(row), _list.Count, _list.KeyAt, i => _list[i], i => !IsHeaderOnly(i)));
            _list.RebuildItems();
        }

        _drag.Content = content;
        _drag.Ended = ended;
    }

    internal void AddRowConfiguration(Action<T, Node> configure) => _configureRow += configure;

    internal override bool IsSortable(int column)
    {
        Get(ref _columnsRevision);
        return column < _shown.Length && _columns[_shown[column]].IsSortable;
    }

    internal override bool IsResizable(int column) => _columns[_shown[column]].IsResizable;

    internal override void ReportNatural(int column, float width)
    {
        if (!_layout.ReportNatural(column, width) || _columnsPending)
            return;
        _columnsPending = true;
        Set(ref _columnsVersion, _columnsVersion + 1); // Applied at the next frame, after this layout.
    }

    private void ApplyColumnGrowth()
    {
        if (!_columnsPending)
            return;
        _columnsPending = false;
        _fitted.Clear();
        _layout.EndFit(_fitted);
        _layout.Invalidate();
        InvalidateLayout();
        if (_fitted.Count == 0)
            return;
        WidthsChanged();
        foreach (int column in _fitted)
        {
            if (_userFits.Remove(_columns[_shown[column]].Identity))
                _fittedByUser.Add(column);
        }

        _userFits.Clear();
        if (_fittedByUser.Count == 0)
            return;
        foreach (int column in _fittedByUser)
            OnResized(column);
        _fittedByUser.Clear();
    }

    internal override void ResizeShown(int column, float width)
    {
        _layout.SetUserWidth(column, width);
        InvalidateLayout();
    }

    internal override void FitShown(int column, bool byUser)
    {
        if (byUser)
            _userFits.Add(_columns[_shown[column]].Identity);

        // The widest content on screen: the column is measured as Auto at the next layout, the header and the cells
        // in view reporting their natural widths, and keeps the widest as its width.
        _layout.BeginFit(column);
        _fitPending = true;
        InvalidateLayout();
    }

    private bool _fitPending;

    /// <summary>Resizes a column by the keyboard's step.</summary>
    private void ResizeCurrent(float amount)
    {
        int column = _currentColumn;
        if (column >= _shown.Length || !IsResizable(column))
            return;
        float width = Math.Clamp(_layout.WidthOf(column) + amount, _columns[_shown[column]].MinimumWidth, _columns[_shown[column]].MaximumWidth);
        ResizeShown(column, width);
        RevealColumn(column);
        _resized?.Invoke(new TableViewColumnResizedEventArgs(_shown[column], _columns[_shown[column]].Id, width));
    }

    // ---- Layout ----

    private float HorizontalBesideSpace() =>
        _list.ShowsScrollBars && _list.HorizontalBar is { } bar && Host is { ScrollBars: ScrollBarMode.AlwaysBeside }
            ? bar.Thickness + (2 * ScrollBar.EdgeMargin)
            : 0;

    private void ApplyReservedBottom(float hKept)
    {
        if (hKept == _hKept)
            return;
        _hKept = hKept;
        _list.ContentPadding = hKept > 0 ? new Insets(0, 0, 0, hKept) : default;
    }

    private void InvalidateRowColumns()
    {
        ReadOnlySpan<Node> children = _list.Children;
        for (int i = 0; i < children.Length; i++)
        {
            TableGroupedRow.In(children[i])?.InvalidateColumns();
        }
    }

    private void UpdateRowClips()
    {
        float clipHeight = _hKept > 0 ? _list.ViewportSizeUntracked.Height : float.PositiveInfinity;
        float bottomEdge = _list.Size.Height;
        ReadOnlySpan<Node> children = _list.Children;
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] is TableGroupedRow grouped)
            {
                grouped.UpdateViewportClip(clipHeight);
                grouped.Row.UpdateViewportClip(clipHeight - grouped.Position.Y, bottomEdge - grouped.Position.Y);
            }
            else if (children[i] is TableRowNode row)
            {
                row.UpdateViewportClip(clipHeight, bottomEdge);
            }
        }

        if (_alternate is null)
            return;
        for (int i = 0; i < _list.MaterializedCount; i++)
        {
            if (_list.TryGetMaterializedAt(i, out int index, out Node node) && TableGroupedRow.In(node) is { } row)
                row.SetAlternate((index & 1) != 0);
        }
    }

    private void OnListMeasured()
    {
        if (_measuringList)
            return;

        // When the rows list lays out on its own (source changes, RowExtent, or ScrollBarMode changes),
        // re-layout the table if either beside-bar reservation changed.
        float hSpace = HorizontalBesideSpace();
        float wantedH = hSpace > 0 && _layout.Total > _list.ViewportSizeUntracked.Width + 0.5f ? hSpace : 0;
        if (_list.KeptBesideSpace != _vKept || wantedH != _hKept)
            InvalidateLayout();

        UpdateRowClips();
        _isEmpty.Value = _list.Count == 0;
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        if (!constraints.HasBoundedWidth || !constraints.HasBoundedHeight)
            throw new InvalidOperationException("A TableView needs a bounded size: give it .Grow() in a column, a fixed size, or put it where its size is limited.");
        float width = constraints.MaxWidth;
        float height = constraints.MaxHeight;

        // Inside WinUI's 1 px outer border (TableView BorderThickness 1), which takes layout space there.
        float inner = MathF.Max(0, width - (2 * OuterBorder));
        float header = HeaderExtent;
        float listHeight = MathF.Max(0, height - header - (2 * OuterBorder));
        float hSpace = HorizontalBesideSpace();

        // In AlwaysBeside, vertical and horizontal bars depend on each other: the vertical bar narrows the columns
        // (which can trigger horizontal overflow), and the horizontal bar shortens the rows viewport (which can
        // trigger vertical overflow). Coordinate both in at most two bounded passes.
        float kept = _list.KeptBesideSpace;
        for (int attempt = 0; ; attempt++)
        {
            float availableWidth = MathF.Max(0, inner - kept);
            if (_layout.Update(availableWidth))
            {
                _list.ContentCrossExtent = _layout.Total;
                _header.InvalidateColumns();
                InvalidateRowColumns();
                WidthsChanged();
            }

            float hKept = hSpace > 0 && _layout.Total > availableWidth + 0.5f ? hSpace : 0;
            ApplyReservedBottom(hKept);

            _measuringList = true;
            try
            {
                _list.Measure(pass, Constraints.Tight(new Size(inner, listHeight)));
            }
            finally
            {
                _measuringList = false;
            }

            float now = _list.KeptBesideSpace;
            if (now == kept || attempt == 1)
                break;
            kept = now;
            pass.AllowRemeasure();
        }

        bool reachedEndBefore = HeaderReachesEndEdge;
        _vKept = kept;
        _innerWidth = inner;
        if (HeaderReachesEndEdge != reachedEndBefore)
            _header.RefreshCells();
        UpdateRowClips();

        _list.SetPosition(new Point(padding.Left + OuterBorder, padding.Top + OuterBorder + header));
        if (_showsHeader)
        {
            _header.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, inner - kept), header)));
            _header.SetPosition(new Point(padding.Left + OuterBorder + (pass.RightToLeft ? kept : 0), padding.Top + OuterBorder));
        }

        if (_empty is { IsVisible: true })
        {
            _empty.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, inner - kept), listHeight)));
            _empty.SetPosition(new Point(padding.Left + OuterBorder + (pass.RightToLeft ? kept : 0), padding.Top + OuterBorder + header));
        }

        if (_fitPending)
        {
            // The cells in view report their natural widths during this frame's layout (rows lay out on their own, as
            // relayout boundaries); the fitted widths are taken at the next frame.
            _fitPending = false;
            _columnsPending = true;
            Set(ref _columnsVersion, _columnsVersion + 1);
        }

        return new Size(width, height);
    }

    /// <summary>The table's border (<see cref="TableViewPresenter.PaintFrame"/>).</summary>
    protected override void PaintContent(PaintContext context) => Look.PaintFrame(context, Host!.PaintEnvironment.Theme, Size);

    // ---- Selection and the current cell ----

    internal override bool IsRowSelected(object row) => _navigator.Selection.Contains(_key((T)row));

    internal override bool IsLastRow(object row) =>
        _list.Count > 0 && EqualityComparer<TKey>.Default.Equals(_key(_list[_list.Count - 1]), _key((T)row));

    internal override bool HeaderReachesEndEdge => _vKept == 0 && _layout.Total >= _innerWidth - 0.5f;

    internal override int FocusedColumnOf(object row)
    {
        Get(ref _currentVersion);
        Get(ref _groupsVersion);
        return _navigator.ShowsFocus(_key((T)row)) && !_headerCurrent && !OnGroupHeader(CurrentIndex) ? _currentColumn : -1;
    }

    internal override int FocusedHeaderColumn
    {
        get
        {
            Get(ref _currentVersion);
            return _navigator.IsFocusVisible && _headerCurrent ? _currentColumn : -1;
        }
    }

    /// <summary>Puts the keyboard on a column of the current row, of the header, or on the header of the row's group.</summary>
    private void SetPlace(int column, bool header = false, bool group = false)
    {
        _currentColumn = column;
        _headerCurrent = header;
        _groupCurrent = group;
        Set(ref _currentVersion, _currentVersion + 1);
    }

    private int CurrentIndex => _navigator.CurrentUntracked is (true, var key) ? _list.IndexOf(key) : -1;

    internal override void OnRowPressed(object row, int column, KeyModifiers modifiers, int clickCount)
    {
        T item = (T)row;
        int index = _list.IndexOf(_key(item));
        if (index < 0)
            return;
        SetPlace(column);
        if (_navigator.Choose(index, modifiers) && clickCount == 2)
            _invoked?.Invoke(item);
    }

    /// <summary>The keys that are not the rows': a column's width, menus, and everything while the keyboard is on the header.</summary>
    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this)
            return;
        KeyModifiers modifiers = e.Modifiers;
        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool shift = (modifiers & KeyModifiers.Shift) != 0;
        bool control = (modifiers & primary) != 0;
        bool alt = (modifiers & KeyModifiers.Alt) != 0;
        bool rtl = IsRightToLeft;
        int count = _list.Count;
        int index = CurrentIndex;
        int column = _currentColumn;
        Key key = e.Key;

        if (alt)
        {
            if (key.Named is NamedKey.ArrowLeft or NamedKey.ArrowRight)
            {
                bool grow = (key.Named == NamedKey.ArrowRight) != rtl;
                float step = shift ? ResizeStep * ResizeLargeStepFactor : ResizeStep;
                ResizeCurrent(grow ? step : -step);
                e.Handled = true;
            }

            return;
        }

        if (key.Named == NamedKey.ContextMenu || (key.Named == NamedKey.F10 && shift))
        {
            // The focus is the table's: the request is the current cell's, then its row's.
            Node? cell = _headerCurrent ? _header.CellAt(column) : index < 0 ? null : OnGroupHeader(index) ? (_list.MaterializedNode(index) as TableGroupedRow)?.Header : TableGroupedRow.In(_list.MaterializedNode(index))?.CellAt(column) ?? _list.MaterializedNode(index);
            if (_headerCurrent && OnHeaderMenu(column, cell ?? _header, byKeyboard: true))
                e.Handled = true;
            else if (cell is not null && Host is { } host)
                e.Handled = ContextRequests.Raise(host, cell, ContextRequestSource.Keyboard, null);
            return;
        }

        if (key.Named == NamedKey.Escape && _header.CancelMove())
        {
            e.Handled = true;
            return;
        }

        if (_headerCurrent)
        {
            // Control+Shift with an arrow moves the header's column, and is the header's where it cannot
            // (TableView::TryHandleHeaderColumnReorderKey).
            if (_reorders && shift && control && key.Named is NamedKey.ArrowLeft or NamedKey.ArrowRight)
            {
                if (!_header.IsMoving)
                    MoveShown(column, column + ((key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1));
                e.Handled = true;
                return;
            }

            switch (key.Named)
            {
                case NamedKey.ArrowDown when count > 0 && _grouping is not null:
                    ShowRowOrGroup(index >= 0 ? index : Math.Min(_list.FirstVisibleIndex, count - 1));
                    break;
                case NamedKey.ArrowDown when count > 0:
                    _navigator.MoveTo(_rowSource.Nearest(index >= 0 ? index : _list.FirstVisibleIndex), shift: false, control: false);
                    break;
                case NamedKey.ArrowLeft:
                case NamedKey.ArrowRight:
                    StepColumn((key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1, header: true);
                    break;
                case NamedKey.Home:
                    SetPlace(0, header: true);
                    RevealColumn(0);
                    break;
                case NamedKey.End:
                    SetPlace(Math.Max(0, _shown.Length - 1), header: true);
                    RevealColumn(_shown.Length - 1);
                    break;
                case NamedKey.Enter:
                    OnHeaderClicked(column, modifiers);
                    break;
                default:
                    if (key == Key.Space)
                    {
                        OnHeaderClicked(column, modifiers);
                        break;
                    }

                    return;
            }

            e.Handled = true;
            return;
        }
    }

    /// <summary>The rows as shown, a collapsed group's place taken by its header; the keyboard has a cell in them too.</summary>
    private sealed class RowSource(TableViewNode<T, TKey> table) : ItemSource<TKey>
    {
        public override int Count => table._list.Count;

        public override int FirstVisibleIndex => table._list.FirstVisibleIndex;

        internal override bool HasText => false;

        internal override bool TakesKeys => !table._headerCurrent;

        public override TKey KeyAt(int index) => table._list.KeyAt(index);

        public override int IndexOf(TKey key) => table._list.IndexOf(key);

        public override Node? NodeOf(int index) => TableGroupedRow.In(table._list.MaterializedNode(index));

        internal override Node? FocusNodeOf(int index) => null; // A row shows the focus on its cell.

        public override bool IsEnabled(int index) => !table.IsHeaderOnly(index) && table.IsRowEnabled(index);

        internal override bool CanBeCurrent(int index) => table.IsHeaderOnly(index) || table.IsRowEnabled(index);

        public override bool Invoke(int index)
        {
            if (table._invoked is not { } invoked)
                return false;
            invoked(table._list[index]);
            return true;
        }

        /// <summary>The navigator moves to a row: the keyboard is on the row's cell in the current column.</summary>
        public override void Reveal(int index)
        {
            table.SetPlace(table._currentColumn);
            table._list.ScrollToIndex(index, ScrollAlignment.Nearest);
        }

        public override int Move(int index, ItemMove move) => MoveAlong(index, move, ItemMove.Up, ItemMove.Down, Page);

        /// <summary>The nearest row that can be used from a place on, or before it if there is none after.</summary>
        public int Nearest(int index)
        {
            index = Math.Clamp(index, 0, Count - 1);
            return NextEnabled(index, 1) is >= 0 and int on ? on : Math.Max(0, NextEnabled(index, -1));
        }

        private int Page => Math.Max(1, (int)(table._list.ViewportSizeUntracked.Height / MathF.Max(1, float.IsNaN(table._rowHeight) ? DefaultRowHeight : table._rowHeight)) - 1);

        public override bool OnKey(int index, KeyEventArgs e)
        {
            bool shift = (e.Modifiers & KeyModifiers.Shift) != 0;
            bool control = (e.Modifiers & (table.Host?.Input.PrimaryModifier ?? KeyModifiers.Control)) != 0;
            if (table._grouping is not null && table.OnGroupedKey(e.Key, index, shift, control))
                return true;
            int last = Count - 1;
            switch (e.Key.Named)
            {
                case NamedKey.ArrowUp when !shift && !control && table._showsHeader && Move(index, ItemMove.Up) == index:
                    table.SetPlace(table._currentColumn, header: true);
                    return true;
                case NamedKey.ArrowLeft:
                case NamedKey.ArrowRight:
                    table.StepColumn((e.Key.Named == NamedKey.ArrowRight) != table.IsRightToLeft ? 1 : -1, header: false);
                    return true;
                case NamedKey.Home when !control:
                    table.MoveCellTo(0);
                    return true;
                case NamedKey.End when !control:
                    table.MoveCellTo(Math.Max(0, table._shown.Length - 1));
                    return true;
                case NamedKey.Home:
                    return GoTo(0, ItemMove.First);
                case NamedKey.End:
                    return GoTo(last, ItemMove.Last);
                case NamedKey.PageUp when table.IsHeaderOnly(Math.Max(0, index - Page)):
                    table.ShowGroupCurrent(Math.Max(0, index - Page));
                    return true;
                case NamedKey.PageDown when table.IsHeaderOnly(Math.Min(last, index + Page)):
                    table.ShowGroupCurrent(Math.Min(last, index + Page));
                    return true;
                default:
                    return false;
            }

            // Control is part of the key here and does not keep the selection as it is.
            bool GoTo(int end, ItemMove move)
            {
                if (table.IsHeaderOnly(end))
                    table.ShowGroupCurrent(end);
                else
                    table._navigator.MoveTo(Move(index, move), shift, control: false);
                return true;
            }
        }
    }

    private bool IsRowEnabled(int index) => TableGroupedRow.In(_list.MaterializedNode(index)) is not { IsEnabled: false };

    private void StepColumn(int step, bool header)
    {
        int column = Math.Clamp(_currentColumn + step, 0, Math.Max(0, _shown.Length - 1));
        if (header)
            SetPlace(column, header: true);
        else
            MoveCellTo(column);
        RevealColumn(column);
    }

    private void MoveCellTo(int column)
    {
        if (_navigator.CurrentUntracked.HasItem)
            SetPlace(column);
        RevealColumn(column);
    }

    /// <summary>Scrolls across so that a column is in view, unless it is frozen.</summary>
    private void RevealColumn(int column)
    {
        if (column < _layout.Frozen || column >= _shown.Length)
            return;
        float frozen = _layout.FrozenWidth;
        float viewport = _list.CrossViewportUntracked - frozen;
        float start = _layout.StartOf(column) - frozen;
        float width = _layout.WidthOf(column);
        float offset = _list.CrossOffsetUntracked;
        float target = offset;
        if (start < offset || width > viewport)
            target = start;
        else if (start + width > offset + viewport)
            target = start + width - viewport;
        if (target != offset)
            _list.ScrollTo(target, _list.CurrentOffsetUntracked.Y);
    }
}
