namespace Fuju;

public static partial class Modifiers
{
    /// <summary>Sets how many items can be selected in a <see cref="ListViewNode{T, TKey}"/>.</summary>
    public static ListViewNode<T, TKey> Selects<T, TKey>(this ListViewNode<T, TKey> list, SelectionMode mode)
        where TKey : notnull
    {
        list.SelectionKind = mode;
        return list;
    }

    /// <summary>
    /// Sets how many items can be selected in a <see cref="ListViewNode{T, TKey}"/> and binds the selection to
    /// application state.
    /// </summary>
    public static ListViewNode<T, TKey> Selects<T, TKey>(
        this ListViewNode<T, TKey> list,
        SelectionMode mode,
        Func<IReadOnlySet<TKey>> selected,
        Action<IReadOnlySet<TKey>> select)
        where TKey : notnull
    {
        list.SelectionKind = mode;
        list.BindSelection(selected, select);
        return list;
    }

    /// <summary>
    /// Sets the fixed extent along the list's flow axis (height when vertical, width when horizontal), or
    /// <see cref="float.NaN"/> for items sized to their content.
    /// </summary>
    public static ListViewNode<T, TKey> ItemHeight<T, TKey>(this ListViewNode<T, TKey> list, float height)
        where TKey : notnull
    {
        list.ItemExtent = height;
        return list;
    }

    /// <summary>Calls <paramref name="invoked"/> when an item is clicked or activated with <c>Enter</c>.</summary>
    public static ListViewNode<T, TKey> OnItemInvoked<T, TKey>(this ListViewNode<T, TKey> list, Action<T> invoked)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(invoked);
        list.SetInvoked(invoked);
        return list;
    }

    /// <summary>Sets the text matched by type-ahead navigation; the item's <c>ToString()</c> by default.</summary>
    public static ListViewNode<T, TKey> TypeAheadText<T, TKey>(this ListViewNode<T, TKey> list, Func<T, string> text)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(text);
        list.SetTextOf(text);
        return list;
    }

    /// <summary>Enables drag-and-drop reordering of items in the list view.</summary>
    /// <param name="list">The list view.</param>
    /// <param name="reorder">Called when a dragged item is dropped onto a valid insertion point.</param>
    /// <param name="canDrag">Optionally determines whether an item can start a drag.</param>
    /// <param name="canDrop">Optionally determines whether a proposed drop location is allowed.</param>
    public static ListViewNode<T, TKey> OnReorder<T, TKey>(
        this ListViewNode<T, TKey> list,
        Action<ListViewReorderEventArgs<T>> reorder,
        Func<T, bool>? canDrag = null,
        Func<ListViewReorderEventArgs<T>, bool>? canDrop = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(reorder);
        if (list.ReorderController is ListReorderController<T, TKey> existing)
            existing.UpdateHandlers(reorder, canDrag, canDrop);
        else
            list.ReorderController = new ListReorderController<T, TKey>(list, reorder, canDrag, canDrop);
        return list;
    }
}
