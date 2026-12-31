using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Binds how far a tree is scrolled two ways to reactive state, as
    /// <see cref="ScrollOffset{T}(T, Func{Point}, Action{Point}?)"/> does for a list: the first value is where it opens, a
    /// changed one scrolls it there at once, and a scroll of any kind reports the new offset.
    /// </summary>
    public static TreeViewNode<T, TKey> ScrollOffset<T, TKey>(this TreeViewNode<T, TKey> tree, Func<Point> offset, Action<Point>? onChanged = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tree);
        ScrollOffsetBinding.Start(tree.Rows, offset, onChanged);
        return tree;
    }

    /// <summary>Sets how many items can be selected, the tree keeping the selection.</summary>
    public static TreeViewNode<T, TKey> Selects<T, TKey>(this TreeViewNode<T, TKey> tree, SelectionMode mode)
        where TKey : notnull
    {
        tree.SelectionKind = mode;
        return tree;
    }

    /// <summary>
    /// Sets how many items can be selected and binds the selection to the application's state: the selected items'
    /// keys, replaced by a new set on every change.
    /// </summary>
    public static TreeViewNode<T, TKey> Selects<T, TKey>(this TreeViewNode<T, TKey> tree, SelectionMode mode,
        Func<IReadOnlySet<TKey>> selected, Action<IReadOnlySet<TKey>> select)
        where TKey : notnull
    {
        tree.SelectionKind = mode;
        tree.BindSelection(selected, select);
        return tree;
    }

    /// <summary>
    /// Selects one item at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>).
    /// </summary>
    /// <param name="tree">The control.</param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Stores the key of the item the user selects, or <see langword="null"/> when they deselect it.</param>
    public static TreeViewNode<T, TKey> Selects<T, TKey>(this TreeViewNode<T, TKey> tree, Func<TKey?> selected, Action<TKey?> select)
        where TKey : class
    {
        tree.SelectionKind = SelectionMode.Single;
        tree.BindSelection(SingleSelection.OfReference(selected), SingleSelection.ToReference(select));
        return tree;
    }

    /// <summary>
    /// Selects one item at most and binds its key to the application's state, <see langword="null"/> for none
    /// (<c>.Selects(() =&gt; Chosen, k =&gt; Chosen = k)</c>, with <c>Chosen</c> an <c>int?</c> for <c>int</c> keys).
    /// </summary>
    /// <param name="tree">The control.</param>
    /// <param name="selected">The selected item's key; tracked. A key no item has selects none.</param>
    /// <param name="select">Stores the key of the item the user selects, or <see langword="null"/> when they deselect it.</param>
    public static TreeViewNode<T, TKey> Selects<T, TKey>(this TreeViewNode<T, TKey> tree, Func<TKey?> selected, Action<TKey?> select)
        where TKey : struct
    {
        tree.SelectionKind = SelectionMode.Single;
        tree.BindSelection(SingleSelection.OfValue(selected), SingleSelection.ToValue(select));
        return tree;
    }

    /// <summary>
    /// Binds which items are expanded to the application's state: <paramref name="isExpanded"/> is read (tracked) for the
    /// visible items, and the tree calls <paramref name="setExpanded"/> when the user expands or collapses one. Without it
    /// the tree keeps the expansion itself, every item collapsed at first.
    /// </summary>
    public static TreeViewNode<T, TKey> Expanded<T, TKey>(this TreeViewNode<T, TKey> tree, Func<T, bool> isExpanded, Action<T, bool> setExpanded)
        where TKey : notnull
    {
        tree.Rows.BindExpansion(isExpanded, setExpanded);
        return tree;
    }

    /// <summary>Calls a handler when an item is invoked: clicked, or <c>Enter</c> on the current item (WinUI's <c>ItemInvoked</c>).</summary>
    public static TreeViewNode<T, TKey> OnItemInvoked<T, TKey>(this TreeViewNode<T, TKey> tree, Action<T> invoked)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(invoked);
        tree.SetInvoked(invoked);
        return tree;
    }

    /// <summary>Sets the text that type-ahead matches typed characters against; the item's <c>ToString()</c> by default.</summary>
    public static TreeViewNode<T, TKey> TypeAheadText<T, TKey>(this TreeViewNode<T, TKey> tree, Func<T, string> text)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(text);
        tree.SetTextOf(text);
        return tree;
    }

    /// <summary>
    /// Enables drag-and-drop reordering of items in the tree. Holding the drag near an end scrolls the tree, and over a
    /// collapsed item for a second expands it; a dragged item that is selected takes the other selected ones with it
    /// (<see cref="TreeViewReorderEventArgs{T}.Items"/>). <c>Alt</c>+<c>Shift</c> and an arrow collapses the current item and
    /// moves it by one place among its siblings.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="reorder">Called when a dragged item is dropped onto a valid location.</param>
    /// <param name="canDrag">Optionally determines whether an item can start a drag; by default every item can be dragged.</param>
    /// <param name="canDrop">Optionally determines whether a proposed drop location is allowed while hovering.</param>
    public static TreeViewNode<T, TKey> OnReorder<T, TKey>(
        this TreeViewNode<T, TKey> tree,
        Action<TreeViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag = null,
        Func<TreeViewReorderEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(reorder);
        tree.Rows.Reorder ??= new TreeReorderController<T, TKey>(tree, tree.Rows, () => tree.ItemPresenter);
        tree.Rows.Reorder.UpdateHandlers(reorder, canDrag, canDrop);
        return tree;
    }

    /// <summary>
    /// Lets the items of a tree be dragged out of it, as
    /// <see cref="DragItems{T, TKey}(HierarchyListNode{T, TKey}, Func{IReadOnlyList{T}, DragContent?}, Action{IReadOnlyList{T}, DragResult}?)"/> does those of a hierarchy list.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="content">What a drag of these items offers, or <see langword="null"/> not to drag them out.</param>
    /// <param name="ended">Called when the drag ends, with the items and what the drop did.</param>
    public static TreeViewNode<T, TKey> DragItems<T, TKey>(this TreeViewNode<T, TKey> tree, Func<IReadOnlyList<T>, DragContent?> content,
        Action<IReadOnlyList<T>, DragResult>? ended = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tree);
        tree.Rows.DragItems(content, ended);
        return tree;
    }

    /// <summary>
    /// Sets the height of a tree's rows, 32 by default, or <see cref="float.NaN"/> for rows as high as their content and at
    /// least 32.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="height">The height in logical pixels, the 2 px above and below a row's backplate included.</param>
    [Modifier]
    public static TreeViewNode<T, TKey> ItemHeight<T, TKey>(this TreeViewNode<T, TKey> tree, float height)
        where TKey : notnull
    {
        tree.ItemExtent = height;
        return tree;
    }

    /// <summary>Has a tree draw its rows with a presenter of its own instead of the design's; see <see cref="ListPresenter"/>.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="presenter">How the rows look.</param>
    public static TreeViewNode<T, TKey> ItemPresenter<T, TKey>(this TreeViewNode<T, TKey> tree, ListPresenter presenter)
        where TKey : notnull
    {
        tree.ItemPresenter = presenter;
        return tree;
    }

    /// <summary>Sets whether rows show a check box in <see cref="SelectionMode.Toggle"/>; they do by default.</summary>
    /// <param name="tree">The tree.</param>
    /// <param name="shows">Whether they do.</param>
    [Modifier]
    public static TreeViewNode<T, TKey> CheckBoxes<T, TKey>(this TreeViewNode<T, TKey> tree, bool shows)
        where TKey : notnull
    {
        tree.ShowsCheckBoxes = shows;
        return tree;
    }

    /// <summary>
    /// Sets whether an item goes with those under it in <see cref="SelectionMode.Toggle"/>; it does by default, as in WinUI.
    /// Checking an item checks everything under it, an item is checked once all of its children are, and it shows a dash
    /// while only some are.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="cascades">Whether it does; <see langword="false"/> for items that are each selected on their own.</param>
    /// <remarks>
    /// The tree reads the children of expanded items only, so a selected key stands for everything under its item:
    /// children read later are selected with it. Taking one out replaces the key by those of the item's other children. A
    /// disabled item goes with the one above it.
    /// </remarks>
    [Modifier]
    public static TreeViewNode<T, TKey> CascadeSelection<T, TKey>(this TreeViewNode<T, TKey> tree, bool cascades)
        where TKey : notnull
    {
        tree.CascadesSelection = cascades;
        return tree;
    }

    /// <summary>
    /// Sets what stands under an item while its children load, in place of the design's loading indicator, where the
    /// children's content will be.
    /// </summary>
    /// <param name="tree">The tree, made with a function that loads children.</param>
    /// <param name="content">Makes it, given the item whose children are loading.</param>
    public static TreeViewNode<T, TKey> LoadingContent<T, TKey>(this TreeViewNode<T, TKey> tree, Func<T, Node> content)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(content);
        tree.SetLoadingContent(content);
        return tree;
    }

    /// <summary>
    /// Calls a handler when loading an item's children fails, after the item is collapsed again; without one the
    /// application's handler of unobserved errors is told. Expanding the item again loads again.
    /// </summary>
    /// <param name="tree">The tree, made with a function that loads children.</param>
    /// <param name="failed">Called with the item and what the load threw.</param>
    public static TreeViewNode<T, TKey> OnLoadFailed<T, TKey>(this TreeViewNode<T, TKey> tree, Action<T, Exception> failed)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(failed);
        tree.Rows.LoadFailed = failed;
        return tree;
    }

    /// <summary>
    /// Calls <paramref name="configure"/> with each row the tree makes, to put any modifier on the whole row: a context
    /// menu, a tooltip, a test identifier, a drag of its own, <c>.Enter(...)</c> and <c>.Exit(...)</c>.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="configure">
    /// Called once for each row made (rows are made as they come into view), after its own modifiers, with the item and the
    /// row; not tracked. The row of an item's children loading is not one.
    /// </param>
    /// <remarks>
    /// The menu key and <c>Shift</c>+<c>F10</c> open the current row's menu, and its tooltip opens for the keyboard as for
    /// the pointer. A <c>.DragSource(...)</c> takes the place of the drag of <c>.OnReorder(...)</c> and <c>.DragItems(...)</c>.
    /// </remarks>
    public static TreeViewNode<T, TKey> ItemContainer<T, TKey>(this TreeViewNode<T, TKey> tree, Action<T, Node> configure)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(configure);
        tree.SetItemContainer(configure);
        return tree;
    }

    /// <summary>
    /// Sets which items can be used. A disabled one is drawn so, and clicks, the keyboard, ranges and <c>Control</c>+<c>A</c>
    /// pass over it, whether its row is in view or not.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="isEnabled">Whether an item can be used; tracked for the rows there are.</param>
    public static TreeViewNode<T, TKey> ItemEnabled<T, TKey>(this TreeViewNode<T, TKey> tree, Func<T, bool> isEnabled)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(isEnabled);
        tree.SetItemEnabled(isEnabled);
        return tree;
    }
}
