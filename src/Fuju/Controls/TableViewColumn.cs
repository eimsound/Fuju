namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A column of <see cref="TableView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, TableViewColumn{T}[])"/>: its header, the node each row shows in it, and its width. Name the
    /// row's type in the cell's lambda, which is how the column learns it: <c>TableViewColumn("Name", (Order o) =&gt;
    /// Text(o.Name), Star)</c>.
    /// </summary>
    /// <param name="header">
    /// What the header shows: text, which is also the column's name for accessibility, or any content
    /// (<c>Slot(() =&gt; …)</c>), given a name if there is no text in it.
    /// </param>
    /// <param name="cell">Creates a row's cell content, each time the cell is created (cells are created only while in or near view).</param>
    /// <param name="width">
    /// A <see cref="GridTrack"/>: a number of logical pixels, <see cref="Auto"/> (the default: as wide as the widest
    /// cell created so far and the header), or <see cref="Star"/> and its multiples (a share of the width the other
    /// columns leave; <c>.AtLeast(…)</c> sets the share's minimum, 48 by default). Dragging the header's edge makes
    /// the column a fixed width.
    /// </param>
    public static TableViewColumn<T> TableViewColumn<T>(ContentSlot header, Func<T, Node> cell, GridTrack? width = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(cell);
        return new TableViewColumn<T>(header, cell, width ?? GridTrack.Auto);
    }
}

/// <summary>A column of a table; see <see cref="UI.TableViewColumn{T}"/>.</summary>
/// <typeparam name="T">The rows' type.</typeparam>
/// <remarks>
/// Its container (<c>.ItemContainer(…)</c>) is its header cell, for a tooltip or a menu on it; the cells under it are
/// reached with <see cref="CellContainer"/>.
/// </remarks>
public sealed class TableViewColumn<T> : IItemEntry
{
    /// <summary>
    /// The smallest width a column gets by resizing or as a share, unless its track says otherwise: WinUI's
    /// <c>TableViewColumn.MinWidth</c> default (<c>TableView.idl</c>).
    /// </summary>
    public const float DefaultMinimumWidth = 20;

    private Func<bool>? _visible;
    private bool _isVisible = true;
    private Signal<int>? _changes; // Made when a table first reads the column: configuring a new column writes no state.

    internal TableViewColumn(ContentSlot header, Func<T, Node> cell, GridTrack width)
    {
        HeaderContent = header;
        Cell = cell;
        Width = width;
    }

    /// <summary>The header's text, or the name given with other content; empty for content without a name. Tracked.</summary>
    public string Header => HeaderContent.Name ?? "";

    /// <summary>What the header shows.</summary>
    public ContentSlot HeaderContent { get; }

    /// <inheritdoc/>
    public Action<Node>? ConfigureContainer { get; set; }

    internal Action<T, Node>? ConfigureCell { get; private set; }

    /// <summary>
    /// What identifies the column while the table's columns change, and what a sort names it by, or
    /// <see langword="null"/>: the column object itself then is its identity. See <see cref="WithId"/>.
    /// </summary>
    public string? Id { get; private set; }

    /// <summary>The declared width.</summary>
    public GridTrack Width { get; }

    /// <summary>Whether the table shows the column; tracked. See <see cref="Visible(Func{bool})"/>.</summary>
    public bool IsVisible => _visible is { } visible ? visible() : _isVisible;

    /// <summary>Whether a click on the header asks for a sort by this column.</summary>
    public bool IsSortable { get; private set; }

    /// <summary>Whether the header's end edge can be dragged to resize the column. True by default.</summary>
    public bool IsResizable { get; private set; } = true;

    /// <summary>How the cells' content is placed across the column. <see cref="Align.Start"/> by default.</summary>
    public Align CellAlignment { get; private set; } = Align.Start;

    /// <summary>What the table keeps the column's width and state under.</summary>
    internal object Identity => (object?)Id ?? this;

    internal Func<T, Node> Cell { get; }

    internal SortKey<T>? SortKey { get; private set; }

    /// <summary>The smallest width the column takes.</summary>
    internal float MinimumWidth => Width.MinSize > 0 ? Width.MinSize : (Width.Kind == GridTrackKind.Fixed ? MathF.Min(DefaultMinimumWidth, Width.Value) : DefaultMinimumWidth);

    /// <summary>The largest width the column takes.</summary>
    internal float MaximumWidth => Width.MaxSize;

    /// <summary>
    /// Makes the column sortable by a key read from each row, compared with the key type's default comparer. The table
    /// uses it when it sorts rows itself (<c>.SortRows()</c>); otherwise a click only reports the requested sort.
    /// </summary>
    /// <typeparam name="TValue">The key's type.</typeparam>
    /// <param name="key">Reads a row's key; it is read once per row and sort.</param>
    /// <param name="comparer">The comparer; <see cref="Comparer{T}.Default"/> if <see langword="null"/>.</param>
    public TableViewColumn<T> SortBy<TValue>(Func<T, TValue> key, IComparer<TValue>? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        SortKey = new ValueSortKey<T, TValue>(key, comparer ?? Comparer<TValue>.Default);
        IsSortable = true;
        return Changed();
    }

    /// <summary>Makes the column sortable by a comparison of two rows; see <see cref="SortBy{TValue}"/>.</summary>
    public TableViewColumn<T> SortBy(Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        SortKey = new ComparisonSortKey<T>(comparison);
        IsSortable = true;
        return Changed();
    }

    /// <summary>
    /// Makes the header clickable for sorting without a key: the table reports the requested sort and the application
    /// orders the rows it supplies (from a database query, say).
    /// </summary>
    public TableViewColumn<T> Sortable(bool sortable = true)
    {
        IsSortable = sortable;
        return Changed();
    }

    /// <summary>Lets the user resize the column, or not.</summary>
    public TableViewColumn<T> Resizable(bool resizable)
    {
        IsResizable = resizable;
        return Changed();
    }

    /// <summary>Places the cells' content across the column: <see cref="Align.End"/> for numbers, say.</summary>
    public TableViewColumn<T> AlignCells(Align alignment)
    {
        CellAlignment = alignment;
        return Changed();
    }

    /// <summary>
    /// Changes the node of each of the column's cells, with any modifier, given the row's item:
    /// <c>.CellContainer((o, cell) =&gt; cell.ToolTip(o.Notes))</c>. The node is the whole cell, the space around its content
    /// included. Called again, it adds to what was said before.
    /// </summary>
    /// <remarks>
    /// The function runs once for each cell created, as the column's cell function does, and is not tracked. A context menu
    /// opens for the current cell with the menu key too, and a tooltip shows when the keyboard reaches the cell.
    /// </remarks>
    public TableViewColumn<T> CellContainer(Action<T, Node> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ConfigureCell += configure;
        return this;
    }

    /// <summary>
    /// Gives the column an id, unique among the table's columns. The table keeps a column's width, sort and place of the
    /// current cell by it, so they survive columns that are made anew each time the function that returns them runs, and
    /// the application saves its column layout under it. Without one, the column object is its own identity.
    /// </summary>
    public TableViewColumn<T> WithId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
        return Changed();
    }

    /// <summary>Shows or hides the column. A hidden column keeps its width and its sort (WinUI's <c>TableViewColumn.Visibility</c>).</summary>
    public TableViewColumn<T> Visible(bool visible)
    {
        _visible = null;
        _isVisible = visible;
        return Changed();
    }

    /// <summary>Shows the column while a tracked condition holds; see <see cref="Visible(bool)"/>.</summary>
    public TableViewColumn<T> Visible(Func<bool> visible)
    {
        ArgumentNullException.ThrowIfNull(visible);
        _visible = visible;
        return Changed();
    }

    /// <summary>Has the running computation, a table's, follow later changes made with the methods above.</summary>
    internal void Follow() => _ = (_changes ??= new Signal<int>(0)).Value;

    private TableViewColumn<T> Changed()
    {
        if (_changes is { } changes)
            changes.Value = changes.Peek() + 1;
        return this;
    }
}

/// <summary>What a table reports when the user has given a column another width; see <c>.OnColumnResized(…)</c>.</summary>
public sealed class TableViewColumnResizedEventArgs
{
    internal TableViewColumnResizedEventArgs(int column, string? columnId, float width)
    {
        Column = column;
        ColumnId = columnId;
        Width = width;
    }

    /// <summary>The column's index among the table's columns.</summary>
    public int Column { get; }

    /// <summary>The column's id, if it has one.</summary>
    public string? ColumnId { get; }

    /// <summary>Its new width, in logical pixels.</summary>
    public float Width { get; }
}

/// <summary>What a table reports when the user has moved a column (WinUI's <c>TableViewColumnReorderedEventArgs</c>); see <c>.ReorderColumns(…)</c>.</summary>
public sealed class TableViewColumnReorderedEventArgs
{
    internal TableViewColumnReorderedEventArgs(string? columnId, int oldIndex, int newIndex)
    {
        ColumnId = columnId;
        OldIndex = oldIndex;
        NewIndex = newIndex;
    }

    /// <summary>The moved column's id, if it has one.</summary>
    public string? ColumnId { get; }

    /// <summary>The column's index among all the columns, the hidden ones included, before the move.</summary>
    public int OldIndex { get; }

    /// <summary>
    /// Its index after the move: where to insert the column once it has been removed from <see cref="OldIndex"/>.
    /// </summary>
    public int NewIndex { get; }
}

/// <summary>
/// The widths and positions of a table's columns: declared tracks, widths the user set, and the widest content seen
/// in each <c>Auto</c> column, resolved against the viewport's width.
/// </summary>
internal sealed class TableColumnLayout
{
    private GridTrack[] _tracks = [];
    private float[] _min = [];
    private float[] _max = [];
    private float[] _user = [];
    private float[] _natural = [];
    private float[] _width = [];
    private float[] _start = [0];
    private float _viewport = -1;
    private int _frozenRequest;

    /// <summary>
    /// Installs other columns: column <c>i</c> keeps the widths of old column <c>from[i]</c>, or starts afresh if that is
    /// negative.
    /// </summary>
    public void Reset(GridTrack[] tracks, float[] minimums, float[] maximums, ReadOnlySpan<int> from)
    {
        int n = tracks.Length;
        var user = new float[n];
        var natural = new float[n];
        var width = new float[n];
        var fitting = _anyFitting ? new bool[n] : [];
        for (int i = 0; i < n; i++)
        {
            int old = from[i];
            user[i] = old < 0 ? float.NaN : _user[old];
            if (old < 0)
                continue;
            natural[i] = _natural[old];
            width[i] = _width[old];
            if (_anyFitting)
                fitting[i] = _fitting[old];
        }

        _tracks = tracks;
        _min = minimums;
        _max = maximums;
        _user = user;
        _natural = natural;
        _width = width;
        _fitting = fitting;
        _start = new float[n + 1];
        for (int i = 0; i < n; i++)
            _start[i + 1] = _start[i] + width[i];
        Frozen = Math.Min(Frozen, n);
        _viewport = -1;
        Version++;
    }

    /// <summary>The width the user or the application gave a column, or NaN while it has its declared one.</summary>
    public float UserWidthOf(int column) => _user[column];

    public int Count => _tracks.Length;

    /// <summary>Changes on every change of a width or of the frozen columns.</summary>
    public int Version { get; private set; }

    /// <summary>The columns' total width.</summary>
    public float Total => _start[^1];

    /// <summary>How many leading columns stay in place while the others scroll across.</summary>
    public int Frozen { get; private set; }

    /// <summary>The frozen columns' total width.</summary>
    public float FrozenWidth => _start[Frozen];

    public float WidthOf(int column) => _width[column];

    public float StartOf(int column) => _start[column];

    public bool IsAuto(int column) => (float.IsNaN(_user[column]) && _tracks[column].Kind == GridTrackKind.Auto) || (_fitting.Length > 0 && _fitting[column]);

    private bool[] _fitting = [];
    private bool _anyFitting;

    /// <summary>Starts fitting a column to its content: it is measured as Auto at the next layout.</summary>
    public void BeginFit(int column)
    {
        if (_fitting.Length == 0)
            _fitting = new bool[_tracks.Length];
        _fitting[column] = true;
        _anyFitting = true;
        _natural[column] = 0;
        _viewport = -1;
    }

    /// <summary>Ends fitting: each fitted column keeps the widest content measured as its width. Returns whether any did.</summary>
    /// <param name="fitted">Receives the fitted columns.</param>
    public bool EndFit(List<int> fitted)
    {
        if (!_anyFitting)
            return false;
        _anyFitting = false;
        for (int i = 0; i < _fitting.Length; i++)
        {
            if (!_fitting[i])
                continue;
            _fitting[i] = false;
            fitted.Add(i);
            SetUserWidth(i, MathF.Max(_natural[i], _min[i]));
        }

        return true;
    }

    public int FrozenRequest
    {
        get => Math.Min(_frozenRequest, _tracks.Length);
        set
        {
            _frozenRequest = value;
            _viewport = -1;
        }
    }

    /// <summary>The column whose span contains a start-relative x, or the nearest end column; 0 without columns.</summary>
    public int ColumnAt(float x)
    {
        int lo = 0;
        int hi = _tracks.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (_start[mid] <= x)
                lo = mid;
            else
                hi = mid - 1;
        }

        return lo;
    }

    /// <summary>Records the natural width of content in an Auto column; returns whether the column must grow.</summary>
    public bool ReportNatural(int column, float width)
    {
        if (width <= _natural[column] + 0.01f)
            return false;
        _natural[column] = width;
        return IsAuto(column) && width > _width[column] + 0.01f;
    }

    /// <summary>Sets a width the user chose (NaN returns the column to its declared track).</summary>
    public void SetUserWidth(int column, float width)
    {
        _user[column] = float.IsNaN(width) ? width : Math.Clamp(width, _min[column], _max[column]);
        _viewport = -1;
    }

    /// <summary>Resolves the widths for a viewport, unless nothing changed since the last time; returns whether it resolved them.</summary>
    public bool Update(float viewport)
    {
        if (viewport == _viewport)
            return false;
        _viewport = viewport;
        int n = _tracks.Length;
        float used = 0;
        float stars = 0;
        for (int i = 0; i < n; i++)
        {
            GridTrack track = _tracks[i];
            float width;
            if (_fitting.Length > 0 && _fitting[i])
                width = Math.Clamp(_natural[i], _min[i], _max[i]);
            else if (!float.IsNaN(_user[i]))
                width = _user[i];
            else if (track.Kind == GridTrackKind.Fixed)
                width = Math.Clamp(track.Value, MathF.Min(track.MinSize, track.Value), _max[i]);
            else if (track.Kind == GridTrackKind.Auto)
                width = Math.Clamp(_natural[i], _min[i], _max[i]);
            else
            {
                stars += track.Value;
                continue;
            }

            _width[i] = width;
            used += width;
        }

        if (stars > 0)
        {
            float free = MathF.Max(0, viewport - used);
            for (int i = 0; i < n; i++)
            {
                GridTrack track = _tracks[i];
                if (!float.IsNaN(_user[i]) || track.Kind != GridTrackKind.Star)
                    continue;
                _width[i] = Math.Clamp(free * track.Value / stars, _min[i], _max[i]);
            }
        }

        float x = 0;
        for (int i = 0; i < n; i++)
        {
            _start[i] = x;
            x += _width[i];
        }

        _start[n] = x;

        // Frozen columns only while they leave room for at least one scrolling column's minimum.
        int frozen = FrozenRequest;
        while (frozen > 0 && _start[frozen] > viewport - DefaultMinimumScroll)
            frozen--;
        Frozen = frozen;

        Version++;
        return true;
    }

    /// <summary>Lays out again at the next update, after a column's content grew.</summary>
    public void Invalidate() => _viewport = -1;

    private const float DefaultMinimumScroll = 48;
}
