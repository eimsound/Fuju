namespace Fuju;

/// <summary>A container that places its children one after another along an axis.</summary>
/// <remarks>
/// <para>
/// Children without a grow factor are measured first, unbounded along the axis. If the container's
/// own size along the axis is bounded, whatever space they and the gaps leave is then divided between
/// the growing children in proportion to their factors, and the container fills that axis. A growing
/// child's minimum and maximum along the axis (<c>.MinWidth</c>, <c>.MaxWidth</c>, a fixed
/// <c>.Width</c>, and the same for heights) are honoured: a child whose share would break a limit is
/// held at it and the rest is divided between the others. A child whose limits leave it one size along
/// the axis (a fixed <c>.Height</c> in a column, as a <c>Spacer().Height(1)</c> rule has) cannot grow
/// and is not a growing child: it does not make the container fill the axis. With an unbounded axis,
/// growing children are measured like the others.
/// </para>
/// <para>
/// Across the axis each child gets the container's maximum, and is forced to it when its alignment
/// (its own <c>.AlignSelf</c>, else the container's <c>.AlignItems</c>) is <see cref="Align.Stretch"/>
/// and the maximum is bounded. The container is as thick as its thickest child, or fills the cross
/// axis when its own alignment stretches.
/// </para>
/// <para>
/// Across a row, the children aligned by <see cref="Align.Baseline"/> form one group (<see cref="BaselineGroup"/>):
/// those with a first line of text (<see cref="Node.FirstLine"/>) have their baselines on one line, and one without (an
/// icon, a box) has its centre on the middle of the letters of the child with the tallest ones, or, with no text among
/// them, on the others' centres. The group is as tall as its largest extent above the shared baseline and below it;
/// such children are never stretched, and a text that wraps grows downwards while what is beside it stays with its
/// first line. <see cref="Align.LastBaseline"/> puts a child in the same group by its last line. A row as tall as the group has it at the top; a taller row (a fixed or minimum height, a tight height
/// from the parent, a taller child aligned otherwise) centres the group as a whole, every member moved alike, so
/// <see cref="Align.Baseline"/> serves wherever <see cref="Align.Center"/> would. Across a column,
/// <see cref="Align.Baseline"/> is <see cref="Align.Start"/>.
/// </para>
/// <para>
/// A row flows from the start edge: left to right, or right to left in mirrored layout. Placements
/// are made from the start edge and mirrored by <see cref="Layout"/>.
/// </para>
/// <para>
/// Invalidation: changing the gap, alignment or justification lays the container out again; a child's
/// grow factor, size limits or self alignment lay out the child and the container.
/// </para>
/// </remarks>
public abstract class LinearLayout : Layout
{
    private readonly bool _horizontal;
    private float _gap;
    private Align _alignItems;
    private Justify _justify;

    // Scratch for distributing free space between growing children; grows as needed and is reused.
    private float[] _weights = [];
    private float[] _mins = [];
    private float[] _maxs = [];
    private float[] _shares = [];
    private bool[] _frozen = [];

    // Scratch for the first lines of the children a row aligns by baseline; grows as needed and is reused.
    private TextLine[] _lines = [];

    private protected LinearLayout(bool horizontal)
    {
        _horizontal = horizontal;
    }

    /// <summary>The space between adjacent children, in logical pixels.</summary>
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

    /// <summary>How children are placed across the axis, unless they set their own alignment.</summary>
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

    /// <summary>How free space along the axis is distributed.</summary>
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

    /// <inheritdoc/>
    protected sealed override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        bool row = _horizontal;
        float minMain = row ? constraints.MinWidth : constraints.MinHeight;
        float maxMain = row ? constraints.MaxWidth : constraints.MaxHeight;
        float minCross = row ? constraints.MinHeight : constraints.MinWidth;
        float maxCross = row ? constraints.MaxHeight : constraints.MaxWidth;
        bool crossBounded = float.IsFinite(maxCross);
        bool canGrow = float.IsFinite(maxMain);

        int count = children.Count;
        PixelGrid grid = children.Grid;
        float gap = grid.Round(_gap);
        float used = count > 1 ? gap * (count - 1) : 0;
        int growing = 0;
        float cross = 0;

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            if (canGrow && Grows(child.Node, row))
            {
                growing++;
                continue;
            }

            float crossMin = crossBounded && CrossAlignment(child.Node) == Align.Stretch ? maxCross : 0;
            Size size = child.Measure(Make(row, 0, float.PositiveInfinity, crossMin, maxCross));
            used += row ? size.Width : size.Height;
            cross = MathF.Max(cross, row ? size.Height : size.Width);
        }

        if (growing > 0)
        {
            EnsureScratch(growing);
            int k = 0;
            for (int i = 0; i < count; i++)
            {
                Node node = children[i].Node;
                if (!Grows(node, row))
                    continue;
                _weights[k] = node.GrowFactor;
                MainLimits(node, row, out _mins[k], out _maxs[k]);
                k++;
            }

            float free = MathF.Max(0, maxMain - used);
            Distribution.Share(_weights.AsSpan(0, growing), _mins.AsSpan(0, growing), _maxs.AsSpan(0, growing), free, _shares, _frozen, grid);

            k = 0;
            for (int i = 0; i < count; i++)
            {
                LayoutChild child = children[i];
                if (!Grows(child.Node, row))
                    continue;
                float share = _shares[k++];
                float crossMin = crossBounded && CrossAlignment(child.Node) == Align.Stretch ? maxCross : 0;
                Size size = child.Measure(Make(row, share, share, crossMin, maxCross));
                used += row ? size.Width : size.Height;
                cross = MathF.Max(cross, row ? size.Height : size.Width);
            }
        }

        // Across a row, the children aligned by baseline form one group, as tall as they need.
        BaselineGroup group = new(grid);
        if (row)
        {
            for (int i = 0; i < count; i++)
            {
                LayoutChild child = children[i];
                Align own = CrossAlignment(child.Node);
                if (!IsBaseline(own))
                    continue;
                if (group.IsEmpty && _lines.Length < count)
                    _lines = new TextLine[Math.Max(count, _lines.Length * 2)];
                TextLine line = _lines[i] = LineOf(child.Node, own);
                group.Add(line, child.Size.Height);
            }

            cross = MathF.Max(cross, group.Height);
        }

        bool baselines = !group.IsEmpty;
        float main = growing > 0 ? maxMain : Clamp(used, minMain, maxMain);
        float crossSize = _alignItems == Align.Stretch && crossBounded ? maxCross : Clamp(cross, minCross, maxCross);

        // A row taller than the group (a fixed or minimum height, a taller child) centres the group as a whole.
        float groupTop = baselines ? group.OffsetIn(crossSize) : 0;
        float leftover = MathF.Max(0, main - used);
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
            case Justify.SpaceBetween when count > 1:
                between += leftover / (count - 1);
                break;
        }

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Size size = child.Size;
            float childMain = row ? size.Width : size.Height;
            float childCross = row ? size.Height : size.Width;
            Align alignment = CrossAlignment(child.Node);
            float offset = baselines && IsBaseline(alignment)
                ? groupTop + group.TopOf(_lines[i], childCross)
                : AlignOffset(alignment, crossSize, childCross);

            if (row)
                child.Place(position, offset);
            else
                child.Place(offset, position);
            position += childMain + between;
        }

        return row ? new Size(main, crossSize) : new Size(crossSize, main);
    }

    private Align CrossAlignment(Node node) =>
        (_horizontal ? node.VerticalSelfAlignment : node.HorizontalSelfAlignment) ?? _alignItems;

    /// <summary>Whether a child takes a share of the free space: it has a grow factor and its limits leave it a range.</summary>
    private static bool Grows(Node node, bool row)
    {
        if (node.GrowFactor <= 0)
            return false;
        MainLimits(node, row, out float min, out float max);
        return max > min;
    }

    /// <summary>A child's own limits along the axis: a fixed size, else its minimum and maximum.</summary>
    private static void MainLimits(Node node, bool row, out float min, out float max)
    {
        min = row ? node.MinimumWidth : node.MinimumHeight;
        max = MathF.Max(min, row ? node.MaximumWidth : node.MaximumHeight);
        float fixedSize = row ? node.FixedWidth : node.FixedHeight;
        if (!float.IsNaN(fixedSize))
            min = max = MathF.Min(MathF.Max(fixedSize, min), max);
    }

    private void EnsureScratch(int count)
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

    /// <summary>Whether children aligned this way join their line's <see cref="BaselineGroup"/>.</summary>
    internal static bool IsBaseline(Align alignment) => alignment is Align.Baseline or Align.LastBaseline;

    /// <summary>The line of text a child aligned by baseline is placed by: its first, or its last.</summary>
    internal static TextLine LineOf(Node child, Align alignment) => alignment == Align.LastBaseline ? child.LastLine : child.FirstLine;

    /// <summary>
    /// Where a child goes across an extent; <see cref="Align.Stretch"/> and <see cref="Align.Baseline"/> at the start,
    /// <see cref="Align.LastBaseline"/> at the end.
    /// </summary>
    internal static float AlignOffset(Align alignment, float available, float size) => alignment switch
    {
        Align.Center => (available - size) / 2,
        Align.End or Align.LastBaseline => available - size,
        _ => 0,
    };

    private static Constraints Make(bool row, float minMain, float maxMain, float minCross, float maxCross) =>
        row ? new Constraints(minMain, maxMain, minCross, maxCross) : new Constraints(minCross, maxCross, minMain, maxMain);

    private static float Clamp(float value, float min, float max) => MathF.Min(MathF.Max(value, min), max);
}

/// <summary>
/// A container that places its children from the start edge to the end edge: left to right, or
/// right to left in mirrored layout. Created with <c>UI.Row</c>.
/// </summary>
public sealed class RowLayout : LinearLayout
{
    /// <summary>Creates an empty row.</summary>
    public RowLayout()
        : base(horizontal: true)
    {
    }

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);
}

/// <summary>A container that places its children from top to bottom. Created with <c>UI.Column</c>.</summary>
public sealed class ColumnLayout : LinearLayout
{
    /// <summary>Creates an empty column.</summary>
    public ColumnLayout()
        : base(horizontal: false)
    {
    }

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);
}

/// <summary>
/// A container that places its children on top of each other, later ones in front. Created with
/// <c>UI.Stack</c>.
/// </summary>
/// <remarks>
/// Each child is measured with the container's maximum size, and forced to it on each bounded axis
/// where its alignment is <see cref="Align.Stretch"/>. A child's alignment on each axis is its own
/// (<c>.AlignSelf</c>), else <see cref="ItemAlignment"/>. The container is as large as its largest
/// child. <see cref="Align.Start"/> is the start edge horizontally (left, or right in mirrored layout).
/// </remarks>
public sealed class StackLayout : Layout
{
    private Align _alignItems;

    /// <summary>Creates an empty stack.</summary>
    public StackLayout()
    {
    }

    /// <summary>How children are placed, on both axes, unless they set their own alignment.</summary>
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

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = 0;
        float height = 0;
        int count = children.Count;
        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            bool stretchX = (node.HorizontalSelfAlignment ?? _alignItems) == Align.Stretch;
            bool stretchY = (node.VerticalSelfAlignment ?? _alignItems) == Align.Stretch;
            Size size = child.Measure(new Constraints(
                stretchX ? (constraints.HasBoundedWidth ? constraints.MaxWidth : constraints.MinWidth) : 0,
                constraints.MaxWidth,
                stretchY ? (constraints.HasBoundedHeight ? constraints.MaxHeight : constraints.MinHeight) : 0,
                constraints.MaxHeight));
            width = MathF.Max(width, size.Width);
            height = MathF.Max(height, size.Height);
        }

        Size own = constraints.Constrain(new Size(width, height));
        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            Size size = child.Size;
            child.Place(
                LinearLayout.AlignOffset(node.HorizontalSelfAlignment ?? _alignItems, own.Width, size.Width),
                LinearLayout.AlignOffset(node.VerticalSelfAlignment ?? _alignItems, own.Height, size.Height));
        }

        return own;
    }
}
