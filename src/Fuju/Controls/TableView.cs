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
        return new TableViewNode<T, TKey>(rows, key, columns);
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

    /// <summary>The number of columns.</summary>
    public abstract int ColumnCount { get; }

    /// <summary>A column's current width, as laid out.</summary>
    public float ColumnWidth(int column) => ColumnLayout.WidthOf(column);

    internal abstract TableColumnLayout ColumnLayout { get; }

    internal abstract ListNode Body { get; }

    internal abstract SelectionMode SelectionModeUntyped { get; }

    /// <summary>Creates the content of a cell; called inside the cell's scope.</summary>
    internal abstract Node CreateCell(object row, int column);

    internal abstract Align AlignmentOf(int column);

    internal abstract string HeaderOf(int column);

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

    internal abstract void SetColumnWidth(int column, float width);

    internal abstract void FitColumn(int column);

    internal abstract void OnFocusStateChanged();

    /// <summary>The scroll position across, as the rows and the header see it.</summary>
    internal float CrossOffset => Body.CrossOffsetUntracked;
}

/// <summary>A table; see <see cref="UI.TableView{T, TKey}"/>.</summary>
/// <typeparam name="T">The rows' type.</typeparam>
/// <typeparam name="TKey">The rows' key type.</typeparam>
public sealed class TableViewNode<T, TKey> : TableViewNode
    where TKey : notnull
{
    private readonly TableViewColumn<T>[] _columns;
    private readonly TableColumnLayout _layout;
    private readonly Func<IEnumerable<T>> _source;
    private readonly Func<T, TKey> _key;
    private readonly ListNode<T, TKey> _list;
    private readonly TableHeaderRow _header;
    private readonly ItemSelection<TKey> _selection = new();
    private readonly Func<int, TKey> _keyAt;
    private readonly Func<TKey, int> _indexOf;

    // Sorting: the request (bound or kept here) and whether the table orders the rows itself.
    private Func<TableViewSort> _sort;
    private Action<TableViewSort> _setSort;
    private readonly Signal<TableViewSort> _ownSort = new(TableViewSort.None);
    private readonly Signal<bool> _sortsRows = new(false);
    private readonly List<T> _sortInput = [];
    private readonly List<T> _sortOutput = [];
    private int[] _permutation = [];
    private TableViewSort? _presentedSort;
    private int[] _scratch = [];

    // The current cell: tracked, so that rows show the focus visual on it.
    private TKey _currentKey = default!;
    private bool _hasCurrent;
    private int _currentColumn;
    private bool _headerCurrent;
    private bool _focusVisible;
    private int _currentVersion;
    private int _columnsVersion;
    private bool _columnsPending;
    private float _rowHeight = DefaultRowHeight;
    private float _innerWidth;
    private float _vKept;
    private float _hKept;
    private bool _measuringList;

    private Action<T>? _invoked;
    private Action<TableViewColumnMenuEventArgs>? _menu;

    internal TableViewNode(Func<IEnumerable<T>> rows, Func<T, TKey> key, TableViewColumn<T>[] columns)
    {
        _columns = (TableViewColumn<T>[])columns.Clone();
        _source = rows;
        _key = key;
        int n = _columns.Length;
        var tracks = new GridTrack[n];
        var minimums = new float[n];
        var maximums = new float[n];
        for (int i = 0; i < n; i++)
        {
            tracks[i] = _columns[i].Width;
            minimums[i] = _columns[i].MinimumWidth;
            maximums[i] = _columns[i].MaximumWidth;
        }

        _layout = new TableColumnLayout(tracks, minimums, maximums);
        _sort = () => _ownSort.Value;
        _setSort = s => _ownSort.Value = s;
        _keyAt = i => _key(_list![i]);
        _indexOf = k => _list!.IndexOf(k);

        _header = new TableHeaderRow(this);
        _list = new ListNode<T, TKey>(Present, key, row => new TableRowNode(this, row!), Orientation.Vertical);
        _list.Role(SemanticRole.GenericContainer); // Rows are the grid's, not a list's.
        _list.ItemsTakePresses = true; // Rows are pressed, not selected as text.
        _list.FixedItemExtent = _rowHeight;
        _list.ContentCrossExtent = 0;
        NodeInput.Of(_list).Focusability = Focusability.NotFocusable;
        _list.AddCrossFollower(_header);
        _list.SetAfterMeasure(OnListMeasured);
        AddChild(_header);
        AddChild(_list);

        NodeInput input = NodeInput.Of(this);
        input.Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(this, OnKey);
        Interaction.AddFollower(_header); // Told when the table's focus state changes.
        Interaction.Semantics = new TableViewSemantics(this);
        Binding<int>.Start(this, () => Get(ref _columnsVersion), static (n, _) => ((TableViewNode<T, TKey>)n).ApplyColumnGrowth());
    }

    /// <inheritdoc/>
    public override int ColumnCount => _columns.Length;

    /// <summary>The columns.</summary>
    public ReadOnlySpan<TableViewColumn<T>> Columns => _columns;

    /// <summary>The list of rows inside the table: its scroll position, visible range and materialised rows.</summary>
    public ListNode<T, TKey> Rows => _list;

    /// <summary>How many leading columns stay in place while the others scroll across.</summary>
    public int FrozenColumnCount
    {
        get => _layout.FrozenRequest;
        set
        {
            if (value == _layout.FrozenRequest)
                return;
            _layout.FrozenRequest = value;
            InvalidateLayout();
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
            _list.FixedItemExtent = value;
        }
    }

    /// <summary>How many rows can be selected.</summary>
    public SelectionMode SelectionKind
    {
        get => _selection.Mode;
        set => _selection.Mode = value;
    }

    /// <summary>The selected rows' keys; tracked.</summary>
    public IReadOnlySet<TKey> SelectedKeys => _selection.Keys;

    /// <summary>The sort the table shows (and applies, with <c>.SortRows()</c>); tracked.</summary>
    public TableViewSort CurrentSort => _sort() ?? TableViewSort.None;

    /// <summary>Whether the table orders the rows itself by the columns' sort keys.</summary>
    public bool SortsRows => Reactive.Untracked(() => _sortsRows.Value);

    /// <summary>The current row's key and whether there is one; tracked.</summary>
    public (bool HasRow, TKey Key, int Column) CurrentCell
    {
        get
        {
            Get(ref _currentVersion);
            return (_hasCurrent, _currentKey, _currentColumn);
        }
    }

    internal override TableColumnLayout ColumnLayout => _layout;

    internal override ListNode Body => _list;

    internal override SelectionMode SelectionModeUntyped => _selection.Mode;

    internal void BindSort(Func<TableViewSort> sort, Action<TableViewSort> setSort, bool sortsRows)
    {
        ArgumentNullException.ThrowIfNull(sort);
        ArgumentNullException.ThrowIfNull(setSort);
        _sort = sort;
        _setSort = setSort;
        _sortsRows.Value = sortsRows;
    }

    internal void KeepSort(bool sortsRows) => _sortsRows.Value = sortsRows;

    internal void BindSelection(Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select) => _selection.Bind(selected, select);

    internal void SetInvoked(Action<T> invoked) => _invoked = invoked;

    internal void SetColumnMenu(Action<TableViewColumnMenuEventArgs> menu) => _menu = menu;

    /// <summary>Makes a row current, as a click does without selecting, and scrolls it into view.</summary>
    public void MoveCurrent(TKey key, int column = 0)
    {
        int index = _list.IndexOf(key);
        if (index < 0)
            throw new ArgumentException("No row has the key.", nameof(key));
        SetCurrent(key, Math.Clamp(column, 0, _columns.Length - 1), header: false);
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
    }

    // ---- Sorting ----

    /// <summary>The rows as the list receives them: the source, ordered by the sort when the table sorts.</summary>
    private IEnumerable<T> Present()
    {
        IEnumerable<T> rows = _source();
        if (!_sortsRows.Value)
            return rows;
        TableViewSort sort = _sort() ?? TableViewSort.None;
        if (!sort.Equals(_presentedSort))
        {
            if (_presentedSort is not null)
                _list?.StartAtTopOnNextChange(); // A new order is shown from its start.
            _presentedSort = sort;
        }

        if (sort.Count == 0)
            return rows;

        List<T> input = _sortInput;
        input.Clear();
        // Not a test for IReadOnlyList<T>: a cast to that covariant interface keeps its type data for every list and
        // array type (about 16 KB); arrays, lists and state lists are copied directly instead.
        if (rows is T[] array)
        {
            input.AddRange(array);
        }
        else if (rows is List<T> rowList)
        {
            input.AddRange(rowList);
        }
        else if (rows is StateList<T> state)
        {
            for (int i = 0; i < state.Count; i++)
                input.Add(state[i]);
        }
        else
        {
            foreach (T row in rows)
                input.Add(row);
        }

        Reactive.Untracked(() =>
        {
            SortRowsNow(input, sort);
            return 0;
        });
        return _sortOutput;
    }

    private void SortRowsNow(List<T> input, TableViewSort sort)
    {
        int count = input.Count;
        var comparer = new RowComparer(sort.Count);
        for (int i = 0; i < sort.Count; i++)
        {
            TableViewSortColumn c = sort[i];
            if (c.Column < _columns.Length && _columns[c.Column].SortKey is { } key)
            {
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

    internal override (int Position, bool Descending, int Count) SortStateOf(int column)
    {
        TableViewSort sort = _sort() ?? TableViewSort.None;
        int at = sort.IndexOf(column);
        return at < 0 ? (-1, false, sort.Count) : (at, sort[at].Descending, sort.Count);
    }

    internal override void OnHeaderClicked(int column, KeyModifiers modifiers)
    {
        if (!_columns[column].IsSortable)
            return;
        TableViewSort current = Reactive.Untracked(_sort) ?? TableViewSort.None;
        TableViewSort next = current.Toggle(column, add: (modifiers & KeyModifiers.Shift) != 0);
        if (!_sortsRows.Value)
            _list.StartAtTopOnNextChange(); // The application's rows in the new order arrive with its next change.
        _setSort(next);
    }

    internal override bool OnHeaderMenu(int column, Node header, bool byKeyboard)
    {
        if (_menu is not { } menu)
            return false;
        menu(new TableViewColumnMenuEventArgs(column, header, byKeyboard));
        return true;
    }

    // ---- Columns ----

    internal override Node CreateCell(object row, int column) =>
        _columns[column].Cell((T)row) ?? throw new InvalidOperationException("A table column's cell returned null.");

    internal override Align AlignmentOf(int column) => _columns[column].CellAlignment;

    internal override string HeaderOf(int column) => _columns[column].Header;

    internal override bool IsSortable(int column) => _columns[column].IsSortable;

    internal override bool IsResizable(int column) => _columns[column].IsResizable;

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
        _layout.EndFit();
        _layout.Invalidate();
        InvalidateLayout();
    }

    internal override void SetColumnWidth(int column, float width)
    {
        _layout.SetUserWidth(column, width);
        InvalidateLayout();
    }

    internal override void FitColumn(int column)
    {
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
        if (!_columns[column].IsResizable)
            return;
        SetColumnWidth(column, _layout.WidthOf(column) + amount);
        RevealColumn(column);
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
            if (children[i] is TableRowNode row)
                row.InvalidateColumns();
        }
    }

    private void UpdateRowClips()
    {
        float clipHeight = _hKept > 0 ? _list.ViewportSizeUntracked.Height : float.PositiveInfinity;
        float bottomEdge = _list.Size.Height;
        ReadOnlySpan<Node> children = _list.Children;
        for (int i = 0; i < children.Length; i++)
        {
            if (children[i] is TableRowNode row)
                row.UpdateViewportClip(clipHeight, bottomEdge);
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
        float listHeight = MathF.Max(0, height - HeaderHeight - (2 * OuterBorder));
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

        _list.SetPosition(new Point(padding.Left + OuterBorder, padding.Top + OuterBorder + HeaderHeight));
        _header.Measure(pass, Constraints.Tight(new Size(MathF.Max(0, inner - kept), HeaderHeight)));
        _header.SetPosition(new Point(padding.Left + OuterBorder + (pass.RightToLeft ? kept : 0), padding.Top + OuterBorder));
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

    /// <summary>The table's border: 1 px of <see cref="TableViewStyles.Divider"/> (<c>TabularSurfaceOuterBorderBrush</c>), rounded <c>ControlCornerRadius</c>.</summary>
    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;
        context.FillQuad(new Rect(0, 0, Size.Width, Size.Height), default, theme.Get(TableViewStyles.Divider), new Edges(OuterBorder, OuterBorder, OuterBorder, OuterBorder),
            new CornerRadii(theme.Get(ThemeMetrics.CornerRadius)));
    }

    // ---- Selection and the current cell ----

    internal override bool IsRowSelected(object row) => _selection.Contains(_key((T)row));

    internal override bool IsLastRow(object row) =>
        _list.Count > 0 && EqualityComparer<TKey>.Default.Equals(_key(_list[_list.Count - 1]), _key((T)row));

    internal override bool HeaderReachesEndEdge => _vKept == 0 && _layout.Total >= _innerWidth - 0.5f;

    internal override int FocusedColumnOf(object row)
    {
        Get(ref _currentVersion);
        if (!_hasCurrent || _headerCurrent || !_focusVisible)
            return -1;
        return EqualityComparer<TKey>.Default.Equals(_currentKey, _key((T)row)) ? _currentColumn : -1;
    }

    internal override int FocusedHeaderColumn
    {
        get
        {
            Get(ref _currentVersion);
            return _headerCurrent && _focusVisible ? _currentColumn : -1;
        }
    }

    internal override void OnFocusStateChanged()
    {
        bool visible = InteractionState is { IsFocusVisible: true };
        if (visible == _focusVisible)
            return;
        _focusVisible = visible;
        if (visible && !_hasCurrent && !_headerCurrent && _list.Count > 0)
        {
            // Keyboard focus arriving shows the first visible row as current, as a list view's focus does.
            int first = Math.Min(_list.FirstVisibleIndex, _list.Count - 1);
            _currentKey = _key(_list[first]);
            _hasCurrent = true;
        }

        Set(ref _currentVersion, _currentVersion + 1);
    }

    private void SetCurrent(TKey key, int column, bool header)
    {
        _currentKey = key;
        _hasCurrent = !header || _hasCurrent;
        _currentColumn = column;
        _headerCurrent = header;
        Set(ref _currentVersion, _currentVersion + 1);
    }

    private int CurrentIndex => _hasCurrent ? _list.IndexOf(_currentKey) : -1;

    internal override void OnRowPressed(object row, int column, KeyModifiers modifiers, int clickCount)
    {
        T item = (T)row;
        TKey key = _key(item);
        int index = _list.IndexOf(key);
        if (index < 0)
            return;
        SetCurrent(key, column, header: false);
        KeyModifiers primary = Host?.Input.PrimaryModifier ?? KeyModifiers.Control;
        bool toggle = (modifiers & primary) != 0;
        bool range = (modifiers & KeyModifiers.Shift) != 0;
        if (range)
            _selection.SelectRange(index, _list.Count, _keyAt, _indexOf, add: toggle);
        else if (toggle)
            _selection.Toggle(key);
        else
            _selection.SelectOnly(key);
        if (clickCount == 2 && !range && !toggle)
            _invoked?.Invoke(item);
    }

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
            if (_headerCurrent)
                OnHeaderMenu(column, _header.CellAt(column) ?? (Node)_header, byKeyboard: true);
            e.Handled = _headerCurrent;
            return;
        }

        if (_headerCurrent)
        {
            switch (key.Named)
            {
                case NamedKey.ArrowDown when count > 0:
                    MoveTo(_hasCurrent && index >= 0 ? index : Math.Min(_list.FirstVisibleIndex, count - 1), column, false, false);
                    break;
                case NamedKey.ArrowLeft:
                case NamedKey.ArrowRight:
                    MoveColumn((key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1, header: true);
                    break;
                case NamedKey.Home:
                    SetCurrent(_currentKey, 0, header: true);
                    RevealColumn(0);
                    break;
                case NamedKey.End:
                    SetCurrent(_currentKey, _columns.Length - 1, header: true);
                    RevealColumn(_columns.Length - 1);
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

        if (count == 0)
            return;
        if (index < 0)
            index = Math.Min(_list.FirstVisibleIndex, count - 1);
        int page = Math.Max(1, (int)(_list.ViewportSizeUntracked.Height / MathF.Max(1, float.IsNaN(_rowHeight) ? DefaultRowHeight : _rowHeight)) - 1);

        switch (key.Named)
        {
            case NamedKey.ArrowUp:
                if (index == 0 && !shift && !control)
                {
                    SetCurrent(_currentKey, column, header: true);
                    break;
                }

                MoveTo(Math.Max(0, index - 1), column, shift, control);
                break;
            case NamedKey.ArrowDown:
                MoveTo(Math.Min(count - 1, index + 1), column, shift, control);
                break;
            case NamedKey.PageUp:
                MoveTo(Math.Max(0, index - page), column, shift, control);
                break;
            case NamedKey.PageDown:
                MoveTo(Math.Min(count - 1, index + page), column, shift, control);
                break;
            case NamedKey.Home:
                if (control)
                    MoveTo(0, column, shift, false);
                else
                    MoveCellTo(0);
                break;
            case NamedKey.End:
                if (control)
                    MoveTo(count - 1, column, shift, false);
                else
                    MoveCellTo(_columns.Length - 1);
                break;
            case NamedKey.ArrowLeft:
            case NamedKey.ArrowRight:
                MoveColumn((key.Named == NamedKey.ArrowRight) != rtl ? 1 : -1, header: false);
                break;
            case NamedKey.Enter:
                if (_invoked is null)
                    return;
                _invoked(_list[index]);
                break;
            default:
                if (key == Key.Space)
                {
                    TKey k = _key(_list[index]);
                    SetCurrent(k, column, header: false);
                    if (shift)
                        _selection.SelectRange(index, count, _keyAt, _indexOf, add: control);
                    else if (control)
                        _selection.Toggle(k);
                    else
                        _selection.SelectOnly(k);
                    break;
                }

                if (control && !shift && key.IsCharacter && (key.CodePoint == 'a' || key.CodePoint == 'A'))
                {
                    _selection.SelectAll(count, _keyAt);
                    break;
                }

                return;
        }

        e.Handled = true;
    }

    /// <summary>Moves the current row as the arrows do: selecting it, extending to it with Shift, only moving with Control.</summary>
    private void MoveTo(int index, int column, bool shift, bool control)
    {
        TKey key = _key(_list[index]);
        SetCurrent(key, column, header: false);
        _list.ScrollToIndex(index, ScrollAlignment.Nearest);
        if (shift)
            _selection.SelectRange(index, _list.Count, _keyAt, _indexOf, add: control);
        else if (!control)
            _selection.SelectOnly(key);
    }

    private void MoveColumn(int step, bool header)
    {
        int column = Math.Clamp(_currentColumn + step, 0, _columns.Length - 1);
        if (header)
            SetCurrent(_currentKey, column, header: true);
        else
            MoveCellTo(column);
        RevealColumn(column);
    }

    private void MoveCellTo(int column)
    {
        if (_hasCurrent)
            SetCurrent(_currentKey, column, header: false);
        RevealColumn(column);
    }

    /// <summary>Scrolls across so that a column is in view, unless it is frozen.</summary>
    private void RevealColumn(int column)
    {
        if (column < _layout.Frozen)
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
