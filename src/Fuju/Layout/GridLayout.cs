namespace Fuju;

/// <summary>
/// A container that places its children in the cells of columns and rows. Created with
/// <c>UI.Grid(columns: [Auto, Star, 2 * Star, 120], ...)</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Placement.</b> A child goes where <c>.Cell(column, row)</c> puts it and covers as many tracks as
/// <c>.Span(columns:, rows:)</c> says. Columns count from the start edge, so the first column is on the
/// right in mirrored layout. Children without a cell fill the free cells in order, row by row, after the
/// explicitly placed ones have taken theirs; a column past the last is clamped to it. Rows beyond those
/// declared are added as needed and are <see cref="GridTrack.Auto"/>.
/// </para>
/// <para>
/// <b>Track sizing.</b> Each child is measured once, so the tracks are resolved in an order that lets
/// as many children as possible be measured after the size of their cell is known:
/// </para>
/// <list type="number">
/// <item>Fixed tracks take their size, clamped to their limits; other tracks start at their minimum.</item>
/// <item>
/// Children spanning an Auto column and no Star column are measured with the width they could have
/// (at most the grid's), and the Auto columns grow to fit them: first those spanning one column, then
/// in order of span, each spreading what its columns lack evenly over its Auto columns, within their
/// maximums.
/// </item>
/// <item>
/// Star columns share the width the other columns and the gaps leave, in proportion to their weights;
/// one whose share breaks its minimum or maximum is held there and the rest is shared again. If the
/// grid's width is unbounded, the children in Star columns are measured unbounded instead and the Star
/// columns are sized like content but kept in proportion: each gets its weight times the largest
/// width per weight its children need.
/// </item>
/// <item>
/// The remaining children that span no Star row are measured with their final cell width, and the Auto
/// rows grow to fit every child measured so far that spans an Auto row and no Star row, as columns did.
/// </item>
/// <item>
/// Star rows share the remaining height as Star columns shared the width, and the children in them are
/// measured last, with their final cell size.
/// </item>
/// </list>
/// <para>
/// A child is stretched (<see cref="Align.Stretch"/>, the default) only along an axis whose tracks were
/// final when it was measured; otherwise it keeps its own size there and sits at the start of the cell.
/// In practice children stretch across Fixed and Star tracks and keep their content size in Auto tracks,
/// which they size. Alignment is the child's own (<c>.AlignSelf</c>) else the grid's (<c>.AlignItems</c>).
/// </para>
/// <para>
/// The grid's size is the sum of its tracks and gaps, clamped to its constraints. With a bounded width
/// and at least one Star column it fills the width; likewise for height.
/// </para>
/// <para>
/// Invalidation: changing tracks, gaps or alignment lays the grid out again; a child's cell, span, size
/// limits or alignment lay out the child and the grid.
/// </para>
/// </remarks>
public sealed class GridLayout : Layout
{
    private const byte SpansAutoColumn = 1 << 0;
    private const byte SpansStarColumn = 1 << 1;
    private const byte SpansAutoRow = 1 << 2;
    private const byte SpansStarRow = 1 << 3;
    private const byte Measured = 1 << 4;

    private GridTrack[] _columns;
    private GridTrack[] _rows;
    private float _columnGap;
    private float _rowGap;

    // The pass's device pixel grid and the gaps rounded to it; only valid inside Arrange.
    private PixelGrid _grid;
    private float _cgap;
    private float _rgap;
    private Align _alignX = Align.Stretch;
    private Align _alignY = Align.Stretch;

    // Scratch reused across passes; it only grows.
    private float[] _columnSizes = [];
    private float[] _rowSizes = [];
    private int _columnCount;
    private int _rowCount;
    private int[] _cellColumn = [];
    private int[] _cellRow = [];
    private int[] _columnSpan = [];
    private int[] _rowSpan = [];
    private byte[] _state = [];
    private bool[] _occupied = [];
    private float[] _weights = [];
    private float[] _mins = [];
    private float[] _maxs = [];
    private float[] _shares = [];
    private bool[] _frozen = [];

    /// <summary>Creates an empty grid.</summary>
    /// <param name="columns">The columns, from the start edge.</param>
    /// <param name="rows">The rows, from the top; more Auto rows are added as children need them.</param>
    public GridLayout(ReadOnlySpan<GridTrack> columns, ReadOnlySpan<GridTrack> rows = default)
    {
        _columns = columns.ToArray();
        _rows = rows.ToArray();
    }

    /// <summary>The declared columns, from the start edge. An empty list means one Auto column.</summary>
    public ReadOnlySpan<GridTrack> Columns => _columns;

    /// <summary>The declared rows, from the top.</summary>
    public ReadOnlySpan<GridTrack> Rows => _rows;

    /// <summary>The space between adjacent columns, in logical pixels.</summary>
    public float ColumnSpacing
    {
        get => _columnGap;
        set
        {
            if (value == _columnGap)
                return;
            _columnGap = value;
            InvalidateLayout();
        }
    }

    /// <summary>The space between adjacent rows, in logical pixels.</summary>
    public float RowSpacing
    {
        get => _rowGap;
        set
        {
            if (value == _rowGap)
                return;
            _rowGap = value;
            InvalidateLayout();
        }
    }

    /// <summary>How children are placed horizontally in their cells, unless they set their own alignment.</summary>
    public Align HorizontalItemAlignment
    {
        get => _alignX;
        set
        {
            if (value == _alignX)
                return;
            _alignX = value;
            InvalidateLayout();
        }
    }

    /// <summary>How children are placed vertically in their cells, unless they set their own alignment.</summary>
    public Align VerticalItemAlignment
    {
        get => _alignY;
        set
        {
            if (value == _alignY)
                return;
            _alignY = value;
            InvalidateLayout();
        }
    }

    /// <summary>The size of each column as of the last layout, from the start edge.</summary>
    public ReadOnlySpan<float> ColumnSizes => _columnSizes.AsSpan(0, _columnCount);

    /// <summary>The size of each row as of the last layout, including rows added for children.</summary>
    public ReadOnlySpan<float> RowSizes => _rowSizes.AsSpan(0, _rowCount);

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);

    /// <summary>Replaces the columns.</summary>
    public void SetColumns(ReadOnlySpan<GridTrack> columns)
    {
        if (columns.SequenceEqual(_columns))
            return;
        _columns = columns.ToArray();
        InvalidateLayout();
    }

    /// <summary>Replaces the declared rows.</summary>
    public void SetRows(ReadOnlySpan<GridTrack> rows)
    {
        if (rows.SequenceEqual(_rows))
            return;
        _rows = rows.ToArray();
        InvalidateLayout();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        int columns = Math.Max(1, _columns.Length);
        EnsureChildScratch(count);
        for (int i = 0; i < count; i++)
            _currentChildren[i] = children[i].Node;
        try
        {
            return ArrangeTracks(children, constraints, columns);
        }
        finally
        {
            Array.Clear(_currentChildren, 0, count);
        }
    }

    private Size ArrangeTracks(LayoutChildren children, in Constraints constraints, int columns)
    {
        int count = children.Count;
        _grid = children.Grid;
        _cgap = _grid.Round(_columnGap);
        _rgap = _grid.Round(_rowGap);
        int rows = PlaceChildren(children, columns);
        EnsureTrackScratch(columns, rows);
        _columnCount = columns;
        _rowCount = rows;

        Span<float> columnSizes = _columnSizes.AsSpan(0, columns);
        Span<float> rowSizes = _rowSizes.AsSpan(0, rows);
        InitialSizes(_columns, columnSizes, _grid);
        InitialSizes(_rows, rowSizes, _grid);
        Classify(count);

        float width = constraints.MaxWidth;
        float height = constraints.MaxHeight;

        // Auto columns, from the children that span one and no Star column.
        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & (SpansAutoColumn | SpansStarColumn)) == SpansAutoColumn)
                MeasureChild(children[i], i, constraints, columnsFinal: false, rowsFinal: RowsFixed(i));
        }

        GrowAutoTracks(horizontal: true, count);

        if (HasStar(_columns, columns))
        {
            if (float.IsFinite(width))
            {
                ShareStars(_columns, columnSizes, width - Total(columnSizes, _cgap, skipStars: _columns));
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    if ((_state[i] & (SpansStarColumn | Measured)) == SpansStarColumn)
                        MeasureChild(children[i], i, constraints, columnsFinal: false, rowsFinal: RowsFixed(i));
                }

                SizeStarsToContent(horizontal: true, count);
            }
        }

        // Every column is final now. Children outside Star rows are measured with their cell width.
        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & (SpansStarRow | Measured)) == 0)
                MeasureChild(children[i], i, constraints, columnsFinal: true, rowsFinal: RowsFixed(i));
        }

        GrowAutoTracks(horizontal: false, count);

        if (HasStar(_rows, rows))
        {
            bool bounded = float.IsFinite(height);
            if (bounded)
                ShareStars(_rows, rowSizes, height - Total(rowSizes, _rgap, skipStars: _rows));

            for (int i = 0; i < count; i++)
            {
                if ((_state[i] & Measured) == 0)
                    MeasureChild(children[i], i, constraints, columnsFinal: true, rowsFinal: bounded);
            }

            if (!bounded)
                SizeStarsToContent(horizontal: false, count);
        }

        float contentWidth = Total(columnSizes, _cgap, skipStars: null);
        float contentHeight = Total(rowSizes, _rgap, skipStars: null);

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            float x = Offset(columnSizes, _cgap, _cellColumn[i]);
            float y = Offset(rowSizes, _rgap, _cellRow[i]);
            float cellWidth = Span(columnSizes, _cgap, _cellColumn[i], _columnSpan[i]);
            float cellHeight = Span(rowSizes, _rgap, _cellRow[i], _rowSpan[i]);
            Size size = child.Size;
            child.Place(
                x + LinearLayout.AlignOffset(node.HorizontalSelfAlignment ?? _alignX, cellWidth, size.Width),
                y + LinearLayout.AlignOffset(node.VerticalSelfAlignment ?? _alignY, cellHeight, size.Height));
        }

        return new Size(contentWidth, contentHeight);
    }

    // ---- Placement ----

    /// <summary>Assigns every child a cell and spans; returns the number of rows needed.</summary>
    private int PlaceChildren(LayoutChildren children, int columns)
    {
        int count = children.Count;
        int rows = Math.Max(1, _rows.Length);
        Array.Clear(_occupied);

        // Explicit cells first, so that automatic placement flows around them.
        for (int i = 0; i < count; i++)
        {
            Node node = children[i].Node;
            int column = node.GridColumn;
            int row = node.GridRow;
            _columnSpan[i] = Math.Min(node.GridColumnSpan, columns);
            _rowSpan[i] = node.GridRowSpan;
            if (column < 0 || row < 0)
            {
                _cellColumn[i] = -1;
                continue;
            }

            column = Math.Min(column, columns - 1);
            _columnSpan[i] = Math.Min(_columnSpan[i], columns - column);
            _cellColumn[i] = column;
            _cellRow[i] = row;
            Occupy(column, row, _columnSpan[i], _rowSpan[i], columns);
            rows = Math.Max(rows, row + _rowSpan[i]);
        }

        int cursorRow = 0;
        int cursorColumn = 0;
        for (int i = 0; i < count; i++)
        {
            if (_cellColumn[i] >= 0)
                continue;

            Node node = children[i].Node;
            int fixedColumn = node.GridColumn;
            int fixedRow = node.GridRow;
            int span = _columnSpan[i];
            int rowSpan = _rowSpan[i];
            if (fixedColumn >= 0)
            {
                // A column without a row: the first free row in that column.
                int column = Math.Min(fixedColumn, columns - 1);
                span = _columnSpan[i] = Math.Min(span, columns - column);
                int row = 0;
                while (!IsFree(column, row, span, rowSpan, columns))
                    row++;
                Assign(i, column, row, columns, ref rows);
                continue;
            }

            if (fixedRow >= 0)
            {
                int column = 0;
                while (column + span <= columns && !IsFree(column, fixedRow, span, rowSpan, columns))
                    column++;
                if (column + span > columns)
                    column = 0; // The row is full: overlap at its start rather than move to another row.
                Assign(i, column, fixedRow, columns, ref rows);
                continue;
            }

            while (true)
            {
                if (cursorColumn + span > columns)
                {
                    cursorColumn = 0;
                    cursorRow++;
                }

                if (IsFree(cursorColumn, cursorRow, span, rowSpan, columns))
                    break;
                cursorColumn++;
            }

            Assign(i, cursorColumn, cursorRow, columns, ref rows);
            cursorColumn += span;
        }

        return rows;
    }

    private void Assign(int child, int column, int row, int columns, ref int rows)
    {
        _cellColumn[child] = column;
        _cellRow[child] = row;
        Occupy(column, row, _columnSpan[child], _rowSpan[child], columns);
        rows = Math.Max(rows, row + _rowSpan[child]);
    }

    private bool IsFree(int column, int row, int span, int rowSpan, int columns)
    {
        for (int r = row; r < row + rowSpan; r++)
        {
            for (int c = column; c < column + span; c++)
            {
                int index = (r * columns) + c;
                if (index < _occupied.Length && _occupied[index])
                    return false;
            }
        }

        return true;
    }

    private void Occupy(int column, int row, int span, int rowSpan, int columns)
    {
        int needed = (row + rowSpan) * columns;
        if (needed > _occupied.Length)
            Array.Resize(ref _occupied, Math.Max(needed, _occupied.Length * 2));
        for (int r = row; r < row + rowSpan; r++)
        {
            for (int c = column; c < column + span; c++)
                _occupied[(r * columns) + c] = true;
        }
    }

    // ---- Track sizing ----

    private static GridTrack TrackAt(GridTrack[] tracks, int index) => index < tracks.Length ? tracks[index] : GridTrack.Auto;

    private static void InitialSizes(GridTrack[] tracks, Span<float> sizes, PixelGrid grid)
    {
        for (int i = 0; i < sizes.Length; i++)
        {
            GridTrack track = TrackAt(tracks, i);
            sizes[i] = grid.Round(track.Kind == GridTrackKind.Fixed
                ? MathF.Min(MathF.Max(track.Value, track.MinSize), track.MaxSize)
                : track.MinSize);
        }
    }

    private void Classify(int count)
    {
        for (int i = 0; i < count; i++)
        {
            byte state = 0;
            for (int c = _cellColumn[i]; c < _cellColumn[i] + _columnSpan[i]; c++)
            {
                GridTrackKind kind = TrackAt(_columns, c).Kind;
                if (kind == GridTrackKind.Auto)
                    state |= SpansAutoColumn;
                else if (kind == GridTrackKind.Star)
                    state |= SpansStarColumn;
            }

            for (int r = _cellRow[i]; r < _cellRow[i] + _rowSpan[i]; r++)
            {
                GridTrackKind kind = TrackAt(_rows, r).Kind;
                if (kind == GridTrackKind.Auto)
                    state |= SpansAutoRow;
                else if (kind == GridTrackKind.Star)
                    state |= SpansStarRow;
            }

            _state[i] = state;
        }
    }

    private bool RowsFixed(int child) => (_state[child] & (SpansAutoRow | SpansStarRow)) == 0;

    private static bool HasStar(GridTrack[] tracks, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (TrackAt(tracks, i).Kind == GridTrackKind.Star)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Measures a child once. Along an axis whose tracks are final it gets its cell's size, forced when it
    /// stretches; along the others it gets at most what the tracks could become and the grid allows.
    /// </summary>
    private void MeasureChild(LayoutChild child, int i, in Constraints constraints, bool columnsFinal, bool rowsFinal)
    {
        Node node = child.Node;
        float minW = 0;
        float maxW;
        if (columnsFinal || (_state[i] & (SpansAutoColumn | SpansStarColumn)) == 0)
        {
            maxW = Span(_columnSizes, _cgap, _cellColumn[i], _columnSpan[i]);
            if ((node.HorizontalSelfAlignment ?? _alignX) == Align.Stretch)
                minW = maxW;
        }
        else
        {
            maxW = MathF.Min(constraints.MaxWidth, PotentialSpan(_columns, _columnSizes, _cgap, _cellColumn[i], _columnSpan[i]));
        }

        float minH = 0;
        float maxH;
        if (rowsFinal)
        {
            maxH = Span(_rowSizes, _rgap, _cellRow[i], _rowSpan[i]);
            if ((node.VerticalSelfAlignment ?? _alignY) == Align.Stretch)
                minH = maxH;
        }
        else
        {
            maxH = MathF.Min(constraints.MaxHeight, PotentialSpan(_rows, _rowSizes, _rgap, _cellRow[i], _rowSpan[i]));
        }

        child.Measure(new Constraints(minW, maxW, minH, maxH));
        _state[i] |= Measured;
    }

    /// <summary>The largest a span could become: fixed tracks as they are, others up to their maximum.</summary>
    private static float PotentialSpan(GridTrack[] tracks, float[] sizes, float gap, int start, int span)
    {
        float total = gap * (span - 1);
        for (int t = start; t < start + span; t++)
        {
            GridTrack track = TrackAt(tracks, t);
            total += track.Kind == GridTrackKind.Fixed ? sizes[t] : track.MaxSize;
        }

        return total;
    }

    /// <summary>
    /// Grows Auto tracks to fit the measured children that span at least one and no Star track: single
    /// spans first, then in order of span, each spreading its shortfall evenly over its Auto tracks.
    /// </summary>
    private void GrowAutoTracks(bool horizontal, int count)
    {
        GridTrack[] tracks = horizontal ? _columns : _rows;
        float[] sizes = horizontal ? _columnSizes : _rowSizes;
        float gap = horizontal ? _cgap : _rgap;
        byte auto = horizontal ? SpansAutoColumn : SpansAutoRow;
        byte star = horizontal ? SpansStarColumn : SpansStarRow;
        int[] starts = horizontal ? _cellColumn : _cellRow;
        int[] spans = horizontal ? _columnSpan : _rowSpan;
        int trackCount = horizontal ? _columnCount : _rowCount;

        int largest = 1;
        for (int span = 1; span <= largest; span++)
        {
            for (int i = 0; i < count; i++)
            {
                byte state = _state[i];
                if ((state & (auto | star | Measured)) != (auto | Measured))
                    continue;
                largest = Math.Max(largest, spans[i]);
                if (spans[i] != span)
                    continue;
                Node node = ChildNode(i);
                float needed = horizontal ? node.Size.Width : node.Size.Height;
                Spread(tracks, sizes, starts[i], span, needed - Span(sizes, gap, starts[i], span), _grid);
            }

            if (span >= trackCount)
                break;
        }
    }

    /// <summary>
    /// Adds a shortfall to the Auto tracks of a span, evenly, within their maximums, each part rounded up to the device
    /// pixel grid.
    /// </summary>
    private static void Spread(GridTrack[] tracks, float[] sizes, int start, int span, float shortfall, PixelGrid grid)
    {
        while (shortfall > 0.001f)
        {
            int growable = 0;
            for (int t = start; t < start + span; t++)
            {
                GridTrack track = TrackAt(tracks, t);
                if (track.Kind == GridTrackKind.Auto && sizes[t] < grid.Round(track.MaxSize))
                    growable++;
            }

            if (growable == 0)
                return;

            float share = grid.RoundUp(shortfall / growable);
            for (int t = start; t < start + span; t++)
            {
                GridTrack track = TrackAt(tracks, t);
                if (track.Kind != GridTrackKind.Auto || sizes[t] >= grid.Round(track.MaxSize))
                    continue;
                float grown = MathF.Min(sizes[t] + share, grid.Round(track.MaxSize));
                shortfall -= grown - sizes[t];
                sizes[t] = grown;
            }
        }
    }

    /// <summary>Shares free space between the Star tracks by weight, within their limits.</summary>
    private void ShareStars(GridTrack[] declared, Span<float> sizes, float free)
    {
        int stars = 0;
        EnsureShareScratch(sizes.Length);
        for (int t = 0; t < sizes.Length; t++)
        {
            GridTrack track = TrackAt(declared, t);
            if (track.Kind != GridTrackKind.Star)
                continue;
            _weights[stars] = track.Value;
            _mins[stars] = track.MinSize;
            _maxs[stars] = track.MaxSize;
            stars++;
        }

        Distribution.Share(_weights.AsSpan(0, stars), _mins.AsSpan(0, stars), _maxs.AsSpan(0, stars), MathF.Max(0, free), _shares, _frozen, _grid);

        int k = 0;
        for (int t = 0; t < sizes.Length; t++)
        {
            if (TrackAt(declared, t).Kind == GridTrackKind.Star)
                sizes[t] = _shares[k++];
        }
    }

    /// <summary>
    /// With an unbounded axis: every Star track gets its weight times the largest size per weight that
    /// a measured child in Star tracks needs beyond the other tracks it spans, within its limits.
    /// </summary>
    private void SizeStarsToContent(bool horizontal, int count)
    {
        GridTrack[] tracks = horizontal ? _columns : _rows;
        float[] sizes = horizontal ? _columnSizes : _rowSizes;
        float gap = horizontal ? _cgap : _rgap;
        byte star = horizontal ? SpansStarColumn : SpansStarRow;
        int[] starts = horizontal ? _cellColumn : _cellRow;
        int[] spans = horizontal ? _columnSpan : _rowSpan;
        int trackCount = horizontal ? _columnCount : _rowCount;

        float perWeight = 0;
        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & (star | Measured)) != (star | Measured))
                continue;
            float other = gap * (spans[i] - 1);
            float weight = 0;
            for (int t = starts[i]; t < starts[i] + spans[i]; t++)
            {
                GridTrack track = TrackAt(tracks, t);
                if (track.Kind == GridTrackKind.Star)
                    weight += track.Value;
                else
                    other += sizes[t];
            }

            Node node = ChildNode(i);
            float needed = (horizontal ? node.Size.Width : node.Size.Height) - other;
            perWeight = MathF.Max(perWeight, needed / weight);
        }

        for (int t = 0; t < trackCount; t++)
        {
            GridTrack track = TrackAt(tracks, t);
            if (track.Kind == GridTrackKind.Star)
                sizes[t] = MathF.Min(MathF.Max(_grid.RoundUp(perWeight * track.Value), _grid.Round(track.MinSize)), _grid.Round(track.MaxSize));
        }
    }

    // The children of the pass being arranged, by index; only valid inside Arrange.
    private Node ChildNode(int index) => _currentChildren[index];

    private Node[] _currentChildren = [];

    private static float Total(ReadOnlySpan<float> sizes, float gap, GridTrack[]? skipStars)
    {
        float total = sizes.Length > 1 ? gap * (sizes.Length - 1) : 0;
        for (int t = 0; t < sizes.Length; t++)
        {
            if (skipStars is null || TrackAt(skipStars, t).Kind != GridTrackKind.Star)
                total += sizes[t];
        }

        return total;
    }

    private static float Offset(ReadOnlySpan<float> sizes, float gap, int index)
    {
        float offset = 0;
        for (int t = 0; t < index; t++)
            offset += sizes[t] + gap;
        return offset;
    }

    private static float Span(ReadOnlySpan<float> sizes, float gap, int start, int span)
    {
        float total = gap * (span - 1);
        for (int t = start; t < start + span; t++)
            total += sizes[t];
        return total;
    }

    // ---- Scratch ----

    private void EnsureChildScratch(int count)
    {
        if (_cellColumn.Length >= count)
            return;
        int size = Math.Max(count, _cellColumn.Length * 2);
        _cellColumn = new int[size];
        _cellRow = new int[size];
        _columnSpan = new int[size];
        _rowSpan = new int[size];
        _state = new byte[size];
        _currentChildren = new Node[size];
    }

    private void EnsureTrackScratch(int columns, int rows)
    {
        if (_columnSizes.Length < columns)
            _columnSizes = new float[Math.Max(columns, _columnSizes.Length * 2)];
        if (_rowSizes.Length < rows)
            _rowSizes = new float[Math.Max(rows, _rowSizes.Length * 2)];
    }

    private void EnsureShareScratch(int count)
    {
        if (_weights.Length >= count)
            return;
        int size = Math.Max(count, _weights.Length * 2);
        _weights = new float[size];
        _mins = new float[size];
        _maxs = new float[size];
        _shares = new float[size];
        _frozen = new bool[size];
    }
}
