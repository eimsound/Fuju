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
/// Each child is measured once, with at most the container's size along the axis and its maximum
/// across it. A line takes children while they and the gaps between them fit; a child too long for
/// any line gets a line of its own. With an unbounded axis everything is on one line.
/// </para>
/// <para>
/// Within each line, <see cref="Justification"/> distributes the line's free space along the axis
/// and each child is aligned across the line by its own alignment (<c>.AlignSelf</c>) or
/// <see cref="ItemAlignment"/>. The line is as thick as its thickest child; <see cref="Align.Stretch"/>
/// acts as <see cref="Align.Start"/>, because a line's thickness is known only after its children are
/// measured. Lines follow each other from the top (or, for a vertical flow, from the start edge),
/// <see cref="LineSpacing"/> apart. A horizontal flow starts at the start edge and is mirrored in
/// right-to-left layout. Growth factors are not used.
/// </para>
/// <para>
/// The container is as long as its longest line and as thick as its lines and the gaps between them,
/// within its constraints.
/// </para>
/// <para>
/// Invalidation: changing the orientation, gaps, alignment or justification lays the container out
/// again; a child's size limits or self alignment lay out the child and the container.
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
        int lines = 0;
        float length = 0;
        float thickness = 0;
        for (int i = 0; i < count; i++)
        {
            Size size = children[i].Measure(childConstraints);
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

        float longest = 0;
        float total = lines > 1 ? lineGap * (lines - 1) : 0;
        for (int l = 0; l < lines; l++)
        {
            longest = MathF.Max(longest, _lineLength[l]);
            total += _lineThickness[l];
        }

        float ownMain = Clamp(longest, minMain, maxMain);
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

            for (int i = first; i < end; i++)
            {
                LayoutChild child = children[i];
                Size size = child.Size;
                float main = row ? size.Width : size.Height;
                float cross = row ? size.Height : size.Width;
                Align alignment = (row ? child.Node.VerticalSelfAlignment : child.Node.HorizontalSelfAlignment) ?? _alignItems;
                float offset = lineOffset + LinearLayout.AlignOffset(alignment, _lineThickness[l], cross);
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

    private void EnsureLines(int count)
    {
        if (_lineStart.Length >= count)
            return;
        int size = Math.Max(count, _lineStart.Length * 2);
        _lineStart = new int[size];
        _lineLength = new float[size];
        _lineThickness = new float[size];
    }

    private static float Clamp(float value, float min, float max) => MathF.Min(MathF.Max(value, min), max);
}
