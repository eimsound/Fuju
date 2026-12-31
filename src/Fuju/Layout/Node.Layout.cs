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
            _host?.OnSubtreeInheritedChanged(this, text: true); // An overlay shown from inside the subtree follows it.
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

    /// <summary>
    /// Places this node to the start of the given sibling in a <see cref="RelativePanelLayout"/> (to the left in
    /// left-to-right layout, to the right in right-to-left layout), separated by the panel's column spacing.
    /// </summary>
    public Node? RelativeStartOf
    {
        get => _extras?.Layout?.Relative?.StartOf;
        set
        {
            if (ReferenceEquals(value, RelativeStartOf))
                return;
            RelativeData.StartOf = value;
            InvalidatePlacement();
        }
    }

    /// <summary>
    /// Places this node to the end of the given sibling in a <see cref="RelativePanelLayout"/> (to the right in
    /// left-to-right layout, to the left in right-to-left layout), separated by the panel's column spacing.
    /// </summary>
    public Node? RelativeEndOf
    {
        get => _extras?.Layout?.Relative?.EndOf;
        set
        {
            if (ReferenceEquals(value, RelativeEndOf))
                return;
            RelativeData.EndOf = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Places this node above the given sibling in a <see cref="RelativePanelLayout"/>, separated by row spacing.</summary>
    public Node? RelativeAbove
    {
        get => _extras?.Layout?.Relative?.Above;
        set
        {
            if (ReferenceEquals(value, RelativeAbove))
                return;
            RelativeData.Above = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Places this node below the given sibling in a <see cref="RelativePanelLayout"/>, separated by row spacing.</summary>
    public Node? RelativeBelow
    {
        get => _extras?.Layout?.Relative?.Below;
        set
        {
            if (ReferenceEquals(value, RelativeBelow))
                return;
            RelativeData.Below = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's start edge with the given sibling's start edge in a <see cref="RelativePanelLayout"/>.</summary>
    public Node? RelativeAlignStartWith
    {
        get => _extras?.Layout?.Relative?.AlignStartWith;
        set
        {
            if (ReferenceEquals(value, RelativeAlignStartWith))
                return;
            RelativeData.AlignStartWith = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's end edge with the given sibling's end edge in a <see cref="RelativePanelLayout"/>.</summary>
    public Node? RelativeAlignEndWith
    {
        get => _extras?.Layout?.Relative?.AlignEndWith;
        set
        {
            if (ReferenceEquals(value, RelativeAlignEndWith))
                return;
            RelativeData.AlignEndWith = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's top edge with the given sibling's top edge in a <see cref="RelativePanelLayout"/>.</summary>
    public Node? RelativeAlignTopWith
    {
        get => _extras?.Layout?.Relative?.AlignTopWith;
        set
        {
            if (ReferenceEquals(value, RelativeAlignTopWith))
                return;
            RelativeData.AlignTopWith = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's bottom edge with the given sibling's bottom edge in a <see cref="RelativePanelLayout"/>.</summary>
    public Node? RelativeAlignBottomWith
    {
        get => _extras?.Layout?.Relative?.AlignBottomWith;
        set
        {
            if (ReferenceEquals(value, RelativeAlignBottomWith))
                return;
            RelativeData.AlignBottomWith = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's horizontal centre with the given sibling's horizontal centre in a <see cref="RelativePanelLayout"/>.</summary>
    public Node? RelativeAlignHorizontalCenterWith
    {
        get => _extras?.Layout?.Relative?.AlignHorizontalCenterWith;
        set
        {
            if (ReferenceEquals(value, RelativeAlignHorizontalCenterWith))
                return;
            RelativeData.AlignHorizontalCenterWith = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's vertical centre with the given sibling's vertical centre in a <see cref="RelativePanelLayout"/>.</summary>
    public Node? RelativeAlignVerticalCenterWith
    {
        get => _extras?.Layout?.Relative?.AlignVerticalCenterWith;
        set
        {
            if (ReferenceEquals(value, RelativeAlignVerticalCenterWith))
                return;
            RelativeData.AlignVerticalCenterWith = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Aligns this node's start edge with the panel's content start edge in a <see cref="RelativePanelLayout"/>.</summary>
    public bool RelativeAlignStartWithPanel
    {
        get => GetRelativeFlag(RelativePlacement.AlignStart);
        set => SetRelativeFlag(RelativePlacement.AlignStart, value);
    }

    /// <summary>Aligns this node's end edge with the panel's content end edge in a <see cref="RelativePanelLayout"/>.</summary>
    public bool RelativeAlignEndWithPanel
    {
        get => GetRelativeFlag(RelativePlacement.AlignEnd);
        set => SetRelativeFlag(RelativePlacement.AlignEnd, value);
    }

    /// <summary>Aligns this node's top edge with the panel's content top edge in a <see cref="RelativePanelLayout"/>.</summary>
    public bool RelativeAlignTopWithPanel
    {
        get => GetRelativeFlag(RelativePlacement.AlignTop);
        set => SetRelativeFlag(RelativePlacement.AlignTop, value);
    }

    /// <summary>Aligns this node's bottom edge with the panel's content bottom edge in a <see cref="RelativePanelLayout"/>.</summary>
    public bool RelativeAlignBottomWithPanel
    {
        get => GetRelativeFlag(RelativePlacement.AlignBottom);
        set => SetRelativeFlag(RelativePlacement.AlignBottom, value);
    }

    /// <summary>Centres this node horizontally inside the panel's content box in a <see cref="RelativePanelLayout"/>.</summary>
    public bool RelativeAlignHorizontalCenterWithPanel
    {
        get => GetRelativeFlag(RelativePlacement.AlignHCenter);
        set => SetRelativeFlag(RelativePlacement.AlignHCenter, value);
    }

    /// <summary>Centres this node vertically inside the panel's content box in a <see cref="RelativePanelLayout"/>.</summary>
    public bool RelativeAlignVerticalCenterWithPanel
    {
        get => GetRelativeFlag(RelativePlacement.AlignVCenter);
        set => SetRelativeFlag(RelativePlacement.AlignVCenter, value);
    }

    /// <summary>Distance from the start edge of an <see cref="AbsoluteLayout"/> (left in LTR, right in RTL), or <see cref="float.NaN"/> if unset.</summary>
    public float AbsoluteStart
    {
        get => _extras?.Layout?.Absolute?.Start ?? float.NaN;
        set
        {
            if (value.Equals(AbsoluteStart))
                return;
            AbsoluteData.Start = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Distance from the end edge of an <see cref="AbsoluteLayout"/> (right in LTR, left in RTL), or <see cref="float.NaN"/> if unset.</summary>
    public float AbsoluteEnd
    {
        get => _extras?.Layout?.Absolute?.End ?? float.NaN;
        set
        {
            if (value.Equals(AbsoluteEnd))
                return;
            AbsoluteData.End = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Distance from the top edge of an <see cref="AbsoluteLayout"/>, or <see cref="float.NaN"/> if unset.</summary>
    public float AbsoluteTop
    {
        get => _extras?.Layout?.Absolute?.Top ?? float.NaN;
        set
        {
            if (value.Equals(AbsoluteTop))
                return;
            AbsoluteData.Top = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Distance from the bottom edge of an <see cref="AbsoluteLayout"/>, or <see cref="float.NaN"/> if unset.</summary>
    public float AbsoluteBottom
    {
        get => _extras?.Layout?.Absolute?.Bottom ?? float.NaN;
        set
        {
            if (value.Equals(AbsoluteBottom))
                return;
            AbsoluteData.Bottom = value;
            InvalidatePlacement();
        }
    }

    /// <summary>Stacking order for painting and hit-testing within an <see cref="AbsoluteLayout"/>; higher values sit in front.</summary>
    public int AbsoluteZIndex
    {
        get => _extras?.Layout?.Absolute?.ZIndex ?? 0;
        set
        {
            if (value == AbsoluteZIndex)
                return;
            AbsoluteData.ZIndex = value;
            Parent?.InvalidatePaint();
        }
    }

    /// <summary>The padding as physical edges, in the direction of the last layout, rounded to device pixels as layout rounds it.</summary>
    protected internal Edges ResolvedPadding => LayoutGrid.Round((_extras?.Padding ?? default).Resolve(IsRightToLeft));

    /// <summary>
    /// The node's first line of text as of its last layout, from its top edge; <see cref="TextLine.None"/> when it shows
    /// no text. A text reports its own first line; another node reports that of its first visible child that has one,
    /// where the child is placed, so a button or a stack around a text forwards the text's line. A scrolling container
    /// reports none.
    /// </summary>
    /// <remarks>
    /// A container reads it during its own layout, after measuring the child, to align by it
    /// (<see cref="Align.Baseline"/>). Reading it makes the container depend on the line: a later change inside the
    /// node lays the container out again even where it cannot change the node's size (a font size inside a box of fixed
    /// size), which would otherwise stop at the node.
    /// </remarks>
    public TextLine FirstLine
    {
        get
        {
            _flags |= NodeFlags.FirstLineRead;
            SettleForLine();
            return GetFirstLine();
        }
    }

    /// <summary>
    /// Finds the node's first line of text as of its last layout, for <see cref="FirstLine"/>. The default returns the
    /// <see cref="FirstLine"/> of the first visible child that has one (looking through <c>Show</c> and <c>For</c>),
    /// moved by where the child is placed. A node that draws text itself, or that shows its children somewhere other
    /// than where they are placed, overrides it.
    /// </summary>
    /// <returns>The line, from the node's top edge, or <see cref="TextLine.None"/>.</returns>
    protected virtual TextLine GetFirstLine()
    {
        ReadOnlySpan<Node> children = Children;
        for (int i = 0; i < children.Length; i++)
        {
            Node child = children[i];
            if (!child.IsVisible)
                continue;
            TextLine line = child.FirstLine;
            if (!line.IsNone)
                return FromChild(child, line);
        }

        return TextLine.None;
    }

    /// <summary>
    /// The node's last line of text as of its last layout, from its top edge; <see cref="TextLine.None"/> when it shows no
    /// text. As <see cref="FirstLine"/>, from the other end: a text reports its own last line, another node that of its
    /// last visible child that has one. Read by a container that aligns by <see cref="Align.LastBaseline"/>, with the same
    /// effect on its layout.
    /// </summary>
    public TextLine LastLine
    {
        get
        {
            _flags |= NodeFlags.FirstLineRead;
            SettleForLine();
            return GetLastLine();
        }
    }

    /// <summary>
    /// Finds the node's last line of text as of its last layout, for <see cref="LastLine"/>. The default returns the
    /// <see cref="LastLine"/> of the last visible child that has one, moved by where the child is placed. A node that
    /// overrides <see cref="GetFirstLine"/> overrides it as well.
    /// </summary>
    /// <returns>The line, from the node's top edge, or <see cref="TextLine.None"/>.</returns>
    protected virtual TextLine GetLastLine()
    {
        ReadOnlySpan<Node> children = Children;
        for (int i = children.Length - 1; i >= 0; i--)
        {
            Node child = children[i];
            if (!child.IsVisible)
                continue;
            TextLine line = child.LastLine;
            if (!line.IsNone)
                return FromChild(child, line);
        }

        return TextLine.None;
    }

    /// <summary>A child's line seen from this node's top edge.</summary>
    private TextLine FromChild(Node child, TextLine line)
    {
        float scale = ScaleOfChild(child);
        if (scale != 1f)
            line = new TextLine(line.Baseline * scale, line.Middle * scale);
        return line.Offset(child.Position.Y);
    }

    internal RelativePlacement? RelativePlacementOrNull => _extras?.Layout?.Relative;

    internal AbsolutePlacement? AbsolutePlacementOrNull => _extras?.Layout?.Absolute;

    private LayoutExtras LayoutData => Extras.Layout ??= new LayoutExtras();

    private RelativePlacement RelativeData => LayoutData.Relative ??= new RelativePlacement();

    private AbsolutePlacement AbsoluteData => LayoutData.Absolute ??= new AbsolutePlacement();

    private bool GetRelativeFlag(byte bit) => ((_extras?.Layout?.Relative?.PanelFlags ?? 0) & bit) != 0;

    private void SetRelativeFlag(byte bit, bool value)
    {
        if (value == GetRelativeFlag(bit))
            return;
        RelativePlacement rel = RelativeData;
        if (value)
            rel.PanelFlags |= bit;
        else
            rel.PanelFlags &= (byte)~bit;
        InvalidatePlacement();
    }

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

        if (node.LiveOrigin is { } origin)
            return CurrentRightToLeft(origin);
        return node._host?.Direction == LayoutDirection.RightToLeft;
    }

    /// <summary>
    /// The direction a node resolves to now, from what it and its ancestors set, rather than as of its last layout: an
    /// overlay can be laid out before the page its origin is in, in the same frame.
    /// </summary>
    private static bool CurrentRightToLeft(Node node)
    {
        for (Node n = node; ; n = n._parent)
        {
            NodeExtras? extras = n._extras;
            switch (extras?.Layout?.Direction ?? LayoutDirection.Inherit)
            {
                case LayoutDirection.LeftToRight:
                    return false;
                case LayoutDirection.RightToLeft:
                    return true;
            }

            if (extras?.Locale?.Direction is { } direction)
                return direction == LayoutDirection.RightToLeft;
            if (n._parent is null)
                return n.LiveOrigin is { } origin ? CurrentRightToLeft(origin) : n._host?.Direction == LayoutDirection.RightToLeft;
        }
    }

    private static bool ResolveRightToLeft(NodeExtras? extras, bool inherited) =>
        (extras?.Layout?.Direction ?? LayoutDirection.Inherit) switch
        {
            LayoutDirection.LeftToRight => false,
            LayoutDirection.RightToLeft => true,
            _ => extras?.Locale?.Direction is { } direction ? direction == LayoutDirection.RightToLeft : inherited,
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
