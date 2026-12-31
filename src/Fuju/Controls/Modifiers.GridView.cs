using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Binds how far a grid is scrolled two ways to reactive state, as
    /// <see cref="ScrollOffset{T}(T, Func{Point}, Action{Point}?)"/> does for a list: the first value is where it opens, a
    /// changed one scrolls it there at once, and a scroll of any kind reports the new offset.
    /// </summary>
    public static GridViewNode<T, TKey> ScrollOffset<T, TKey>(this GridViewNode<T, TKey> grid, Func<Point> offset, Action<Point>? onChanged = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(grid);
        ScrollOffsetBinding.Start(grid.Scroll, offset, onChanged);
        return grid;
    }

    /// <summary>Sets the size of the tiles, in logical pixels.</summary>
    public static GridViewNode<T, TKey> ItemSize<T, TKey>(this GridViewNode<T, TKey> grid, float width, float height)
        where TKey : notnull
    {
        grid.ItemWidth = width;
        grid.ItemHeight = height;
        return grid;
    }

    /// <summary>Has the tiles' size follow a tracked function, such as one that reads a slider: <c>.ItemSize(() =&gt; new Size(Zoom * 4, Zoom * 3))</c>.</summary>
    public static GridViewNode<T, TKey> ItemSize<T, TKey>(this GridViewNode<T, TKey> grid, Func<Size> size)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(size);
        Binding<Size>.Start(grid, size, static (n, v) => ((GridViewNode<T, TKey>)n).ItemSize(v.Width, v.Height));
        return grid;
    }

    /// <summary>Sets the gap between columns and between rows, in logical pixels.</summary>
    public static GridViewNode<T, TKey> ItemSpacing<T, TKey>(this GridViewNode<T, TKey> grid, float spacing)
        where TKey : notnull
    {
        grid.Spacing = spacing;
        return grid;
    }

    /// <summary>Has the gap between columns and between rows follow a tracked function.</summary>
    public static GridViewNode<T, TKey> ItemSpacing<T, TKey>(this GridViewNode<T, TKey> grid, Func<float> spacing)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(spacing);
        Binding<float>.Start(grid, spacing, static (n, v) => ((GridViewNode<T, TKey>)n).Spacing = v);
        return grid;
    }

    /// <summary>Sets how many items can be selected, the grid keeping the selection.</summary>
    public static GridViewNode<T, TKey> Selects<T, TKey>(this GridViewNode<T, TKey> grid, SelectionMode mode)
        where TKey : notnull
    {
        grid.SelectionMode = mode;
        return grid;
    }

    /// <summary>Sets how many items can be selected and binds the selection, the selected items' keys, to the application's state.</summary>
    public static GridViewNode<T, TKey> Selects<T, TKey>(this GridViewNode<T, TKey> grid, SelectionMode mode,
        Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)
        where TKey : notnull
    {
        grid.SelectionMode = mode;
        grid.BindSelection(selected, select);
        return grid;
    }

    /// <summary>
    /// Selects one item at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>).
    /// </summary>
    /// <param name="grid">The control.</param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Stores the key of the item the user selects, or <see langword="null"/> when they deselect it.</param>
    public static GridViewNode<T, TKey> Selects<T, TKey>(this GridViewNode<T, TKey> grid, Func<TKey?> selected, Action<TKey?> select)
        where TKey : class
    {
        grid.SelectionMode = SelectionMode.Single;
        grid.BindSelection(SingleSelection.OfReference(selected), SingleSelection.ToReference(select));
        return grid;
    }

    /// <summary>
    /// Selects one item at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>, with <c>Chosen</c> an <c>int?</c> for <c>int</c> keys).
    /// </summary>
    /// <param name="grid">The control.</param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Stores the key of the item the user selects, or <see langword="null"/> when they deselect it.</param>
    public static GridViewNode<T, TKey> Selects<T, TKey>(this GridViewNode<T, TKey> grid, Func<TKey?> selected, Action<TKey?> select)
        where TKey : struct
    {
        grid.SelectionMode = SelectionMode.Single;
        grid.BindSelection(SingleSelection.OfValue(selected), SingleSelection.ToValue(select));
        return grid;
    }

    /// <summary>
    /// Sets how many items can be selected as a tracked condition holds: <c>.Selects(() =&gt; Choosing, SelectionMode.Multiple,
    /// SelectionMode.None)</c>. The selection itself stays when the mode changes.
    /// </summary>
    /// <param name="grid">The grid view.</param>
    /// <param name="when">The tracked condition.</param>
    /// <param name="then">The mode while it holds.</param>
    /// <param name="otherwise">The mode while it does not.</param>
    public static GridViewNode<T, TKey> Selects<T, TKey>(this GridViewNode<T, TKey> grid, Func<bool> when, SelectionMode then, SelectionMode otherwise)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(when);
        Binding<bool>.Start(grid, when, (n, v) => ((GridViewNode<T, TKey>)n).SelectionMode = v ? then : otherwise);
        return grid;
    }

    /// <summary>
    /// Shows the items in groups, each under a header that spans the grid and stays at the top while its items scroll
    /// (WinUI's <c>GroupStyle</c> in an <c>ItemsWrapGrid</c>). The groups come in the order of their first items; the items
    /// of a group keep the source's order. Selection and the keyboard go through the groups as through one grid.
    /// </summary>
    /// <param name="grid">The grid view.</param>
    /// <param name="group">What an item's group has in common, such as a date; tracked.</param>
    /// <param name="header">Creates a group's header content; its text by default.</param>
    /// <param name="headerHeight">The headers' height, in logical pixels.</param>
    public static GridViewNode<T, TKey> GroupBy<T, TKey, TGroup>(this GridViewNode<T, TKey> grid, Func<T, TGroup> group,
        Func<TGroup, Node>? header = null, float headerHeight = GridViewStyles.DefaultGroupHeaderHeight)
        where TKey : notnull
        where TGroup : notnull
    {
        ArgumentNullException.ThrowIfNull(group);
        grid.SetGrouping(new ItemGrouping<T, TGroup>(group, header), headerHeight);
        return grid;
    }

    /// <summary>Shows content above the items, as wide as the grid, that scrolls with them (<c>ListViewBase.Header</c>).</summary>
    public static GridViewNode<T, TKey> Header<T, TKey>(this GridViewNode<T, TKey> grid, ContentSlot header)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(header);
        grid.SetHeader(UI.Stack(header.ToNode()));
        return grid;
    }

    /// <summary>Shows content below the items, as wide as the grid, that scrolls with them (<c>ListViewBase.Footer</c>).</summary>
    public static GridViewNode<T, TKey> Footer<T, TKey>(this GridViewNode<T, TKey> grid, ContentSlot footer)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(footer);
        grid.SetFooter(UI.Stack(footer.ToNode()));
        return grid;
    }

    /// <summary>
    /// Changes the node of each tile, with any modifier: <c>.ItemContainer((p, tile) =&gt; tile.ToolTip(p.Name)
    /// .ContextMenu(MenuFlyoutItem("Delete", () =&gt; Delete(p))))</c>. The node is the whole tile, which has the keyboard's
    /// focus. Called again, it adds to what was said before.
    /// </summary>
    /// <remarks>
    /// The function runs once for each tile created, as the template does, and is not tracked. A tile disabled here is
    /// neither clicked nor stopped at by the arrows.
    /// </remarks>
    /// <param name="grid">The grid view.</param>
    /// <param name="configure">Changes a tile, given its item.</param>
    public static GridViewNode<T, TKey> ItemContainer<T, TKey>(this GridViewNode<T, TKey> grid, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(configure);
        grid.AddItemConfiguration(configure);
        return grid;
    }

    /// <summary>
    /// Styles the tiles: a tracked function of an item and whether it is selected that returns a style, or
    /// <see langword="null"/> for the grid's own (<see cref="GridViewPresenter.Tile"/>).
    /// </summary>
    public static GridViewNode<T, TKey> ItemStyle<T, TKey>(this GridViewNode<T, TKey> grid, Func<T, bool, Style?> style)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(style);
        grid.SetItemStyle(style);
        return grid;
    }

    /// <summary>Shows the checkmark on selected tiles, or not; it shows by default.</summary>
    public static GridViewNode<T, TKey> ShowsCheckmark<T, TKey>(this GridViewNode<T, TKey> grid, bool shows)
        where TKey : notnull
    {
        grid.SetShowsCheckmark(shows);
        return grid;
    }

    /// <summary>Gives this grid a look of its own instead of the design's (<see cref="Theming.Design.Grids"/>).</summary>
    public static GridViewNode<T, TKey> Presenter<T, TKey>(this GridViewNode<T, TKey> grid, GridViewPresenter presenter)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(presenter);
        grid.SetPresenter(presenter);
        return grid;
    }

    /// <summary>Has typing move to the item whose text starts with what is typed, as in a list view.</summary>
    /// <param name="grid">The grid view.</param>
    /// <param name="text">An item's text.</param>
    public static GridViewNode<T, TKey> TypeAheadText<T, TKey>(this GridViewNode<T, TKey> grid, Func<T, string> text)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(text);
        grid.SetTextOf(text);
        return grid;
    }

    /// <summary>
    /// Sets how the tiles in view slide to their new places when items are inserted, removed or put in another order, while
    /// new tiles fade in and removed ones fade out; <see langword="null"/> has them there at once. WinUI's 400 ms by default.
    /// </summary>
    /// <param name="grid">The grid view.</param>
    /// <param name="motion">The motion, or <see langword="null"/>.</param>
    public static GridViewNode<T, TKey> ItemMotion<T, TKey>(this GridViewNode<T, TKey> grid, Animation.Motion? motion)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(grid);
        grid.MoveMotion = motion;
        return grid;
    }

    /// <summary>
    /// Lets the items of a grid be dragged out of it, to another control, window or application: every selected one when the
    /// tile under the pointer is one of several selected, else that one alone (WinUI's <c>DragItemsStarting</c>).
    /// </summary>
    /// <param name="grid">The grid view.</param>
    /// <param name="content">
    /// What a drag of these items offers, or <see langword="null"/> not to drag them out: called when the drag starts, with
    /// the items in the grid's order.
    /// </param>
    /// <param name="ended">
    /// Called when the drag ends, with the items and what the drop did: after <see cref="DragEffects.Move"/> the application
    /// removes them. A drop that only put them elsewhere in the grid (<c>.OnReorder(...)</c>) ends as one that nothing took.
    /// </param>
    public static GridViewNode<T, TKey> DragItems<T, TKey>(this GridViewNode<T, TKey> grid, Func<IReadOnlyList<T>, DragContent?> content,
        Action<IReadOnlyList<T>, DragResult>? ended = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        grid.SetDragged(content, ended);
        return grid;
    }

    /// <summary>
    /// Lets the user drag tiles to other places. The grid shows where the tile would go and scrolls near its edges; the
    /// application moves the item in its state, and with it the other selected ones when it is one of several
    /// (<see cref="ListViewReorderEventArgs{T}.Items"/>). <c>Alt</c>+<c>Shift</c> and an arrow moves
    /// the current tile, and those selected with it, by one place. A grouped grid does not reorder.
    /// </summary>
    /// <param name="grid">The grid view.</param>
    /// <param name="reorder">Called when a tile is dropped at another place.</param>
    /// <param name="canDrag">Optionally says whether an item can be dragged.</param>
    /// <param name="canDrop">Optionally says whether it can go where it is held.</param>
    public static GridViewNode<T, TKey> OnReorder<T, TKey>(this GridViewNode<T, TKey> grid, Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag = null, Func<ListViewReorderEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(reorder);
        grid.SetReorder(reorder, canDrag, canDrop);
        return grid;
    }
}
