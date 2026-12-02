namespace Fuju;

public static partial class Modifiers
{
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

    /// <summary>Enables drag-and-drop reordering of items in the tree.</summary>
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
        if (tree.ReorderController is TreeReorderController<T, TKey> existing)
            existing.UpdateHandlers(reorder, canDrag, canDrop);
        else
            tree.ReorderController = new TreeReorderController<T, TKey>(tree, reorder, canDrag, canDrop);
        return tree;
    }
}
