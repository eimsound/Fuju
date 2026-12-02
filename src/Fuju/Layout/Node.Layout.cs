namespace Fuju;

// The layout properties a node carries for its parent's layout: direction, size limits, aspect
// ratio, self alignment and grid placement. Every one of them is set through a modifier
// (Modifiers.Layout.cs); the properties are the qualified nouns the modifiers write.
public abstract partial class Node
{
    /// <summary>
    /// The direction set on this node for itself and its subtree, or <see cref="LayoutDirection.Inherit"/>
    /// (the default) to follow the parent.
    /// </summary>
    /// <remarks>Changing it lays the node out again.</remarks>
    public LayoutDirection FlowDirection
    {
        get => _extras?.Layout?.Direction ?? LayoutDirection.Inherit;
        set
        {
            if (value == FlowDirection)
                return;
            LayoutData.Direction = value;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// The direction the node was laid out in, as of the last layout: its own
    /// <see cref="FlowDirection"/> if it sets one, else its parent's, else its window's.
    /// </summary>
    public LayoutDirection ResolvedDirection => IsRightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;

    /// <summary>The smallest width the node takes, within the parent's constraints. Zero by default.</summary>
    public float MinimumWidth
    {
        get => _extras?.Layout?.MinWidth ?? 0;
        set
        {
            if (value.Equals(MinimumWidth))
                return;
            LayoutData.MinWidth = value;
            InvalidatePlacement();
        }
    }

    /// <summary>The largest width the node takes, within the parent's constraints. Infinite by default.</summary>
    public float MaximumWidth
    {
        get => _extras?.Layout?.MaxWidth ?? float.PositiveInfinity;
        set
        {
            if (value.Equals(MaximumWidth))
                return;
            LayoutData.MaxWidth = value;
            InvalidatePlacement();
        }
    }

    /// <summary>The smallest height the node takes, within the parent's constraints. Zero by default.</summary>
    public float MinimumHeight
    {
        get => _extras?.Layout?.MinHeight ?? 0;
        set
        {
            if (value.Equals(MinimumHeight))
                return;
            LayoutData.MinHeight = value;
            InvalidatePlacement();
        }
    }

    /// <summary>The largest height the node takes, within the parent's constraints. Infinite by default.</summary>
    public float MaximumHeight
    {
        get => _extras?.Layout?.MaxHeight ?? float.PositiveInfinity;
        set
        {
            if (value.Equals(MaximumHeight))
                return;
            LayoutData.MaxHeight = value;
            InvalidatePlacement();
        }
    }

    /// <summary>
    /// The width-to-height ratio the node keeps, or <see cref="float.NaN"/> (the default) for none.
    /// </summary>
    /// <remarks>
    /// Applied after the size limits and fixed sizes: the node takes the largest width it may, and the
    /// height that ratio gives, corrected to fit each limit. It is ignored while both axes are
    /// unbounded and while the constraints are tight.
    /// </remarks>
    public float FixedAspectRatio
    {
        get => _extras?.Layout?.AspectRatio ?? float.NaN;
        set
        {
            if (value.Equals(FixedAspectRatio))
                return;
            LayoutData.AspectRatio = value;
            InvalidatePlacement();
        }
    }

    /// <summary>
    /// How the parent places the node horizontally, overriding the parent's item alignment, or
    /// <see langword="null"/> (the default) to follow it. Used by columns (across their axis),
    /// stacks, grids, wrapping containers and vertical lists.
    /// </summary>
    public Align? HorizontalSelfAlignment
    {
        get => _extras?.Layout?.AlignX;
        set
        {
            if (value == HorizontalSelfAlignment)
                return;
            LayoutData.AlignX = value;
            InvalidatePlacement();
        }
    }

    /// <summary>
    /// How the parent places the node vertically, overriding the parent's item alignment, or
    /// <see langword="null"/> (the default) to follow it. Used by rows (across their axis), stacks,
    /// grids, wrapping containers and horizontal lists.
    /// </summary>
    public Align? VerticalSelfAlignment
    {
        get => _extras?.Layout?.AlignY;
        set
        {
            if (value == VerticalSelfAlignment)
                return;
            LayoutData.AlignY = value;
            InvalidatePlacement();
        }
    }

    /// <summary>The grid column the node starts in, or -1 (the default) to be placed automatically.</summary>
    public int GridColumn
    {
        get => _extras?.Layout?.Column ?? -1;
        set
        {
            if (value == GridColumn)
                return;
            LayoutData.Column = value;
            InvalidatePlacement();
        }
    }

    /// <summary>The grid row the node starts in, or -1 (the default) to be placed automatically.</summary>
    public int GridRow
    {
        get => _extras?.Layout?.Row ?? -1;
        set
        {
            if (value == GridRow)
                return;
            LayoutData.Row = value;
            InvalidatePlacement();
        }
    }

    /// <summary>How many grid columns the node spans; one by default.</summary>
    public int GridColumnSpan
    {
        get => _extras?.Layout?.ColumnSpan ?? 1;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (value == GridColumnSpan)
                return;
            LayoutData.ColumnSpan = value;
            InvalidatePlacement();
        }
    }

    /// <summary>How many grid rows the node spans; one by default.</summary>
    public int GridRowSpan
    {
        get => _extras?.Layout?.RowSpan ?? 1;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            if (value == GridRowSpan)
                return;
            LayoutData.RowSpan = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Whether the last layout ran right to left.</summary>
    public bool IsRightToLeft => (_flags & NodeFlags.RightToLeft) != 0;

    /// <summary>The padding as physical edges, in the direction of the last layout.</summary>
    protected internal Edges ResolvedPadding => (_extras?.Padding ?? default).Resolve(IsRightToLeft);

    private LayoutExtras LayoutData => Extras.Layout ??= new LayoutExtras();

    /// <summary>
    /// The direction a subtree laid out on its own inherits: that of the nearest ancestor that is not a
    /// fragment, as of its last layout, else the window's.
    /// </summary>
    internal static bool InheritedRightToLeft(Node node)
    {
        for (Node? parent = node._parent; parent is not null; parent = parent._parent)
        {
            if (!parent.IsFragment)
                return parent.IsRightToLeft;
        }

        return node._host?.Direction == LayoutDirection.RightToLeft;
    }

    private static bool ResolveRightToLeft(NodeExtras? extras, bool inherited) =>
        (extras?.Layout?.Direction ?? LayoutDirection.Inherit) switch
        {
            LayoutDirection.LeftToRight => false,
            LayoutDirection.RightToLeft => true,
            _ => inherited,
        };

    /// <summary>
    /// The node's own constraints within its parent's: size limits, then fixed sizes, then the aspect
    /// ratio. The parent's constraints always win.
    /// </summary>
    private static Constraints ApplySizing(NodeExtras extras, Constraints constraints)
    {
        LayoutExtras? layout = extras.Layout;
        if (layout is not null)
            constraints = layout.Limit(constraints);
        if (!float.IsNaN(extras.Width))
            constraints = constraints.WithWidth(extras.Width);
        if (!float.IsNaN(extras.Height))
            constraints = constraints.WithHeight(extras.Height);
        if (layout is not null && layout.AspectRatio > 0)
            constraints = LayoutExtras.ApplyAspectRatio(constraints, layout.AspectRatio);
        return constraints;
    }
}
