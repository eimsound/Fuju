namespace Fuju;

/// <summary>
/// A container that positions and sizes its children using constraints relative to sibling nodes and the panel's
/// own edges. Created with <c>UI.RelativePanel</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Precedence.</b> Along each axis, panel edge alignments (<c>.AlignStartWithPanel()</c>,
/// <c>.AlignEndWithPanel()</c>, <c>.AlignTopWithPanel()</c>, <c>.AlignBottomWithPanel()</c>) take precedence over
/// sibling edge alignments (<c>.AlignStartWith</c>, <c>.AlignEndWith</c>, <c>.AlignTopWith</c>,
/// <c>.AlignBottomWith</c>), which take precedence over sibling adjacency (<c>.EndOf</c>, <c>.StartOf</c>,
/// <c>.Below</c>, <c>.Above</c>), which take precedence over centring (<c>.AlignHorizontalCenterWithPanel()</c>,
/// <c>.AlignHorizontalCenterWith</c>, and their vertical counterparts).
/// </para>
/// <para>
/// <b>Sizing.</b> When both edges along an axis are constrained and the child has neither a fixed size along that
/// axis nor a non-stretch self alignment, it is stretched across the span; otherwise it keeps its measured size and
/// centres within the span (or aligns according to <c>.AlignSelf</c>). Adjacent siblings are separated by
/// <see cref="ColumnSpacing"/> and <see cref="RowSpacing"/>.
/// </para>
/// <para>
/// <b>Direction and cycles.</b> Horizontal constraints are flow-relative (<c>Start</c> and <c>End</c>) and mirror
/// automatically in right-to-left layout. Hidden or unmounted siblings are ignored. Circular sibling dependencies
/// throw <see cref="InvalidOperationException"/>.
/// </para>
/// </remarks>
public sealed class RelativePanelLayout : Layout
{
    private float _columnSpacing;
    private float _rowSpacing;

    private readonly Dictionary<Node, int> _indexByNode = [];
    private ResolvedItem[] _items = [];
    private int[] _inDegree = [];
    private int[] _head = [];
    private int[] _queue = [];
    private int[] _order = [];
    private int[] _edgeTo = [];
    private int[] _edgeNext = [];
    private EdgeExpr[] _placedStartX = [];
    private EdgeExpr[] _placedEndX = [];
    private EdgeExpr[] _placedStartY = [];
    private EdgeExpr[] _placedEndY = [];

    /// <summary>Creates an empty relative panel.</summary>
    public RelativePanelLayout()
    {
    }

    /// <summary>The horizontal space between adjacent siblings placed by <c>StartOf</c> or <c>EndOf</c>, in logical pixels.</summary>
    public float ColumnSpacing
    {
        get => _columnSpacing;
        set
        {
            if (value == _columnSpacing)
                return;
            _columnSpacing = value;
            InvalidateLayout();
        }
    }

    /// <summary>The vertical space between adjacent siblings placed by <c>Above</c> or <c>Below</c>, in logical pixels.</summary>
    public float RowSpacing
    {
        get => _rowSpacing;
        set
        {
            if (value == _rowSpacing)
                return;
            _rowSpacing = value;
            InvalidateLayout();
        }
    }

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        if (count == 0)
            return Size.Zero;

        EnsureCapacity(count);
        _indexByNode.Clear();
        for (int i = 0; i < count; i++)
            _indexByNode[children[i].Node] = i;

        Array.Fill(_head, -1, 0, count);
        int edgeCount = 0;
        Span<int> deps = stackalloc int[10];

        for (int i = 0; i < count; i++)
        {
            Node node = children[i].Node;
            RelativePlacement? rel = node.RelativePlacementOrNull;
            ref ResolvedItem item = ref _items[i];
            if (rel is null)
            {
                item = ResolvedItem.Empty;
                _inDegree[i] = 0;
                continue;
            }

            item.PanelFlags = rel.PanelFlags;
            item.StartOf = ResolveSibling(rel.StartOf, i);
            item.EndOf = ResolveSibling(rel.EndOf, i);
            item.Above = ResolveSibling(rel.Above, i);
            item.Below = ResolveSibling(rel.Below, i);
            item.AlignStartWith = ResolveSibling(rel.AlignStartWith, i);
            item.AlignEndWith = ResolveSibling(rel.AlignEndWith, i);
            item.AlignTopWith = ResolveSibling(rel.AlignTopWith, i);
            item.AlignBottomWith = ResolveSibling(rel.AlignBottomWith, i);
            item.AlignHCenterWith = ResolveSibling(rel.AlignHorizontalCenterWith, i);
            item.AlignVCenterWith = ResolveSibling(rel.AlignVerticalCenterWith, i);

            int depCount = 0;
            AddUniqueDep(item.StartOf, deps, ref depCount);
            AddUniqueDep(item.EndOf, deps, ref depCount);
            AddUniqueDep(item.Above, deps, ref depCount);
            AddUniqueDep(item.Below, deps, ref depCount);
            AddUniqueDep(item.AlignStartWith, deps, ref depCount);
            AddUniqueDep(item.AlignEndWith, deps, ref depCount);
            AddUniqueDep(item.AlignTopWith, deps, ref depCount);
            AddUniqueDep(item.AlignBottomWith, deps, ref depCount);
            AddUniqueDep(item.AlignHCenterWith, deps, ref depCount);
            AddUniqueDep(item.AlignVCenterWith, deps, ref depCount);

            _inDegree[i] = depCount;
            for (int d = 0; d < depCount; d++)
            {
                int dep = deps[d];
                _edgeTo[edgeCount] = i;
                _edgeNext[edgeCount] = _head[dep];
                _head[dep] = edgeCount++;
            }
        }

        int qHead = 0, qTail = 0, ordered = 0;
        for (int i = 0; i < count; i++)
        {
            if (_inDegree[i] == 0)
                _queue[qTail++] = i;
        }

        while (qHead < qTail)
        {
            int u = _queue[qHead++];
            _order[ordered++] = u;
            for (int e = _head[u]; e != -1; e = _edgeNext[e])
            {
                int v = _edgeTo[e];
                if (--_inDegree[v] == 0)
                    _queue[qTail++] = v;
            }
        }

        if (ordered < count)
            throw new InvalidOperationException("Circular dependency detected in RelativePanel.");

        float requiredW = 0f;
        float requiredH = 0f;
        bool wBounded = constraints.HasBoundedWidth;
        bool hBounded = constraints.HasBoundedHeight;

        for (int k = 0; k < count; k++)
        {
            int idx = _order[k];
            LayoutChild child = children[idx];
            Node node = child.Node;
            ref readonly ResolvedItem item = ref _items[idx];

            ResolveHorizontalInputs(in item, out EdgeExpr startX, out EdgeExpr endX, out EdgeExpr centerX);
            ResolveVerticalInputs(in item, out EdgeExpr startY, out EdgeExpr endY, out EdgeExpr centerY);

            AxisConstraints(
                in startX, in endX, wBounded, constraints.MaxWidth,
                float.IsNaN(node.FixedWidth), node.HorizontalSelfAlignment,
                out float minW, out float maxW);
            AxisConstraints(
                in startY, in endY, hBounded, constraints.MaxHeight,
                float.IsNaN(node.FixedHeight), node.VerticalSelfAlignment,
                out float minH, out float maxH);

            Size measured = child.Measure(new Constraints(minW, maxW, minH, maxH));

            ResolveAxis(
                in startX, in endX, in centerX, measured.Width,
                node.HorizontalSelfAlignment, !float.IsNaN(node.FixedWidth),
                out _placedStartX[idx], out _placedEndX[idx], ref requiredW);
            ResolveAxis(
                in startY, in endY, in centerY, measured.Height,
                node.VerticalSelfAlignment, !float.IsNaN(node.FixedHeight),
                out _placedStartY[idx], out _placedEndY[idx], ref requiredH);
        }

        Size own = constraints.Constrain(new Size(requiredW, requiredH));
        for (int i = 0; i < count; i++)
            children[i].Place(_placedStartX[i].Evaluate(own.Width), _placedStartY[i].Evaluate(own.Height));

        return own;
    }

    private int ResolveSibling(Node? sibling, int selfIndex)
    {
        if (sibling is null)
            return -1;
        if (_indexByNode.TryGetValue(sibling, out int index))
        {
            if (index == selfIndex)
                throw new InvalidOperationException("Circular dependency detected in RelativePanel.");
            return index;
        }

        return -1;
    }

    private static void AddUniqueDep(int dep, Span<int> deps, ref int count)
    {
        if (dep < 0)
            return;
        for (int i = 0; i < count; i++)
        {
            if (deps[i] == dep)
                return;
        }

        deps[count++] = dep;
    }

    private void ResolveHorizontalInputs(in ResolvedItem item, out EdgeExpr start, out EdgeExpr end, out EdgeExpr center)
    {
        byte flags = item.PanelFlags;
        start = default;
        if ((flags & RelativePlacement.AlignStart) != 0)
            start = new EdgeExpr(0f, 0f, true);
        else if (item.AlignStartWith >= 0)
            start = _placedStartX[item.AlignStartWith];
        else if (item.EndOf >= 0)
            start = _placedEndX[item.EndOf].Shift(_columnSpacing);

        end = default;
        if ((flags & RelativePlacement.AlignEnd) != 0)
            end = new EdgeExpr(0f, 1f, true);
        else if (item.AlignEndWith >= 0)
            end = _placedEndX[item.AlignEndWith];
        else if (item.StartOf >= 0)
            end = _placedStartX[item.StartOf].Shift(-_columnSpacing);

        center = default;
        if (!start.HasValue && !end.HasValue)
        {
            if ((flags & RelativePlacement.AlignHCenter) != 0)
                center = new EdgeExpr(0f, 0.5f, true);
            else if (item.AlignHCenterWith >= 0)
                center = EdgeExpr.Midpoint(_placedStartX[item.AlignHCenterWith], _placedEndX[item.AlignHCenterWith]);
        }
    }

    private void ResolveVerticalInputs(in ResolvedItem item, out EdgeExpr start, out EdgeExpr end, out EdgeExpr center)
    {
        byte flags = item.PanelFlags;
        start = default;
        if ((flags & RelativePlacement.AlignTop) != 0)
            start = new EdgeExpr(0f, 0f, true);
        else if (item.AlignTopWith >= 0)
            start = _placedStartY[item.AlignTopWith];
        else if (item.Below >= 0)
            start = _placedEndY[item.Below].Shift(_rowSpacing);

        end = default;
        if ((flags & RelativePlacement.AlignBottom) != 0)
            end = new EdgeExpr(0f, 1f, true);
        else if (item.AlignBottomWith >= 0)
            end = _placedEndY[item.AlignBottomWith];
        else if (item.Above >= 0)
            end = _placedStartY[item.Above].Shift(-_rowSpacing);

        center = default;
        if (!start.HasValue && !end.HasValue)
        {
            if ((flags & RelativePlacement.AlignVCenter) != 0)
                center = new EdgeExpr(0f, 0.5f, true);
            else if (item.AlignVCenterWith >= 0)
                center = EdgeExpr.Midpoint(_placedStartY[item.AlignVCenterWith], _placedEndY[item.AlignVCenterWith]);
        }
    }

    private static void AxisConstraints(
        in EdgeExpr start,
        in EdgeExpr end,
        bool bounded,
        float maxExtent,
        bool noFixedSize,
        Align? selfAlign,
        out float min,
        out float max)
    {
        if (start.HasValue && end.HasValue)
        {
            bool stretch = noFixedSize && (selfAlign ?? Align.Stretch) == Align.Stretch;
            float df = end.Factor - start.Factor;
            float dOff = end.Offset - start.Offset;
            if (df > 0f)
                max = bounded ? MathF.Max(0f, dOff + (df * maxExtent)) : float.PositiveInfinity;
            else
                max = MathF.Max(0f, dOff);

            min = stretch && float.IsFinite(max) ? max : 0f;
            return;
        }

        min = 0f;
        if (start.HasValue)
        {
            max = start.Factor == 0f
                ? (bounded ? MathF.Max(0f, maxExtent - start.Offset) : float.PositiveInfinity)
                : maxExtent;
        }
        else if (end.HasValue)
        {
            if (end.Factor == 0f)
                max = MathF.Max(0f, end.Offset);
            else if (end.Factor == 1f)
                max = bounded ? MathF.Max(0f, maxExtent + end.Offset) : float.PositiveInfinity;
            else
                max = maxExtent;
        }
        else
        {
            max = maxExtent;
        }
    }

    private static void ResolveAxis(
        in EdgeExpr start,
        in EdgeExpr end,
        in EdgeExpr center,
        float childSize,
        Align? selfAlign,
        bool hasFixedSize,
        out EdgeExpr placedStart,
        out EdgeExpr placedEnd,
        ref float required)
    {
        if (start.HasValue && end.HasValue)
        {
            float df = end.Factor - start.Factor;
            if (df > 0f)
            {
                float need = (childSize - (end.Offset - start.Offset)) / df;
                if (need > required)
                    required = need;
            }

            bool stretched = !hasFixedSize && (selfAlign ?? Align.Stretch) == Align.Stretch;
            if (stretched)
            {
                placedStart = start;
                placedEnd = end;
            }
            else
            {
                switch (selfAlign ?? Align.Center)
                {
                    case Align.Start:
                    case Align.Baseline: // A relative panel does not align by baselines.
                        placedStart = start;
                        placedEnd = start.Shift(childSize);
                        break;
                    case Align.End:
                    case Align.LastBaseline:
                        placedStart = end.Shift(-childSize);
                        placedEnd = end;
                        break;
                    default:
                        EdgeExpr mid = EdgeExpr.Midpoint(start, end);
                        placedStart = mid.Shift(-childSize * 0.5f);
                        placedEnd = mid.Shift(childSize * 0.5f);
                        break;
                }
            }
        }
        else if (start.HasValue)
        {
            placedStart = start;
            placedEnd = start.Shift(childSize);
        }
        else if (end.HasValue)
        {
            placedStart = end.Shift(-childSize);
            placedEnd = end;
        }
        else if (center.HasValue)
        {
            placedStart = center.Shift(-childSize * 0.5f);
            placedEnd = center.Shift(childSize * 0.5f);
        }
        else
        {
            placedStart = new EdgeExpr(0f, 0f, true);
            placedEnd = new EdgeExpr(childSize, 0f, true);
        }

        if (placedStart.Factor > 0f)
        {
            float need = -placedStart.Offset / placedStart.Factor;
            if (need > required)
                required = need;
        }

        if (placedEnd.Factor < 1f)
        {
            float need = placedEnd.Offset / (1f - placedEnd.Factor);
            if (need > required)
                required = need;
        }
    }

    private void EnsureCapacity(int count)
    {
        if (_items.Length < count)
        {
            int cap = Math.Max(count, _items.Length == 0 ? 8 : _items.Length * 2);
            _items = new ResolvedItem[cap];
            _inDegree = new int[cap];
            _head = new int[cap];
            _queue = new int[cap];
            _order = new int[cap];
            _placedStartX = new EdgeExpr[cap];
            _placedEndX = new EdgeExpr[cap];
            _placedStartY = new EdgeExpr[cap];
            _placedEndY = new EdgeExpr[cap];
        }

        int maxEdges = count * 10;
        if (_edgeTo.Length < maxEdges)
        {
            int edgeCap = Math.Max(maxEdges, _edgeTo.Length == 0 ? 32 : _edgeTo.Length * 2);
            _edgeTo = new int[edgeCap];
            _edgeNext = new int[edgeCap];
        }
    }

    private readonly struct EdgeExpr(float offset, float factor, bool hasValue)
    {
        public readonly float Offset = offset;
        public readonly float Factor = factor;
        public readonly bool HasValue = hasValue;

        public float Evaluate(float panelSize) => Offset + (Factor * panelSize);

        public EdgeExpr Shift(float delta) => new(Offset + delta, Factor, true);

        public static EdgeExpr Midpoint(in EdgeExpr a, in EdgeExpr b) =>
            new((a.Offset + b.Offset) * 0.5f, (a.Factor + b.Factor) * 0.5f, true);
    }

    private struct ResolvedItem
    {
        public static readonly ResolvedItem Empty = new()
        {
            StartOf = -1,
            EndOf = -1,
            Above = -1,
            Below = -1,
            AlignStartWith = -1,
            AlignEndWith = -1,
            AlignTopWith = -1,
            AlignBottomWith = -1,
            AlignHCenterWith = -1,
            AlignVCenterWith = -1,
        };

        public byte PanelFlags;
        public int StartOf;
        public int EndOf;
        public int Above;
        public int Below;
        public int AlignStartWith;
        public int AlignEndWith;
        public int AlignTopWith;
        public int AlignBottomWith;
        public int AlignHCenterWith;
        public int AlignVCenterWith;
    }
}
