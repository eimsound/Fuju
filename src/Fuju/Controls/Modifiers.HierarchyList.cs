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
}
