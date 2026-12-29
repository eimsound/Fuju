namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Binds which items of a hierarchy list are expanded to the application's state, as
    /// <see cref="Expanded{T, TKey}(TreeViewNode{T, TKey}, Func{T, bool}, Action{T, bool})"/> does for a tree:
    /// <paramref name="isExpanded"/> is read (tracked) for every visible item that can have children, and the list calls
    /// <paramref name="setExpanded"/> when the user expands or collapses one
    /// (<see cref="HierarchyListNode{T, TKey}.SetExpanded"/>); the rows follow when the state the getter read changes.
    /// Without it the list keeps the expansion itself, every item collapsed at first.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="isExpanded">Whether an item is expanded; tracked.</param>
    /// <param name="setExpanded">Called with the item and its new expansion when the user expands or collapses it.</param>
    /// <example><c>HierarchyList(() =&gt; roots, f =&gt; f.Path, f =&gt; f.Children, row =&gt; …).Expanded(f =&gt; Open.Contains(f.Path), (f, open) =&gt; …)</c></example>
    public static HierarchyListNode<T, TKey> Expanded<T, TKey>(this HierarchyListNode<T, TKey> list, Func<T, bool> isExpanded, Action<T, bool> setExpanded)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        list.BindExpansion(isExpanded, setExpanded);
        return list;
    }

    /// <summary>
    /// Calls a handler when loading an item's children fails, after the item is collapsed again; without one the
    /// application's handler of unobserved errors is told. Expanding the item again loads again.
    /// </summary>
    /// <param name="list">The list, made with a function that loads children.</param>
    /// <param name="failed">Called with the item and what the load threw.</param>
    public static HierarchyListNode<T, TKey> OnLoadFailed<T, TKey>(this HierarchyListNode<T, TKey> list, Action<T, Exception> failed)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(failed);
        list.LoadFailed = failed;
        return list;
    }

    /// <summary>
    /// Lets the items of a hierarchy list be moved by dragging, as a tree's: a line or an outline shows where an item would
    /// go, holding the drag near an end scrolls the list, and over a collapsed item for a second expands it. With
    /// <c>.ItemNavigation(...)</c>, a dragged item that is selected takes the other selected ones with it.
    /// </summary>
    /// <param name="list">The list. It becomes a drop target for its own items; a row that starts a drag of its own keeps it.</param>
    /// <param name="reorder">Called when an item is dropped; it moves the items in the application's state.</param>
    /// <param name="canDrag">Whether an item can be dragged; every one can if <see langword="null"/>.</param>
    /// <param name="canDrop">Whether the item may go where it is being dragged.</param>
    public static HierarchyListNode<T, TKey> OnReorder<T, TKey>(
        this HierarchyListNode<T, TKey> list,
        Action<TreeViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag = null,
        Func<TreeViewReorderEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(reorder);
        list.Reorder ??= new TreeReorderController<T, TKey>(list, list, static () => Theming.AppTheme.Design.Lists) { Selection = list.ItemSelection };
        list.Reorder.UpdateHandlers(reorder, canDrag, canDrop);
        return list;
    }
}
