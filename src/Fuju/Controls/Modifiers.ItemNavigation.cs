using Fuju.Input;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Gives a list whose rows are the application's own a list view's selection and keyboard: one <c>Tab</c> stop, the
    /// arrows, <c>Home</c>, <c>End</c> and the page keys, <c>Space</c>, <c>Enter</c>, typing to an item, and clicks that
    /// select; see <see cref="ItemNavigator{TKey}"/>. The template reads the navigator for how a row looks.
    /// </summary>
    /// <param name="list">The list. Section headers (<c>.StickyHeaders(...)</c>) and disabled rows are passed over.</param>
    /// <param name="navigator">The selection and the current item; one per list.</param>
    /// <param name="invoked">Called when an item is clicked, or <c>Enter</c> is pressed on it.</param>
    /// <param name="text">The text typing matches; the item's <c>ToString()</c> by default.</param>
    /// <param name="isEnabled">
    /// Whether an item can be used, tracked for its row; every one can if <see langword="null"/>. Say it here rather than
    /// only with <c>.Enabled(...)</c> on the row, which the list cannot see of rows out of view.
    /// </param>
    /// <remarks>
    /// Accessibility: the list is a list box of options with their selected state and position, or a list of list items with
    /// <see cref="SelectionMode.None"/>; <c>.Role(...)</c> on the list or a row says otherwise.
    /// </remarks>
    /// <example>
    /// <code>
    /// var places = new ItemNavigator&lt;string&gt;();
    /// List(() =&gt; Places, p =&gt; p.Path, p =&gt; Text(p.Name)
    ///         .Padding(12, 8)
    ///         .Style(() =&gt; places.IsSelected(p.Path) ? Chosen : Plain))
    ///     .ItemNavigation(places, p =&gt; Open(p));
    /// </code>
    /// </example>
    public static ListNode<T, TKey> ItemNavigation<T, TKey>(this ListNode<T, TKey> list, ItemNavigator<TKey> navigator,
        Action<T>? invoked = null, Func<T, string>? text = null, Func<T, bool>? isEnabled = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(navigator);
        var source = new ListItemSource<T, TKey>(list) { Invoked = invoked, Enabled = isEnabled };
        if (text is not null)
            source.Text = text;
        list.ItemsTakePresses = true;
        list.ItemSelection = navigator.Selection;
        if (list.Reorder is { } reorder)
            reorder.Selection = navigator.Selection;
        navigator.Attach(list, source);
        list.AddItemPrepared((node, index) =>
        {
            if (list.IsHeaderIndex(index))
                return;
            navigator.AttachItem(node, list.KeyAt(index));
            source.BindEnabled(node, list[index]);
        });
        return list;
    }

    /// <summary>
    /// Gives a hierarchy list whose rows are the application's own a tree's selection and keyboard: what
    /// <see cref="ItemNavigation{T, TKey}(ListNode{T, TKey}, ItemNavigator{TKey}, Action{T}?, Func{T, string}?, Func{T, bool}?)"/> gives a
    /// list, and the arrows along the row, which expand an item or move to its first child, and collapse it or move to its
    /// parent; <c>*</c> expands an item's siblings.
    /// </summary>
    /// <param name="list">The hierarchy list. Placeholders and disabled rows are passed over.</param>
    /// <param name="navigator">The selection and the current item; one per list.</param>
    /// <param name="invoked">Called when an item is clicked, or <c>Enter</c> is pressed on it.</param>
    /// <param name="text">The text typing matches; the item's <c>ToString()</c> by default.</param>
    /// <param name="isEnabled">
    /// Whether an item can be used, tracked for its row; every one can if <see langword="null"/>. Say it here rather than
    /// only with <c>.Enabled(...)</c> on the row, which the list cannot see of rows out of view.
    /// </param>
    /// <remarks>
    /// Accessibility: the list is a tree of tree items with their level, position among their siblings, and expanded and
    /// selected states.
    /// </remarks>
    public static HierarchyListNode<T, TKey> ItemNavigation<T, TKey>(this HierarchyListNode<T, TKey> list, ItemNavigator<TKey> navigator,
        Action<T>? invoked = null, Func<T, string>? text = null, Func<T, bool>? isEnabled = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(navigator);
        var source = new HierarchyItemSource<T, TKey>(list) { Invoked = invoked, Enabled = isEnabled, Navigator = navigator };
        if (text is not null)
            source.Text = text;
        list.ItemsTakePresses = true;
        list.ItemSelection = navigator.Selection;
        if (list.Reorder is { } reorder)
            reorder.Selection = navigator.Selection;
        navigator.Attach(list, source);
        list.AddItemPrepared((node, index) =>
        {
            if (list[index].IsPlaceholder)
                return;
            navigator.AttachItem(node, list.KeyAt(index));
            source.BindEnabled(node, list[index].Item);
        });
        return list;
    }

    /// <summary>
    /// Gives the items of a <c>For</c> a list view's selection and keyboard, as
    /// <see cref="ItemNavigation{T, TKey}(ListNode{T, TKey}, ItemNavigator{TKey}, Action{T}?, Func{T, string}?, Func{T, bool}?)"/> gives a
    /// list: the container takes the focus, and the arrows go to the nearest item that way, in a column, a row or rows that
    /// wrap.
    /// </summary>
    /// <param name="container">The node the items are in, directly or deeper: it takes the focus for them.</param>
    /// <param name="navigator">The selection and the current item; one per container.</param>
    /// <param name="items">The items. Hidden and disabled ones are passed over.</param>
    /// <param name="invoked">Called when an item is clicked, or <c>Enter</c> is pressed on it.</param>
    /// <param name="text">The text typing matches; the item's <c>ToString()</c> by default.</param>
    /// <example>
    /// <code>
    /// ForNode&lt;Tag, int&gt; tags = For(() =&gt; Tags, t =&gt; t.Id, t =&gt; Chip(t));
    /// Wrap(tags).ItemNavigation(navigator, tags);
    /// </code>
    /// </example>
    public static TNode ItemNavigation<TNode, T, TKey>(this TNode container, ItemNavigator<TKey> navigator, ForNode<T, TKey> items,
        Action<T>? invoked = null, Func<T, string>? text = null)
        where TNode : Node
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(items);
        var source = new ForItemSource<T, TKey>(container, items) { Invoked = invoked };
        if (text is not null)
            source.Text = text;
        navigator.Attach(container, source);
        items.SetItemPrepared((node, item) => navigator.AttachItem(node, items.KeyOf(item)));
        return container;
    }
}
