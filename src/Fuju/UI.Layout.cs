namespace Fuju;

// Container factories. Horizontal terms are direction-relative: a row flows from the start edge.
public static partial class UI
{
    /// <summary>A container that places its children from top to bottom.</summary>
    public static ColumnLayout Column(params ReadOnlySpan<Node> children)
    {
        var column = new ColumnLayout();
        foreach (Node child in children)
            column.Add(child);
        return column;
    }

    /// <summary>
    /// A container that places its children from the start edge to the end edge: left to right, or
    /// right to left in mirrored layout.
    /// </summary>
    public static RowLayout Row(params ReadOnlySpan<Node> children)
    {
        var row = new RowLayout();
        foreach (Node child in children)
            row.Add(child);
        return row;
    }

    /// <summary>A container that places its children on top of each other, later ones in front.</summary>
    public static StackLayout Stack(params ReadOnlySpan<Node> children)
    {
        var stack = new StackLayout();
        foreach (Node child in children)
            stack.Add(child);
        return stack;
    }

    /// <summary>An empty node that takes a row's or column's free space (a grow factor of one).</summary>
    public static SpacerNode Spacer() => new();

    /// <summary>
    /// A container that places its children from the start edge and wraps them onto new lines when
    /// they no longer fit; <c>.Orientation(Orientation.Vertical)</c> flows top to bottom instead.
    /// </summary>
    public static WrapLayout Wrap(params ReadOnlySpan<Node> children)
    {
        var wrap = new WrapLayout();
        foreach (Node child in children)
            wrap.Add(child);
        return wrap;
    }

    /// <summary>
    /// A scrolling container that shows its content through a clipped viewport. It scrolls where its
    /// own size is limited, so give it <c>.Grow()</c> in a column or a fixed size.
    /// </summary>
    /// <param name="content">The content to scroll.</param>
    /// <param name="axes">The axes to scroll along; vertical by default.</param>
    public static ScrollViewNode ScrollView(Node content, ScrollAxes axes = ScrollAxes.Vertical) => new(content, axes);

    /// <summary>
    /// A scrolling list that creates nodes only for the items in or near its viewport, matched by key
    /// across changes. It takes the same parameters as <c>For</c>, which always creates every item.
    /// Items that scroll out of range are destroyed with their state, except the one that holds the keyboard focus.
    /// </summary>
    /// <param name="source">The tracked sequence. It may be a LINQ query; what its filters read is tracked.</param>
    /// <param name="key">Identifies an item across changes. Keys must be unique.</param>
    /// <param name="template">Creates the node for an item, each time the item is materialised.</param>
    /// <param name="orientation">The axis the items follow each other along; vertical by default.</param>
    public static ListNode<T, TKey> List<T, TKey>(
        Func<IEnumerable<T>> source, Func<T, TKey> key, Func<T, Node> template, Orientation orientation = Orientation.Vertical)
        where TKey : notnull => new(source, key, template, orientation);

    /// <summary>
    /// A lazy list over a hierarchy flattened to its visible rows: the roots and, under each expanded item, its children,
    /// creating nodes only for the rows in or near view. See <see cref="HierarchyListNode{T, TKey}"/>; the tree control
    /// is built on it.
    /// </summary>
    /// <param name="roots">The tracked roots.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique in the whole hierarchy.</param>
    /// <param name="children">An item's children, or <see langword="null"/> for none; read (tracked) only for expanded items.</param>
    /// <param name="template">Creates a row's node, each time the row is materialised; it receives the item and its depth.</param>
    /// <param name="hasChildren">Whether an item can be expanded, if that is cheaper to know than its children.</param>
    public static HierarchyListNode<T, TKey> HierarchyList<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key, Func<T, IEnumerable<T>?> children,
        Func<HierarchyEntry<T>, Node> template, Func<T, bool>? hasChildren = null)
        where TKey : notnull => new(roots, key, children, null, hasChildren, template);

    /// <summary>
    /// A lazy list over a hierarchy whose children are loaded asynchronously, the first time an item is expanded; a
    /// placeholder row (<see cref="HierarchyEntry{T}.IsPlaceholder"/>) stands under it meanwhile.
    /// </summary>
    /// <param name="roots">The tracked roots.</param>
    /// <param name="key">Identifies an item across changes; keys must be unique in the whole hierarchy.</param>
    /// <param name="loadChildren">Loads an item's children; its awaits resume on the UI thread, and its token is cancelled with the list's scope.</param>
    /// <param name="template">Creates a row's node, each time the row is materialised.</param>
    /// <param name="hasChildren">Whether an item can be expanded before its children are loaded; every item can if <see langword="null"/>.</param>
    public static HierarchyListNode<T, TKey> HierarchyList<T, TKey>(Func<IEnumerable<T>> roots, Func<T, TKey> key,
        Func<T, CancellationToken, Task<IEnumerable<T>>> loadChildren, Func<HierarchyEntry<T>, Node> template, Func<T, bool>? hasChildren = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(loadChildren);
        return new(roots, key, null, new HierarchyListNode<T, TKey>.AsyncLoader(loadChildren), hasChildren, template);
    }

    /// <summary>A grid track sized to its content; see <see cref="GridTrack"/>.</summary>
    public static GridTrack Auto => GridTrack.Auto;

    /// <summary>A grid track that takes one share of the remaining space; <c>2 * Star</c> takes two. See <see cref="GridTrack"/>.</summary>
    public static GridTrack Star => GridTrack.Star;

    /// <summary>
    /// A grid with declared columns and as many Auto rows as its children need:
    /// <c>Grid(columns: [Auto, Star, 2 * Star, 120], ...)</c>.
    /// </summary>
    /// <param name="columns">The columns, from the start edge.</param>
    /// <param name="children">The children; place them with <c>.Cell(column, row)</c>, or let them fill the cells in order.</param>
    public static GridLayout Grid(ReadOnlySpan<GridTrack> columns, params ReadOnlySpan<Node> children) =>
        Grid(columns, default, children);

    /// <summary>A grid with declared columns and rows: <c>Grid(columns: [Auto, Star], rows: [Auto, Star], ...)</c>.</summary>
    /// <param name="columns">The columns, from the start edge.</param>
    /// <param name="rows">The rows, from the top; more Auto rows are added as children need them.</param>
    /// <param name="children">The children; place them with <c>.Cell(column, row)</c>, or let them fill the cells in order.</param>
    public static GridLayout Grid(ReadOnlySpan<GridTrack> columns, ReadOnlySpan<GridTrack> rows, params ReadOnlySpan<Node> children)
    {
        var grid = new GridLayout(columns, rows);
        foreach (Node child in children)
            grid.Add(child);
        return grid;
    }

    /// <summary>
    /// A container that scales its single child uniformly to fit the space it is given, keeping its aspect ratio.
    /// </summary>
    /// <param name="child">The child to scale.</param>
    public static ViewboxNode Viewbox(Node child)
    {
        ArgumentNullException.ThrowIfNull(child);
        return new(child);
    }

    /// <summary>
    /// A container that places and sizes its children relative to its own edges and to sibling nodes.
    /// </summary>
    /// <param name="children">The children, placed with <c>.EndOf</c>, <c>.Below</c>, <c>.AlignEndWithPanel</c>, and related modifiers.</param>
    public static RelativePanelLayout RelativePanel(params ReadOnlySpan<Node> children)
    {
        var panel = new RelativePanelLayout();
        foreach (Node child in children)
            panel.Add(child);
        return panel;
    }

    /// <summary>
    /// A container that places each child at explicit coordinates or edge offsets, as WinUI's <c>Canvas</c> panel does.
    /// </summary>
    /// <param name="children">The children, positioned with <c>.Start</c>, <c>.Top</c>, <c>.End</c>, <c>.Bottom</c>, <c>.At</c>, and <c>.ZIndex</c>.</param>
    public static AbsoluteLayout Absolute(params ReadOnlySpan<Node> children)
    {
        var layout = new AbsoluteLayout();
        foreach (Node child in children)
            layout.Add(child);
        return layout;
    }
}
