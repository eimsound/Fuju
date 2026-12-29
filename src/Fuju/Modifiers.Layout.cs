namespace Fuju;

// Layout modifiers: space, size, alignment, direction and the per-container ones. Horizontal terms are
// direction-relative throughout: start and end, never left and right (see LayoutDirection).
public static partial class Modifiers
{
    // ---- Space ----

    /// <summary>Sets the same padding on every side.</summary>
    [Modifier]
    public static T Padding<T>(this T node, float all)
        where T : Node
    {
        node.ContentPadding = new Insets(all);
        return node;
    }

    /// <summary>Sets horizontal (start and end) and vertical (top and bottom) padding.</summary>
    public static T Padding<T>(this T node, float horizontal, float vertical)
        where T : Node
    {
        node.ContentPadding = new Insets(horizontal, vertical);
        return node;
    }

    /// <summary>
    /// Sets the padding on each side, in direction-relative terms: <paramref name="start"/> is on the
    /// left in left-to-right layout and on the right in right-to-left layout. Write it with named
    /// arguments: <c>.Padding(start: 12, end: 4)</c>.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="start">The padding at the start edge.</param>
    /// <param name="top">The padding at the top.</param>
    /// <param name="end">The padding at the end edge.</param>
    /// <param name="bottom">The padding at the bottom.</param>
    public static T Padding<T>(this T node, float start = 0, float top = 0, float end = 0, float bottom = 0)
        where T : Node
    {
        node.ContentPadding = new Insets(start, top, end, bottom);
        return node;
    }

    /// <summary>Sets the padding on each side from direction-relative insets.</summary>
    [Modifier]
    public static T Padding<T>(this T node, Insets padding)
        where T : Node
    {
        node.ContentPadding = padding;
        return node;
    }

    /// <summary>Sets the space between a row's or column's children.</summary>
    [Modifier]
    public static T Gap<T>(this T node, float gap)
        where T : LinearLayout
    {
        node.Spacing = gap;
        return node;
    }

    // ---- Size ----

    /// <summary>Fixes the width, within the parent's constraints. <see cref="float.NaN"/> sizes to the content.</summary>
    [Modifier]
    public static T Width<T>(this T node, float width)
        where T : Node
    {
        node.FixedWidth = width;
        return node;
    }

    /// <summary>Fixes the height, within the parent's constraints. <see cref="float.NaN"/> sizes to the content.</summary>
    [Modifier]
    public static T Height<T>(this T node, float height)
        where T : Node
    {
        node.FixedHeight = height;
        return node;
    }

    /// <summary>
    /// Sets the smallest width the node takes. The parent's constraints win over it; it wins over a
    /// fixed width.
    /// </summary>
    [Modifier]
    public static T MinWidth<T>(this T node, float width)
        where T : Node
    {
        node.MinimumWidth = width;
        return node;
    }

    /// <summary>
    /// Sets the largest width the node takes. The parent's constraints win over it; it wins over a
    /// fixed width. <see cref="float.PositiveInfinity"/> removes the limit.
    /// </summary>
    [Modifier]
    public static T MaxWidth<T>(this T node, float width)
        where T : Node
    {
        node.MaximumWidth = width;
        return node;
    }

    /// <summary>
    /// Sets the smallest height the node takes. The parent's constraints win over it; it wins over a
    /// fixed height.
    /// </summary>
    [Modifier]
    public static T MinHeight<T>(this T node, float height)
        where T : Node
    {
        node.MinimumHeight = height;
        return node;
    }

    /// <summary>
    /// Sets the largest height the node takes. The parent's constraints win over it; it wins over a
    /// fixed height. <see cref="float.PositiveInfinity"/> removes the limit.
    /// </summary>
    [Modifier]
    public static T MaxHeight<T>(this T node, float height)
        where T : Node
    {
        node.MaximumHeight = height;
        return node;
    }

    /// <summary>
    /// Keeps the node's width-to-height ratio: it takes the largest width it may and the height the
    /// ratio gives, corrected to fit its limits. Ignored where neither axis is bounded.
    /// <see cref="float.NaN"/> removes the ratio.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="ratio">Width divided by height, such as <c>16f / 9</c>.</param>
    [Modifier]
    public static T AspectRatio<T>(this T node, float ratio)
        where T : Node
    {
        node.FixedAspectRatio = ratio;
        return node;
    }

    /// <summary>
    /// Makes the node take a share of its row's or column's free space, within its own minimum and
    /// maximum along that axis.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="factor">Its share relative to its siblings' factors.</param>
    [Modifier]
    public static T Grow<T>(this T node, float factor = 1)
        where T : Node
    {
        node.GrowFactor = factor;
        return node;
    }

    // ---- Alignment ----

    /// <summary>
    /// Sets how a row's or column's children are placed across its axis. <see cref="Align.Baseline"/> lines a row's
    /// children up by their first line of text.
    /// </summary>
    [Modifier]
    public static T AlignItems<T>(this T node, Align alignment)
        where T : LinearLayout
    {
        node.ItemAlignment = alignment;
        return node;
    }

    /// <summary>Sets how a stack's children are placed, on both axes.</summary>
    [Modifier]
    public static StackLayout AlignItems(this StackLayout node, Align alignment)
    {
        node.ItemAlignment = alignment;
        return node;
    }

    /// <summary>Sets how a row or column distributes free space along its axis.</summary>
    [Modifier]
    public static T Justify<T>(this T node, Justify justification)
        where T : LinearLayout
    {
        node.Justification = justification;
        return node;
    }

    /// <summary>
    /// Overrides how the parent places this node: across the axis of a row, column or list, on both
    /// axes in a stack or grid cell, and across the line in a wrapping container.
    /// </summary>
    [Modifier]
    public static T AlignSelf<T>(this T node, Align alignment)
        where T : Node
    {
        node.HorizontalSelfAlignment = alignment;
        node.VerticalSelfAlignment = alignment;
        return node;
    }

    /// <summary>
    /// Overrides how the parent places this node, per axis. A row reads only the vertical alignment and
    /// a column only the horizontal one; stacks and grid cells read both.
    /// </summary>
    public static T AlignSelf<T>(this T node, Align horizontal, Align vertical)
        where T : Node
    {
        node.HorizontalSelfAlignment = horizontal;
        node.VerticalSelfAlignment = vertical;
        return node;
    }

    // ---- Direction ----

    /// <summary>
    /// Sets the layout direction of the node and its subtree. <see cref="LayoutDirection.RightToLeft"/>
    /// mirrors the layout: rows flow from the right, start padding is on the right, start alignment is
    /// the right edge. <see cref="LayoutDirection.Inherit"/> follows the parent again.
    /// </summary>
    [Modifier]
    public static T Direction<T>(this T node, LayoutDirection direction)
        where T : Node
    {
        node.FlowDirection = direction;
        return node;
    }

    // ---- Grid ----

    /// <summary>Sets the same space between a grid's columns and between its rows.</summary>
    [Modifier]
    public static GridLayout Gap(this GridLayout node, float gap)
    {
        node.ColumnSpacing = gap;
        node.RowSpacing = gap;
        return node;
    }

    /// <summary>Sets the space between a grid's columns and between its rows.</summary>
    public static GridLayout Gap(this GridLayout node, float columns, float rows)
    {
        node.ColumnSpacing = columns;
        node.RowSpacing = rows;
        return node;
    }

    /// <summary>Sets the space between a grid's columns.</summary>
    [Modifier]
    public static GridLayout ColumnGap(this GridLayout node, float gap)
    {
        node.ColumnSpacing = gap;
        return node;
    }

    /// <summary>Sets the space between a grid's rows.</summary>
    [Modifier]
    public static GridLayout RowGap(this GridLayout node, float gap)
    {
        node.RowSpacing = gap;
        return node;
    }

    /// <summary>Sets how a grid's children are placed in their cells, on both axes. The default stretches.</summary>
    [Modifier]
    public static GridLayout AlignItems(this GridLayout node, Align alignment)
    {
        node.HorizontalItemAlignment = alignment;
        node.VerticalItemAlignment = alignment;
        return node;
    }

    /// <summary>
    /// Sets how a grid's children are placed in their cells, per axis. Vertically, <see cref="Align.Baseline"/> lines up
    /// the children of each row by their first line of text.
    /// </summary>
    public static GridLayout AlignItems(this GridLayout node, Align horizontal, Align vertical)
    {
        node.HorizontalItemAlignment = horizontal;
        node.VerticalItemAlignment = vertical;
        return node;
    }

    // ---- Wrap ----

    /// <summary>Sets the same space between a wrapping container's children and between its lines.</summary>
    [Modifier]
    public static WrapLayout Gap(this WrapLayout node, float gap)
    {
        node.Spacing = gap;
        node.LineSpacing = gap;
        return node;
    }

    /// <summary>Sets the space between a wrapping container's children in a line and between its lines.</summary>
    public static WrapLayout Gap(this WrapLayout node, float items, float lines)
    {
        node.Spacing = items;
        node.LineSpacing = lines;
        return node;
    }

    /// <summary>Sets the space between a wrapping container's lines.</summary>
    [Modifier]
    public static WrapLayout LineGap(this WrapLayout node, float gap)
    {
        node.LineSpacing = gap;
        return node;
    }

    /// <summary>
    /// Sets how a wrapping container's children are placed across their line. In a horizontal flow,
    /// <see cref="Align.Baseline"/> lines up the children of each line by their first line of text.
    /// </summary>
    [Modifier]
    public static WrapLayout AlignItems(this WrapLayout node, Align alignment)
    {
        node.ItemAlignment = alignment;
        return node;
    }

    /// <summary>Sets how each line of a wrapping container distributes its free space.</summary>
    [Modifier]
    public static WrapLayout Justify(this WrapLayout node, Justify justification)
    {
        node.Justification = justification;
        return node;
    }

    /// <summary>Sets the axis a wrapping container flows along; lines follow each other across it.</summary>
    [Modifier]
    public static WrapLayout Orientation(this WrapLayout node, Orientation orientation)
    {
        node.FlowOrientation = orientation;
        return node;
    }

    // ---- Scrolling ----

    /// <summary>Shows or hides a scrolling container's scroll bars. They are shown by default while the content overflows.</summary>
    [Modifier]
    public static T ScrollBars<T>(this T node, bool visible)
        where T : Scroller
    {
        node.ShowsScrollBars = visible;
        return node;
    }

    /// <summary>
    /// Lets a finger's or pen's pan, and its fling, go on in the scrolling container around this one when it reaches
    /// this one's edge, in the same move. Off by default. See <see cref="Scroller.ChainsPan"/>.
    /// </summary>
    [Modifier]
    public static T ChainPan<T>(this T node, bool chain = true)
        where T : Scroller
    {
        node.ChainsPan = chain;
        return node;
    }

    /// <summary>
    /// Lets the user scroll a scrolling container, or leaves it to the program: off, the wheel, the trackpad, a finger's
    /// pan, the keys and assistive technologies pass it by to the container around it, its scroll bars are hidden, and
    /// only code and focus move it. On by default. See <see cref="Scroller.IsUserScrollEnabled"/>.
    /// </summary>
    [Modifier]
    public static T UserScrollEnabled<T>(this T node, bool enabled)
        where T : Scroller
    {
        node.IsUserScrollEnabled = enabled;
        return node;
    }

    // ---- Lazy list ----

    /// <summary>Sets the space between a list's items.</summary>
    [Modifier]
    public static ListNode<T, TKey> Gap<T, TKey>(this ListNode<T, TKey> node, float gap)
        where TKey : notnull
    {
        node.Spacing = gap;
        return node;
    }

    /// <summary>Sets how a list's items are placed across its axis. The default stretches them.</summary>
    [Modifier]
    public static ListNode<T, TKey> AlignItems<T, TKey>(this ListNode<T, TKey> node, Align alignment)
        where TKey : notnull
    {
        node.ItemAlignment = alignment;
        return node;
    }

    /// <summary>Sets how far beyond each end of a list's viewport items are created, in logical pixels.</summary>
    [Modifier]
    public static ListNode<T, TKey> Overscan<T, TKey>(this ListNode<T, TKey> node, float extent)
        where TKey : notnull
    {
        node.OverscanExtent = extent;
        return node;
    }

    /// <summary>
    /// Has a list scrolled to its very top keep the items in view where they are when items are inserted before the
    /// first, instead of staying at its top and showing them: for a list that loads earlier items as its top is reached.
    /// </summary>
    [Modifier]
    public static ListNode<T, TKey> KeepItemsInViewAtStart<T, TKey>(this ListNode<T, TKey> node, bool keep = true)
        where TKey : notnull
    {
        node.KeepsItemsInViewAtStart = keep;
        return node;
    }

    /// <summary>
    /// Sets the extent a list assumes for items it has not measured until it has measured any; after
    /// that it uses their average.
    /// </summary>
    [Modifier]
    public static ListNode<T, TKey> EstimatedItemSize<T, TKey>(this ListNode<T, TKey> node, float extent)
        where TKey : notnull
    {
        node.EstimatedItemExtent = extent;
        return node;
    }

    /// <summary>
    /// Gives every item of a list the same extent along its axis (their height, in a vertical list): the list then
    /// measures each item at exactly that extent and computes positions instead of summing measured ones, so very long
    /// lists scroll and jump exactly. <see cref="float.NaN"/> lets items size themselves again.
    /// </summary>
    [Modifier]
    public static T ItemExtent<T>(this T node, float extent)
        where T : ListNode
    {
        node.FixedItemExtent = extent;
        return node;
    }

    /// <summary>
    /// Makes a list scroll across its axis too, over content <paramref name="extent"/> logical pixels wide (high, for a
    /// horizontal list); <see cref="float.NaN"/> stops it. See <see cref="ListNode.ContentCrossExtent"/>.
    /// </summary>
    [Modifier]
    public static T ScrollsAcross<T>(this T node, float extent)
        where T : ListNode
    {
        node.ContentCrossExtent = extent;
        return node;
    }

    /// <summary>
    /// Has the items in view slide to their new places when items are inserted, removed or put in another order, and the
    /// new ones fade in; <see langword="null"/> has them there at once. See <see cref="ListNode.MoveMotion"/>.
    /// </summary>
    [Modifier]
    public static T ItemMotion<T>(this T node, Animation.Motion? motion)
        where T : ListNode
    {
        node.MoveMotion = motion;
        return node;
    }

    /// <summary>
    /// Pins the active section header (an item for which <paramref name="isHeader"/> returns
    /// <see langword="true"/>) at the start edge of the list's viewport while scrolling through its
    /// section, clipping scrolled items below it and pushing it out smoothly as the next header arrives.
    /// Pass <see langword="null"/> to turn sticky headers off.
    /// </summary>
    /// <param name="node">The list.</param>
    /// <param name="isHeader">Identifies items that act as section headers; <see langword="null"/> disables sticky headers.</param>
    public static ListNode<T, TKey> StickyHeaders<T, TKey>(this ListNode<T, TKey> node, Func<T, bool>? isHeader)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(node);
        node.SetStickyHeaders(isHeader);
        return node;
    }

    // ---- Grid placement ----

    /// <summary>
    /// Places the node in a grid cell. Columns and rows count from zero; columns count from the start
    /// edge. A node without a cell is placed in the next free cell, row by row.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="column">The column it starts in.</param>
    /// <param name="row">The row it starts in.</param>
    public static T Cell<T>(this T node, int column, int row)
        where T : Node
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        node.GridColumn = column;
        node.GridRow = row;
        return node;
    }

    /// <summary>Makes the node span several grid columns or rows from its cell.</summary>
    /// <param name="node">The node.</param>
    /// <param name="columns">The number of columns it covers; at least one.</param>
    /// <param name="rows">The number of rows it covers; at least one.</param>
    public static T Span<T>(this T node, int columns = 1, int rows = 1)
        where T : Node
    {
        node.GridColumnSpan = columns;
        node.GridRowSpan = rows;
        return node;
    }

    // ---- Viewbox ----

    /// <summary>
    /// Sets how a viewbox scales its child to the available space (<see cref="Fuju.Stretch.Uniform"/> by default;
    /// <see cref="Fuju.Stretch.Fill"/> is not supported).
    /// </summary>
    [Modifier]
    public static ViewboxNode Stretch(this ViewboxNode node, Stretch stretch)
    {
        node.StretchMode = stretch;
        return node;
    }

    /// <summary>Sets whether a viewbox may scale up, down, or both (<see cref="Fuju.StretchDirection.Both"/> by default).</summary>
    [Modifier]
    public static ViewboxNode StretchDirection(this ViewboxNode node, StretchDirection direction)
    {
        node.StretchDirectionMode = direction;
        return node;
    }

    /// <summary>Sets how a viewbox places its scaled child inside its content box, on both axes.</summary>
    [Modifier]
    public static ViewboxNode AlignItems(this ViewboxNode node, Align alignment)
    {
        node.HorizontalContentAlignment = alignment;
        node.VerticalContentAlignment = alignment;
        return node;
    }

    /// <summary>Sets how a viewbox places its scaled child inside its content box, per axis.</summary>
    public static ViewboxNode AlignItems(this ViewboxNode node, Align horizontal, Align vertical)
    {
        node.HorizontalContentAlignment = horizontal;
        node.VerticalContentAlignment = vertical;
        return node;
    }

    // ---- RelativePanel ----

    /// <summary>Sets the same space between siblings placed by relative adjacency horizontally and vertically.</summary>
    [Modifier]
    public static RelativePanelLayout Gap(this RelativePanelLayout node, float gap)
    {
        node.ColumnSpacing = gap;
        node.RowSpacing = gap;
        return node;
    }

    /// <summary>Sets the horizontal and vertical space between siblings placed by relative adjacency.</summary>
    public static RelativePanelLayout Gap(this RelativePanelLayout node, float columns, float rows)
    {
        node.ColumnSpacing = columns;
        node.RowSpacing = rows;
        return node;
    }

    /// <summary>Sets the horizontal space between siblings placed by <c>StartOf</c> or <c>EndOf</c>.</summary>
    [Modifier]
    public static RelativePanelLayout ColumnGap(this RelativePanelLayout node, float gap)
    {
        node.ColumnSpacing = gap;
        return node;
    }

    /// <summary>Sets the vertical space between siblings placed by <c>Above</c> or <c>Below</c>.</summary>
    [Modifier]
    public static RelativePanelLayout RowGap(this RelativePanelLayout node, float gap)
    {
        node.RowSpacing = gap;
        return node;
    }

    /// <summary>Places this node to the start of <paramref name="sibling"/> in a <see cref="RelativePanelLayout"/>.</summary>
    public static T StartOf<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeStartOf = sibling;
        return node;
    }

    /// <summary>Places this node to the end of <paramref name="sibling"/> in a <see cref="RelativePanelLayout"/>.</summary>
    public static T EndOf<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeEndOf = sibling;
        return node;
    }

    /// <summary>Places this node above <paramref name="sibling"/> in a <see cref="RelativePanelLayout"/>.</summary>
    public static T Above<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAbove = sibling;
        return node;
    }

    /// <summary>Places this node below <paramref name="sibling"/> in a <see cref="RelativePanelLayout"/>.</summary>
    public static T Below<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeBelow = sibling;
        return node;
    }

    /// <summary>Aligns this node's start edge with <paramref name="sibling"/>'s start edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignStartWith<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAlignStartWith = sibling;
        return node;
    }

    /// <summary>Aligns this node's end edge with <paramref name="sibling"/>'s end edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignEndWith<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAlignEndWith = sibling;
        return node;
    }

    /// <summary>Aligns this node's top edge with <paramref name="sibling"/>'s top edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignTopWith<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAlignTopWith = sibling;
        return node;
    }

    /// <summary>Aligns this node's bottom edge with <paramref name="sibling"/>'s bottom edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignBottomWith<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAlignBottomWith = sibling;
        return node;
    }

    /// <summary>Aligns this node's horizontal centre with <paramref name="sibling"/>'s horizontal centre in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignHorizontalCenterWith<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAlignHorizontalCenterWith = sibling;
        return node;
    }

    /// <summary>Aligns this node's vertical centre with <paramref name="sibling"/>'s vertical centre in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignVerticalCenterWith<T>(this T node, Node? sibling)
        where T : Node
    {
        node.RelativeAlignVerticalCenterWith = sibling;
        return node;
    }

    /// <summary>Aligns this node's start edge with the panel's content start edge in a <see cref="RelativePanelLayout"/>.</summary>
    [Modifier]
    public static T AlignStartWithPanel<T>(this T node, bool align)
        where T : Node
    {
        node.RelativeAlignStartWithPanel = align;
        return node;
    }

    /// <summary>Aligns this node's start edge with the panel's content start edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignStartWithPanel<T>(this T node)
        where T : Node => node.AlignStartWithPanel(true);

    /// <summary>Aligns this node's end edge with the panel's content end edge in a <see cref="RelativePanelLayout"/>.</summary>
    [Modifier]
    public static T AlignEndWithPanel<T>(this T node, bool align)
        where T : Node
    {
        node.RelativeAlignEndWithPanel = align;
        return node;
    }

    /// <summary>Aligns this node's end edge with the panel's content end edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignEndWithPanel<T>(this T node)
        where T : Node => node.AlignEndWithPanel(true);

    /// <summary>Aligns this node's top edge with the panel's content top edge in a <see cref="RelativePanelLayout"/>.</summary>
    [Modifier]
    public static T AlignTopWithPanel<T>(this T node, bool align)
        where T : Node
    {
        node.RelativeAlignTopWithPanel = align;
        return node;
    }

    /// <summary>Aligns this node's top edge with the panel's content top edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignTopWithPanel<T>(this T node)
        where T : Node => node.AlignTopWithPanel(true);

    /// <summary>Aligns this node's bottom edge with the panel's content bottom edge in a <see cref="RelativePanelLayout"/>.</summary>
    [Modifier]
    public static T AlignBottomWithPanel<T>(this T node, bool align)
        where T : Node
    {
        node.RelativeAlignBottomWithPanel = align;
        return node;
    }

    /// <summary>Aligns this node's bottom edge with the panel's content bottom edge in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignBottomWithPanel<T>(this T node)
        where T : Node => node.AlignBottomWithPanel(true);

    /// <summary>Centres this node horizontally inside the panel's content box in a <see cref="RelativePanelLayout"/>.</summary>
    [Modifier]
    public static T AlignHorizontalCenterWithPanel<T>(this T node, bool align)
        where T : Node
    {
        node.RelativeAlignHorizontalCenterWithPanel = align;
        return node;
    }

    /// <summary>Centres this node horizontally inside the panel's content box in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignHorizontalCenterWithPanel<T>(this T node)
        where T : Node => node.AlignHorizontalCenterWithPanel(true);

    /// <summary>Centres this node vertically inside the panel's content box in a <see cref="RelativePanelLayout"/>.</summary>
    [Modifier]
    public static T AlignVerticalCenterWithPanel<T>(this T node, bool align)
        where T : Node
    {
        node.RelativeAlignVerticalCenterWithPanel = align;
        return node;
    }

    /// <summary>Centres this node vertically inside the panel's content box in a <see cref="RelativePanelLayout"/>.</summary>
    public static T AlignVerticalCenterWithPanel<T>(this T node)
        where T : Node => node.AlignVerticalCenterWithPanel(true);

    // ---- Absolute ----

    /// <summary>Sets the distance from the start edge of an <see cref="AbsoluteLayout"/> (left in LTR, right in RTL).</summary>
    [Modifier]
    public static T Start<T>(this T node, float start)
        where T : Node
    {
        node.AbsoluteStart = start;
        return node;
    }

    /// <summary>Sets the distance from the end edge of an <see cref="AbsoluteLayout"/> (right in LTR, left in RTL).</summary>
    [Modifier]
    public static T End<T>(this T node, float end)
        where T : Node
    {
        node.AbsoluteEnd = end;
        return node;
    }

    /// <summary>Sets the distance from the top edge of an <see cref="AbsoluteLayout"/>.</summary>
    [Modifier]
    public static T Top<T>(this T node, float top)
        where T : Node
    {
        node.AbsoluteTop = top;
        return node;
    }

    /// <summary>Sets the distance from the bottom edge of an <see cref="AbsoluteLayout"/>.</summary>
    [Modifier]
    public static T Bottom<T>(this T node, float bottom)
        where T : Node
    {
        node.AbsoluteBottom = bottom;
        return node;
    }

    /// <summary>Sets the stacking order within an <see cref="AbsoluteLayout"/>; higher values sit in front.</summary>
    [Modifier]
    public static T ZIndex<T>(this T node, int zIndex)
        where T : Node
    {
        node.AbsoluteZIndex = zIndex;
        return node;
    }

    /// <summary>Sets the start and top coordinates within an <see cref="AbsoluteLayout"/> from a point.</summary>
    [Modifier]
    public static T At<T>(this T node, Point position)
        where T : Node
    {
        node.AbsoluteStart = position.X;
        node.AbsoluteTop = position.Y;
        return node;
    }

    /// <summary>Sets the start and top coordinates within an <see cref="AbsoluteLayout"/>.</summary>
    public static T At<T>(this T node, float start, float top)
        where T : Node
    {
        node.AbsoluteStart = start;
        node.AbsoluteTop = top;
        return node;
    }
}
