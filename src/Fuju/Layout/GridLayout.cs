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
/// <b>Track sizing.</b> The tracks are resolved in an order that lets as many children as possible be measured after
/// the size of their cell is known:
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
/// A child is stretched (<see cref="Align.Stretch"/>, the default) to its cell on both axes, as in CSS Grid and WinUI. An
/// Auto track is sized by its children's own sizes first; a child that stretches and is not as large as the track is
/// then measured again in it: across Auto columns once they are settled, so that the rows are as tall as the children
/// are at their final widths, and down Auto rows last. A child with a size of its own on an axis, or with an aspect
/// ratio, keeps its size in an Auto track and sits at the start of the cell. Only a layout in which a child or its cell
/// changed measures it again, and nesting grids does not multiply the measurements. Alignment is the child's own (<c>.AlignSelf</c>) else the grid's (<c>.AlignItems</c>).
/// </para>
/// <para>
/// <b>Baseline.</b> Vertically, the children aligned by <see cref="Align.Baseline"/> whose cells start in the same row
/// form one group (<see cref="BaselineGroup"/>), as in a row: their first lines of text share a baseline and a child
/// without text is centred on the letters. A child spanning several rows joins the group of its first row, as in CSS
/// Grid. When Auto rows are sized (and Star rows sized to content), a member needs its top in the group plus its height,
/// so an Auto row is at least as tall as the group of the members that end in it; a member spanning several rows spreads
/// that need over them as any spanning child does. A member that also spans a Star row in a bounded grid is measured
/// after the Auto rows are sized, as any such child is: it joins its group then and no Auto row grows for it. The group
/// is centred in its row by the members that end there, every member moved alike, but never so far that a member
/// spanning further rows passes the end of its area; a row whose members all span further keeps its group at the top.
/// Horizontally <see cref="Align.Baseline"/> is <see cref="Align.Start"/>.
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
    private const byte AlignsBaseline = 1 << 5;
    private const byte Grouped = 1 << 6;
    private const byte AutoWidth = 1 << 7; // Measured before its columns were settled.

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
    private bool[] _autoHeight = []; // Per child: measured before its rows were settled.
    private readonly ChildMeasures _measures = new();
    private bool[] _occupied = [];
    private float[] _weights = [];
    private float[] _mins = [];
    private float[] _maxs = [];
    private float[] _shares = [];
    private bool[] _frozen = [];

    // Baseline alignment: per child, the first line it joined its row's group with; per row, the group, how far down
    // the group goes and how low its members that end in the row reach.
    private TextLine[] _lines = [];
    private BaselineGroup[] _groups = [];
    private float[] _groupTops = [];
    private float[] _groupBottoms = [];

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
        _measures.Begin(children);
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
        bool baselines = Classify(count);
        if (baselines)
            EnsureBaselineScratch(count, rows);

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

        // Every column is final now. The children that stretch across one they sized take its width, and with it the height
        // the rows are sized by. Children outside Star rows are measured with their cell width.
        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & AutoWidth) != 0)
                StretchAcross(children[i], i);
            else if ((_state[i] & (SpansStarRow | Measured)) == 0)
                MeasureChild(children[i], i, constraints, columnsFinal: true, rowsFinal: RowsFixed(i));
        }

        // Every child that sizes Auto rows is measured now: each row's baseline group gives its members' needs.
        if (baselines)
            GroupBaselines(children, count);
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
            {
                if (baselines)
                    GroupBaselines(children, count);
                SizeStarsToContent(horizontal: false, count);
            }
        }

        float contentWidth = Total(columnSizes, _cgap, skipStars: null);
        float contentHeight = Total(rowSizes, _rgap, skipStars: null);

        if (baselines)
        {
            GroupBaselines(children, count); // The children of Star rows, measured last.
            CentreGroups(count, rows);
        }

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            FitDown(child, i);
            float x = Offset(columnSizes, _cgap, _cellColumn[i]);
            float y = Offset(rowSizes, _rgap, _cellRow[i]);
            float cellWidth = Span(columnSizes, _cgap, _cellColumn[i], _columnSpan[i]);
            float cellHeight = Span(rowSizes, _rgap, _cellRow[i], _rowSpan[i]);
            Size size = _measures.SizeOf(i);
            float top = (_state[i] & AlignsBaseline) != 0
                ? _groupTops[_cellRow[i]] + _groups[_cellRow[i]].TopOf(_lines[i], size.Height)
                : LinearLayout.AlignOffset(node.VerticalSelfAlignment ?? _alignY, cellHeight, size.Height);
            child.Place(x + LinearLayout.AlignOffset(node.HorizontalSelfAlignment ?? _alignX, cellWidth, size.Width), y + top);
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

    /// <summary>Records which kinds of track each child spans and whether it aligns by baseline; returns whether any does.</summary>
    private bool Classify(int count)
    {
        bool baselines = false;
        for (int i = 0; i < count; i++)
        {
            byte state = 0;
            if (LinearLayout.IsBaseline(ChildNode(i).VerticalSelfAlignment ?? _alignY))
            {
                state |= AlignsBaseline;
                baselines = true;
            }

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
            _autoHeight[i] = false;
        }

        return baselines;
    }

    /// <summary>
    /// Adds the measured children aligned by baseline that are not in a group yet to the group of the row their cell
    /// starts in, reading each one's line once.
    /// </summary>
    private void GroupBaselines(LayoutChildren children, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & (AlignsBaseline | Measured | Grouped)) != (AlignsBaseline | Measured))
                continue;
            LayoutChild child = children[i];
            _measures.Settle(child, i); // The line is read from its layout.
            TextLine line = _lines[i] = LinearLayout.LineOf(child.Node, child.Node.VerticalSelfAlignment ?? _alignY);
            _groups[_cellRow[i]].Add(line, _measures.SizeOf(i).Height);
            _state[i] |= Grouped;
        }
    }

    /// <summary>
    /// How far down each row's group goes: centred in the row by the members that end in it, and never so far that a
    /// member spanning further rows passes the end of its area. A row whose members all span further keeps its group
    /// at the top.
    /// </summary>
    private void CentreGroups(int count, int rows)
    {
        Array.Fill(_groupBottoms, float.NaN, 0, rows);
        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & AlignsBaseline) == 0 || _rowSpan[i] != 1)
                continue;
            int r = _cellRow[i];
            float bottom = _groups[r].TopOf(_lines[i], _measures.SizeOf(i).Height) + _measures.SizeOf(i).Height;
            _groupBottoms[r] = float.IsNaN(_groupBottoms[r]) ? bottom : MathF.Max(_groupBottoms[r], bottom);
        }

        for (int r = 0; r < rows; r++)
            _groupTops[r] = float.IsNaN(_groupBottoms[r]) ? 0 : _grid.Round(MathF.Max(0, (_rowSizes[r] - _groupBottoms[r]) / 2));

        for (int i = 0; i < count; i++)
        {
            if ((_state[i] & AlignsBaseline) == 0 || _rowSpan[i] == 1)
                continue;
            int r = _cellRow[i];
            float height = _measures.SizeOf(i).Height;
            float room = Span(_rowSizes, _rgap, r, _rowSpan[i]) - _groups[r].TopOf(_lines[i], height) - height;
            _groupTops[r] = MathF.Max(0, MathF.Min(_groupTops[r], room));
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
    /// Measures a child. Along an axis whose tracks are final it gets its cell's size, forced when it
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
            _state[i] |= AutoWidth;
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
            _autoHeight[i] = true;
            maxH = MathF.Min(constraints.MaxHeight, PotentialSpan(_rows, _rowSizes, _rgap, _cellRow[i], _rowSpan[i]));
        }

        _measures.Measure(child, i, new Constraints(minW, maxW, minH, maxH), isLast: !WillStretchAcross(node, i) && !WillStretchDown(node, i));
        _state[i] |= Measured;
    }

    /// <summary>Whether a child is to be measured again in the width of columns it was measured before.</summary>
    private bool WillStretchAcross(Node node, int i) =>
        (_state[i] & AutoWidth) != 0 && (node.HorizontalSelfAlignment ?? _alignX) == Align.Stretch && ChildMeasures.CanStretch(node, horizontal: true);

    /// <summary>Whether a child is to be measured again in the height of rows it was measured before.</summary>
    private bool WillStretchDown(Node node, int i) =>
        _autoHeight[i] && (node.VerticalSelfAlignment ?? _alignY) == Align.Stretch && ChildMeasures.CanStretch(node, horizontal: false);

    /// <summary>Gives a child measured before its columns were settled their width, if it stretches.</summary>
    private void StretchAcross(LayoutChild child, int i)
    {
        if (!WillStretchAcross(child.Node, i))
            return;
        float width = Span(_columnSizes, _cgap, _cellColumn[i], _columnSpan[i]);
        if (!_measures.Stretches(i, horizontal: true, width))
            return;
        Constraints before = _measures.ConstraintsOf(i);
        _measures.Measure(child, i, new Constraints(width, width, before.MinHeight, before.MaxHeight), isLast: !WillStretchDown(child.Node, i));
    }

    /// <summary>Gives a child measured before its rows were settled their height, if it stretches, and ends its layout.</summary>
    private void FitDown(LayoutChild child, int i)
    {
        if (WillStretchDown(child.Node, i))
        {
            float height = Span(_rowSizes, _rgap, _cellRow[i], _rowSpan[i]);
            if (_measures.Stretches(i, horizontal: false, height))
            {
                Constraints before = _measures.ConstraintsOf(i);
                _measures.Fit(child, i, new Constraints(before.MinWidth, before.MaxWidth, height, height));
                return;
            }
        }

        _measures.Finish(child, i);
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
                Size own = _measures.SizeOf(i);
                float needed = horizontal ? own.Width : own.Height;
                if (!horizontal && (state & Grouped) != 0)
                    needed += _groups[starts[i]].TopOf(_lines[i], own.Height); // Its place in the row's group.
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

            Size own = _measures.SizeOf(i);
            float needed = (horizontal ? own.Width : own.Height) - other;
            if (!horizontal && (_state[i] & Grouped) != 0)
                needed += _groups[starts[i]].TopOf(_lines[i], own.Height);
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
        _autoHeight = new bool[size];
        _currentChildren = new Node[size];
    }

    private void EnsureTrackScratch(int columns, int rows)
    {
        if (_columnSizes.Length < columns)
            _columnSizes = new float[Math.Max(columns, _columnSizes.Length * 2)];
        if (_rowSizes.Length < rows)
            _rowSizes = new float[Math.Max(rows, _rowSizes.Length * 2)];
    }

    private void EnsureBaselineScratch(int children, int rows)
    {
        if (_lines.Length < children)
            _lines = new TextLine[Math.Max(children, _lines.Length * 2)];
        if (_groups.Length < rows)
        {
            int size = Math.Max(rows, _groups.Length * 2);
            _groups = new BaselineGroup[size];
            _groupTops = new float[size];
            _groupBottoms = new float[size];
        }

        BaselineGroup empty = new(_grid);
        for (int r = 0; r < rows; r++)
            _groups[r] = empty;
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
