namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// A column of <see cref="TableView{T, TKey}"/>: its header, the node each row shows in it, and its width. Name the
    /// row's type in the cell's lambda, which is how the column learns it: <c>TableViewColumn("Name", (Order o) =&gt;
    /// Text(o.Name), Star)</c>.
    /// </summary>
    /// <param name="header">The header's text, which is also the column's name for accessibility.</param>
    /// <param name="cell">Creates a row's cell content, each time the cell is created (cells are created only while in or near view).</param>
    /// <param name="width">
    /// A <see cref="GridTrack"/>: a number of logical pixels, <see cref="Auto"/> (the default: as wide as the widest
    /// cell created so far and the header), or <see cref="Star"/> and its multiples (a share of the width the other
    /// columns leave; <c>.AtLeast(…)</c> sets the share's minimum, 48 by default). Dragging the header's edge makes
    /// the column a fixed width.
    /// </param>
    public static TableViewColumn<T> TableViewColumn<T>(string header, Func<T, Node> cell, GridTrack? width = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(cell);
        return new TableViewColumn<T>(header, cell, width ?? GridTrack.Auto);
    }
}

/// <summary>A column of a table; see <see cref="UI.TableViewColumn{T}"/>.</summary>
/// <typeparam name="T">The rows' type.</typeparam>
public sealed class TableViewColumn<T>
{
    /// <summary>
    /// The smallest width a column gets by resizing or as a share, unless its track says otherwise: WinUI's
    /// <c>TableViewColumn.MinWidth</c> default (<c>TableView.idl</c>).
    /// </summary>
    public const float DefaultMinimumWidth = 20;

    internal TableViewColumn(string header, Func<T, Node> cell, GridTrack width)
    {
        Header = header;
        Cell = cell;
        Width = width;
    }

    /// <summary>The header's text.</summary>
    public string Header { get; }

    /// <summary>The declared width.</summary>
    public GridTrack Width { get; }

    /// <summary>Whether a click on the header asks for a sort by this column.</summary>
    public bool IsSortable { get; private set; }

    /// <summary>Whether the header's end edge can be dragged to resize the column. True by default.</summary>
    public bool IsResizable { get; private set; } = true;

    /// <summary>How the cells' content is placed across the column. <see cref="Align.Start"/> by default.</summary>
    public Align CellAlignment { get; private set; } = Align.Start;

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
        return this;
    }

    /// <summary>Makes the column sortable by a comparison of two rows; see <see cref="SortBy{TValue}"/>.</summary>
    public TableViewColumn<T> SortBy(Comparison<T> comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        SortKey = new ComparisonSortKey<T>(comparison);
        IsSortable = true;
        return this;
    }

    /// <summary>
    /// Makes the header clickable for sorting without a key: the table reports the requested sort and the application
    /// orders the rows it supplies (from a database query, say).
    /// </summary>
    public TableViewColumn<T> Sortable(bool sortable = true)
    {
        IsSortable = sortable;
        return this;
    }

    /// <summary>Lets the user resize the column, or not.</summary>
    public TableViewColumn<T> Resizable(bool resizable)
    {
        IsResizable = resizable;
        return this;
    }

    /// <summary>Places the cells' content across the column: <see cref="Align.End"/> for numbers, say.</summary>
    public TableViewColumn<T> AlignCells(Align alignment)
    {
        CellAlignment = alignment;
        return this;
    }
}

/// <summary>
/// The widths and positions of a table's columns: declared tracks, widths the user set, and the widest content seen
/// in each <c>Auto</c> column, resolved against the viewport's width.
/// </summary>
internal sealed class TableColumnLayout
{
    private readonly GridTrack[] _tracks;
    private readonly float[] _min;
    private readonly float[] _max;
    private readonly float[] _user;
    private readonly float[] _natural;
    private readonly float[] _width;
    private readonly float[] _start;
    private float _viewport = -1;
    private int _frozenRequest;

    public TableColumnLayout(GridTrack[] tracks, float[] minimums, float[] maximums)
    {
        _tracks = tracks;
        _min = minimums;
        _max = maximums;
        int n = tracks.Length;
        _user = new float[n];
        Array.Fill(_user, float.NaN);
        _natural = new float[n];
        _width = new float[n];
        _start = new float[n + 1];
    }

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
    public bool EndFit()
    {
        if (!_anyFitting)
            return false;
        _anyFitting = false;
        for (int i = 0; i < _fitting.Length; i++)
        {
            if (!_fitting[i])
                continue;
            _fitting[i] = false;
            SetUserWidth(i, MathF.Max(_natural[i], _min[i]));
        }

        return true;
    }

    public bool IsUserSized(int column) => !float.IsNaN(_user[column]);

    public float MinimumOf(int column) => _min[column];

    public int FrozenRequest
    {
        get => _frozenRequest;
        set
        {
            _frozenRequest = Math.Clamp(value, 0, _tracks.Length);
            _viewport = -1;
        }
    }

    /// <summary>The column whose span contains a start-relative x, or the nearest end column.</summary>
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

    /// <summary>The widest content seen in a column, for fitting it.</summary>
    public float NaturalOf(int column) => _natural[column];

    /// <summary>Forgets the content widths seen, before fitting a column to what is on screen.</summary>
    public void ResetNatural(int column) => _natural[column] = 0;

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
        int frozen = _frozenRequest;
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
