namespace Fuju;

/// <summary>
/// The layout properties most nodes leave at their defaults: size limits, aspect ratio, self
/// alignment, direction and grid placement. Hangs off <see cref="NodeExtras"/> and is allocated on
/// first use.
/// </summary>
internal sealed class LayoutExtras
{
    public float MinWidth;
    public float MaxWidth = float.PositiveInfinity;
    public float MinHeight;
    public float MaxHeight = float.PositiveInfinity;
    public float AspectRatio = float.NaN;
    public Align? AlignX;
    public Align? AlignY;
    public LayoutDirection Direction;
    public int Column = -1;
    public int Row = -1;
    public int ColumnSpan = 1;
    public int RowSpan = 1;
    public RelativePlacement? Relative;
    public AbsolutePlacement? Absolute;

    /// <summary>
    /// Narrows a parent's constraints to the node's own limits. The parent's constraints win: the
    /// limits are clamped into its range, so a tight constraint is never loosened.
    /// </summary>
    public Constraints Limit(in Constraints constraints)
    {
        float minW = Clamp(MinWidth, constraints.MinWidth, constraints.MaxWidth);
        float maxW = Clamp(MaxWidth, constraints.MinWidth, constraints.MaxWidth);
        float minH = Clamp(MinHeight, constraints.MinHeight, constraints.MaxHeight);
        float maxH = Clamp(MaxHeight, constraints.MinHeight, constraints.MaxHeight);
        return new Constraints(minW, MathF.Max(minW, maxW), minH, MathF.Max(minH, maxH));
    }

    /// <summary>
    /// The tight constraints that keep a width-to-height ratio within the given range: as wide as
    /// allowed, then as tall as the ratio says, then corrected to fit each limit in turn.
    /// </summary>
    /// <returns>The constraints unchanged if they are tight or unbounded on both axes.</returns>
    public static Constraints ApplyAspectRatio(in Constraints c, float ratio)
    {
        if (c.IsTight || !(ratio > 0) || (!c.HasBoundedWidth && !c.HasBoundedHeight))
            return c;

        float width;
        float height;
        if (c.HasBoundedWidth)
        {
            width = c.MaxWidth;
            height = width / ratio;
        }
        else
        {
            height = c.MaxHeight;
            width = height * ratio;
        }

        if (height > c.MaxHeight)
        {
            height = c.MaxHeight;
            width = height * ratio;
        }

        if (width < c.MinWidth)
        {
            width = c.MinWidth;
            height = width / ratio;
        }

        if (height < c.MinHeight)
        {
            height = c.MinHeight;
            width = height * ratio;
        }

        return Constraints.Tight(c.Constrain(new Size(width, height)));
    }

    private static float Clamp(float value, float min, float max) => MathF.Min(MathF.Max(value, min), max);
}

/// <summary>
/// Sibling and panel placement rules read by <see cref="RelativePanelLayout"/>, allocated on a child
/// only when a relative modifier or property is set.
/// </summary>
internal sealed class RelativePlacement
{
    public const byte AlignStart = 1 << 0;
    public const byte AlignEnd = 1 << 1;
    public const byte AlignTop = 1 << 2;
    public const byte AlignBottom = 1 << 3;
    public const byte AlignHCenter = 1 << 4;
    public const byte AlignVCenter = 1 << 5;

    public byte PanelFlags;
    public Node? StartOf;
    public Node? EndOf;
    public Node? Above;
    public Node? Below;
    public Node? AlignStartWith;
    public Node? AlignEndWith;
    public Node? AlignTopWith;
    public Node? AlignBottomWith;
    public Node? AlignHorizontalCenterWith;
    public Node? AlignVerticalCenterWith;
}

/// <summary>
/// Coordinate, edge-offset and z-order placement rules read by <see cref="AbsoluteLayout"/>, allocated on a
/// child only when an absolute placement modifier or property is set.
/// </summary>
internal sealed class AbsolutePlacement
{
    public float Start = float.NaN;
    public float End = float.NaN;
    public float Top = float.NaN;
    public float Bottom = float.NaN;
    public int ZIndex;
}
