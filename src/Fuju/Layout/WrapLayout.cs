namespace Fuju;

/// <summary>The axis a wrapping container or a lazy list flows along.</summary>
public enum Orientation : byte
{
    /// <summary>Along the horizontal axis, from the start edge.</summary>
    Horizontal,

    /// <summary>Along the vertical axis, from the top.</summary>
    Vertical,
}

/// <summary>
/// A container that places its children one after another along an axis and starts a new line when
/// the next child would not fit. Created with <c>UI.Wrap</c>.
/// </summary>
/// <remarks>
/// <para>
/// Each child is measured with at most the container's size along the axis and its maximum
/// across it. A line takes children while they and the gaps between them fit; a child too long for
/// any line gets a line of its own. With an unbounded axis everything is on one line.
/// </para>
/// <para>
/// A line's children with a grow factor (<c>.Grow</c>) then share the space the line has left, in proportion to their
/// factors and within their maximums, each on top of its own size, as CSS's <c>flex-grow</c> does with a basis of
/// <c>auto</c>. Which children a line takes is decided by their own sizes. A growing child makes the container fill its
/// axis, as in a row; along an unbounded axis nothing grows.
/// </para>
/// <para>
/// Within each line, <see cref="Justification"/> distributes the line's free space along the axis
/// and each child is aligned across the line by its own alignment (<c>.AlignSelf</c>) or
/// <see cref="ItemAlignment"/>. The line is as thick as its thickest child, and a child
/// aligned by <see cref="Align.Stretch"/> is made as thick as its line, unless it has a size of its own there or an
/// aspect ratio. In a horizontal flow, the children of a line aligned by <see cref="Align.Baseline"/> form one group
/// (<see cref="BaselineGroup"/>), as in a row: their first lines of text share a baseline, a child without text is
/// centred on the letters, the line is at least as thick as the group, and a line made thicker by another child
/// centres the group as a whole. In a vertical flow <see cref="Align.Baseline"/> is <see cref="Align.Start"/>.
/// Lines follow each other from the top (or, for a vertical flow, from the start edge),
/// <see cref="LineSpacing"/> apart. A horizontal flow starts at the start edge and is mirrored in
/// right-to-left layout.
/// </para>
/// <para>
/// The container is as long as its longest line and as thick as its lines and the gaps between them,
/// within its constraints.
/// </para>
/// <para>
/// Invalidation: changing the orientation, gaps, alignment or justification lays the container out
/// again; a child's size limits, grow factor or self alignment lay out the child and the container.
/// </para>
/// </remarks>
public sealed class WrapLayout : Layout
{
    private Orientation _orientation;
    private float _gap;
    private float _lineGap;
    private Align _alignItems;
    private Justify _justify;

    // Per line: index of its first child, its length along the axis and its thickness.
    private int[] _lineStart = [];
    private float[] _lineLength = [];
    private float[] _lineThickness = [];

    // Per line, the group of its children aligned by baseline; per child, the first line it was added with.
    private BaselineGroup[] _groups = [];
    private TextLine[] _lines = [];

    private readonly ChildMeasures _measures = new();

    // The growing children of one line: weights, the most each can grow by and its share.
    private float[] _weights = [];
    private float[] _mins = [];
    private float[] _maxs = [];
    private float[] _shares = [];
    private bool[] _frozen = [];

    /// <summary>Creates an empty wrapping container that flows horizontally.</summary>
    public WrapLayout()
    {
    }

    /// <summary>The axis children flow along. Lines follow each other across it.</summary>
    public Orientation FlowOrientation
    {
        get => _orientation;
        set
        {
            if (value == _orientation)
                return;
            _orientation = value;
            InvalidateLayout();
        }
    }

    /// <summary>The space between adjacent children in a line, in logical pixels.</summary>
    public float Spacing
    {
        get => _gap;
        set
        {
            if (value == _gap)
                return;
            _gap = value;
            InvalidateLayout();
        }
    }

    /// <summary>The space between adjacent lines, in logical pixels.</summary>
    public float LineSpacing
    {
        get => _lineGap;
        set
        {
            if (value == _lineGap)
                return;
            _lineGap = value;
            InvalidateLayout();
        }
    }

    /// <summary>How children are placed across their line, unless they set their own alignment.</summary>
    public Align ItemAlignment
    {
        get => _alignItems;
        set
        {
            if (value == _alignItems)
                return;
            _alignItems = value;
            InvalidateLayout();
        }
    }

    /// <summary>How each line's free space along the axis is distributed.</summary>
    public Justify Justification
    {
        get => _justify;
        set
        {
            if (value == _justify)
                return;
            _justify = value;
            InvalidateLayout();
        }
    }

    /// <summary>The number of lines as of the last layout.</summary>
    public int LineCount { get; private set; }

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        bool row = _orientation == Orientation.Horizontal;
        float maxMain = row ? constraints.MaxWidth : constraints.MaxHeight;
        float minMain = row ? constraints.MinWidth : constraints.MinHeight;
        float minCross = row ? constraints.MinHeight : constraints.MinWidth;
        float maxCross = row ? constraints.MaxHeight : constraints.MaxWidth;
        var childConstraints = row
            ? new Constraints(0, maxMain, 0, maxCross)
            : new Constraints(0, maxCross, 0, maxMain);

        int count = children.Count;
        PixelGrid grid = children.Grid;
        float gap = grid.Round(_gap);
        float lineGap = grid.Round(_lineGap);
        EnsureLines(count + 1);
        _measures.Begin(children);
        bool grows = false;
        int lines = 0;
        float length = 0;
        float thickness = 0;
        for (int i = 0; i < count; i++)
        {
            Size size = _measures.Measure(children[i], i, childConstraints, isLast: children[i].Grow <= 0 && !WillStretch(children[i].Node));
            grows |= children[i].Grow > 0;
            float main = row ? size.Width : size.Height;
            float cross = row ? size.Height : size.Width;
            bool startsLine = lines == 0 || (length > 0 && grid.Round(length + gap + main) > maxMain); // Rounded: a sum of grid values compares exactly.
            if (startsLine)
            {
                if (lines > 0)
                {
                    _lineLength[lines - 1] = length;
                    _lineThickness[lines - 1] = thickness;
                }

                _lineStart[lines++] = i;
                length = main;
                thickness = cross;
            }
            else
            {
                length += gap + main;
                thickness = MathF.Max(thickness, cross);
            }
        }

        if (lines > 0)
        {
            _lineLength[lines - 1] = length;
            _lineThickness[lines - 1] = thickness;
        }

        _lineStart[lines] = count;
        LineCount = lines;

        bool fills = false;
        if (grows && float.IsFinite(maxMain))
        {
            for (int l = 0; l < lines; l++)
                fills |= GrowLine(children, l, gap, maxMain, maxCross, row);
        }

        // Across a horizontal flow, the children of a line aligned by baseline form one group, which can make it thicker.
        bool baselines = false;
        if (row)
        {
            for (int l = 0; l < lines; l++)
            {
                BaselineGroup group = new(grid);
                for (int i = _lineStart[l]; i < _lineStart[l + 1]; i++)
                {
                    LayoutChild child = children[i];
                    Align own = Alignment(child.Node);
                    if (!LinearLayout.IsBaseline(own))
                        continue;
                    if (!baselines)
                    {
                        baselines = true;
                        EnsureBaselines(lines, count);
                        Array.Clear(_groups, 0, l); // The lines before have none.
                    }

                    _measures.Settle(child, i); // The line is read from its layout.
                    TextLine line = _lines[i] = LinearLayout.LineOf(child.Node, own);
                    group.Add(line, _measures.SizeOf(i).Height);
                }

                if (baselines)
                {
                    _groups[l] = group;
                    _lineThickness[l] = MathF.Max(_lineThickness[l], group.Height);
                }
            }
        }

        float longest = 0;
        float total = lines > 1 ? lineGap * (lines - 1) : 0;
        for (int l = 0; l < lines; l++)
        {
            longest = MathF.Max(longest, _lineLength[l]);
            total += _lineThickness[l];
        }

        float ownMain = fills ? maxMain : Clamp(longest, minMain, maxMain);
        float ownCross = Clamp(total, minCross, maxCross);

        float lineOffset = 0;
        for (int l = 0; l < lines; l++)
        {
            int first = _lineStart[l];
            int end = _lineStart[l + 1];
            int inLine = end - first;
            float leftover = MathF.Max(0, ownMain - _lineLength[l]);
            float position = 0;
            float between = gap;
            switch (_justify)
            {
                case Justify.Center:
                    position = leftover / 2;
                    break;
                case Justify.End:
                    position = leftover;
                    break;
                case Justify.SpaceBetween when inLine > 1:
                    between += leftover / (inLine - 1);
                    break;
            }

            // A line thicker than its baseline group centres the group as a whole.
            float groupTop = baselines && !_groups[l].IsEmpty ? _groups[l].OffsetIn(_lineThickness[l]) : 0;
            for (int i = first; i < end; i++)
            {
                LayoutChild child = children[i];
                Align alignment = Alignment(child.Node);
                if (alignment == Align.Stretch && _measures.Stretches(i, horizontal: !row, _lineThickness[l]))
                {
                    Constraints before = _measures.ConstraintsOf(i);
                    float across = _lineThickness[l];
                    _measures.Fit(child, i, row
                        ? new Constraints(before.MinWidth, before.MaxWidth, across, across)
                        : new Constraints(across, across, before.MinHeight, before.MaxHeight));
                }
                else
                {
                    _measures.Finish(child, i);
                }

                Size size = _measures.SizeOf(i);
                float main = row ? size.Width : size.Height;
                float cross = row ? size.Height : size.Width;
                float offset = lineOffset + (row && LinearLayout.IsBaseline(alignment)
                    ? groupTop + _groups[l].TopOf(_lines[i], cross)
                    : LinearLayout.AlignOffset(alignment, _lineThickness[l], cross));
                if (row)
                    child.Place(position, offset);
                else
                    child.Place(offset, position);
                position += main + between;
            }

            lineOffset += _lineThickness[l] + lineGap;
        }

        return row ? new Size(ownMain, ownCross) : new Size(ownCross, ownMain);
    }

    /// <summary>
    /// Gives a line's free space to its growing children and measures the line again; returns whether any child grows.
    /// </summary>
    private bool GrowLine(LayoutChildren children, int line, float gap, float maxMain, float maxCross, bool row)
    {
        int first = _lineStart[line];
        int end = _lineStart[line + 1];
        EnsureShares(end - first);
        int growing = 0;
        for (int i = first; i < end; i++)
        {
            Node node = children[i].Node;
            if (!CanGrow(node, i, row, out float room))
                continue;
            _weights[growing] = node.GrowFactor;
            _mins[growing] = 0;
            _maxs[growing++] = room;
        }

        if (growing == 0)
            return false;
        float free = MathF.Max(0, maxMain - _lineLength[line]);
        Distribution.Share(_weights.AsSpan(0, growing), _mins.AsSpan(0, growing), _maxs.AsSpan(0, growing), free, _shares, _frozen, children.Grid);

        float length = gap * (end - first - 1);
        float thickness = 0;
        int k = 0;
        for (int i = first; i < end; i++)
        {
            LayoutChild child = children[i];
            Size size = _measures.SizeOf(i);
            if (CanGrow(child.Node, i, row, out _) && _shares[k++] is > 0 and float share)
            {
                float extent = (row ? size.Width : size.Height) + share;
                size = _measures.Measure(
                    child, i, row ? new Constraints(extent, extent, 0, maxCross) : new Constraints(0, maxCross, extent, extent), isLast: !WillStretch(child.Node));
            }

            length += row ? size.Width : size.Height;
            thickness = MathF.Max(thickness, row ? size.Height : size.Width);
        }

        _lineLength[line] = length;
        _lineThickness[line] = thickness;
        return true;
    }

    /// <summary>Whether a child takes a share of its line's free space, and the most it can take.</summary>
    private bool CanGrow(Node node, int index, bool row, out float room)
    {
        room = 0;
        if (node.GrowFactor <= 0 || !float.IsNaN(row ? node.FixedWidth : node.FixedHeight))
            return false;
        Size size = _measures.SizeOf(index);
        room = (row ? node.MaximumWidth : node.MaximumHeight) - (row ? size.Width : size.Height);
        return room > 0;
    }

    /// <summary>Whether a child is to be measured again as thick as its line.</summary>
    private bool WillStretch(Node node) =>
        Alignment(node) == Align.Stretch && ChildMeasures.CanStretch(node, horizontal: _orientation == Orientation.Vertical);

    private Align Alignment(Node node) =>
        (_orientation == Orientation.Horizontal ? node.VerticalSelfAlignment : node.HorizontalSelfAlignment) ?? _alignItems;

    private void EnsureBaselines(int lines, int children)
    {
        if (_groups.Length < lines)
            _groups = new BaselineGroup[Math.Max(lines, _groups.Length * 2)];
        if (_lines.Length < children)
            _lines = new TextLine[Math.Max(children, _lines.Length * 2)];
    }

    private void EnsureLines(int count)
    {
        if (_lineStart.Length >= count)
            return;
        int size = Math.Max(count, _lineStart.Length * 2);
        _lineStart = new int[size];
        _lineLength = new float[size];
        _lineThickness = new float[size];
    }

    private void EnsureShares(int count)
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

    private static float Clamp(float value, float min, float max) => MathF.Min(MathF.Max(value, min), max);
}
